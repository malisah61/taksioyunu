"""Convert Kenney CC0 GLB models (Starter Kit City Builder) into the TKM library (Unity space)."""
import os
import sys
import numpy as np
from mb import Mesh, Style
sys.path.insert(0, os.path.dirname(__file__))
from glb import load_primitives


def convert(path, name, colormap=None, window_glow=True):
    m = Mesh(name)
    for p in load_primitives(path):
        P = p['pos'].copy(); P[:, 0] *= -1
        N = p['nrm'].copy() if p['nrm'] is not None else np.tile([0, 1.0, 0], (len(P), 1))
        N[:, 0] *= -1
        I = p['idx'].reshape(-1, 3)[:, [0, 2, 1]].reshape(-1)
        uv = p['uv'].copy(); uv[:, 1] = 1.0 - uv[:, 1]
        st = Style((1, 1, 1), 0.15)
        m.add(P, N, I, st, uv=uv, material='atlas', fix=False)
        if colormap is not None and window_glow:
            # dark texels on vertical faces = windows -> glow at night (random per window in shader)
            part = m.parts[-1]
            th, tw = colormap.shape[:2]
            tx = np.clip((uv[:, 0] % 1) * tw, 0, tw - 1).astype(int)
            ty = np.clip((1 - (uv[:, 1] % 1)) * th, 0, th - 1).astype(int)
            col = colormap[ty, tx, :3]
            lum = col @ np.array([0.3, 0.59, 0.11])
            vertical = np.abs(N[:, 1]) < 0.3
            win = (lum < 0.16) & vertical & (P[:, 1] > 0.12)
            part[4][win, 3] = 0.5
            part[5][win, :3] = [1.0, 0.85, 0.55]
            part[3][win, 3] = 0.8
    return m
