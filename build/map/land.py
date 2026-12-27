"""Finds the terrain, the ground in every month and the river borders of all provinces.

Usage: python land.py <built scenario.json> <scenario.source.json> <data folder>
The data folder holds land/ (see fetch_land.py), NE2.tif and rivers.geojson. Writes "rivers" and "provinces" in the
section "land" of the source file. All other values there are maintained by hand. See docs/map-data.md.
"""
import collections
import gzip
import json
import math
import os
import re
import sys
from functools import lru_cache
from multiprocessing import Pool

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
from scipy.spatial import cKDTree

from fetch_land import YEARS, ZOOM

Image.MAX_IMAGE_PIXELS = None
TILE = 256
WIDTH = 2 ** ZOOM * TILE

# Where the rules below miss what the land was like at the time or is known for.
OVERRIDES = {
    'province.be-wlx': 'forest',  # Ardennes
    'province.by-br': 'marsh', 'province.ua-56': 'marsh',  # Pripet marshes
    'province.nl-fl': 'marsh', 'province.nl-fr': 'marsh',
}


def pixel_x(lon):
    return (np.asarray(lon) + 180) / 360 * WIDTH


def pixel_y(lat):
    return (1 - np.arcsinh(np.tan(np.radians(np.clip(lat, -85, 85)))) / np.pi) / 2 * WIDTH


def latitude(y):
    return np.degrees(np.arctan(np.sinh(np.pi * (1 - 2 * np.asarray(y) / WIDTH))))


def month_sums(path):
    """Sum and number of the daily values per station, month and kind. Values with a quality flag are left out."""
    temperature, rain = collections.defaultdict(lambda: [0, 0]), collections.defaultdict(lambda: [0, 0])
    with gzip.open(path, 'rt') as lines:
        for line in lines:
            field = line.split(',')
            if field[5]:
                continue
            if field[2] in ('TMAX', 'TMIN', 'TAVG'):
                entry = temperature[field[0], int(field[1][4:6]), field[2]]
            elif field[2] == 'PRCP':
                entry = rain[field[0], int(field[1][4:6])]
            else:
                continue
            entry[0] += int(field[3])
            entry[1] += 1
    return dict(temperature), dict(rain)


class Climate:
    """Monthly temperature (°C) and rain (mm) between the stations."""

    def __init__(self, folder):
        temperature, rain = collections.defaultdict(list), collections.defaultdict(list)
        with Pool(len(YEARS)) as pool:
            for warm, wet in pool.map(month_sums, [f'{folder}/{year}.csv.gz' for year in YEARS]):
                for key, (total, days) in warm.items():
                    if days >= 20:
                        temperature[key].append(total / days / 10)
                for key, (total, days) in wet.items():
                    if days >= 20:
                        rain[key].append(total / days / 10 * 30.4)
        stations = {}
        with open(f'{folder}/stations.txt') as lines:
            for line in lines:
                stations[line[:11]] = float(line[12:20]), float(line[21:30]), float(line[31:37])

        def mean(values):
            return sum(values) / len(values)

        def temperature_of(station, month):
            high, low = temperature.get((station, month, 'TMAX')), temperature.get((station, month, 'TMIN'))
            if high and low:
                return (mean(high) + mean(low)) / 2
            average = temperature.get((station, month, 'TAVG'))
            return mean(average) if average else None

        self.temperature = self.table(stations, temperature_of)
        self.rain = self.table(stations, lambda station, month: mean(rain[station, month]) if (station, month) in rain else None)

    @staticmethod
    def table(stations, value):
        points, values = [], []
        for station, (lat, lon, height) in stations.items():
            year = [value(station, month) for month in range(1, 13)]
            if height > -900 and all(entry is not None for entry in year):
                points.append((lat, lon, height))
                values.append(year)
        points = np.array(points)
        return cKDTree(Climate.on_globe(points[:, 0], points[:, 1])), points[:, 2], np.array(values)

    @staticmethod
    def on_globe(lat, lon):
        lat, lon = np.radians(lat), np.radians(lon)
        return np.stack([np.cos(lat) * np.cos(lon), np.cos(lat) * np.sin(lon), np.sin(lat)], -1) * 6371

    @staticmethod
    def between(table, lat, lon, height=None):
        """Mean of the points, each from its eight nearest stations. It gets 6 °C colder per 1000 m."""
        tree, heights, values = table
        distance, index = tree.query(Climate.on_globe(lat, lon), k=8)
        weight = 1 / (distance + 20) ** 2
        weight /= weight.sum(1, keepdims=True)
        found = values[index]
        if height is not None:
            found = found + ((heights[index] - height[:, None]) * 0.006)[..., None]
        return (found * weight[..., None]).sum(1).mean(0)


class Land:
    def __init__(self, folder):
        self.folder = f'{folder}/land'
        self.cover = np.asarray(Image.open(f'{folder}/NE2.tif').convert('RGB'))
        self.climate = Climate(self.folder)
        self.random = np.random.default_rng(1)

    @lru_cache(400)
    def tile(self, x, y):
        path = f'{self.folder}/{x % 2 ** ZOOM}_{y}.png'
        if not os.path.exists(path):
            return np.zeros((TILE, TILE), np.float32)
        rgb = np.asarray(Image.open(path).convert('RGB')).astype(np.float32)
        return rgb[..., 0] * 256 + rgb[..., 1] + rgb[..., 2] / 256 - 32768

    def elevation(self, x0, y0, x1, y1):
        out = np.zeros((y1 - y0, x1 - x0), np.float32)
        for tx in range(x0 // TILE, (x1 - 1) // TILE + 1):
            for ty in range(max(0, y0 // TILE), min(2 ** ZOOM - 1, (y1 - 1) // TILE) + 1):
                a, b = max(x0, tx * TILE), min(x1, (tx + 1) * TILE)
                c, d = max(y0, ty * TILE), min(y1, (ty + 1) * TILE)
                out[c - y0:d - y0, a - x0:b - x0] = self.tile(tx, ty)[c - ty * TILE:d - ty * TILE, a - tx * TILE:b - tx * TILE]
        return out

    def measure(self, province):
        """Means over the area: relief within 15 km, share of steep land, forest and desert, temperature and rain."""
        reliefs, weights, colours, heights, lats, lons = [], [], [], [], [], []
        for polygon in province['polygons']:
            shell = np.array(polygon[0], float).reshape(-1, 2) / 1e4
            x, y = pixel_x(shell[:, 0]), pixel_y(shell[:, 1])
            x0, x1, y0, y1 = int(x.min()) - 1, int(x.max()) + 2, int(y.min()) - 1, int(y.max()) + 2
            image = Image.new('L', (x1 - x0, y1 - y0), 0)
            ImageDraw.Draw(image).polygon(list(zip(x - x0, y - y0)), fill=1, outline=1)
            mask = np.asarray(image) > 0
            if not mask.any():
                continue
            radius = max(1, round(7.5 / (2.445 * math.cos(math.radians(latitude((y0 + y1) / 2))))))
            edge = radius + 1
            ground = np.maximum(self.elevation(x0 - edge, y0 - edge, x1 + edge, y1 + edge), 0)
            relief = nd.maximum_filter(ground, 2 * radius + 1) - nd.minimum_filter(ground, 2 * radius + 1)
            yy, xx = np.nonzero(mask)
            weight = 1
            if len(yy) > 20000:
                chosen, weight = self.random.choice(len(yy), 20000, False), len(yy) / 20000
                yy, xx = yy[chosen], xx[chosen]
            lat, lon = latitude(yy + y0 + .5), (xx + x0 + .5) / WIDTH * 360 - 180
            scale = self.cover.shape[1] / 360
            colours.append(self.cover[
                np.clip(((90 - lat) * scale).astype(int), 0, self.cover.shape[0] - 1),
                ((lon + 180) * scale).astype(int) % self.cover.shape[1]].astype(float))
            reliefs.append(relief[edge:-edge, edge:-edge][yy, xx])
            heights.append(ground[edge:-edge, edge:-edge][yy, xx])
            weights.append(np.cos(np.radians(lat)) ** 2 * weight)
            lats.append(lat)
            lons.append(lon)
        relief, colour, height, lat, lon, weight = map(np.concatenate, (reliefs, colours, heights, lats, lons, weights))
        weight /= weight.sum()
        red, green, blue = colour.T
        light = colour.mean(1)
        forest = np.clip((green - red + 4) / 26, 0, 1) * .5 + np.clip((205 - light) / 70, 0, 1) * .5
        desert = np.clip((light - 178) / 34, 0, 1) * np.clip((red - blue - 14) / 26, 0, 1)
        sample = self.random.choice(len(weight), min(40, len(weight)), False, weight if (weight > 0).sum() >= 40 else None)

        def mean(values):
            return float((values * weight).sum())

        return dict(
            people=province['population'] * 1000 / max(1, province['area']),
            latitude=mean(lat),
            relief=mean(relief),
            steep=mean(relief > 600),
            forest=mean(forest > .55),
            desert=mean(desert),
            darkest=min(round(mean(band)) for band in (red, green, blue)),
            temperature=[round(float(v), 1) for v in Climate.between(self.climate.temperature, lat[sample], lon[sample], height[sample])],
            rain=[round(float(v)) for v in Climate.between(self.climate.rain, lat[sample], lon[sample])])


def terrain_of(province, land):
    """The first kind that fits. All limits are our own estimates."""
    if province in OVERRIDES:
        return OVERRIDES[province]
    people, rain = land['people'], sum(land['rain'])
    if people >= 700 and land['relief'] < 400:
        return 'urban'
    if land['relief'] >= 550 or land['steep'] >= .4:
        return 'mountains'
    bright = land['darkest'] > 150 and land['temperature'][6] > 15 and abs(land['latitude']) < 50
    if (land['desert'] >= .5 and rain < 350 and people < 30) or (rain < 250 and people < 15 and bright):
        return 'desert'
    if land['forest'] >= .5 and abs(land['latitude']) < 22 and rain >= 1300 and people < 60:
        return 'jungle'
    if land['relief'] >= 200:
        return 'hills'
    return 'forest' if land['forest'] >= .5 and people < 35 else 'plains'


def ground_of(land):
    """A letter per month: snow below -2 °C, mud in very wet months and in cool ones next to snow, otherwise dry."""
    temperature, rain = land['temperature'], land['rain']
    snow = [value < -2 for value in temperature]
    return ''.join(
        'S' if snow[month]
        else 'M' if rain[month] >= 220 or (temperature[month] < 7 and (snow[month - 1] or snow[(month + 1) % 12]))
        else 'D' for month in range(12))


def river_borders(provinces, path):
    """Pairs of neighbours whose common border follows a large river over at least half its length."""
    stretch = np.array([.65, 1])  # degrees of longitude are shorter
    points = []
    with open(path) as source:
        features = json.load(source)['features']
    for feature in features:
        shape = feature['geometry']
        if not shape or feature['properties']['scalerank'] > 7:
            continue
        for line in [shape['coordinates']] if shape['type'] == 'LineString' else shape['coordinates']:
            line = np.array(line)[:, :2]
            for a, b in zip(line, line[1:]):
                count = max(1, int(np.hypot(*(b - a)) / .02))
                points += [a + (b - a) * k / count for k in range(count)]
    tree = cKDTree(np.array(points) * stretch)
    owner, borders = {}, collections.defaultdict(list)
    for province in provinces:
        for polygon in province['polygons']:
            for ring in polygon:
                corners = [tuple(ring[k:k + 2]) for k in range(0, len(ring), 2)]
                for a, b in zip(corners, corners[1:] + corners[:1]):
                    edge = (min(a, b), max(a, b))
                    if edge in owner and owner[edge] != province['id']:
                        borders[tuple(sorted((owner[edge], province['id'])))].append(edge)
                    else:
                        owner[edge] = province['id']
    rivers = []
    for pair, edges in borders.items():
        along = total = 0
        for a, b in edges:
            a, b = np.array(a) / 1e4, np.array(b) / 1e4
            length = np.hypot(*((b - a) * stretch))
            count = max(1, int(length / .02))
            steps = np.array([a + (b - a) * (k + .5) / count for k in range(count)])
            # The borders of Europe are drawn more precisely.
            nearby = .05 if -25 < steps[0][0] < 60 and 34 < steps[0][1] < 72 else .14
            total += length
            along += length * (tree.query(steps * stretch)[0] < nearby).mean()
        if total and along / total >= .5:
            rivers.append(list(pair))
    return sorted(rivers)


def main(built, source, folder):
    with open(built, encoding='utf-8') as file:
        provinces = json.load(file)['provinces']
    land = Land(folder)
    found = {province['id']: land.measure(province) for province in provinces}
    kinds = {province: [f'terrain.{terrain_of(province, facts)}', ground_of(facts)] for province, facts in found.items()}
    rivers = river_borders(provinces, f'{folder}/rivers.geojson')
    print(collections.Counter(kind for kind, _ in kinds.values()), len(rivers), 'rivers')

    def lines(entries):
        return ',\n'.join('      ' + entry for entry in entries)

    text = (
        '    "rivers": [\n' + lines(json.dumps(pair) for pair in rivers)
        + '\n    ],\n    "provinces": {\n' + lines(f'"{province}": {json.dumps(kinds[province])}' for province in sorted(kinds))
        + '\n    }\n  },\n')
    with open(source, encoding='utf-8') as file:
        old = file.read()
    new, count = re.subn(r'    "rivers": \[\n.*?\n    \},?\n  \},\n', lambda _: text, old, count=1, flags=re.S)
    if count != 1:
        raise SystemExit('The section "land" was not found.')
    json.loads(new)
    with open(source, 'w', encoding='utf-8', newline='\n') as file:
        file.write(new)


if __name__ == '__main__':
    main(*sys.argv[1:4])
