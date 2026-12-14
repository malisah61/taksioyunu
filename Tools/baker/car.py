"""Procedural vehicles: smooth lofted body (no boxes), wheels, lights, taxi details and a full cockpit."""
import math
import numpy as np
import cabin as CB
from mb import (Mesh, S, Style, rounded_box, lathe, lathe_hard, torus, cylinder, sphere, disc, place, combine,
                grid_quads, smooth_normals, pixel_text, text_width, quad, mat_trs, xform)

# ----------------------------------------------------------------------------- palette
PAINT = S('#ffffff', 0.86, paint=1.0)            # replaced at runtime by _PaintColor
GLASS = S('#1b2430', 0.95, metal=0.0)
BLACK = S('#141619', 0.35)
TRIM = S('#22252a', 0.45)
RUBBER = S('#18191b', 0.12)
CHROME = S('#c9ced6', 0.9, metal=1.0)
SILVER = S('#9aa1aa', 0.7, metal=0.8)
HEAD = S('#f3f6ff', 0.9, emit=0.25, ecol='#fff6dc', group=1)
HEAD_RIM = S('#5d6672', 0.85, metal=0.9)
TAIL = S('#a1121a', 0.8, emit=0.35, ecol='#ff1a1a', group=2)
REVERSE = S('#e9ecef', 0.8, emit=0.0, ecol='#ffffff', group=5)
BLINK_L = S('#e08a12', 0.8, emit=0.0, ecol='#ffae1a', group=3)
BLINK_R = S('#e08a12', 0.8, emit=0.0, ecol='#ffae1a', group=4)
PLATE = S('#f4f4f0', 0.4)
PLATE_BLUE = S('#1c3fa8', 0.4)
INK = S('#101010', 0.3)
SIGN_Y = S('#ffd21a', 0.6, emit=0.0, night=1.0, ecol='#ffd84a', group=6)
SIGN_B = S('#121212', 0.5)
SIGN_TXT = S('#151515', 0.5)
CHECK_W = S('#f2f2f2', 0.75)
CHECK_K = S('#111111', 0.75)

# interior
DASH = S('#2a2c30', 0.25)
DASH2 = S('#1d1f22', 0.3)
SOFT = S('#3a3c40', 0.15)
FABRIC = S('#43454a', 0.08)
FABRIC2 = S('#2f3034', 0.08)
LINER = S('#7c7a75', 0.05)
CARPET = S('#1e1f21', 0.05)
GAUGE = S('#0c0e12', 0.6)
GAUGE_RING = S('#b7bcc4', 0.8, metal=0.9)
GAUGE_MARK = S('#eef3ff', 0.4, emit=0.6, ecol='#d6e6ff')
NEEDLE = S('#ff3a1a', 0.5, emit=0.9, ecol='#ff4a20')
SCREEN = S('#05070a', 0.9)
MIRROR = S('#7d8794', 1.0, metal=1.0)
LEATHER = S('#26272a', 0.35)


class Spec:
    def __init__(self, **kw):
        self.__dict__.update(kw)


SPECS = {
    # name: length, width, wheelbase, front overhang, wheel radius, silhouette control points (z_norm, top)
    'serce': Spec(L=4.05, W=1.74, WB=2.52, FO=0.82, R=0.30, track=1.48, hatch=True, van=False,
                  top=[(-1.00, 0.78), (-0.985, 0.96), (-0.93, 1.12), (-0.86, 1.30), (-0.62, 1.47), (0.08, 1.50),
                       (0.47, 1.00), (0.86, 0.86), (0.97, 0.80), (1.0, 0.70)],
                  belt=(1.00, 1.05), sill=0.24, bumper_low=0.30, wheel='alloy5'),
    'marti': Spec(L=4.53, W=1.79, WB=2.64, FO=0.90, R=0.31, track=1.52, hatch=False, van=False,
                  top=[(-1.00, 0.74), (-0.985, 0.92), (-0.94, 1.00), (-0.72, 1.035), (-0.62, 1.07), (-0.36, 1.44),
                       (0.14, 1.47), (0.52, 1.00), (0.90, 0.84), (0.975, 0.80), (1.0, 0.70)],
                  belt=(0.98, 1.03), sill=0.24, bumper_low=0.28, wheel='alloy5'),
    'atmaca': Spec(L=4.62, W=1.83, WB=2.70, FO=0.92, R=0.33, track=1.56, hatch=False, van=False,
                   top=[(-1.00, 0.74), (-0.985, 0.93), (-0.92, 1.01), (-0.70, 1.04), (-0.58, 1.10), (-0.30, 1.42),
                        (0.10, 1.435), (0.50, 0.98), (0.90, 0.80), (0.975, 0.76), (1.0, 0.66)],
                   belt=(0.96, 1.00), sill=0.22, bumper_low=0.24, wheel='sport'),
    'pelikan': Spec(L=4.42, W=1.82, WB=2.76, FO=0.86, R=0.31, track=1.54, hatch=True, van=True,
                    top=[(-1.00, 0.84), (-0.99, 1.30), (-0.97, 1.74), (-0.92, 1.85), (0.30, 1.86), (0.42, 1.70),
                         (0.62, 1.12), (0.88, 0.96), (0.975, 0.86), (1.0, 0.74)],
                    belt=(1.06, 1.10), sill=0.28, bumper_low=0.32, wheel='steel'),
    'albatros': Spec(L=4.92, W=1.87, WB=2.90, FO=0.96, R=0.34, track=1.60, hatch=False, van=False,
                     top=[(-1.00, 0.76), (-0.985, 0.95), (-0.94, 1.04), (-0.74, 1.065), (-0.62, 1.10), (-0.34, 1.46),
                          (0.16, 1.49), (0.53, 1.02), (0.90, 0.86), (0.975, 0.82), (1.0, 0.72)],
                     belt=(1.00, 1.05), sill=0.25, bumper_low=0.28, wheel='multi'),
    'simsek': Spec(L=4.32, W=1.84, WB=2.72, FO=0.84, R=0.33, track=1.58, hatch=True, van=False, ev=True,
                   top=[(-1.00, 0.80), (-0.985, 1.00), (-0.95, 1.18), (-0.84, 1.40), (-0.55, 1.57), (0.10, 1.60),
                        (0.50, 1.06), (0.88, 0.90), (0.975, 0.84), (1.0, 0.74)],
                   belt=(1.04, 1.10), sill=0.28, bumper_low=0.32, wheel='aero'),
    'suv': Spec(L=4.55, W=1.86, WB=2.68, FO=0.88, R=0.36, track=1.60, hatch=True, van=False,
                top=[(-1.00, 0.88), (-0.99, 1.10), (-0.96, 1.40), (-0.90, 1.62), (-0.60, 1.70), (0.12, 1.72),
                     (0.48, 1.14), (0.88, 1.00), (0.975, 0.94), (1.0, 0.84)],
                belt=(1.12, 1.18), sill=0.34, bumper_low=0.40, wheel='multi'),
    'dolmus': Spec(L=5.9, W=2.0, WB=3.6, FO=1.0, R=0.36, track=1.70, hatch=True, van=True,
                   top=[(-1.00, 0.90), (-0.995, 1.60), (-0.98, 2.30), (-0.95, 2.42), (0.50, 2.45), (0.62, 2.20),
                        (0.75, 1.30), (0.92, 1.10), (0.985, 1.00), (1.0, 0.86)],
                   belt=(1.18, 1.22), sill=0.34, bumper_low=0.40, wheel='steel'),
}


for _k, _v in SPECS.items():
    _v.name = _k


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def interp_ctrl(ctrl, u):
    """Monotone cubic (Fritsch-Carlson) interpolation of control points [(u, v)]."""
    xs = np.array([c[0] for c in ctrl]); ys = np.array([c[1] for c in ctrl])
    n = len(xs)
    d = np.diff(ys) / np.diff(xs)
    m = np.zeros(n)
    m[0] = d[0]; m[-1] = d[-1]
    for i in range(1, n - 1):
        if d[i - 1] * d[i] <= 0:
            m[i] = 0
        else:
            w1 = 2 * (xs[i + 1] - xs[i]) + (xs[i] - xs[i - 1])
            w2 = (xs[i + 1] - xs[i]) + 2 * (xs[i] - xs[i - 1])
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    u = np.clip(u, xs[0], xs[-1])
    k = np.clip(np.searchsorted(xs, u) - 1, 0, n - 2)
    h = xs[k + 1] - xs[k]
    t = (u - xs[k]) / h
    h00 = 2 * t ** 3 - 3 * t ** 2 + 1; h10 = t ** 3 - 2 * t ** 2 + t
    h01 = -2 * t ** 3 + 3 * t ** 2; h11 = t ** 3 - t ** 2
    return h00 * ys[k] + h10 * h * m[k] + h01 * ys[k + 1] + h11 * h * m[k + 1]


class Body:
    """Lofted car body. Stations along z, profile points around the right half (x>=0), mirrored."""

    def __init__(self, sp, lod=0):
        self.sp = sp
        self.lod = lod
        L = sp.L
        self.zf = L / 2 - sp.FO          # front axle
        self.zr = self.zf - sp.WB         # rear axle
        # station sampling: dense near ends and around arches
        u = np.concatenate([
            -1 + (1 - np.cos(np.linspace(0, math.pi / 2, 9))) * 0.12,
            np.linspace(-0.86, 0.86, 64 if lod == 0 else 34)[1:-1],
            1 - (1 - np.cos(np.linspace(0, math.pi / 2, 9)))[::-1] * 0.12])
        extra = []
        for za in (self.zf, self.zr):
            ua = za / (L / 2)
            ra = (sp.R + 0.08) / (L / 2)
            extra += list(np.linspace(ua - ra * 1.05, ua + ra * 1.05, 15 if lod == 0 else 9))
        u = np.unique(np.round(np.concatenate([u, extra]), 5))
        u = u[(u >= -1) & (u <= 1)]
        self.u = u
        self.z = u * L / 2

    def params(self, u):
        sp = self.sp
        L = sp.L
        z = u * L / 2
        top = interp_ctrl(sp.top, u)
        b0, b1 = sp.belt
        belt_line = b1 + (b0 - b1) * (u + 1) / 2
        belt = np.minimum(belt_line, top - 0.025)
        cab = smoothstep(0.03, 0.16, top - belt_line)
        # plan view: superellipse half width
        pw = 5.5
        hw = sp.W / 2 * np.power(np.clip(1 - np.abs(u) ** pw, 0, 1), 1 / pw)
        # bottom line with wheel arches
        bl = sp.bumper_low
        bottom = np.where(np.abs(u) > 0.80, bl + (np.abs(u) - 0.80) / 0.2 * 0.18 * smoothstep(0.8, 1.0, np.abs(u)), sp.sill)
        bottom = np.where((np.abs(u) > 0.70) & (np.abs(u) <= 0.80), bl + (sp.sill - bl) * smoothstep(0.80, 0.70, np.abs(u)), bottom)
        ra = sp.R + 0.075
        for za in (self.zf, self.zr):
            dz = z - za
            arch = np.where(np.abs(dz) < ra, sp.R + np.sqrt(np.clip(ra * ra - dz * dz, 0, None)), 0)
            bottom = np.maximum(bottom, arch)
        # close the nose/tail: top and bottom meet at end
        endk = smoothstep(0.955, 1.0, np.abs(u))
        mid = (bottom + belt) * 0.5
        bottom = bottom + (mid - bottom) * endk * 0.35
        return dict(z=z, top=top, belt=belt, cab=cab, hw=hw, bottom=bottom)

    SIDE_F = [0.0, 0.07, 0.26, 0.46, 0.66, 0.86, 1.0]
    ROOF_F = [0.0, 0.10, 0.22, 0.36, 0.50, 0.64, 0.78, 0.90, 1.0]

    def section(self, pr, nlow=9):
        """Return (pts(K,2) for x>=0 from bottom-center to top-center, tags per point)."""
        hw = max(pr['hw'], 1e-4)
        yb = pr['bottom']; ybelt = pr['belt']; yt = pr['top']; c = pr['cab']
        rb = min(0.10, hw * 0.8, max((ybelt - yb) * 0.4, 0.01))
        pts = []
        tags = []
        pts.append((0.0, yb)); tags.append('under')
        pts.append(((hw - rb) * 0.5, yb)); tags.append('under')
        pts.append((hw - rb, yb)); tags.append('under')
        for a in np.linspace(math.pi * 1.5, math.pi * 2, 4)[1:]:
            pts.append((hw - rb + rb * math.cos(a), yb + rb + rb * math.sin(a))); tags.append('low')
        y0 = yb + rb
        hwb = hw - 0.035 * min(1, hw / 0.3)
        for t in np.linspace(0, 1, nlow)[1:]:
            y = y0 + (ybelt - y0) * t
            x = hw + (hwb - hw) * t * t + 0.012 * math.sin(math.pi * t) * min(1, hw / 0.3)
            pts.append((x, y)); tags.append('side')
        # upper curve: shoulder inset + superellipse with tumblehome, resampled by arc length
        inset = 0.055 * c
        x0 = max(hwb - inset, 1e-4)
        y0u = ybelt + 0.012 * c
        n = 2.3 + 3.2 * c
        tumble = 0.13 * c
        th = np.linspace(0, math.pi / 2, 240)
        fx = np.cos(th) ** (2 / n); fy = np.sin(th) ** (2 / n)
        yy = y0u + (yt - y0u) * fy
        hfrac = (yy - y0u) / max(yt - y0u, 1e-4)
        xx = (x0 - tumble * hfrac) * fx
        xx[-1] = 0.0
        seg = np.hypot(np.diff(xx), np.diff(yy))
        cum = np.concatenate([[0], np.cumsum(seg)])
        # corner = where tangent turns 45 degrees
        ang = np.degrees(np.arctan2(np.abs(np.diff(yy)), np.abs(np.diff(xx)) + 1e-12))
        kc = int(np.argmax(ang < 45)) if (ang < 45).any() else len(ang) // 2
        kc = min(max(kc, 2), len(cum) - 3)
        side_len, roof_len = cum[kc], cum[-1] - cum[kc]
        def at(L):
            return float(np.interp(L, cum, xx)), float(np.interp(L, cum, yy))
        for k, f in enumerate(self.SIDE_F):
            px, py = at(side_len * f)
            if k == 0:
                px, py = x0, y0u
            pts.append((px, py)); tags.append('s%d' % k)
        for k, f in enumerate(self.ROOF_F[1:], 1):
            px, py = at(side_len + roof_len * f)
            if k == len(self.ROOF_F) - 1:
                px = 0.0
            pts.append((px, py)); tags.append('r%d' % k)
        return np.array(pts), tags

    def build(self, style_fn):
        """style_fn(z, x, y, nrm, tag, prm) -> Style. Returns Mesh (both sides)."""
        prs = [self.params(u) for u in self.u]
        secs = [self.section(p) for p in prs]
        K = len(secs[0][0])
        Z = len(prs)
        G = np.zeros((Z, K, 3))
        for i, (pr, (pts, tags)) in enumerate(zip(prs, secs)):
            G[i, :, 0] = pts[:, 0]; G[i, :, 1] = pts[:, 1]; G[i, :, 2] = pr['z']
        tags = secs[len(secs) // 2][1]
        # smooth normals on the half grid (mirror-aware: at x=0 the normal has no x)
        P = G.reshape(-1, 3)
        I = grid_quads(Z, K)
        N = smooth_normals(P, I)
        # orient normals outward: compare with vector from axis center
        cen = np.zeros_like(P); cen[:, 1] = 0.75; cen[:, 2] = P[:, 2] * 0.9
        out = P - cen
        flip = np.einsum('ij,ij->i', N, out) < 0
        N[flip] *= -1
        N = N.reshape(Z, K, 3)
        # center points: kill x component of normals
        N[:, 0, 0] = 0; N[:, -1, 0] = 0
        N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
        mesh = Mesh('body')
        # emit quads with per-quad style; vertices shared inside a style group, split between groups
        groups = {}
        for i in range(Z - 1):
            for j in range(K - 1):
                a, b, c, d = G[i, j], G[i + 1, j], G[i + 1, j + 1], G[i, j + 1]
                if np.linalg.norm(np.cross(b - a, d - a)) < 1e-10 and np.linalg.norm(np.cross(c - b, c - d)) < 1e-10:
                    continue
                cen = (a + b + c + d) / 4
                nq = N[i, j] + N[i + 1, j] + N[i + 1, j + 1] + N[i, j + 1]
                nq /= max(np.linalg.norm(nq), 1e-9)
                prm = prs[i] if abs(prs[i]['z'] - cen[2]) < abs(prs[i + 1]['z'] - cen[2]) else prs[i + 1]
                st = style_fn(cen[2], cen[0], cen[1], nq, tags[j], prm, i, j)
                key = id(st)
                g = groups.setdefault(key, [st, {}, []])
                idx = []
                for (ii, jj) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    v = g[1].get((ii, jj))
                    if v is None:
                        v = len(g[1]); g[1][(ii, jj)] = v
                    idx.append(v)
                g[2] += [idx[0], idx[1], idx[2], idx[0], idx[2], idx[3]]
        for st, vmap, tri in groups.values():
            Pp = np.zeros((len(vmap), 3)); Nn = np.zeros((len(vmap), 3))
            for (ii, jj), v in vmap.items():
                Pp[v] = G[ii, jj]; Nn[v] = N[ii, jj]
            Ii = np.array(tri, np.int64)
            mesh.add(Pp, Nn, Ii, st)
            Pm = Pp.copy(); Pm[:, 0] *= -1
            Nm = Nn.copy(); Nm[:, 0] *= -1
            mesh.add(Pm, Nm, Ii, mirror_style(st))
        self.grid = G
        self.prs = prs
        self.tags = tags
        return mesh

    def shell(self, pred, offset, style, name_style=None):
        """Inner surface: quads of the body grid where pred(tag, z, prm) is true, offset inward."""
        G = self.grid
        Z, K = G.shape[:2]
        P = G.reshape(-1, 3)
        I = grid_quads(Z, K)
        N = smooth_normals(P, I)
        cen = np.zeros_like(P); cen[:, 1] = 0.75; cen[:, 2] = P[:, 2] * 0.9
        flip = np.einsum('ij,ij->i', N, P - cen) < 0
        N[flip] *= -1
        N = N.reshape(Z, K, 3)
        Ps, Ns, Is = [], [], []
        for i in range(Z - 1):
            for j in range(K - 1):
                zc = (G[i, j, 2] + G[i + 1, j, 2]) / 2
                prm = self.prs[i]
                if not pred(self.tags[j], zc, prm):
                    continue
                q = np.array([G[i, j], G[i + 1, j], G[i + 1, j + 1], G[i, j + 1]])
                nq = np.array([N[i, j], N[i + 1, j], N[i + 1, j + 1], N[i, j + 1]])
                q = q - nq * offset
                base = len(Ps) * 4
                Ps.append(q); Ns.append(-nq); Is.append(np.array([0, 1, 2, 0, 2, 3]) + base)
        mesh = Mesh('shell')
        if not Ps:
            return mesh
        Pp = np.vstack(Ps); Nn = np.vstack(Ns); Ii = np.concatenate(Is)
        mesh.add(Pp, Nn, Ii, style)
        Pm = Pp.copy(); Pm[:, 0] *= -1
        Nm = Nn.copy(); Nm[:, 0] *= -1
        mesh.add(Pm, Nm, Ii, style)
        return mesh

    def surface_x(self, z, y):
        """Approximate body half-width at (z, y) (outer surface), for placing details."""
        i = int(np.argmin(np.abs(self.z - z)))
        row = self.grid[i]
        best = 0.0
        for j in range(len(row) - 1):
            y0, y1 = row[j, 1], row[j + 1, 1]
            if (y0 - y) * (y1 - y) <= 0 and abs(y1 - y0) > 1e-6:
                t = (y - y0) / (y1 - y0)
                best = max(best, row[j, 0] + (row[j + 1, 0] - row[j, 0]) * t)
        return best

    def surface_z(self, x, y, front=True):
        """Outermost z of the body surface at lateral x and height y (front or rear)."""
        G = self.grid
        best = None
        order = range(len(self.z) - 1, -1, -1) if front else range(len(self.z))
        for i in order:
            row = G[i]
            for j in range(len(row) - 1):
                y0, y1 = row[j, 1], row[j + 1, 1]
                if (y0 - y) * (y1 - y) <= 0 and abs(y1 - y0) > 1e-6:
                    t = (y - y0) / (y1 - y0)
                    xs = row[j, 0] + (row[j + 1, 0] - row[j, 0]) * t
                    if xs >= abs(x):
                        return self.z[i]
        return self.z[-1] if front else self.z[0]

    def top_at(self, z):
        i = int(np.argmin(np.abs(self.z - z)))
        return self.prs[i]['top']


def Body_front_cabin_end(sp):
    """Last z inside the cabin before the front wheel arches."""
    zf = sp.L / 2 - sp.FO
    return zf - sp.R - 0.18


def roof_y(body, x, z):
    """Outer body surface height at lateral x over station z (highest crossing of the section)."""
    G = body.grid
    i = int(np.argmin(np.abs(G[:, 0, 2] - z)))
    sec = G[i]
    best = None
    for k in range(len(sec) - 1):
        x0, y0, x1, y1 = sec[k, 0], sec[k, 1], sec[k + 1, 0], sec[k + 1, 1]
        if (x0 - x) * (x1 - x) <= 0 and abs(x1 - x0) > 1e-9:
            y = y0 + (y1 - y0) * (x - x0) / (x1 - x0)
            best = y if best is None else max(best, y)
    return float(best if best is not None else sec[:, 1].max())


def mirror_style(st):
    if st.group == 3:
        return st.with_(group=4)
    if st.group == 4:
        return st.with_(group=3)
    return st


# ----------------------------------------------------------------------------- body styling
def make_style_fn(sp, body, taxi):
    L = sp.L
    zf, zr = body.zf, body.zr
    # pillar positions from silhouette: find windshield and rear window spans
    us = np.linspace(-1, 1, 400)
    tops = interp_ctrl(sp.top, us)
    b0, b1 = sp.belt
    belts = b1 + (b0 - b1) * (us + 1) / 2
    cabin = tops - belts > 0.12
    zs = us * L / 2
    zc = zs[cabin]
    z_cab0, z_cab1 = (zc.min(), zc.max()) if len(zc) else (-0.5, 0.5)
    roof_h = tops.max()
    roofzone = tops > roof_h - 0.06
    zr0, zr1 = zs[roofzone].min(), zs[roofzone].max()
    # B pillar between front & rear doors
    zB = (zr0 + zr1) * 0.5 - 0.05 if not sp.van else zr0 + (zr1 - zr0) * 0.55
    door_front0 = zf - sp.R - 0.08 + 0.02
    door_split = zB - 0.03
    door_rear1 = zr + sp.R + 0.10
    sp.z_cab0, sp.z_cab1, sp.zr0, sp.zr1, sp.zB = z_cab0, z_cab1, zr0, zr1, zB
    sp.door_front0, sp.door_split, sp.door_rear1 = door_front0, door_split, door_rear1
    lower_dark = sp.sill + 0.075

    cache = {}

    def get(name, st):
        return cache.setdefault(name, st)

    def fn(z, x, y, n, tag, pr, i, j):
        u = z / (L / 2)
        top, belt, cab = pr['top'], pr['belt'], pr['cab']
        if tag == 'under':
            return get('under', S('#101112', 0.1))
        if u < -0.955 and tag == 'side' and y < sp.bumper_low + 0.12:
            return get('rearlow', S('#17181a', 0.35))
        if u > 0.955 and tag == 'side' and y < sp.bumper_low + 0.09:
            return get('frontlow', S('#17181a', 0.35))
        if tag == 'low' or (tag == 'side' and y < lower_dark):
            return get('rocker', S('#1a1b1d', 0.35))
        if tag == 'side':
            for zz in ((door_front0, door_split, door_rear1) if not sp.van else (door_front0, door_split)):
                if abs(z - zz) < 0.008 and y > lower_dark + 0.02:
                    return get('seam', S('#0c0c0d', 0.2))
            return get('paint', PAINT)
        # upper part, tag s0..s6 (side, s0 = shoulder seal) / r1..r8 (roof)
        if cab < 0.5:
            return get('paint', PAINT)
        kind = tag[0]; k = int(tag[1:])
        in_ws = z > zr1 + 0.015          # windshield stations
        in_rw = z < zr0 - 0.015          # rear window stations
        if kind == 's':
            if k == 0:
                return get('seal', BLACK)
            if k >= 5:
                return get('paint', PAINT) if not sp.van else get('seal', BLACK)
            if z < zr0 - (0.30 if sp.hatch else 0.05) and not sp.van:
                return get('paint', PAINT)          # C pillar
            if abs(z - zB) < 0.05:
                return get('bpillar', BLACK)
            if sp.van and abs(z - (zr0 + 0.35)) < 0.05:
                return get('bpillar', BLACK)
            return get('glass', GLASS)
        # roof band
        if k == 1:
            return get('pillar', PAINT if not sp.van else BLACK)
        if in_ws or in_rw:
            if (in_ws and z < zr1 + 0.06) or (in_rw and z > zr0 - 0.06):
                return get('seal', BLACK)
            return get('glass', GLASS)
        return get('paint', PAINT)
    return fn


# ----------------------------------------------------------------------------- wheels
def wheel_mesh(R, width, kind, seg=28):
    m = Mesh('wheel')
    w = width
    # tire around Y axis then rotate so axle = X
    prof = []
    for t in np.linspace(-math.pi / 2, math.pi / 2, 9):
        prof.append((R - 0.035 + 0.035 * math.cos(t), w / 2 * math.sin(t) * 1.0))
    tire_side_in = [(R * 0.68, -w / 2 + 0.01), (R - 0.035, -w / 2)]
    tire_side_out = [(R - 0.035, w / 2), (R * 0.68, w / 2 - 0.01)]
    P, N, I = lathe(tire_side_in + prof + tire_side_out, seg)
    m.add(*place((P, N, I), r=(0, 0, 90)), RUBBER)
    # tread grooves (thin dark rings)
    for yy in (-w * 0.18, w * 0.18):
        P, N, I = lathe([(R + 0.0015, yy - 0.006), (R + 0.0015, yy + 0.006)], seg)
        m.add(*place((P, N, I), r=(0, 0, 90)), S('#0e0e0f', 0.05))
    # rim
    rr = R * 0.66
    rim_col = {'alloy5': SILVER, 'sport': S('#2b2e33', 0.8, metal=0.9), 'steel': S('#6a6f76', 0.5, metal=0.6),
               'multi': SILVER, 'aero': S('#d8dce2', 0.8, metal=0.7)}[kind]
    P, N, I = lathe([(rr * 0.98, -w * 0.42), (rr, -w * 0.30), (rr * 0.96, w * 0.32), (rr * 0.86, w * 0.36)], seg)
    m.add(*place((P, N, I), r=(0, 0, 90)), rim_col.with_(smooth=0.5))
    # face (outer side = +x)
    hub = S('#c0c5cc', 0.85, metal=1.0)
    if kind == 'steel':
        P, N, I = lathe([(rr * 0.86, w * 0.36), (rr * 0.7, w * 0.30), (rr * 0.45, w * 0.33), (rr * 0.2, w * 0.38), (0.001, w * 0.39)], 24)
        m.add(*place((P, N, I), r=(0, 0, -90)), S('#d4d7dc', 0.7, metal=0.8))
        for k in range(8):
            a = k * 45
            P, N, I = cylinder(0.022, 0.02, 8)
            m.add(*place((P, N, I), t=(w * 0.31, math.cos(math.radians(a)) * rr * 0.55, math.sin(math.radians(a)) * rr * 0.55), r=(0, 0, -90)), S('#222', 0.3))
    elif kind == 'aero':
        P, N, I = lathe([(rr * 0.86, w * 0.36), (rr * 0.6, w * 0.38), (0.001, w * 0.40)], 24)
        m.add(*place((P, N, I), r=(0, 0, -90)), rim_col)
        for k in range(5):
            a = k * 72 + 10
            P, N, I = rounded_box((0.012, rr * 0.55, 0.05), 0.005, 1)
            m.add(*place((P, N, I), t=(w * 0.39, math.cos(math.radians(a)) * rr * 0.45, math.sin(math.radians(a)) * rr * 0.45), r=(a - 90, 0, 0)), S('#2a2d31', 0.6))
    else:
        nsp = {'alloy5': 5, 'sport': 10, 'multi': 7}[kind]
        thick = {'alloy5': 0.07, 'sport': 0.028, 'multi': 0.045}[kind]
        P, N, I = cylinder(rr * 0.24, 0.03, 18)
        m.add(*place((P, N, I), t=(w * 0.33, 0, 0), r=(0, 0, -90)), hub)
        # dark backing
        P, N, I = disc(rr * 0.97, 28, 0, up=True)
        m.add(*place((P, N, I), t=(w * 0.20, 0, 0), r=(0, 0, -90)), S('#141517', 0.2))
        for k in range(nsp):
            a = k * 360.0 / nsp
            P, N, I = rounded_box((0.03, rr * 0.80, thick), 0.012, 2)
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            m.add(*place((P, N, I), t=(w * 0.31, ca * rr * 0.55, sa * rr * 0.55), r=(a - 90, 0, 0)), rim_col)
        # lug nuts
        for k in range(5):
            a = k * 72 + 36
            P, N, I = cylinder(0.011, 0.015, 6)
            m.add(*place((P, N, I), t=(w * 0.345, math.cos(math.radians(a)) * rr * 0.16, math.sin(math.radians(a)) * rr * 0.16), r=(0, 0, -90)), S('#7c828a', 0.6, metal=1))
    # brake disc + caliper (visible through spokes)
    P, N, I = cylinder(rr * 0.82, 0.02, 24)
    m.add(*place((P, N, I), t=(w * 0.05, 0, 0), r=(0, 0, -90)), S('#5a5d61', 0.5, metal=0.8))
    P, N, I = rounded_box((0.05, 0.12, 0.08), 0.015, 2)
    m.add(*place((P, N, I), t=(w * 0.12, rr * 0.55, -rr * 0.2)), S('#b3261e', 0.5) if kind == 'sport' else S('#3b3e42', 0.4))
    return m


# ----------------------------------------------------------------------------- details
def add_details(m, sp, body, taxi, ptype):
    L, W = sp.L, sp.W
    zf = L / 2
    # mirrors
    zm = sp.z_cab1 - 0.12
    ym = sp.belt[0] + 0.10
    xm = body.surface_x(zm, sp.belt[0] - 0.02)
    for sgn in (1, -1):
        P, N, I = rounded_box((0.16, 0.11, 0.10), 0.04, 3)
        m.add(*place((P, N, I), t=(sgn * (xm + 0.11), ym, zm - 0.02), r=(0, sgn * -12, 0)), PAINT)
        P, N, I = rounded_box((0.10, 0.03, 0.05), 0.012, 2)
        m.add(*place((P, N, I), t=(sgn * (xm + 0.04), ym - 0.03, zm)), BLACK)
        P, N, I = rounded_box((0.13, 0.08, 0.01), 0.004, 1)
        m.add(*place((P, N, I), t=(sgn * (xm + 0.11), ym, zm - 0.072), r=(0, sgn * -12, 0)), MIRROR)
        # side blinker on mirror
        P, N, I = rounded_box((0.05, 0.015, 0.02), 0.006, 1)
        m.add(*place((P, N, I), t=(sgn * (xm + 0.16), ym - 0.035, zm + 0.02)), BLINK_R if sgn > 0 else BLINK_L)
    # door handles
    for zz in (sp.door_split + 0.18, sp.door_rear1 + 0.20) if not sp.van else (sp.door_split + 0.18, sp.door_split - 0.25):
        yy = sp.belt[0] - 0.09
        xx = body.surface_x(zz, yy)
        for sgn in (1, -1):
            P, N, I = rounded_box((0.025, 0.028, 0.14), 0.012, 2)
            m.add(*place((P, N, I), t=(sgn * (xx + 0.004), yy, zz)), CHROME if ptype in ('albatros',) else BLACK)
    # plates are added by add_plates() after the depth maps exist
    for front in ():
        zz = zf - 0.005 if front else -zf + 0.02
        yy = sp.bumper_low + 0.13 if front else body.top_at(-sp.L / 2 + 0.1) - 0.26
        zz = zz if front else -L / 2 + 0.035
        P, N, I = rounded_box((0.52, 0.12, 0.012), 0.006, 1)
        xz = 0.0
        # place in front of surface
        surf_u = 0.985
        zpos = (L / 2) * (surf_u if front else -surf_u)
        m.add(*place((P, N, I), t=(xz, yy, zpos + (0.012 if front else -0.012))), PLATE)
        P, N, I = rounded_box((0.05, 0.11, 0.013), 0.004, 1)
        m.add(*place((P, N, I), t=(-0.235, yy, zpos + (0.013 if front else -0.013))), PLATE_BLUE)
        m.anchor('plate_front' if front else 'plate_rear', (0.02, yy, zpos + (0.019 if front else -0.019)), (0, 180 if front else 0, 0))
    # exhaust
    if not getattr(sp, 'ev', False):
        P, N, I = cylinder(0.035, 0.12, 12)
        m.add(*place((P, N, I), t=(0.45, sp.bumper_low + 0.04, -L / 2 + 0.06), r=(90, 0, 0)), SILVER)
        m.anchor('exhaust', (0.45, sp.bumper_low + 0.04, -L / 2 - 0.05))
    # wipers
    for sgn in (-1, 1):
        zz = sp.z_cab1 - 0.03
        yy = body.top_at(zz) + 0.012
        P, N, I = rounded_box((0.55, 0.012, 0.02), 0.006, 1)
        m.add(*place((P, N, I), t=(sgn * 0.22 - 0.05, yy, zz), r=(0, 0, 0)), BLACK)
    # antenna fin
    zz = sp.zr0 + 0.10
    P, N, I = rounded_box((0.05, 0.06, 0.16), 0.024, 3)
    m.add(*place((P, N, I), t=(0, body.top_at(zz) + 0.022, zz), r=(-8, 0, 0)), BLACK)
    if sp.van:
        # roof rails
        for sgn in (-1, 1):
            P, N, I = rounded_box((0.04, 0.035, (sp.zr1 - sp.zr0) * 0.9), 0.015, 2)
            m.add(*place((P, N, I), t=(sgn * (W / 2 - 0.22), body.top_at((sp.zr0 + sp.zr1) / 2) + 0.012, (sp.zr0 + sp.zr1) / 2 - 0.05)), SILVER)
    # third brake light
    zz = sp.zr0 - 0.02
    if taxi or True:
        P, N, I = rounded_box((0.28, 0.025, 0.03), 0.01, 1)
        m.add(*place((P, N, I), t=(0, body.top_at(zz) - 0.03, zz - 0.01)), TAIL)


class DepthMap:
    """Orthographic depth of the body surface seen from the front (+z) or rear (-z), x>=0 half."""

    def __init__(self, G, front=True, res=0.008):
        self.front = front
        self.res = res
        xs = G[..., 0]; ys = G[..., 1]
        self.x0, self.y0 = 0.0, float(ys.min()) - 0.02
        self.nx = int(math.ceil(float(xs.max()) / res)) + 3
        self.ny = int(math.ceil((float(ys.max()) - self.y0) / res)) + 3
        D = np.full((self.ny, self.nx), -np.inf)
        Z, K = G.shape[:2]
        sgn = 1.0 if front else -1.0
        zz = G[..., 2] * sgn
        rows = range(Z - 1)
        zlim = np.percentile(zz, 70)
        for i in rows:
            if max(zz[i].max(), zz[i + 1].max()) < zlim:
                continue
            for j in range(K - 1):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                for tri in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                    px = np.array([G[a, b, 0] for a, b in tri]) / res
                    py = (np.array([G[a, b, 1] for a, b in tri]) - self.y0) / res
                    pz = np.array([zz[a, b] for a, b in tri])
                    area = (px[1] - px[0]) * (py[2] - py[0]) - (px[2] - px[0]) * (py[1] - py[0])
                    if abs(area) < 1e-9:
                        continue
                    x0 = max(int(math.floor(px.min())), 0); x1 = min(int(math.ceil(px.max())), self.nx - 1)
                    y0 = max(int(math.floor(py.min())), 0); y1 = min(int(math.ceil(py.max())), self.ny - 1)
                    if x0 > x1 or y0 > y1:
                        continue
                    gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
                    w0 = ((px[1] - gx) * (py[2] - gy) - (px[2] - gx) * (py[1] - gy)) / area
                    w1 = ((px[2] - gx) * (py[0] - gy) - (px[0] - gx) * (py[2] - gy)) / area
                    w2 = 1 - w0 - w1
                    msk = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
                    if not msk.any():
                        continue
                    dz = w0 * pz[0] + w1 * pz[1] + w2 * pz[2]
                    sub = D[y0:y1 + 1, x0:x1 + 1]
                    upd = msk & (dz > sub)
                    sub[upd] = dz[upd]
        self.D = D

    def depth(self, x, y):
        fx = np.abs(np.asarray(x, float)) / self.res
        fy = (np.asarray(y, float) - self.y0) / self.res
        ix = np.clip(np.floor(fx).astype(int), 0, self.nx - 2); iy = np.clip(np.floor(fy).astype(int), 0, self.ny - 2)
        tx = np.clip(fx - ix, 0, 1); ty = np.clip(fy - iy, 0, 1)
        d00 = self.D[iy, ix]; d10 = self.D[iy, ix + 1]; d01 = self.D[iy + 1, ix]; d11 = self.D[iy + 1, ix + 1]
        stack = np.stack([d00, d10, d01, d11])
        finite = np.isfinite(stack)
        mx = np.where(finite, stack, -1e9).max(0)
        stack = np.where(finite, stack, mx)
        d = (stack[0] * (1 - tx) * (1 - ty) + stack[1] * tx * (1 - ty) + stack[2] * (1 - tx) * ty + stack[3] * tx * ty)
        return d

    def half_width(self, ya, yb):
        """Smallest covered half-width (x >= 0, contiguous from the centre) between heights ya..yb."""
        r0 = max(int(math.floor((ya - self.y0) / self.res)), 0)
        r1 = min(int(math.ceil((yb - self.y0) / self.res)) + 1, self.ny - 1)
        hw = None
        for r in range(r0, r1 + 1):
            fin = np.isfinite(self.D[r])
            if not fin[0]:
                return 0.0
            bad = np.where(~fin)[0]
            last = (int(bad[0]) - 1) if len(bad) else (len(fin) - 1)
            w = last * self.res
            hw = w if hw is None else min(hw, w)
        return hw if hw is not None else 0.0

    def point(self, x, y, offset=0.0):
        d = self.depth(x, y) + offset
        sgn = 1.0 if self.front else -1.0
        return np.stack([np.asarray(x, float) * np.ones_like(d), np.asarray(y, float) * np.ones_like(d), d * sgn], -1)

    def normal(self, x, y):
        e = self.res * 1.5
        x = np.asarray(x, float); y = np.asarray(y, float)
        dzx = (self.depth(x + e, y) - self.depth(x - e, y)) / (2 * e)
        dzy = (self.depth(x, y + e) - self.depth(x, y - e)) / (2 * e)
        dzx = np.where(x < 0, -dzx, dzx) if False else dzx
        sgn = 1.0 if self.front else -1.0
        n = np.stack([-dzx * np.sign(x + 1e-9) * 1.0, -dzy, np.ones_like(dzx)], -1)
        n[..., 0] = -(self.depth(np.abs(x) + e, y) - self.depth(np.abs(x) - e, y)) / (2 * e) * np.sign(x + 1e-12)
        n[..., 2] *= sgn
        n = np.clip(n, -8, 8)
        return n / np.linalg.norm(n, axis=-1, keepdims=True)


DECAL_LOD = [0]
DECAL_SKIPPED = []   # (mesh, cx, cy): body yüzeyine sığmadığı için atlanan çıkartmalar (bake uyarı verir)


def decal(m, dm, cx, cy, a, b, style, offset=0.004, n_exp=3.0, nx=16, ny=8, tilt=0.0):
    """Superellipse patch lying on the body surface (front/rear depth map)."""
    if DECAL_LOD[0]:
        nx, ny = max(4, nx // 2), max(3, ny // 2)
    s = np.linspace(-1, 1, nx); t = np.linspace(-1, 1, ny)
    S_, T_ = np.meshgrid(s, t, indexing='ij')
    phi = np.arctan2(T_, S_)
    c, sn = np.abs(np.cos(phi)), np.abs(np.sin(phi))
    R = (c ** n_exp + sn ** n_exp) ** (-1.0 / n_exp)
    sq = np.maximum(c, sn)
    k = R * sq
    k = np.where((np.abs(S_) < 1e-9) & (np.abs(T_) < 1e-9), 1.0, k)
    lx, ly = S_ * k * a, T_ * k * b
    ct, st = math.cos(tilt), math.sin(tilt)
    X = cx + lx * ct - ly * st
    Y = cy + lx * st + ly * ct
    P = dm.point(X, Y, offset)
    N = dm.normal(X, Y)
    valid = np.isfinite(P).all(-1) & (np.abs(P[..., 2]) < 50)
    if not valid.all():
        DECAL_SKIPPED.append((m.name, round(float(cx), 3), round(float(cy), 3)))
        return
    m.add(P.reshape(-1, 3), N.reshape(-1, 3), grid_quads(nx, ny), style)


def fit_x(dm, want_x, cy, a, b, margin=0.012):
    """Lamp centre |x| so that a lamp of half-size (a, b) lies fully on the body silhouette."""
    hw = dm.half_width(cy - b - 0.01, cy + b + 0.01)
    return min(want_x, hw - a - margin)


def add_lights(m, sp, body, ptype):
    L, W = sp.L, sp.W
    ev = getattr(sp, 'ev', False)
    G = body.grid
    fdm = DepthMap(G, True)
    rdm = DepthMap(G, False)
    front_top = body.top_at(L / 2 - 0.10)
    rear_top = body.top_at(-L / 2 + 0.10)
    sporty = ptype in ('atmaca', 'simsek', 'albatros')
    # ---- headlights
    hy = front_top - (0.10 if not sp.van else 0.13)
    hw_, hh_ = (0.20, 0.058) if sporty else (0.19, 0.068)
    hx_abs = fit_x(fdm, W / 2 - 0.235, hy, hw_ + 0.018, hh_ + 0.016 + (hw_ + 0.018) * 0.10)
    for sgn in (1, -1):
        hx = sgn * hx_abs
        tilt = sgn * (0.10 if sporty else 0.05)
        decal(m, fdm, hx, hy, hw_ + 0.018, hh_ + 0.016, S('#2c3138', 0.8, metal=0.8), offset=0.003, tilt=tilt)
        decal(m, fdm, hx, hy, hw_, hh_, HEAD, offset=0.007, tilt=tilt)
        for k in (-0.55, 0.35):
            decal(m, fdm, hx + sgn * k * hw_, hy + 0.004, 0.026, 0.026, S('#ffffff', 0.95, emit=0.8, ecol='#ffffff', group=1),
                  offset=0.011, n_exp=2.0, nx=10, ny=10)
        # DRL under the lens
        decal(m, fdm, hx, hy - hh_ - 0.022, hw_ * 0.85, 0.008, S('#f6fbff', 0.8, emit=1.0, ecol='#eaf4ff'), offset=0.006, tilt=tilt, n_exp=4)
        # amber blinker at the outer end of the lens
        decal(m, fdm, hx + sgn * (hw_ - 0.03), hy - 0.002, 0.026, hh_ * 0.7, BLINK_R if sgn > 0 else BLINK_L, offset=0.010, n_exp=4)
        # fog lights in bumper
        fy = sp.bumper_low + 0.10
        decal(m, fdm, sgn * (W / 2 - 0.30), fy, 0.055, 0.055, S('#121315', 0.4), offset=0.003, n_exp=2.0, nx=12, ny=12)
        decal(m, fdm, sgn * (W / 2 - 0.30), fy, 0.038, 0.038, S('#eef3fa', 0.9, emit=0.15, ecol='#ffffff', group=1), offset=0.006, n_exp=2.0, nx=12, ny=12)
    # ---- grille
    gy = front_top - 0.20 if not sp.van else front_top - 0.24
    if not ev:
        gw = 0.33 if not sp.van else 0.38
        decal(m, fdm, 0, gy, gw + 0.02, 0.07, CHROME, offset=0.003, n_exp=4)
        decal(m, fdm, 0, gy, gw, 0.055, S('#0b0c0d', 0.4), offset=0.006, n_exp=4)
        for k in range(-2, 3):
            decal(m, fdm, 0, gy + k * 0.021, gw - 0.02, 0.0035, S('#34383d', 0.7, metal=0.7), offset=0.009, n_exp=6, ny=3)
        decal(m, fdm, 0, gy + 0.002, 0.045, 0.026, CHROME, offset=0.013, n_exp=2, nx=12, ny=8)
    else:
        decal(m, fdm, 0, front_top - 0.04, W / 2 - 0.25, 0.007, S('#e9f3ff', 0.8, emit=1.0, ecol='#dff0ff'), offset=0.006, n_exp=6)
    # lower intake
    iy = sp.bumper_low + 0.10
    decal(m, fdm, 0, iy, 0.40, 0.055, S('#0d0e0f', 0.35), offset=0.004, n_exp=5)
    # ---- tail lights
    # vans: tall lamps beside the rear door (the roof area tapers); cars: under the boot lid / hatch
    ty = rear_top - 0.11 if not sp.van else sp.belt[0] - 0.20
    tw_, th_ = (0.20, 0.06) if not sp.van else (0.07, 0.16)
    tx_abs = fit_x(rdm, W / 2 - (0.21 if not sp.van else 0.10), ty, tw_ + 0.014, th_ + 0.012)
    if tx_abs < tw_ + 0.10:  # very narrow tail: smaller lamps
        tw_ *= 0.8
        tx_abs = fit_x(rdm, W / 2 - (0.21 if not sp.van else 0.10), ty, tw_ + 0.014, th_ + 0.012)
    for sgn in (1, -1):
        tx = sgn * tx_abs
        decal(m, rdm, tx, ty, tw_ + 0.014, th_ + 0.012, S('#2a0a0c', 0.8), offset=0.003)
        decal(m, rdm, tx, ty, tw_, th_, TAIL, offset=0.007)
        decal(m, rdm, tx - sgn * tw_ * 0.62, ty - th_ * 0.25, tw_ * 0.25, th_ * 0.45, REVERSE, offset=0.010, n_exp=4)
        decal(m, rdm, tx + sgn * tw_ * 0.45, ty + th_ * 0.25, tw_ * 0.20, th_ * 0.40, BLINK_R if sgn > 0 else BLINK_L, offset=0.010, n_exp=4)
        ry = sp.bumper_low + 0.15
        decal(m, rdm, sgn * (W / 2 - 0.16), ry, 0.06, 0.014, S('#7a0f12', 0.8), offset=0.004, n_exp=4)
    m.anchor('tail_L', (-(W / 2 - 0.2), ty, -L / 2))
    m.anchor('tail_R', ((W / 2 - 0.2), ty, -L / 2))
    sp._fdm, sp._rdm = fdm, rdm


def add_plates(m, sp, body, plate_code):
    for front in (True, False):
        dm = sp._fdm if front else sp._rdm
        if front:
            yy = sp.bumper_low + 0.14
        elif sp.van:
            yy = sp.belt[0] - 0.16      # van: on the rear door under the window
        else:
            yy = body.top_at(-sp.L / 2 + 0.1) - 0.27
        decal(m, dm, 0.0, yy, 0.262, 0.062, S('#111', 0.4), offset=0.004, n_exp=8, nx=6, ny=4)
        decal(m, dm, 0.0, yy, 0.255, 0.056, PLATE, offset=0.008, n_exp=8, nx=6, ny=4)
        decal(m, dm, -0.232, yy, 0.022, 0.054, PLATE_BLUE, offset=0.010, n_exp=8, nx=4, ny=4)
        p = dm.point(0.0, yy, 0.0)
        zf = float(p[2]) + (0.012 if front else -0.012)
        if plate_code:
            P, N, I = pixel_text(plate_code, 0.0105)
            ang = 180 if front else 0
            m.add(*place((P, N, I), t=(0.015, yy, zf), r=(0, ang, 0)), INK, fix=False)
        m.anchor('plate_front' if front else 'plate_rear', (0.015, yy, zf), (0, 180 if front else 0, 0))


def add_checker(m, sp, body):
    belt = sp.belt[0]
    y0 = belt - 0.245
    cell = 0.075
    z0, z1 = sp.door_rear1 + 0.02, sp.door_front0 - 0.04
    nz = int((z1 - z0) / cell)
    for sgn in (1, -1):
        Ps, Ns, Is = [], [], []
        Pk, Nk, Ik = [], [], []
        for iz in range(nz):
            za, zb = z0 + iz * cell, z0 + (iz + 1) * cell
            for row in range(2):
                ya, yb = y0 + row * 0.0375, y0 + (row + 1) * 0.0375
                xa = body.surface_x(za, (ya + yb) / 2) + 0.0035
                xb = body.surface_x(zb, (ya + yb) / 2) + 0.0035
                P = np.array([[sgn * xa, ya, za], [sgn * xb, ya, zb], [sgn * xb, yb, zb], [sgn * xa, yb, za]])
                N = np.tile([sgn * 1.0, 0, 0], (4, 1))
                tgt = (Ps, Ns, Is) if (iz + row) % 2 == 0 else (Pk, Nk, Ik)
                base = len(tgt[0]) * 4
                tgt[0].append(P); tgt[1].append(N); tgt[2].append(np.array([0, 1, 2, 0, 2, 3]) + base)
        m.add(np.vstack(Ps), np.vstack(Ns), np.concatenate(Is), CHECK_W)
        m.add(np.vstack(Pk), np.vstack(Nk), np.concatenate(Ik), CHECK_K)


def add_taxi_sign(m, sp, body, plate_code):
    zr0, zr1 = sp.zr0, sp.zr1
    zc = (zr0 + zr1) / 2 + 0.05
    ytop = body.top_at(zc)
    # base pads
    P, N, I = rounded_box((0.56, 0.035, 0.20), 0.015, 2)
    m.add(*place((P, N, I), t=(0, ytop + 0.012, zc)), SIGN_B)
    # sign box (rounded, slightly wedge)
    P, N, I = rounded_box((0.62, 0.16, 0.22), 0.05, 3)
    m.add(*place((P, N, I), t=(0, ytop + 0.11, zc)), SIGN_Y)
    # lettering front & back
    for front in (True, False):
        P, N, I = pixel_text('TAKSİ', 0.016)
        ang = 180 if front else 0
        dz = 0.111 if front else -0.111
        m.add(*place((P, N, I), t=(0, ytop + 0.11, zc + dz), r=(0, ang, 0)), SIGN_TXT, fix=False)
    m.anchor('roof_sign', (0, ytop + 0.11, zc))
    # side text "TAKSİ" on front doors
    zz = (sp.door_front0 + sp.door_split) / 2
    yy = sp.belt[0] - 0.36
    for sgn in (1, -1):
        xx = body.surface_x(zz, yy) + 0.004
        P, N, I = pixel_text('TAKSİ', 0.018)
        m.add(*place((P, N, I), t=(sgn * xx, yy, zz), r=(0, -90 * sgn, 0)), INK, fix=False)
    # number on rear quarter (only when a code is given; the game adds it per city at runtime)
    zz = (sp.door_rear1 + sp.door_split) / 2
    for sgn in ((1, -1) if plate_code else ()):
        xx = body.surface_x(zz, yy) + 0.004
        P, N, I = pixel_text(plate_code, 0.012)
        m.add(*place((P, N, I), t=(sgn * xx, yy, zz), r=(0, -90 * sgn, 0)), INK, fix=False)


# ----------------------------------------------------------------------------- cockpit
def cockpit(sp, body):
    """Interior seen from the driver's seat (left-hand drive)."""
    m = Mesh('interior')
    W = sp.W
    zws = sp.z_cab1             # windshield base (front end of cabin)
    zroof_f = sp.zr1
    zroof_r = sp.zr0
    belt = sp.belt[0]
    roof = body.top_at((zroof_f + zroof_r) / 2)
    inner_w = W / 2 - 0.11
    xd = -0.37 * W / 1.79       # driver x
    dash_back = zws - 0.62
    dash_front = zws - 0.05
    dash_top = belt + 0.015
    # floor + carpet
    P, N, I = rounded_box((inner_w * 2, 0.04, zws - sp.zr0 + 0.6), 0.02, 1)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.02, (zws + sp.zr0 - 0.8) / 2)), CARPET)
    # main dashboard: lower block + top pad (sloped)
    P, N, I = rounded_box((inner_w * 2, 0.30, dash_front - dash_back), 0.08, 3)
    m.add(*place((P, N, I), t=(0, dash_top - 0.17, (dash_front + dash_back) / 2)), DASH)
    P, N, I = rounded_box((inner_w * 2 - 0.02, 0.07, dash_front - dash_back - 0.05), 0.035, 3)
    m.add(*place((P, N, I), t=(0, dash_top - 0.01, (dash_front + dash_back) / 2 + 0.02), r=(-6, 0, 0)), SOFT)
    # decorative trim strip
    P, N, I = rounded_box((inner_w * 2 - 0.04, 0.025, 0.02), 0.01, 2)
    m.add(*place((P, N, I), t=(0, dash_top - 0.12, dash_back - 0.005)), S('#6b6f76', 0.75, metal=0.7))
    # instrument binnacle
    zb = dash_back + 0.10
    P, N, I = rounded_box((0.46, 0.16, 0.22), 0.06, 3)
    m.add(*place((P, N, I), t=(xd, dash_top + 0.04, zb + 0.06)), DASH2)
    # gauge faces
    for k, gx in enumerate((-0.10, 0.10)):
        P, N, I = cylinder(0.072, 0.01, 28)
        m.add(*place((P, N, I), t=(xd + gx, dash_top + 0.015, zb - 0.045), r=(-90 + 12, 0, 0)), GAUGE)
        P, N, I = torus(0.074, 0.007, 28, 6)
        m.add(*place((P, N, I), t=(xd + gx, dash_top + 0.015, zb - 0.047), r=(-90 + 12, 0, 0)), GAUGE_RING)
        # tick marks around 240 degrees
        for t in range(11):
            a = math.radians(-120 + t * 24)
            P, N, I = rounded_box((0.004, 0.012, 0.003), 0.001, 1)
            r0 = 0.058
            lx, ly = math.sin(a) * r0, math.cos(a) * r0
            mm = mat_trs((xd + gx, dash_top + 0.015, zb - 0.052), (-90 + 12, 0, 0)) @ mat_trs((lx, 0.006, -ly), (90, 0, 0)) @ mat_trs((0, 0, 0), (0, 0, -math.degrees(a)))
            P2, N2 = xform(P, N, mm)
            m.add(P2, N2, I, GAUGE_MARK)
        m.anchor('gauge_speed' if k == 0 else 'gauge_rpm', (xd + gx, dash_top + 0.015, zb - 0.056), (12, 0, 0))
    # center screen (GPS) + vents
    P, N, I = rounded_box((0.26, 0.17, 0.05), 0.02, 2)
    m.add(*place((P, N, I), t=(0.0, dash_top - 0.04, dash_back + 0.03), r=(14, 0, 0)), DASH2)
    P, N, I = rounded_box((0.22, 0.13, 0.01), 0.005, 1)
    m.add(*place((P, N, I), t=(0.0, dash_top - 0.04, dash_back + 0.003), r=(14, 0, 0)), SCREEN)
    m.anchor('gps_screen', (0.0, dash_top - 0.04, dash_back - 0.004), (14, 0, 0))
    for vx in (-0.62 * W / 1.79, -0.08, 0.08, 0.62 * W / 1.79):
        P, N, I = rounded_box((0.11, 0.045, 0.03), 0.015, 2)
        m.add(*place((P, N, I), t=(vx, dash_top - 0.11 if abs(vx) < 0.2 else dash_top - 0.06, dash_back - 0.002)), S('#111214', 0.3))
        for s_ in range(3):
            P, N, I = rounded_box((0.09, 0.004, 0.012), 0.002, 1)
            m.add(*place((P, N, I), t=(vx, (dash_top - 0.11 if abs(vx) < 0.2 else dash_top - 0.06) - 0.013 + s_ * 0.013, dash_back - 0.017)), S('#4a4d52', 0.5, metal=0.5))
    # center console + gear lever + handbrake
    P, N, I = rounded_box((0.22, 0.22, 0.70), 0.06, 3)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.17, dash_back - 0.35)), DASH)
    P, N, I = rounded_box((0.16, 0.06, 0.22), 0.03, 2)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.30, dash_back - 0.05)), DASH2)
    P, N, I = cylinder(0.012, 0.11, 8)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.31, dash_back - 0.10)), BLACK)
    P, N, I = sphere(0.028, 12, 8)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.43, dash_back - 0.10)), LEATHER)
    P, N, I = rounded_box((0.04, 0.04, 0.22), 0.018, 2)
    m.add(*place((P, N, I), t=(0, sp.sill + 0.30, dash_back - 0.42), r=(-14, 0, 0)), LEATHER)
    # taximeter box on dash top, right of centre, facing the driver
    tx = 0.20 * W / 1.79
    P, N, I = rounded_box((0.17, 0.065, 0.09), 0.012, 2)
    m.add(*place((P, N, I), t=(tx, dash_top + 0.065, dash_back + 0.13), r=(-8, -12, 0)), S('#141516', 0.5))
    P, N, I = rounded_box((0.14, 0.038, 0.004), 0.002, 1)
    m.add(*place((P, N, I), t=(tx - 0.008, dash_top + 0.068, dash_back + 0.085), r=(-8, -12, 0)), S('#1a0606', 0.9))
    m.anchor('taximeter_screen', (tx - 0.008, dash_top + 0.068, dash_back + 0.082), (-8, -12, 0))
    # inner shells that follow the exterior: roof liner, rails, pillars, door tops
    zr0_, zr1_, zB_ = sp.zr0, sp.zr1, sp.zB
    def is_roof(tag, z, prm):
        return tag.startswith('r') and prm['cab'] > 0.5 and zr0_ - 0.03 < z < zr1_ + 0.05
    def is_rail(tag, z, prm):
        return tag in ('s5', 's6') and prm['cab'] > 0.5
    def is_apillar(tag, z, prm):
        return tag == 'r1' and prm['cab'] > 0.5 and z > zr1_ - 0.02
    def is_cpillar(tag, z, prm):
        if not (prm['cab'] > 0.5):
            return False
        if tag == 'r1' and z < zr0_ + 0.02:
            return True
        return tag.startswith('s') and tag not in ('s0',) and z < zr0_ - (0.30 if sp.hatch else 0.05) and not sp.van
    def is_bpillar(tag, z, prm):
        return tag.startswith('s') and abs(z - zB_) < 0.05 and prm['cab'] > 0.5
    def is_door(tag, z, prm):
        return (tag == 'side' or tag == 's0') and prm['cab'] > 0.3 and z < dash_front and z > sp.zr0 - 0.55
    m.add_mesh(body.shell(is_roof, 0.035, LINER))
    m.add_mesh(body.shell(is_rail, 0.03, LINER))
    m.add_mesh(body.shell(is_apillar, 0.03, LINER))
    m.add_mesh(body.shell(is_cpillar, 0.03, LINER))
    m.add_mesh(body.shell(is_bpillar, 0.03, LINER))
    m.add_mesh(body.shell(is_door, 0.05, DASH))
    yr = roof - 0.06
    # sun visors
    for sgn in (-1, 1):
        P, N, I = rounded_box((0.34, 0.018, 0.16), 0.008, 2)
        m.add(*place((P, N, I), t=(sgn * 0.33, yr - 0.02, zroof_f - 0.06), r=(8, 0, 0)), S('#a29e96', 0.06))
    # rear view mirror
    P, N, I = cylinder(0.01, 0.06, 6)
    m.add(*place((P, N, I), t=(0, yr - 0.06, zroof_f - 0.02)), BLACK)
    P, N, I = rounded_box((0.25, 0.07, 0.035), 0.02, 2)
    m.add(*place((P, N, I), t=(0, yr - 0.09, zroof_f - 0.04), r=(6, 0, 0)), BLACK)
    m.anchor('rear_mirror', (0, yr - 0.09, zroof_f - 0.06), (6, 180, 0))
    # door panels
    zdf0, zdf1 = dash_front - 0.25, sp.zB
    for sgn in (-1, 1):
        for (z0, z1) in ((sp.zB + 0.02, dash_front - 0.12), (sp.zr0 - 0.35, sp.zB - 0.02)):
            P, N, I = rounded_box((0.07, 0.04, (z1 - z0) * 0.6), 0.018, 2)
            m.add(*place((P, N, I), t=(sgn * (inner_w - 0.01), belt - 0.25, (z0 + z1) / 2 - 0.05)), SOFT)
            P, N, I = rounded_box((0.02, 0.03, 0.09), 0.01, 1)
            m.add(*place((P, N, I), t=(sgn * (inner_w - 0.02), belt - 0.12, z1 - 0.18)), S('#7a7e85', 0.7, metal=0.8))
    # seats. The people are baked once for every car (see cabin.py): the driver is aligned to cam_driver, so
    # the front cushions sit just under his pelvis; the rear bench is set so a seated man clears the roof liner.
    floor_top = sp.sill + 0.04
    cam_z = sp.zB - 0.08                                  # driver eye (cockpit camera)
    seat_z = cam_z + CB.DRIVER_FWD                        # backrest just behind the driver's back
    cam_y = belt + 0.285
    drv_hip = cam_y - 0.10 - CB.DRIVER_HEAD_DY
    front_y = drv_hip - CB.CUSHION_DROP - 0.265          # seat(): cushion top = y + 0.265
    for sx in (xd, -xd):
        seat(m, sx, front_y, seat_z + (CB.FRONT_R_SEAT_FWD if sx > 0 else 0.0), FABRIC, FABRIC2)
    m.anchor('seat_front_R', (-xd, front_y + 0.265, seat_z + CB.FRONT_R_SEAT_FWD))
    rear_z = sp.zr0 - 0.05 if not sp.van else sp.zB - 0.95
    hx = 0.38 * W / 1.79
    hip_z = rear_z + 0.06                                 # runtime: seat anchor z + 0.04
    head_z = hip_z + CB.HEAD_TOP_DZ
    liner = roof_y(body, hx + 0.03, head_z) - 0.035
    hip_y = min(floor_top + CB.REAR_HIP_H + 0.02, liner - CB.HEAD_CLEAR - CB.HEAD_TOP_DY)
    if hip_y < floor_top + CB.REAR_HIP_H - 0.03:
        print('  UYARI %s: arka yolcu tavana sigmiyor (kalca %.3f, taban+%.3f)' % (getattr(sp, 'name', '?'), hip_y, hip_y - floor_top))
    cushion = hip_y - CB.CUSHION_DROP
    bench(m, inner_w - 0.05, cushion - 0.29, rear_z, FABRIC, FABRIC2)   # bench(): cushion top = y + 0.29
    m.anchor('seat_rear_R', (hx, cushion, rear_z + 0.02))
    m.anchor('seat_rear_L', (-hx, cushion, rear_z + 0.02))
    m.anchor('seat_rear_M', (0.0, cushion, rear_z + 0.02))
    m.anchor('liner_rear_R', (hx, liner, head_z))
    m.anchor('floor_rear', (hx, floor_top, rear_z + 0.45))
    m.anchor('cushion_front', (xd, front_y + 0.265, seat_z))
    # steering column + wheel (wheel is a separate mesh): within the driver's reach, column runs into the dash
    wz = min(cam_z + CB.STEER_D, dash_back - 0.10)
    sw_center = (xd, dash_top - 0.10, wz)                # top of the rim stays under the gauges
    cdir = np.array([0.0, -math.sin(math.radians(25)), math.cos(math.radians(25))])   # wheel -> dash
    t1 = max((dash_back + 0.05 - wz) / cdir[2], 0.12)
    P, N, I = cylinder(0.035, t1 - 0.03, 12)               # cylinder grows along local +y; r=115 -> cdir
    m.add(*place((P, N, I), t=tuple(np.array(sw_center) + cdir * 0.03), r=(115, 0, 0)), DASH2)
    P, N, I = cylinder(0.06, 0.07, 14, r2=0.045)           # column shroud where it enters the dash
    m.add(*place((P, N, I), t=tuple(np.array(sw_center) + cdir * (t1 - 0.07)), r=(115, 0, 0)), DASH)
    m.anchor('steer_pivot', sw_center, (-65, 0, 0))
    # toe board: closes the footwell under the dash (no view into the wheel arches / engine bay)
    toe_z = cam_z + CB.DRIVER_FWD + 0.39 + CB.DRIVER_FEET_FWD + 0.20
    tb_z = min(max(dash_back + 0.25, toe_z), Body_front_cabin_end(sp))
    tb_top = dash_top - 0.30
    P, N, I = rounded_box((inner_w * 2, tb_top - floor_top + 0.02, 0.05), 0.02, 1)
    m.add(*place((P, N, I), t=(0, (tb_top + floor_top) / 2, tb_z), r=(-20, 0, 0)), CARPET)
    # driver eye
    m.anchor('cam_driver', (xd, cam_y, cam_z))
    m.anchor('driver_head', (xd, cam_y - 0.10, cam_z - 0.05 + CB.DRIVER_FWD))   # driver's Head bone
    m.anchor('cam_passenger_look', (0, belt + 0.15, rear_z))
    return m


def add_beam(m, a, b, w, d, st):
    v = b - a
    length = np.linalg.norm(v)
    P, N, I = rounded_box((w, length, d), min(w, d) * 0.45, 2)
    # orient: local y -> v
    y = v / length
    x = np.cross(np.array([0, 0, 1.0]), y)
    if np.linalg.norm(x) < 1e-6:
        x = np.array([1.0, 0, 0])
    x /= np.linalg.norm(x)
    z = np.cross(x, y)
    mm = np.eye(4); mm[:3, 0] = x; mm[:3, 1] = y; mm[:3, 2] = z; mm[:3, 3] = (a + b) / 2
    P2, N2 = xform(P, N, mm)
    m.add(P2, N2, I, st)


def seat(m, x, y, z, st, st2):
    P, N, I = rounded_box((0.50, 0.13, 0.50), 0.06, 3)
    m.add(*place((P, N, I), t=(x, y + 0.20, z + 0.05), r=(-4, 0, 0)), st)
    P, N, I = rounded_box((0.48, 0.62, 0.13), 0.06, 3)
    m.add(*place((P, N, I), t=(x, y + 0.53, z - 0.22), r=(-14, 0, 0)), st)
    for sx in (-0.21, 0.21):
        P, N, I = rounded_box((0.08, 0.50, 0.16), 0.04, 2)
        m.add(*place((P, N, I), t=(x + sx, y + 0.50, z - 0.20), r=(-14, 0, 0)), st2)
    P, N, I = rounded_box((0.26, 0.20, 0.10), 0.05, 3)
    m.add(*place((P, N, I), t=(x, y + 0.98, z - 0.33), r=(-8, 0, 0)), st2)
    for sx in (-0.07, 0.07):
        P, N, I = cylinder(0.008, 0.08, 6)
        m.add(*place((P, N, I), t=(x + sx, y + 0.84, z - 0.31)), SILVER)


def bench(m, hw, y, z, st, st2):
    P, N, I = rounded_box((hw * 2, 0.14, 0.52), 0.06, 3)
    m.add(*place((P, N, I), t=(0, y + 0.22, z + 0.12)), st)
    P, N, I = rounded_box((hw * 2, 0.60, 0.14), 0.06, 3)
    m.add(*place((P, N, I), t=(0, y + 0.55, z - 0.16), r=(-12, 0, 0)), st)
    for sx in (-0.42, 0.0, 0.42):
        P, N, I = rounded_box((0.24, 0.16, 0.09), 0.04, 2)
        m.add(*place((P, N, I), t=(sx * hw / 0.8, y + 0.94, z - 0.24), r=(-8, 0, 0)), st2)


def steering_wheel():
    m = Mesh('steering_wheel')
    P, N, I = torus(0.185, 0.019, 40, 10)
    m.add(*place((P, N, I), r=(0, 0, 0)), LEATHER)
    P, N, I = cylinder(0.055, 0.05, 20)
    m.add(*place((P, N, I), t=(0, -0.03, 0)), DASH2)
    P, N, I = disc(0.05, 20, 0.021)
    m.add(*place((P, N, I), t=(0, 0, 0)), S('#2d3035', 0.6))
    for a in (0, 120, 240):
        ang = math.radians(a + 90)
        P, N, I = rounded_box((0.13, 0.018, 0.035), 0.012, 2)
        m.add(*place((P, N, I), t=(math.cos(ang) * 0.11, 0, math.sin(ang) * 0.11), r=(0, -math.degrees(ang), 0)), DASH2)
    P, N, I = rounded_box((0.03, 0.004, 0.01), 0.002, 1)
    m.add(*place((P, N, I), t=(0, 0.021, 0.0)), S('#c7ccd3', 0.9, metal=1))
    return m


def needle():
    m = Mesh('needle')
    P, N, I = rounded_box((0.004, 0.058, 0.003), 0.0015, 1)
    m.add(*place((P, N, I), t=(0, 0.026, 0)), NEEDLE)
    P, N, I = cylinder(0.008, 0.006, 10)
    m.add(*place((P, N, I), r=(90, 0, 0)), S('#1b1d20', 0.5))
    return m


# ----------------------------------------------------------------------------- assemble
def _glass_material(m):
    """Player taxis: window glass gets its own (transparent) material so people inside are visible."""
    gc = np.array(GLASS.col)
    for part in m.parts:
        Cc = part[3]
        if len(Cc) and np.allclose(Cc[0, :3], gc, atol=0.02) and abs(Cc[0, 3] - GLASS.smooth) < 0.02:
            part[7] = 'glass'


def _split_tris(m, pred):
    """Move triangles whose (centroid, mean normal) satisfy pred out of m into a new Mesh (vertices copied)."""
    out = Mesh('part')
    keep = []
    for part in m.parts:
        P, N, UV, Cc, E, E2, I, mat = part
        T = np.asarray(I).reshape(-1, 3)
        if len(T) == 0:
            keep.append(part); continue
        sel = pred(P[T].mean(1), N[T].mean(1))
        if not sel.any():
            keep.append(part); continue
        Tm, Tk = T[sel], T[~sel]
        used = np.unique(Tm)
        remap = -np.ones(len(P), int); remap[used] = np.arange(len(used))
        out.parts.append([P[used], N[used], UV[used], Cc[used], E[used], E2[used], remap[Tm].reshape(-1), mat])
        if len(Tk):
            keep.append([P, N, UV, Cc, E, E2, Tk.reshape(-1), mat])
    m.parts = keep
    return out


def split_rear_door(m, interior, sp, body):
    """Right rear door as its own mesh (hinged at the B pillar) + an inner trim panel; the matching interior
    door trim is removed so the opening shows the cabin."""
    W = sp.W
    z0, z1 = sp.door_rear1 + 0.004, sp.door_split - 0.004
    tops = lambda zz: np.array([body.top_at(float(v)) for v in zz])
    door = _split_tris(m, lambda c, n: (c[:, 0] > W * 0.28) & (c[:, 2] > z0) & (c[:, 2] < z1) & (c[:, 1] > 0.20)
                       & (c[:, 1] < tops(c[:, 2]) - 0.10))
    if not door.parts:
        return None
    allP = np.concatenate([p[0] for p in door.parts])
    hinge = np.array([allP[:, 0].max() - 0.03, 0.0, sp.door_split - 0.01])
    inner = []
    for P, N, UV, Cc, E, E2, I, mat in door.parts:
        if mat == 'glass':
            continue
        T = np.asarray(I).reshape(-1, 3)
        n = len(P)
        Cin = np.tile(np.array([*DASH.col, DASH.smooth]), (n, 1))
        inner.append([P - N * 0.045, -N, UV.copy(), Cin, np.zeros((n, 4)), np.zeros((n, 4)), T[:, ::-1].reshape(-1), 'vc'])
    door.parts.extend(inner)
    for part in door.parts:
        part[0] = part[0] - hinge
    door.name = 'door'
    m.anchor('door_RR_hinge', tuple(hinge))
    m.anchor('door_RR_stand', (W / 2 + 0.42, 0.0, (sp.door_rear1 + sp.door_split) / 2 - 0.05), (0, -90, 0))
    if interior is not None:
        _split_tris(interior, lambda c, n: (c[:, 0] > W / 2 - 0.24) & (c[:, 2] > z0 - 0.01) & (c[:, 2] < z1 + 0.01)
                    & (c[:, 1] > sp.sill + 0.02) & (c[:, 1] < sp.belt[0] + 0.12))
    return door


def build_car(ptype, taxi=False, plate_code='', with_interior=False, lod=0):
    sp = SPECS[ptype]
    body = Body(sp, lod)
    sp.lod = lod
    fn = make_style_fn(sp, body, taxi)
    m = body.build(fn)
    m.name = ptype + ('_taxi' if taxi else '')
    add_details(m, sp, body, taxi, ptype)
    DECAL_LOD[0] = lod
    add_lights(m, sp, body, ptype)
    add_plates(m, sp, body, plate_code)
    if taxi:
        add_checker(m, sp, body)
    if taxi:
        add_taxi_sign(m, sp, body, plate_code)
    # wheel anchors
    half_t = sp.track / 2
    for nm, x, z in (('wheel_FL', -half_t, body.zf), ('wheel_FR', half_t, body.zf),
                     ('wheel_RL', -half_t, body.zr), ('wheel_RR', half_t, body.zr)):
        m.anchor(nm, (x, sp.R, z))
    m.anchor('head_L', (-sp.W * 0.33, sp.belt[0] - 0.08, sp.L / 2))
    m.anchor('head_R', (sp.W * 0.33, sp.belt[0] - 0.08, sp.L / 2))
    m.anchor('door_R', (sp.W / 2 + 0.6, 0.0, sp.zB - 0.5))
    m.anchor('door_L', (-sp.W / 2 - 0.6, 0.0, sp.zB - 0.5))
    m.anchor('hood', (0, sp.belt[0], sp.L / 2 - 0.6))
    m.anchor('dims', (sp.W, body.top_at(0.0), sp.L))
    m.anchor('cam_chase', (0, 2.1 + (0.4 if sp.van else 0), -sp.L / 2 - 4.2))
    out = dict(body=m, spec=sp, bodyobj=body)
    if with_interior:
        out['interior'] = cockpit(sp, body)
        if taxi and lod == 0:
            _glass_material(m)
            out['door'] = split_rear_door(m, out['interior'], sp, body)
    wm = wheel_mesh(sp.R, 0.21 if sp.R < 0.33 else 0.235, sp.wheel, 28 if lod == 0 else 16)
    wm.name = 'wheel_' + ptype
    out['wheel'] = wm
    return out
