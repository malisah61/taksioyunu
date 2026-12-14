"""Low-poly pedestrian for GPU skinning. uv.x = bone index, uv.y = colour slot.
Bones: 0 hips(root) 1 spine 2 head 3 armL 4 armR 5 legL 6 legR.  Slots: 0 fixed 1 skin 2 shirt 3 pants 4 hair 5 shoes."""
import numpy as np
from mb import Mesh, S, rounded_box, sphere, cylinder, place

WHITE = S('#ffffff', 0.25)

BONES = [
    ('hips', None, (0, 0.95, 0)),
    ('spine', 0, (0, 1.05, 0)),
    ('head', 1, (0, 1.52, 0)),
    ('armL', 1, (-0.235, 1.43, 0)),
    ('armR', 1, (0.235, 1.43, 0)),
    ('legL', 0, (-0.10, 0.93, 0)),
    ('legR', 0, (0.10, 0.93, 0)),
]


def part(m, prim, bone, slot, smooth=0.2):
    P, N, I = prim
    uv = np.tile([bone + 0.5, slot + 0.5], (len(P), 1))
    m.add(P, N, I, S('#ffffff', smooth), uv=uv)


def pedestrian(variant=0):
    m = Mesh('ped_%d' % variant)
    female = variant % 2 == 1
    # legs (bone 5/6), pivot at hip; geometry in model space
    for sgn, bone in ((-1, 5), (1, 6)):
        x = sgn * 0.10
        part(m, place(rounded_box((0.15, 0.50, 0.17), 0.06, 2), t=(x, 0.70, 0)), bone, 3)
        part(m, place(rounded_box((0.13, 0.45, 0.15), 0.055, 2), t=(x, 0.28, 0)), bone, 3)
        part(m, place(rounded_box((0.13, 0.09, 0.27), 0.04, 2), t=(x, 0.045, 0.05)), bone, 5)
    # torso (spine)
    if female:
        part(m, place(rounded_box((0.36, 0.30, 0.22), 0.08, 3), t=(0, 1.32, 0)), 1, 2)
        part(m, place(rounded_box((0.40, 0.42, 0.26), 0.1, 3), t=(0, 1.00, 0)), 0, 2)   # skirt/tunic
    else:
        part(m, place(rounded_box((0.42, 0.52, 0.24), 0.08, 3), t=(0, 1.22, 0)), 1, 2)
        part(m, place(rounded_box((0.38, 0.16, 0.22), 0.06, 2), t=(0, 0.95, 0)), 0, 3)
    part(m, place(cylinder(0.055, 0.09, 8), t=(0, 1.48, 0)), 2, 1)
    # head
    part(m, place(sphere(0.115, 12, 9, sy=1.15), t=(0, 1.66, 0.01)), 2, 1)
    part(m, place(rounded_box((0.04, 0.05, 0.04), 0.015, 1), t=(0, 1.65, 0.12)), 2, 1)
    # hair
    if female:
        part(m, place(sphere(0.125, 12, 8, sy=1.05), t=(0, 1.70, -0.015)), 2, 4)
        part(m, place(rounded_box((0.24, 0.30, 0.10), 0.05, 2), t=(0, 1.56, -0.08)), 2, 4)
    else:
        part(m, place(sphere(0.12, 12, 6, sy=0.75), t=(0, 1.73, -0.01)), 2, 4)
    # eyes
    for sx in (-0.04, 0.04):
        part(m, place(sphere(0.014, 6, 4), t=(sx, 1.68, 0.108)), 2, 0)
    # arms (pivot shoulder)
    for sgn, bone in ((-1, 3), (1, 4)):
        x = sgn * 0.255
        part(m, place(rounded_box((0.11, 0.36, 0.12), 0.05, 2), t=(x, 1.25, 0)), bone, 2)
        part(m, place(rounded_box((0.09, 0.30, 0.10), 0.04, 2), t=(x, 0.94, 0.01)), bone, 1)
        part(m, place(sphere(0.055, 8, 6), t=(x, 0.77, 0.015)), bone, 1)
    # eye colour: slot 0 fixed dark
    for p in m.parts:
        uv = p[2]
        fixed = uv[:, 1] < 1.0
        p[3][fixed, :3] = 0.08
    for nm, parent, pos in BONES:
        m.anchor('bone_' + nm, pos, (parent if parent is not None else -1, 0, 0))
    return m
