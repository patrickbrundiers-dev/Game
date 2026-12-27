"""Paints the terrain textures of the map from elevation, land cover, rivers and the provinces of the game.

Usage: python bake_terrain.py <scenario.json> <data folder> <output folder> [world|europe ...]
The data folder holds tiles/ (see fetch_elevation.py), NE2.tif and rivers.geojson. See docs/map-data.md.
"""
import json
import math
import os
import sys
from multiprocessing import Pool

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

Image.MAX_IMAGE_PIXELS = None
BLOCK, MARGIN = 2048, 200


def miller(lat):
    return math.degrees(1.25 * math.log(math.tan(math.pi / 4 + 0.4 * math.radians(lat))))


class Region:
    """A rectangle of the map in the projection of the game. Must match MapTerrain.cs."""

    def __init__(self, west, north, east, south, width, zoom, relief, river_rank):
        self.left, self.top = west, miller(north)
        self.scale = width / (east - west)
        self.width, self.height = width, round((miller(north) - miller(south)) * self.scale / 4) * 4
        self.zoom, self.relief, self.river_rank = zoom, relief, river_rank
        self.k = self.scale / 77  # sizes below were chosen at 77 pixels per degree


REGIONS = {
    'world': Region(-180, 84, 180, -60, 8192, 5, 26, 4),
    'europe': Region(-12.5, 72, 46, 33, 8192, 8, 12, 10),
}


def noise(seed, size, y0, x0, h, w):
    """Smooth noise from 0 to 1 with details of the given size in pixels, equal for all blocks of a region."""
    grid = np.random.default_rng(seed).random((512, 512)).astype(np.float32)

    def axis(start, count):
        at = (np.arange(count) + start) / size
        whole = np.floor(at).astype(int)
        part = (at - whole).astype(np.float32)
        return whole % 512, (whole + 1) % 512, part * part * (3 - 2 * part)

    ya, yb, fy = axis(y0, h)
    xa, xb, fx = axis(x0, w)
    top = grid[ya][:, xa] * (1 - fx) + grid[ya][:, xb] * fx
    low = grid[yb][:, xa] * (1 - fx) + grid[yb][:, xb] * fx
    return top * (1 - fy[:, None]) + low * fy[:, None]


def load(scenario, data):
    global SHELLS, LAKES, RIVERS, COVER, DATA
    DATA = data
    world = json.load(open(scenario, encoding='utf-8'))

    def ring(values):
        points = np.array(values, float).reshape(-1, 2) / 1e4
        points[:, 1] = np.degrees(1.25 * np.log(np.tan(np.pi / 4 + 0.4 * np.radians(points[:, 1]))))
        return points

    SHELLS = [ring(polygon[0]) for province in world['provinces'] for polygon in province['polygons']]
    LAKES = [ring(polygon[0]) for polygon in world['lakes']]
    RIVERS = []
    for feature in json.load(open(f'{data}/rivers.geojson', encoding='utf-8'))['features']:
        geometry = feature['geometry']
        if geometry:
            lines = [geometry['coordinates']] if geometry['type'] == 'LineString' else geometry['coordinates']
            RIVERS += [(feature['properties']['scalerank'], ring((np.array(line)[:, :2] * 1e4).ravel())) for line in lines]
    COVER = np.asarray(Image.open(f'{data}/NE2.tif').convert('RGB'))


def elevation(region, lons, lats):
    n = 2 ** region.zoom
    tx = (lons + 180) / 360 * n
    ty = (1 - np.arcsinh(np.tan(np.radians(lats))) / np.pi) / 2 * n
    x0, x1, y0, y1 = int(np.floor(tx[0])), int(np.floor(tx[-1])), int(ty[0]), int(ty[-1])
    mosaic = np.zeros(((y1 - y0 + 1) * 256, (x1 - x0 + 1) * 256), np.float32)
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            path = f'{DATA}/tiles/{region.zoom}_{x % n}_{y}.png'
            if os.path.exists(path):
                a = np.asarray(Image.open(path).convert('RGB')).astype(np.float32)
                mosaic[(y - y0) * 256:(y - y0 + 1) * 256, (x - x0) * 256:(x - x0 + 1) * 256] = \
                    a[..., 0] * 256 + a[..., 1] + a[..., 2] / 256 - 32768
    gy, gx = np.meshgrid((ty - y0) * 256 - .5, (tx - x0) * 256 - .5, indexing='ij')
    return nd.map_coordinates(mosaic, [gy, gx], order=1, mode='nearest').astype(np.float32)


def bake(job):
    name, by, bx = job
    region = REGIONS[name]
    s, k = region.scale, region.k
    y0, x0 = by - MARGIN, bx - MARGIN
    h = min(BLOCK, region.height - by) + 2 * MARGIN
    w = min(BLOCK, region.width - bx) + 2 * MARGIN
    lons = region.left + (np.arange(w) + x0 + .5) / s
    ym = np.radians(region.top - (np.arange(h) + y0 + .5) / s)
    lats = np.clip(np.degrees((np.arctan(np.exp(ym / 1.25)) - np.pi / 4) / 0.4), -85, 85)
    dem = elevation(region, lons, lats)

    def mask(shapes, factor=1):
        image = Image.new('L', (w * factor, h * factor), 0)
        draw = ImageDraw.Draw(image)
        for shape in shapes:
            x, y = ((shape[:, 0] - region.left) * s - x0) * factor, ((region.top - shape[:, 1]) * s - y0) * factor
            if x.max() > 0 and x.min() < w * factor and y.max() > 0 and y.min() < h * factor and len(shape) > 2:
                draw.polygon(list(zip(x, y)), fill=255)
        return np.asarray(image) > 127

    land = mask(SHELLS)
    grain = lambda seed, size: noise(seed, size, y0, x0, h, w)
    n1, n2, n3, n4 = grain(1, 3), grain(2, 9), grain(3, 40), grain(4, 160)

    # Land cover, blurred by noise so that its coarse pixels do not show.
    per = COVER.shape[1] / 360
    gy, gx = np.meshgrid((90 - lats) * per, (lons + 180) * per, indexing='ij')
    jitter = max(.4, min(1.6, per / s * 2.5))
    gy = gy + ((n2 - .5) * 1.6 + (n3 - .5) * 1.5) * jitter
    gx = gx + ((n1 - .5) + (np.roll(n3, 99, 1) - .5) * 1.5) * jitter
    a, b = int(max(0, gy.min() - 2)), int(gy.max() + 3)
    columns = np.arange(int(np.floor(gx.min())) - 2, int(gx.max()) + 4)
    part = COVER[a:b][:, columns % COVER.shape[1]].astype(np.float32)
    cover = np.stack([nd.map_coordinates(part[..., c], [gy - a, gx - columns[0]], order=1, mode='nearest') for c in range(3)], -1)
    del gy, gx
    light = cover.mean(-1)

    # Olive fields, dark woods, yellow deserts, rock and snow.
    green = np.clip((cover[..., 1] - cover[..., 0] + 4) / 26, 0, 1)
    dark = np.clip((205 - light) / 70, 0, 1)
    height = np.maximum(dem, 0)
    dy, dx = np.gradient(nd.gaussian_filter(height, max(1, 3 * k)))
    slope = np.clip(np.hypot(dx, dy) / (111320 * .65 / s) * 9, 0, 1)
    rough = (grain(5, 70) - .5) * .55 + (grain(6, 24) - .5) * .45 + (n2 - .5) * .3 + (grain(7, 5) - .5) * .22 + (n1 - .5) * .12
    forest = np.clip((green * .4 + dark * .4 + slope * .5 + rough * 1.25 - .62) * 2.6, 0, 1) * .85
    desert = np.clip((light - 178) / 34, 0, 1) * np.clip((cover[..., 0] - cover[..., 2] - 14) / 26, 0, 1)
    ice = np.clip((light - 226) / 14, 0, 1) * np.clip(1 - (cover[..., 0] - cover[..., 2]) / 16, 0, 1)
    ice *= np.clip((np.abs(lats)[:, None] - 55) / 6, 0, 1)
    forest *= (1 - desert) * (1 - ice)
    mix = np.clip(n4 * .7 + n3 * .5 - .1, 0, 1)[..., None]
    color = np.array([139, 132, 88], np.float32) * (1 - mix) + np.array([112, 117, 72], np.float32) * mix
    color = color * .72 + cover * np.array([.86, .84, .66], np.float32) * .24
    blend = lambda base, other, share: base * (1 - share[..., None]) + other * share[..., None]
    color = blend(color, cover * np.array([.80, .70, .52], np.float32) + ((n3 - .5) * 14)[..., None], desert)
    patch = ((grain(8, 14) > .62) * 10. - (grain(9, 11) > .7) * 9.) * (1 - forest) * (1 - ice)
    color += nd.uniform_filter(patch, 3)[..., None]
    color = blend(color, np.array([52, 68, 42], np.float32) + ((n1 - .5) * 34)[..., None], forest * .88)
    north = np.abs(lats)[:, None]
    tree_line = np.interp(north, [0, 28, 47, 60, 84], [2600, 2400, 900, 700, 300])
    snow_line = np.interp(north, [0, 30, 47, 60, 70, 84], [5200, 5100, 2050, 1100, 700, 200])
    color = blend(color, np.array([116, 106, 92], np.float32), np.clip((dem - tree_line + (n2 - .5) * 400) / 900, 0, 1) * (1 - ice) * .9)
    snow = np.maximum(np.clip((dem - snow_line + (n2 - .5) * 500) / 500, 0, 1), ice)
    color = blend(color, np.array([222, 226, 230], np.float32), snow)

    # Light from the north west on two scales: single ridges and whole ranges.
    metres = 111320 * np.cos(np.radians(lats))[:, None] / s
    shade = 0
    for sigma, weight, strength in ((max(.7, 1.2 * k), .62, 1), (max(2, 7 * k), .5, 2)):
        dy, dx = np.gradient(nd.gaussian_filter(height, sigma))
        dx, dy = dx / metres * region.relief * strength, dy / metres * region.relief * strength
        shade = shade + weight * ((dx * .55 + dy * .55 + .63) / np.sqrt(1 + dx * dx + dy * dy) - .63)
    shade = np.clip(shade, -.75, .6)
    color *= (1 + shade * np.where(shade > 0, .75, 1.))[..., None]
    color += ((n1 - .5) * 7)[..., None]

    # Rivers, drawn at twice the size for smooth edges.
    image = Image.new('L', (w * 2, h * 2), 0)
    bank = Image.new('L', (w * 2, h * 2), 0)
    for rank, line in RIVERS:
        x, y = ((line[:, 0] - region.left) * s - x0) * 2, ((region.top - line[:, 1]) * s - y0) * 2
        if rank <= region.river_rank and x.max() > 0 and x.min() < w * 2 and y.max() > 0 and y.min() < h * 2:
            wide = max(1.3, (4.4 - rank * .4) * k * .8) * 2
            points = list(zip(x, y))
            ImageDraw.Draw(bank).line(points, fill=255, width=round(wide + 2.4), joint='curve')
            ImageDraw.Draw(image).line(points, fill=255, width=max(1, round(wide)), joint='curve')
    small = lambda i: np.asarray(i.resize((w, h), Image.BOX)).astype(np.float32) / 255
    color = blend(color, np.array([24, 46, 56], np.float32), small(bank) * .55)
    color = blend(color, np.array([75, 127, 148], np.float32), small(image) * .9)

    # Sea: depth, slopes of the sea floor and light rings along the coast.
    depth = nd.gaussian_filter(np.where(land, 0, np.minimum(dem, 0)), 5 * max(k, .4))
    t = np.clip(np.log1p(-depth) / 8.2, 0, 1)
    sea = blend(np.full((h, w, 3), [64, 103, 116], np.float32), np.array([14, 34, 52], np.float32), t)
    dy, dx = np.gradient(nd.gaussian_filter(np.minimum(dem, 0), max(1.5, 4 * k)))
    sea *= (1 + np.clip((dx + dy) * -.02 * k, -.16, .16))[..., None]
    sea += ((n2 - .5) * 4 + (n3 - .5) * 6 + (grain(10, 1.5) - .5) * 3)[..., None]
    away = nd.distance_transform_edt(~land).astype(np.float32) / k
    line = max(3.2, 1.3 / k)
    foam = np.exp(-away / 9) * .42 + np.exp(-((away - 22) / line) ** 2) * .13 + np.exp(-((away - 40) / line) ** 2) * .07
    sea = blend(sea, np.array([168, 196, 196], np.float32), foam)
    move = max(1, round(7 * k))
    shadow = nd.gaussian_filter(np.roll(land, (move, move), (0, 1)).astype(np.float32), 5 * k)
    sea *= (1 - .3 * shadow)[..., None]

    # Land colours reach a little over the coast, because the coast line of the game covers the seam.
    over = nd.gaussian_filter(nd.binary_dilation(land, iterations=1).astype(np.float32), .6)
    out = np.clip(blend(sea, color, over) * .96, 0, 255).astype(np.uint8)
    return by, bx, out[MARGIN:-MARGIN, MARGIN:-MARGIN]


def main():
    scenario, data, folder = sys.argv[1:4]
    load(scenario, data)
    for name in sys.argv[4:] or REGIONS:
        region = REGIONS[name]
        picture = np.zeros((region.height, region.width, 3), np.uint8)
        jobs = [(name, y, x) for y in range(0, region.height, BLOCK) for x in range(0, region.width, BLOCK)]
        with Pool(min(4, os.cpu_count() or 1)) as pool:
            for y, x, block in pool.imap_unordered(bake, jobs):
                picture[y:y + block.shape[0], x:x + block.shape[1]] = block
        path = f'{folder}/terrain_{name}.webp'
        Image.fromarray(picture).save(path, quality=86, method=4)
        print(path, region.width, region.height, os.path.getsize(path) // 1024, 'KiB')


if __name__ == '__main__':
    main()
