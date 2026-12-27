"""Loads the elevation tiles for bake_terrain.py. Usage: python fetch_elevation.py <data folder>"""
import math
import os
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor
T = f'{sys.argv[1]}/tiles'
os.makedirs(T, exist_ok=True)
def get(a):
    z,x,y=a; p=f'{T}/{z}_{x}_{y}.png'
    if os.path.exists(p): return 0
    for t in range(5):
        try: d=urllib.request.urlopen(f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png',timeout=30).read(); break
        except Exception as e: err=e
    else: print('fail',a,err); return 1
    open(p+'.t','wb').write(d); os.rename(p+'.t',p); return 0
def rng(z,l0,l1,la0,la1):
    n=2**z; ty=lambda la:(1-math.asinh(math.tan(math.radians(la)))/math.pi)/2*n
    return [(z,x,y) for x in range(max(0,int((l0+180)/360*n)),min(n-1,int((l1+180)/360*n))+1) for y in range(max(0,int(ty(la1))),min(n-1,int(ty(la0)))+1)]
L=rng(5,-180,180,-62,85)+rng(8,-13,47,32.5,72.5)
print(len(L),flush=True)
with ThreadPoolExecutor(48) as ex: print('failed',sum(ex.map(get,L)))
