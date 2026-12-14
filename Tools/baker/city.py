"""Procedural buildings, landmarks and street furniture (Turkish city flavour)."""
import math
import random
import numpy as np
from mb import (Mesh, S, rounded_box, box, lathe, lathe_hard, torus, cylinder, sphere, disc, place, prism, quad,
                pixel_text, text_width, combine)

FACADE = S('#ffffff', 0.12, paint=1.0)       # facade colour chosen per instance (paint)
WALL_DARK = S('#55585e', 0.15)
GLASS_W = S('#2a3542', 0.85, night=0.5, ecol='#ffd890')        # windows light up randomly at night
SHOP_GLASS = S('#3b4a58', 0.9, night=1.0, ecol='#fff0c8')
FRAME = S('#f1efe8', 0.3)
FRAME_DARK = S('#3a3c40', 0.4)
SLAB = S('#d9d6cf', 0.15)
RAIL = S('#2c2e31', 0.5, metal=0.6)
ROOF_FLAT = S('#8c8e91', 0.1)
ROOF_TILE = S('#b0472f', 0.25)
TANK = S('#e6e8ea', 0.5, metal=0.3)
SOLAR = S('#1c2f52', 0.9, metal=0.5)
METAL = S('#8f959c', 0.6, metal=0.8)
DARK = S('#25272a', 0.3)
WOOD = S('#7a5233', 0.2)
LAMP = S('#fff3d0', 0.8, emit=0.15, night=1.0, ecol='#ffd890')
STONE = S('#cfc6b4', 0.15)
DOME = S('#8d99a6', 0.55, metal=0.4)
GOLD = S('#d8b24a', 0.8, metal=1.0)
AWNINGS = ['#c0392b', '#2e86c1', '#27ae60', '#d35400', '#8e44ad', '#16a085', '#b7950b', '#7b241c']
SHOPS = ['BAKKAL', 'FIRIN', 'ECZANE', 'KUAFÖR', 'BÜFE', 'KASAP', 'MARKET', 'LOKANTA', 'ÇAY EVİ', 'KIRTASİYE',
         'BERBER', 'PASTANE', 'OPTİK', 'TERZİ', 'ÇİÇEKÇİ', 'KAFE', 'DÖNER', 'SİMİT']


def sign_board(m, text, center, facing_yaw, width, height, bg, fg, depth=0.08, night=True):
    P, N, I = rounded_box((width, height, depth), min(0.05, height * 0.3), 2)
    m.add(*place((P, N, I), t=center, r=(0, facing_yaw, 0)), bg)
    px = min(height * 0.11, (width * 0.92) / max(1, (len(text) * 6 - 1)))
    P, N, I = pixel_text(text, px)
    col = fg.with_(night=1.0) if night else fg
    # text faces -z in local space -> rotate so it faces the board's front (+z local after yaw)
    off = depth / 2 + 0.005
    cz = math.cos(math.radians(facing_yaw)); sz = math.sin(math.radians(facing_yaw))
    t = (center[0] + sz * off, center[1], center[2] + cz * off)
    m.add(*place((P, N, I), t=t, r=(0, facing_yaw + 180, 0)), col, fix=False)


def fquad(m, cx, cy, z, w, h, st):
    """Quad facing +z."""
    P, N, I = quad((cx - w / 2, cy - h / 2, z), (cx - w / 2, cy + h / 2, z), (cx + w / 2, cy + h / 2, z), (cx + w / 2, cy - h / 2, z), n=(0, 0, 1))
    m.add(P, N, I, st)


def window(m, x, y, z, w, h, depth_face=0.0, frame=FRAME, glass=GLASS_W, sill=True):
    """Window on a facade facing +z at z (front plane). Only visible faces (cheap)."""
    fquad(m, x, y, z + 0.015, w + 0.16, h + 0.16, frame)
    fquad(m, x, y, z + 0.03, w, h, glass)
    fquad(m, x, y, z + 0.04, 0.05, h, frame)
    if sill:
        fquad(m, x, y - h / 2 - 0.1, z + 0.12, w + 0.26, 0.06, SLAB)
        P, N, I = quad((x - w / 2 - 0.13, y - h / 2 - 0.07, z), (x - w / 2 - 0.13, y - h / 2 - 0.07, z + 0.12),
                       (x + w / 2 + 0.13, y - h / 2 - 0.07, z + 0.12), (x + w / 2 + 0.13, y - h / 2 - 0.07, z), n=(0, 1, 0))
        m.add(P, N, I, SLAB)


def apartment(seed, floors, width, depth, shop=True, balconies=True, pitched=False):
    """Facade faces +z. Footprint centred on x, z in [-depth, 0] (front at z=0). Ground at y=0."""
    rnd = random.Random(seed)
    m = Mesh('apt')
    fh = 3.0
    H = floors * fh + 0.4
    gh = 3.6 if shop else fh
    H = gh + (floors - 1) * fh + 0.4
    # main volume (facade paint)
    P, N, I = box((width, H, depth))
    m.add(*place((P, N, I), t=(0, H / 2, -depth / 2)), FACADE)
    # base plinth
    P, N, I = box((width + 0.1, 0.5, depth + 0.1))
    m.add(*place((P, N, I), t=(0, 0.25, -depth / 2)), S('#8f8a80', 0.15))
    # floor bands
    for f in range(1, floors):
        y = gh + (f - 1) * fh
        P, N, I = box((width + 0.12, 0.18, depth + 0.12))
        m.add(*place((P, N, I), t=(0, y, -depth / 2)), SLAB)
    # cornice / parapet
    P, N, I = box((width + 0.3, 0.35, depth + 0.3))
    m.add(*place((P, N, I), t=(0, H + 0.05, -depth / 2)), SLAB)
    ncol = max(2, int(width / 3.2))
    colw = width / ncol
    bal_cols = set()
    if balconies:
        for c in range(ncol):
            if rnd.random() < 0.45:
                bal_cols.add(c)
    for f in range(1, floors):
        y = gh + (f - 1) * fh + 1.55
        for c in range(ncol):
            x = -width / 2 + colw * (c + 0.5)
            if c in bal_cols:
                # balcony door + slab + railing
                window(m, x, y - 0.25, 0.0, colw * 0.42, 2.1, sill=False)
                P, N, I = box((colw * 0.9, 0.15, 1.1))
                m.add(*place((P, N, I), t=(x, y - 1.42, 0.55)), SLAB)
                P, N, I = box((colw * 0.9, 0.9, 0.05))
                m.add(*place((P, N, I), t=(x, y - 0.9, 1.08)), RAIL if rnd.random() < 0.5 else FACADE)
                for sgn in (-1, 1):
                    P, N, I = box((0.05, 0.9, 1.1))
                    m.add(*place((P, N, I), t=(x + sgn * colw * 0.45, y - 0.9, 0.55)), RAIL)
            else:
                window(m, x, y, 0.0, colw * 0.48, 1.35)
        # side windows
        for side in (-1, 1):
            for k in range(max(1, int(depth / 4.5))):
                zz = -depth * (k + 0.5) / max(1, int(depth / 4.5))
                xw = side * (width / 2 + 0.02)
                P, N, I = quad((xw, y - 0.68, zz - 0.58), (xw, y + 0.68, zz - 0.58), (xw, y + 0.68, zz + 0.58), (xw, y - 0.68, zz + 0.58), n=(side, 0, 0))
                m.add(P, N, I, FRAME)
                xw = side * (width / 2 + 0.035)
                P, N, I = quad((xw, y - 0.6, zz - 0.5), (xw, y + 0.6, zz - 0.5), (xw, y + 0.6, zz + 0.5), (xw, y - 0.6, zz + 0.5), n=(side, 0, 0))
                m.add(P, N, I, GLASS_W)
    # ground floor
    if shop:
        nshop = max(1, int(width / 6.5))
        sw = width / nshop
        for s_ in range(nshop):
            x = -width / 2 + sw * (s_ + 0.5)
            P, N, I = box((sw - 0.7, 2.5, 0.04))
            m.add(*place((P, N, I), t=(x, 1.75, 0.03)), SHOP_GLASS)
            P, N, I = box((sw - 0.5, 2.7, 0.06))
            m.add(*place((P, N, I), t=(x, 1.75, 0.01)), FRAME_DARK)
            # awning
            ac = S(rnd.choice(AWNINGS), 0.2)
            P, N, I = box((sw - 0.4, 0.08, 1.4))
            m.add(*place((P, N, I), t=(x, 3.25, 0.65), r=(16, 0, 0)), ac)
            P, N, I = box((sw - 0.4, 0.35, 0.05))
            m.add(*place((P, N, I), t=(x, 3.05, 1.33)), ac)
            name = rnd.choice(SHOPS)
            sign_board(m, name, (x, 3.95, 0.12), 0, min(sw - 0.6, 0.62 * (len(name) * 6) * 0.11 + 0.5), 0.62,
                       S('#f5f5f0', 0.3), S('#1d1d1d', 0.3))
        # entrance door to apartment
    else:
        for c in range(ncol):
            x = -width / 2 + colw * (c + 0.5)
            window(m, x, 1.7, 0.0, colw * 0.45, 1.3)
    # entrance
    P, N, I = box((1.3, 2.3, 0.08))
    m.add(*place((P, N, I), t=(width / 2 - 1.0 if shop else 0, 1.65, 0.04)), S('#4a3426', 0.3))
    # roof
    if pitched:
        roof_tiles(m, width + 0.6, depth + 0.6, H + 0.2, -depth / 2, 1.8)
    else:
        P, N, I = box((width - 0.4, 0.1, depth - 0.4))
        m.add(*place((P, N, I), t=(0, H + 0.12, -depth / 2)), ROOF_FLAT)
        # solar water heaters (very Turkish) + tanks + dish
        for k in range(rnd.randint(1, 3)):
            x = rnd.uniform(-width / 2 + 1.5, width / 2 - 1.5)
            zz = -rnd.uniform(1.5, depth - 1.5)
            solar_heater(m, x, H + 0.2, zz)
        if rnd.random() < 0.6:
            P, N, I = cylinder(0.35, 0.05, 12)
            m.add(*place((P, N, I), t=(rnd.uniform(-1, 1), H + 0.9, -depth + 1.0), r=(-60, 20, 0)), S('#d8d8d8', 0.4))
        # stair house
        P, N, I = box((2.4, 2.2, 2.6))
        m.add(*place((P, N, I), t=(width / 4, H + 1.2, -depth / 2)), FACADE)
    m.anchor('size', (width, H, depth))
    return m


def solar_heater(m, x, y, z):
    P, N, I = box((1.6, 0.05, 1.0))
    m.add(*place((P, N, I), t=(x, y + 0.55, z), r=(-35, 0, 0)), SOLAR)
    P, N, I = cylinder(0.25, 1.6, 12)
    m.add(*place((P, N, I), t=(x - 0.8, y + 1.05, z - 0.45), r=(0, 0, -90)), TANK)
    for sx in (-0.7, 0.7):
        P, N, I = box((0.05, 1.0, 0.05))
        m.add(*place((P, N, I), t=(x + sx, y + 0.5, z - 0.4)), METAL)


def roof_tiles(m, w, d, y, zc, h):
    # gable roof along x
    hw, hd = w / 2, d / 2
    pts = [(-hw, y, zc - hd), (hw, y, zc - hd), (hw, y + h, zc), (-hw, y + h, zc)]
    P, N, I = quad(*pts)
    m.add(P, N, I, ROOF_TILE, fixdir=np.tile([0, 0.7, -0.7], (4, 1)))
    pts = [(-hw, y, zc + hd), (-hw, y + h, zc), (hw, y + h, zc), (hw, y, zc + hd)]
    P, N, I = quad(*pts)
    m.add(P, N, I, ROOF_TILE, fixdir=np.tile([0, 0.7, 0.7], (4, 1)))
    for sgn in (-1, 1):
        tri = np.array([[sgn * (hw - 0.3), y, zc - hd + 0.3], [sgn * (hw - 0.3), y, zc + hd - 0.3], [sgn * (hw - 0.3), y + h - 0.2, zc]])
        m.add(tri, np.tile([sgn, 0, 0], (3, 1)), np.array([0, 1, 2]), FACADE)
    # ridge
    P, N, I = box((w + 0.1, 0.15, 0.3))
    m.add(*place((P, N, I), t=(0, y + h, zc)), S('#8c3624', 0.3))


def house(seed, floors, width, depth):
    m = apartment(seed, floors, width, depth, shop=False, balconies=seed % 2 == 0, pitched=True)
    m.name = 'house'
    return m


def tower(seed, floors, width, depth):
    rnd = random.Random(seed)
    m = Mesh('tower')
    fh = 3.4
    H = floors * fh
    gl = S(rnd.choice(['#2f5a73', '#3a6b6b', '#2b3f5c', '#4a5f6e']), 0.92, metal=0.3, night=0.5, ecol='#e8f0ff')
    P, N, I = box((width, H, depth))
    m.add(*place((P, N, I), t=(0, H / 2, -depth / 2)), gl)
    # horizontal spandrel bands
    band = S('#c9cdd2', 0.5, metal=0.4)
    for f in range(floors + 1):
        P, N, I = box((width + 0.1, 0.35, depth + 0.1))
        m.add(*place((P, N, I), t=(0, f * fh, -depth / 2)), band)
    # vertical mullions on front/back
    for k in range(int(width / 1.6) + 1):
        x = -width / 2 + k * width / int(width / 1.6)
        for zz in (0.03, -depth - 0.03):
            P, N, I = box((0.12, H, 0.08))
            m.add(*place((P, N, I), t=(x, H / 2, zz)), band)
    # lobby
    P, N, I = box((width + 0.6, 4.2, depth + 0.6))
    m.add(*place((P, N, I), t=(0, 2.1, -depth / 2)), S('#3d4752', 0.8, metal=0.5, night=1.0, ecol='#fff2d6'))
    P, N, I = box((width + 1.4, 0.3, 4.0))
    m.add(*place((P, N, I), t=(0, 4.4, 1.6)), band)
    # crown + antenna
    P, N, I = box((width * 0.7, 2.5, depth * 0.7))
    m.add(*place((P, N, I), t=(0, H + 1.25, -depth / 2)), band)
    P, N, I = cylinder(0.12, 8.0, 8)
    m.add(*place((P, N, I), t=(0, H + 2.5, -depth / 2)), METAL)
    P, N, I = sphere(0.25, 10, 6)
    m.add(*place((P, N, I), t=(0, H + 10.6, -depth / 2)), S('#ff2b2b', 0.5, emit=0.3, night=1.0, ecol='#ff3030'))
    m.anchor('size', (width, H, depth))
    return m


# ------------------------------------------------------------------ special buildings
def garage_building():
    m = Mesh('b_garaj')
    w, d, h = 22.0, 14.0, 7.0
    P, N, I = box((w, h, d))
    m.add(*place((P, N, I), t=(0, h / 2, -d / 2)), S('#e8e2d0', 0.15))
    P, N, I = box((w + 0.4, 0.6, d + 0.4))
    m.add(*place((P, N, I), t=(0, h, -d / 2)), S('#f2c418', 0.3))
    for k in range(3):
        x = -w / 2 + w * (k + 0.5) / 3
        P, N, I = box((5.2, 4.6, 0.1))
        m.add(*place((P, N, I), t=(x, 2.3, 0.05)), S('#5f6670', 0.5, metal=0.6))
        for r in range(8):
            P, N, I = box((5.2, 0.05, 0.13))
            m.add(*place((P, N, I), t=(x, 0.3 + r * 0.55, 0.06)), S('#4a5058', 0.5, metal=0.6))
        P, N, I = box((5.6, 0.3, 0.3))
        m.add(*place((P, N, I), t=(x, 4.75, 0.15)), S('#2b2d30', 0.3))
    sign_board(m, 'TAKSİ GARAJI', (0, h + 1.4, 0.2), 0, 11.0, 1.6, S('#141414', 0.4), S('#ffd21a', 0.4))
    m.anchor('size', (w, h, d))
    return m


def repair_building():
    m = Mesh('b_tamir')
    w, d, h = 18.0, 13.0, 6.5
    P, N, I = box((w, h, d))
    m.add(*place((P, N, I), t=(0, h / 2, -d / 2)), S('#c8ccd1', 0.2))
    # open bay (dark interior)
    P, N, I = box((9.0, 4.8, 0.2))
    m.add(*place((P, N, I), t=(-3.0, 2.4, 0.02)), S('#1a1b1d', 0.2, night=1.0, ecol='#c8d8ff'))
    P, N, I = box((9.6, 0.4, 0.5))
    m.add(*place((P, N, I), t=(-3.0, 5.0, 0.2)), S('#d35400', 0.3))
    # tyre stacks
    for k in range(3):
        for t_ in range(4):
            P, N, I = lathe([(0.2, 0), (0.33, 0.02), (0.33, 0.22), (0.2, 0.24)], 14)
            m.add(*place((P, N, I), t=(4.5 + k * 0.8, 0.25 * t_, 1.3)), S('#151617', 0.1))
    sign_board(m, 'TAMİRHANE', (0, h + 1.3, 0.2), 0, 9.5, 1.5, S('#c0392b', 0.4), S('#ffffff', 0.4))
    P, N, I = box((3.0, 2.2, 0.06))
    m.add(*place((P, N, I), t=(5.5, 3.4, 0.04)), SHOP_GLASS)
    m.anchor('size', (w, h, d))
    return m


def gas_station():
    m = Mesh('b_benzin')
    # canopy on 4 columns
    cw, cd, ch = 16.0, 10.0, 5.4
    P, N, I = box((cw, 0.8, cd))
    m.add(*place((P, N, I), t=(0, ch, 0)), S('#f4f4f4', 0.4))
    P, N, I = box((cw + 0.1, 0.35, cd + 0.1))
    m.add(*place((P, N, I), t=(0, ch + 0.25, 0)), S('#d62828', 0.4))
    P, N, I = box((cw - 0.6, 0.05, cd - 0.6))
    m.add(*place((P, N, I), t=(0, ch - 0.42, 0)), S('#fffdf2', 0.5, emit=0.1, night=1.0, ecol='#ffffff'))
    for sx in (-5.0, 5.0):
        for sz in (-2.8, 2.8):
            P, N, I = box((0.45, ch, 0.45))
            m.add(*place((P, N, I), t=(sx, ch / 2, sz)), S('#e5e5e5', 0.3))
    # pumps on islands
    for sx in (-5.0, 5.0):
        P, N, I = box((1.2, 0.25, 6.5))
        m.add(*place((P, N, I), t=(sx, 0.12, 0)), S('#9a9a9a', 0.2))
        for sz in (-1.6, 1.6):
            P, N, I = rounded_box((0.9, 1.8, 0.6), 0.08, 2)
            m.add(*place((P, N, I), t=(sx, 1.15, sz)), S('#d62828', 0.5))
            P, N, I = box((0.6, 0.4, 0.62))
            m.add(*place((P, N, I), t=(sx, 1.55, sz)), S('#101418', 0.8, emit=0.3, ecol='#6fd0ff'))
    # shop behind
    P, N, I = box((12.0, 4.0, 6.0))
    m.add(*place((P, N, I), t=(0, 2.0, -9.0)), S('#efefef', 0.2))
    P, N, I = box((8.0, 2.4, 0.05))
    m.add(*place((P, N, I), t=(0, 1.8, -5.97)), SHOP_GLASS)
    sign_board(m, 'MARKET', (0, 3.5, -5.9), 0, 4.0, 0.7, S('#d62828', 0.4), S('#ffffff', 0.4))
    # price totem
    P, N, I = box((1.8, 7.5, 0.5))
    m.add(*place((P, N, I), t=(9.5, 3.75, 4.5)), S('#d62828', 0.4))
    sign_board(m, 'AKARYAKIT', (9.5, 6.5, 4.8), 0, 1.7, 0.5, S('#ffffff', 0.4), S('#d62828', 0.4))
    for k, (lbl, val) in enumerate((('BENZİN', '44.90'), ('MOTORİN', '46.10'), ('LPG', '23.50'))):
        sign_board(m, val, (9.5, 5.4 - k * 0.9, 4.8), 0, 1.5, 0.6, S('#111111', 0.6), S('#ffcf3a', 0.5))
    m.anchor('size', (cw, ch, cd))
    return m


def taxi_stand():
    m = Mesh('b_durak')
    P, N, I = rounded_box((4.0, 2.8, 2.6), 0.15, 2)
    m.add(*place((P, N, I), t=(0, 1.4, -1.3)), S('#f2c418', 0.35))
    P, N, I = box((3.2, 1.2, 0.05))
    m.add(*place((P, N, I), t=(0, 1.6, 0.0)), SHOP_GLASS)
    P, N, I = box((4.4, 0.2, 3.2))
    m.add(*place((P, N, I), t=(0, 2.9, -1.2)), S('#2d2d2d', 0.3))
    sign_board(m, 'TAKSİ DURAĞI', (0, 3.45, 0.2), 0, 4.2, 0.7, S('#151515', 0.4), S('#ffd21a', 0.4))
    # bench
    bench(m, 3.0, 0.8)
    m.anchor('size', (4.0, 3.0, 2.6))
    return m


def bench(m, x, z, yaw=0):
    P, N, I = box((1.6, 0.06, 0.45))
    m.add(*place((P, N, I), t=(x, 0.46, z), r=(0, yaw, 0)), WOOD)
    P, N, I = box((1.6, 0.4, 0.05))
    m.add(*place((P, N, I), t=(x, 0.75, z - 0.22), r=(-10, yaw, 0)), WOOD)
    for sx in (-0.7, 0.7):
        P, N, I = box((0.06, 0.45, 0.4))
        m.add(*place((P, N, I), t=(x + sx, 0.22, z), r=(0, yaw, 0)), DARK)


def mosque():
    m = Mesh('b_cami')
    w = 20.0
    P, N, I = box((w, 9.0, w))
    m.add(*place((P, N, I), t=(0, 4.5, -w / 2)), STONE)
    P, N, I = cylinder(7.2, 2.0, 24)
    m.add(*place((P, N, I), t=(0, 9.0, -w / 2)), STONE)
    prof = [(max(7.4 * math.cos(a), 0.01), 11.0 + 7.4 * math.sin(a) * 0.85) for a in np.linspace(0, math.pi / 2, 10)]
    P, N, I = lathe(prof, 28)
    m.add(*place((P, N, I), t=(0, 0, -w / 2)), DOME)
    P, N, I = cylinder(0.12, 2.0, 8)
    m.add(*place((P, N, I), t=(0, 17.2, -w / 2)), GOLD)
    for sx in (-1, 1):
        for sz in (-1, 1):
            prof = [(max(3.0 * math.cos(a), 0.01), 9.0 + 3.0 * math.sin(a) * 0.8) for a in np.linspace(0, math.pi / 2, 8)]
            P, N, I = lathe(prof, 18)
            m.add(*place((P, N, I), t=(sx * 6.5, 0, -w / 2 + sz * 6.5)), DOME)
    # arched windows
    for k in range(5):
        x = -8 + k * 4
        P, N, I = box((1.4, 3.2, 0.1))
        m.add(*place((P, N, I), t=(x, 4.5, 0.03)), S('#2b3a49', 0.8, night=1.0, ecol='#ffe0a0'))
    # minarets
    for sx in (-1, 1):
        x, z = sx * (w / 2 + 1.5), 1.5
        P, N, I = cylinder(1.1, 26.0, 12)
        m.add(*place((P, N, I), t=(x, 0, z)), STONE)
        P, N, I = cylinder(1.6, 0.6, 12)
        m.add(*place((P, N, I), t=(x, 20.0, z)), STONE)
        P, N, I = cylinder(1.65, 0.12, 12)
        m.add(*place((P, N, I), t=(x, 20.6, z)), S('#fff6dc', 0.3, night=1.0, ecol='#ffe8b0'))
        P, N, I = lathe([(1.15, 26.0), (0.01, 31.0)], 12)
        m.add(P, N, I, DOME) if False else m.add(*place((P, N, I), t=(x, 0, z)), DOME)
        P, N, I = cylinder(0.08, 1.2, 6)
        m.add(*place((P, N, I), t=(x, 31.0, z)), GOLD)
    m.anchor('size', (w, 31.0, w))
    return m


def clock_tower():
    m = Mesh('b_saat')
    P, N, I = box((5.0, 1.2, 5.0))
    m.add(*place((P, N, I), t=(0, 0.6, 0)), STONE)
    P, N, I = box((3.6, 16.0, 3.6))
    m.add(*place((P, N, I), t=(0, 9.2, 0)), S('#d9cdb4', 0.15))
    P, N, I = box((4.2, 3.6, 4.2))
    m.add(*place((P, N, I), t=(0, 18.6, 0)), STONE)
    for k in range(4):
        yaw = k * 90
        c, s_ = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        P, N, I = cylinder(1.3, 0.1, 24)
        m.add(*place((P, N, I), t=(s_ * 2.12, 18.6, c * 2.12), r=(90, yaw, 0)), S('#fbf7ea', 0.4, night=1.0, ecol='#fff3c8'))
        for h, ln in ((0, 0.9), (90, 0.6)):
            P, N, I = box((0.08, ln, 0.04))
            m.add(*place((P, N, I), t=(s_ * 2.2, 18.6, c * 2.2), r=(0, yaw, h + 30)), DARK)
    P, N, I = lathe([(3.2, 20.4), (0.05, 24.0)], 4, a0=45, a1=405)
    m.add(P, N, I, S('#6e4a35', 0.3))
    P, N, I = sphere(0.3, 10, 6)
    m.add(*place((P, N, I), t=(0, 24.2, 0)), GOLD)
    m.anchor('size', (5.0, 24.0, 5.0))
    return m


def mall():
    m = Mesh('b_avm')
    w, d, h = 46.0, 30.0, 14.0
    P, N, I = box((w, h, d))
    m.add(*place((P, N, I), t=(0, h / 2, -d / 2)), S('#d7dbe0', 0.3))
    P, N, I = box((w - 6, h - 4, 0.1))
    m.add(*place((P, N, I), t=(0, h / 2 + 1, 0.03)), S('#3f6f8f', 0.9, metal=0.3, night=1.0, ecol='#f5f0e0'))
    for k in range(9):
        P, N, I = box((0.3, h - 4, 0.3))
        m.add(*place((P, N, I), t=(-w / 2 + 3 + k * (w - 6) / 8, h / 2 + 1, 0.15)), S('#b8bec5', 0.6, metal=0.5))
    sign_board(m, 'AVM', (0, h + 2.0, 0.3), 0, 8.0, 3.2, S('#c0392b', 0.4), S('#ffffff', 0.4))
    P, N, I = box((14.0, 0.5, 6.0))
    m.add(*place((P, N, I), t=(0, 4.5, 3.0)), S('#b8bec5', 0.5))
    m.anchor('size', (w, h, d))
    return m


def hospital():
    m = apartment(77, 6, 26.0, 18.0, shop=False, balconies=False)
    m.name = 'b_hastane'
    H = 3.0 + 5 * 3.0 + 0.4
    sign_board(m, 'HASTANE', (0, H + 1.3, 0.3), 0, 9.0, 1.5, S('#1f5fa8', 0.4), S('#ffffff', 0.4))
    P, N, I = box((3.0, 3.0, 0.3))
    m.add(*place((P, N, I), t=(9.5, H + 1.8, 0.3)), S('#ffffff', 0.4, night=1.0, ecol='#ffffff'))
    P, N, I = box((0.8, 2.4, 0.1))
    m.add(*place((P, N, I), t=(9.5, H + 1.8, 0.5)), S('#c0392b', 0.4))
    P, N, I = box((2.4, 0.8, 0.1))
    m.add(*place((P, N, I), t=(9.5, H + 1.8, 0.5)), S('#c0392b', 0.4))
    return m


def station():
    m = Mesh('b_otogar')
    w, d, h = 40.0, 16.0, 8.0
    P, N, I = box((w, h, d))
    m.add(*place((P, N, I), t=(0, h / 2, -d / 2)), S('#e3d9c6', 0.2))
    P, N, I = box((w + 6, 0.6, 9.0))
    m.add(*place((P, N, I), t=(0, h - 1.5, 4.0)), S('#3a6ea5', 0.4))
    for k in range(7):
        P, N, I = box((0.4, h - 1.8, 0.4))
        m.add(*place((P, N, I), t=(-w / 2 + 2 + k * (w - 4) / 6, (h - 1.8) / 2, 8.0)), S('#d0d0d0', 0.3))
    for k in range(8):
        P, N, I = box((3.4, 2.6, 0.05))
        m.add(*place((P, N, I), t=(-w / 2 + 3 + k * (w - 6) / 7, 2.0, 0.03)), SHOP_GLASS)
    sign_board(m, 'OTOGAR', (0, h + 1.4, 0.2), 0, 9.0, 1.8, S('#3a6ea5', 0.4), S('#ffffff', 0.4))
    m.anchor('size', (w, h, d))
    return m


# ------------------------------------------------------------------ street furniture
def street_lamp():
    m = Mesh('p_lamba')
    P, N, I = cylinder(0.11, 0.5, 10)
    m.add(P, N, I, DARK)
    P, N, I = cylinder(0.07, 7.0, 10, r2=0.05)
    m.add(*place((P, N, I), t=(0, 0.5, 0)), S('#3b3f44', 0.5, metal=0.6))
    # arm
    P, N, I = torus(1.0, 0.04, 16, 6, a0=0, a1=90)
    m.add(*place((P, N, I), t=(0, 7.4, 1.0), r=(0, 0, 90)), S('#3b3f44', 0.5, metal=0.6))
    P, N, I = rounded_box((0.45, 0.16, 0.8), 0.07, 2)
    m.add(*place((P, N, I), t=(0, 8.35, 1.35)), S('#2b2e31', 0.5))
    P, N, I = rounded_box((0.35, 0.05, 0.65), 0.02, 1)
    m.add(*place((P, N, I), t=(0, 8.26, 1.35)), LAMP)
    m.anchor('light', (0, 8.2, 1.35))
    return m


def traffic_light():
    """Pole + 3 lenses. Lens groups: 1 red, 2 yellow, 3 green (state via renderer property)."""
    m = Mesh('p_isik')
    P, N, I = cylinder(0.09, 3.2, 10)
    m.add(P, N, I, S('#2f3236', 0.4, metal=0.5))
    P, N, I = rounded_box((0.42, 1.15, 0.32), 0.06, 2)
    m.add(*place((P, N, I), t=(0, 3.6, 0)), S('#1b1c1e', 0.4))
    cols = [('#ff2a1f', 1, 3.95), ('#ffb21a', 2, 3.6), ('#28e05a', 3, 3.25)]
    for hexc, grp, y in cols:
        P, N, I = cylinder(0.12, 0.04, 16)
        m.add(*place((P, N, I), t=(0, y, 0.15), r=(90, 0, 0)), S(hexc, 0.8, emit=1.0, ecol=hexc, group=grp).with_(col=tuple(c * 0.35 for c in S(hexc).col)))
        P, N, I = rounded_box((0.3, 0.05, 0.16), 0.02, 1)
        m.add(*place((P, N, I), t=(0, y + 0.15, 0.22), r=(20, 0, 0)), S('#111', 0.3))
    m.anchor('head', (0, 3.6, 0.2))
    return m


def bench_model():
    m = Mesh('p_bank')
    bench(m, 0, 0)
    return m


def tree(seed, kind='round'):
    rnd = random.Random(seed)
    m = Mesh('p_agac')
    h = rnd.uniform(3.0, 4.2)
    P, N, I = cylinder(0.16, h, 7, r2=0.11)
    m.add(P, N, I, S('#6b4a2f', 0.1))
    if kind == 'round':
        greens = ['#3f7d3a', '#4b8a3d', '#5d9440', '#356b33']
        for k in range(4):
            r = rnd.uniform(1.1, 1.6)
            P, N, I = sphere(r, 8, 6)
            m.add(*place((P, N, I), t=(rnd.uniform(-0.8, 0.8), h + rnd.uniform(0.2, 1.4), rnd.uniform(-0.8, 0.8))), S(rnd.choice(greens), 0.15))
    elif kind == 'pine':
        for k in range(4):
            r = 1.8 - k * 0.38
            P, N, I = lathe([(r, 0), (0.01, 1.9)], 9)
            m.add(*place((P, N, I), t=(0, h * 0.55 + k * 1.05, 0)), S('#2f6b3c', 0.15))
            P, N, I = disc(r, 9, 0, up=False)
            m.add(*place((P, N, I), t=(0, h * 0.55 + k * 1.05, 0)), S('#2a5f35', 0.15))
    elif kind == 'palm':
        hh = h * 1.8
        m.parts.clear()
        for k in range(6):
            P, N, I = cylinder(0.2 - k * 0.015, hh / 6, 8, r2=0.19 - k * 0.015)
            m.add(*place((P, N, I), t=(k * 0.08, k * hh / 6, 0), r=(0, 0, -4)), S('#8a6a45', 0.1))
        for k in range(8):
            yaw = k * 45 + rnd.uniform(-10, 10)
            P, N, I = rounded_box((0.5, 0.05, 2.6), 0.02, 1)
            m.add(*place((P, N, I), t=(0.5 + math.sin(math.radians(yaw)) * 1.1, hh + 0.1, math.cos(math.radians(yaw)) * 1.1), r=(18, yaw, 0)), S('#3f8a3a', 0.2))
        P, N, I = sphere(0.35, 8, 6)
        m.add(*place((P, N, I), t=(0.48, hh + 0.1, 0)), S('#6b4a2f', 0.1))
    return m


def bush(seed):
    rnd = random.Random(seed)
    m = Mesh('p_cali')
    for k in range(4):
        P, N, I = sphere(rnd.uniform(0.45, 0.7), 8, 6)
        m.add(*place((P, N, I), t=(rnd.uniform(-0.5, 0.5), 0.4, rnd.uniform(-0.5, 0.5))), S(rnd.choice(['#3b7a38', '#477f3a', '#2f6a30']), 0.15))
    return m


def bus_stop():
    m = Mesh('p_durak')
    P, N, I = box((3.6, 0.1, 1.6))
    m.add(*place((P, N, I), t=(0, 2.6, -0.2)), S('#2c3e50', 0.4))
    for sx in (-1.7, 1.7):
        P, N, I = box((0.08, 2.6, 0.08))
        m.add(*place((P, N, I), t=(sx, 1.3, -0.9)), METAL)
    P, N, I = box((3.4, 2.0, 0.04))
    m.add(*place((P, N, I), t=(0, 1.5, -0.95)), S('#9cc4d8', 0.9))
    bench(m, 0, -0.6)
    sign_board(m, 'DURAK', (1.4, 3.0, 0.5), 0, 1.3, 0.45, S('#f2c418', 0.4), S('#151515', 0.4))
    return m


def bollard():
    m = Mesh('p_baba')
    P, N, I = cylinder(0.09, 0.85, 8)
    m.add(P, N, I, S('#2d2f31', 0.4))
    P, N, I = cylinder(0.095, 0.08, 8)
    m.add(*place((P, N, I), t=(0, 0.65, 0)), S('#f2f2f2', 0.4))
    return m


def trash_bin():
    m = Mesh('p_cop')
    P, N, I = cylinder(0.28, 0.9, 12, r2=0.32)
    m.add(P, N, I, S('#2e7d4f', 0.3))
    P, N, I = cylinder(0.34, 0.06, 12)
    m.add(*place((P, N, I), t=(0, 0.9, 0)), S('#1e5a38', 0.3))
    return m


def flag_pole():
    m = Mesh('p_bayrak')
    P, N, I = cylinder(0.08, 12.0, 8, r2=0.05)
    m.add(P, N, I, METAL)
    P, N, I = box((3.0, 2.0, 0.03))
    m.add(*place((P, N, I), t=(1.55, 10.9, 0)), S('#e30a17', 0.3))
    # crescent + star (white)
    P, N, I = cylinder(0.5, 0.05, 20)
    m.add(*place((P, N, I), t=(1.1, 10.9, 0.0), r=(90, 0, 0)), S('#ffffff', 0.3))
    P, N, I = cylinder(0.42, 0.06, 20)
    m.add(*place((P, N, I), t=(1.25, 10.9, 0.0), r=(90, 0, 0)), S('#e30a17', 0.3))
    P, N, I = cylinder(0.18, 0.06, 5)
    m.add(*place((P, N, I), t=(1.78, 10.9, 0.0), r=(90, 0, 0)), S('#ffffff', 0.3))
    return m


def simit_cart():
    m = Mesh('p_simit')
    P, N, I = rounded_box((1.3, 0.9, 0.8), 0.06, 2)
    m.add(*place((P, N, I), t=(0, 1.0, 0)), S('#c0392b', 0.4))
    P, N, I = box((1.2, 0.6, 0.7))
    m.add(*place((P, N, I), t=(0, 1.75, 0)), S('#dde8ee', 0.9))
    for k in range(6):
        P, N, I = torus(0.11, 0.035, 10, 6)
        m.add(*place((P, N, I), t=(-0.4 + (k % 3) * 0.4, 1.55 + (k // 3) * 0.25, 0)), S('#b8742c', 0.3))
    for sx in (-0.5, 0.5):
        P, N, I = lathe([(0.15, -0.04), (0.25, -0.03), (0.25, 0.03), (0.15, 0.04)], 12)
        m.add(*place((P, N, I), t=(sx, 0.28, 0.42), r=(90, 0, 0)), S('#151617', 0.1))
    sign_board(m, 'SİMİT', (0, 2.25, 0.0), 0, 1.2, 0.35, S('#f2c418', 0.4), S('#151515', 0.4))
    return m


def kiosk():
    m = Mesh('p_bufe')
    P, N, I = rounded_box((2.6, 2.6, 2.0), 0.1, 2)
    m.add(*place((P, N, I), t=(0, 1.3, 0)), S('#2e86c1', 0.4))
    P, N, I = box((2.2, 1.0, 0.04))
    m.add(*place((P, N, I), t=(0, 1.5, 1.01)), SHOP_GLASS)
    P, N, I = box((3.0, 0.15, 2.6))
    m.add(*place((P, N, I), t=(0, 2.7, 0.2)), S('#ecf0f1', 0.4))
    sign_board(m, 'BÜFE', (0, 3.1, 1.0), 0, 1.8, 0.45, S('#ffffff', 0.4), S('#c0392b', 0.4))
    return m


def stop_sign():
    m = Mesh('p_dur')
    P, N, I = cylinder(0.04, 2.3, 8)
    m.add(P, N, I, METAL)
    P, N, I = cylinder(0.38, 0.03, 8)
    m.add(*place((P, N, I), t=(0, 2.5, 0.05), r=(90, 22.5, 0)), S('#c4161c', 0.4))
    P, N, I = pixel_text('DUR', 0.032)
    m.add(*place((P, N, I), t=(0, 2.5, 0.088), r=(0, 180, 0)), S('#ffffff', 0.4), fix=False)
    return m


def fountain():
    m = Mesh('p_fiskiye')
    P, N, I = lathe_hard([(4.0, 0), (4.0, 0.6), (3.6, 0.6), (3.6, 0.3), (0.01, 0.3)], 24)
    m.add(P, N, I, STONE)
    P, N, I = disc(3.6, 24, 0.45)
    m.add(P, N, I, S('#3a86b4', 0.95))
    P, N, I = cylinder(0.4, 1.6, 12)
    m.add(P, N, I, STONE)
    P, N, I = lathe([(1.4, 1.6), (1.4, 1.9), (0.2, 1.8)], 16)
    m.add(P, N, I, STONE)
    P, N, I = sphere(0.35, 10, 6, sy=2.0)
    m.add(*place((P, N, I), t=(0, 2.3, 0)), S('#bfe3f5', 0.95, emit=0.1, ecol='#ffffff'))
    return m
