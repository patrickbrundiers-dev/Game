"""Loads elevation tiles and weather observations for land.py. Usage: python fetch_land.py <data folder>

About 1 GB. See docs/map-data.md for the sources and their licences.
"""
import os
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor

ZOOM = 6
YEARS = (1951, 1957, 1963, 1969)
TILES = 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium'
WEATHER = 'https://noaa-ghcn-pds.s3.amazonaws.com'


def load(job):
    url, path = job
    if os.path.exists(path):
        return 0
    error = None
    for _ in range(4):
        try:
            with urllib.request.urlopen(url, timeout=120) as source, open(path + '.part', 'wb') as target:
                while block := source.read(1 << 20):
                    target.write(block)
            os.rename(path + '.part', path)
            return 0
        except OSError as failure:
            error = failure
    print('failed', url, error)
    return 1


if __name__ == '__main__':
    data = sys.argv[1]
    os.makedirs(f'{data}/land', exist_ok=True)
    jobs = [(f'{TILES}/{ZOOM}/{x}/{y}.png', f'{data}/land/{x}_{y}.png') for x in range(2 ** ZOOM) for y in range(2 ** ZOOM)]
    jobs += [(f'{WEATHER}/csv.gz/{year}.csv.gz', f'{data}/land/{year}.csv.gz') for year in YEARS]
    jobs.append((f'{WEATHER}/ghcnd-stations.txt', f'{data}/land/stations.txt'))
    with ThreadPoolExecutor(32) as pool:
        failed = sum(pool.map(load, jobs))
    print(len(jobs), 'files,', failed, 'failed')
    sys.exit(failed > 0)
