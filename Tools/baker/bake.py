"""Bake all procedural / converted models into Assets/_Project/Resources/Taksi/*.bytes.

Usage: python3 Tools/baker/bake.py [--kenney PATH_TO_Starter-Kit-City-Builder/models]
Pure python + numpy. Output is deterministic.
"""
import argparse
import os
import shutil
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import car as C        # noqa: E402
import city as B       # noqa: E402
import humans as HU    # noqa: E402
from mb import write_library   # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Resources', 'Taksi')

PLAYER_CARS = ['serce', 'marti', 'atmaca', 'pelikan', 'albatros', 'simsek']
TRAFFIC_CARS = ['serce', 'marti', 'atmaca', 'albatros', 'simsek', 'suv', 'pelikan', 'dolmus']


def bake_cars():
    meshes = []
    for t in TRAFFIC_CARS:
        d = C.build_car(t, taxi=False, lod=1)
        d['body'].name = 'car_' + t
        meshes.append(d['body'])
        d['wheel'].name = 'wheel_' + t
        meshes.append(d['wheel'])
    for t in PLAYER_CARS:
        d = C.build_car(t, taxi=True, with_interior=True)
        d['body'].name = 'taxi_' + t
        d['interior'].name = 'interior_' + t
        meshes += [d['body'], d['interior']]
        if d.get('door') is not None:
            d['door'].name = 'door_' + t
            meshes.append(d['door'])
    sw = C.steering_wheel(); sw.name = 'steering_wheel'
    nd = C.needle(); nd.name = 'needle'
    meshes += [sw, nd]
    return meshes


def bake_city(kenney_dir):
    meshes = []
    seed = 100
    for i in range(8):
        floors = [4, 5, 6, 7, 8, 5, 6, 9][i]
        width = [12.0, 14.0, 16.0, 13.0, 15.0, 12.5, 18.0, 16.0][i]
        m = B.apartment(seed + i, floors, width, 14.0, shop=True, balconies=True)
        m.name = 'apt_s%d' % i
        meshes.append(m)
    for i in range(6):
        floors = [3, 4, 5, 6, 4, 7][i]
        width = [11.0, 12.0, 13.0, 14.0, 15.0, 12.0][i]
        m = B.apartment(seed + 50 + i, floors, width, 13.0, shop=False, balconies=True)
        m.name = 'apt_r%d' % i
        meshes.append(m)
    for i in range(4):
        m = B.house(seed + 80 + i, [2, 2, 3, 3][i], [10.0, 11.0, 10.5, 12.0][i], 10.0)
        m.name = 'house%d' % i
        meshes.append(m)
    for i in range(3):
        m = B.tower(seed + 90 + i, [14, 18, 24][i], [18.0, 20.0, 16.0][i], [18.0, 16.0, 16.0][i])
        m.name = 'tower%d' % i
        meshes.append(m)
    for fn in (B.garage_building, B.repair_building, B.gas_station, B.taxi_stand, B.mosque, B.clock_tower,
               B.mall, B.hospital, B.station):
        meshes.append(fn())
    props = [B.street_lamp(), B.traffic_light(), B.bus_stop(), B.bollard(), B.trash_bin(), B.flag_pole(),
             B.simit_cart(), B.kiosk(), B.stop_sign(), B.fountain(), B.bench_model()]
    for k, kind in enumerate(['round', 'round', 'round', 'pine', 'pine', 'palm', 'palm']):
        t = B.tree(200 + k, kind)
        t.name = 'tree_%s%d' % (kind, k)
        props.append(t)
    for k in range(2):
        b = B.bush(300 + k); b.name = 'bush%d' % k
        props.append(b)
    meshes += props
    if kenney_dir and os.path.isdir(kenney_dir):
        import kenney as K
        from PIL import Image
        cm = np.array(Image.open(os.path.join(kenney_dir, 'Textures', 'colormap.png')).convert('RGB'), np.float32) / 255
        for nm in ['building-small-a', 'building-small-b', 'building-small-c', 'building-small-d', 'building-garage',
                   'grass-trees', 'grass-trees-tall']:
            meshes.append(K.convert(os.path.join(kenney_dir, nm + '.glb'), 'k_' + nm.replace('-', '_'), cm))
        os.makedirs(os.path.join(OUT, 'Textures'), exist_ok=True)
        shutil.copyfile(os.path.join(kenney_dir, 'Textures', 'colormap.png'), os.path.join(OUT, 'Textures', 'kenney_colormap.png'))
    return meshes


def bake_humans():
    """Quaternius CC0 bodies + animations -> humans.bytes and the two people atlases."""
    tex = os.path.join(OUT, 'Textures')
    os.makedirs(tex, exist_ok=True)
    return HU.bake(os.path.join(OUT, 'humans.bytes'), os.path.join(tex, 'people_atlas.png'))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--kenney', default='')
    a = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    t0 = time.time()
    rep = bake_humans()
    print('humans: ' + ', '.join(f'{k} {v[0]} verts/{v[1]} tris' for k, v in rep.items() if k not in ('clips', 'fit'))
          + f'; {len(rep["clips"])} clips  ({time.time() - t0:.1f}s)')
    # the car cabins are built around cabin.py; warn if the baked poses drifted from it
    import cabin as CB
    fit = rep.get('fit', {})
    drv = fit.get(('erkek', 'Driving_Loop'))
    sit = fit.get(('erkek', 'CarSit_Idle_Loop'))
    if drv and abs(drv[0] - CB.DRIVER_HEAD_DY) > 0.012:
        print(f'UYARI: sürücü baş yüksekliği {drv[0]} != cabin.DRIVER_HEAD_DY {CB.DRIVER_HEAD_DY}')
    if sit and abs(sit[0] + 0.229 - CB.HEAD_TOP_DY) > 0.015:
        print(f'UYARI: oturan yolcu saç üstü {sit[0] + 0.229:.3f} != cabin.HEAD_TOP_DY {CB.HEAD_TOP_DY}')
    print(f'   oturuş ölçüleri (baş-kalça dy, dz): {fit}')
    for name, fn in (('cars', bake_cars), ('city', lambda: bake_city(a.kenney))):
        meshes = fn()
        n = write_library(os.path.join(OUT, name + '.bytes'), meshes)
        verts = sum(m.vcount() for m in meshes)
        print(f'{name}: {len(meshes)} meshes, {verts} verts, {n / 1024:.0f} KiB  ({time.time() - t0:.1f}s)')
        for m in meshes:
            print(f'   {m.name:24s} {m.vcount():6d} verts, {len(m.anchors)} anchors')
    if C.DECAL_SKIPPED:
        print(f'UYARI: gövdeye sığmayan {len(C.DECAL_SKIPPED)} çıkartma atlandı: {C.DECAL_SKIPPED[:12]}')


if __name__ == '__main__':
    main()
