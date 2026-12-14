"""Mesh builder + primitives for the TAKSI asset baker.

Coordinate system = Unity (left-handed): x right, y up, z forward. Front faces wound so that
cross(b-a, c-a) points outward (Unity convention). Every primitive passes through fix_winding,
so generators only need correct normals.

Vertex channels (match Taksi/Lit shader):
  COLOR      rgb = albedo (sRGB), a = smoothness
  TEXCOORD2  x = paint mask, y = metallic, z = emission always, w = emission at night
             (w=1.0 always on at night, w=0.5 random per-window)
  TEXCOORD3  rgb = emission colour (sRGB), a = light group / 10
             (0 none, 1 headlight, 2 brake, 3 blink L, 4 blink R, 5 reverse, 6 sign)
"""
import math
import struct
import numpy as np


def hexcol(h, a=None):
    h = h.lstrip('#')
    if len(h) == 3:
        h = ''.join(ch * 2 for ch in h)
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(c)


class Style:
    """Surface description for vertices."""
    __slots__ = ('col', 'smooth', 'paint', 'metal', 'emit', 'night', 'ecol', 'group')

    def __init__(self, col=(1, 1, 1), smooth=0.3, paint=0.0, metal=0.0, emit=0.0, night=0.0, ecol=None, group=0):
        self.col = col if not isinstance(col, str) else hexcol(col)
        self.smooth = smooth
        self.paint = paint
        self.metal = metal
        self.emit = emit
        self.night = night
        self.ecol = ecol if ecol is not None else (self.col if (emit or night) else (0, 0, 0))
        if isinstance(self.ecol, str):
            self.ecol = hexcol(self.ecol)
        self.group = group

    def with_(self, **kw):
        s = Style(self.col, self.smooth, self.paint, self.metal, self.emit, self.night, self.ecol, self.group)
        for k, v in kw.items():
            setattr(s, k, hexcol(v) if (k in ('col', 'ecol') and isinstance(v, str)) else v)
        return s


def S(col, smooth=0.3, **kw):
    return Style(col, smooth, **kw)


# --------------------------------------------------------------------------- transforms
def mat_trs(t=(0, 0, 0), r=(0, 0, 0), s=(1, 1, 1)):
    """Unity order: rotation = Euler ZXY applied (Unity uses Z, then X, then Y)."""
    rx, ry, rz = [math.radians(a) for a in r]
    cx, sx_ = math.cos(rx), math.sin(rx)
    cy, sy_ = math.cos(ry), math.sin(ry)
    cz, sz_ = math.cos(rz), math.sin(rz)
    Rx = np.array([[1, 0, 0], [0, cx, -sx_], [0, sx_, cx]])
    Ry = np.array([[cy, 0, sy_], [0, 1, 0], [-sy_, 0, cy]])
    Rz = np.array([[cz, -sz_, 0], [sz_, cz, 0], [0, 0, 1]])
    R = Ry @ Rx @ Rz
    m = np.eye(4)
    m[:3, :3] = R @ np.diag(s)
    m[:3, 3] = t
    return m


def xform(P, N, m):
    P2 = (m[:3, :3] @ P.T).T + m[:3, 3]
    nm = np.linalg.inv(m[:3, :3]).T
    N2 = (nm @ N.T).T
    N2 /= np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-12)
    return P2, N2


def fix_winding(P, N, I):
    I = I.reshape(-1, 3).copy()
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    fn = np.cross(b - a, c - a)
    vn = N[I[:, 0]] + N[I[:, 1]] + N[I[:, 2]]
    flip = np.einsum('ij,ij->i', fn, vn) < 0
    I[flip] = I[flip][:, [0, 2, 1]]
    return I.reshape(-1)


def smooth_normals(P, I):
    I3 = I.reshape(-1, 3)
    a, b, c = P[I3[:, 0]], P[I3[:, 1]], P[I3[:, 2]]
    fn = np.cross(b - a, c - a)
    N = np.zeros_like(P)
    for k in range(3):
        np.add.at(N, I3[:, k], fn)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
    return N


# --------------------------------------------------------------------------- mesh
class Mesh:
    def __init__(self, name=''):
        self.name = name
        self.parts = []      # (P, N, UV, C(4), E(4), E2(4), I, material)
        self.anchors = []    # (name, pos(3), euler(3))

    def add(self, P, N, I, style, uv=None, material='vc', fix=True, fixdir=None):
        P = np.asarray(P, float); N = np.asarray(N, float); I = np.asarray(I, np.int64).reshape(-1)
        if fix:
            I = fix_winding(P, N if fixdir is None else fixdir, I)
        n = len(P)
        if uv is None:
            uv = np.full((n, 2), 0.5)
        st = style
        C = np.tile(np.array([*st.col, st.smooth], float), (n, 1))
        E = np.tile(np.array([st.paint, st.metal, st.emit, st.night], float), (n, 1))
        E2 = np.tile(np.array([*st.ecol, st.group / 10.0], float), (n, 1))
        self.parts.append([P, N, np.asarray(uv, float), C, E, E2, I, material])
        return self

    def add_mesh(self, other, m=None):
        for P, N, UV, C, E, E2, I, mat in other.parts:
            if m is not None:
                P, N = xform(P, N, m)
                if np.linalg.det(m[:3, :3]) < 0:
                    I = I.reshape(-1, 3)[:, [0, 2, 1]].reshape(-1)
            self.parts.append([P, N, UV, C, E, E2, I, mat])
        for nm, p, r in other.anchors:
            if m is not None:
                p = (m[:3, :3] @ np.array(p)) + m[:3, 3]
            self.anchors.append((nm, tuple(p), r))
        return self

    def anchor(self, name, pos, rot=(0, 0, 0)):
        self.anchors.append((name, tuple(float(x) for x in pos), tuple(float(x) for x in rot)))

    def mirrored_x(self):
        """Copy mirrored across x=0 (winding fixed)."""
        out = Mesh(self.name)
        m = np.diag([-1.0, 1, 1, 1])
        out.add_mesh(self, m)
        return out

    def merged(self):
        """Concatenate parts -> arrays + submeshes per material."""
        mats = []
        for p in self.parts:
            if p[7] not in mats:
                mats.append(p[7])
        P, N, UV, C, E, E2 = [], [], [], [], [], []
        subs = {m: [] for m in mats}
        base = 0
        for p in self.parts:
            P.append(p[0]); N.append(p[1]); UV.append(p[2]); C.append(p[3]); E.append(p[4]); E2.append(p[5])
            subs[p[7]].append(p[6] + base)
            base += len(p[0])
        if base == 0:
            z = np.zeros((0, 3))
            return z, z, np.zeros((0, 2)), np.zeros((0, 4)), np.zeros((0, 4)), np.zeros((0, 4)), {}
        return (np.vstack(P), np.vstack(N), np.vstack(UV), np.vstack(C), np.vstack(E), np.vstack(E2),
                {m: np.concatenate(v) for m, v in subs.items()})

    def vcount(self):
        return sum(len(p[0]) for p in self.parts)

    def bounds(self):
        P = np.vstack([p[0] for p in self.parts])
        return P.min(0), P.max(0)


# --------------------------------------------------------------------------- primitives
def grid_quads(nu, nv, closed_u=False, closed_v=False):
    """Indices for a (nu x nv) vertex grid, index = i*nv + j."""
    I = []
    iu = nu if closed_u else nu - 1
    iv = nv if closed_v else nv - 1
    for i in range(iu):
        i2 = (i + 1) % nu
        for j in range(iv):
            j2 = (j + 1) % nv
            a, b, c, d = i * nv + j, i2 * nv + j, i2 * nv + j2, i * nv + j2
            I += [a, b, c, a, c, d]
    return np.array(I, np.int64)


def rounded_box(size, r, k=3):
    """Box of given full size with rounded edges (radius r) centered at origin."""
    hx, hy, hz = [s / 2.0 for s in size]
    r = min(r, hx * 0.999, hy * 0.999, hz * 0.999)

    def coords(h):
        if r <= 1e-6:
            return np.array([-h, h])
        th = np.linspace(0, math.pi / 2, k + 1)
        lo = -h + r - r * np.cos(th)
        hi = h - r + r * np.sin(th)
        return np.concatenate([lo, hi])

    cx, cy, cz = coords(hx), coords(hy), coords(hz)
    Ps, Ns, Is = [], [], []
    base = 0
    inner = np.array([hx - r, hy - r, hz - r])
    for axis in range(3):
        for sign in (-1, 1):
            ax = [cx, cy, cz]
            u_ax, v_ax = [a for a in range(3) if a != axis]
            U, V = ax[u_ax], ax[v_ax]
            g = np.zeros((len(U), len(V), 3))
            g[..., u_ax] = U[:, None]
            g[..., v_ax] = V[None, :]
            g[..., axis] = sign * [hx, hy, hz][axis]
            p = g.reshape(-1, 3)
            inn = np.clip(p, -inner, inner)
            d = p - inn
            ln = np.linalg.norm(d, axis=1, keepdims=True)
            n = np.where(ln > 1e-9, d / np.maximum(ln, 1e-12), 0)
            # faces: fallback normal along axis
            fb = np.zeros(3); fb[axis] = sign
            n = np.where(ln > 1e-9, n, fb)
            p = inn + n * r if r > 1e-6 else p
            Ps.append(p); Ns.append(n)
            Is.append(grid_quads(len(U), len(V)) + base)
            base += len(p)
    return np.vstack(Ps), np.vstack(Ns), np.concatenate(Is)


def lathe(profile, seg=24, a0=0.0, a1=360.0, cap_ends=False):
    """Revolve profile [(radius, y)] around the Y axis. Normals from profile tangent (smooth)."""
    prof = np.array(profile, float)
    n = len(prof)
    full = abs(a1 - a0) >= 359.99
    m = seg if full else seg + 1
    ang = np.radians(np.linspace(a0, a1, seg + 1)[:m])
    # 2D normals of profile (pointing outward: rotate tangent)
    t = np.zeros_like(prof)
    t[1:-1] = prof[2:] - prof[:-2]
    t[0] = prof[1] - prof[0]
    t[-1] = prof[-1] - prof[-2]
    n2 = np.stack([t[:, 1], -t[:, 0]], 1)  # (dy, -dr) -> outward if profile goes upward at positive r
    n2 /= np.maximum(np.linalg.norm(n2, axis=1, keepdims=True), 1e-12)
    P = np.zeros((m, n, 3)); N = np.zeros((m, n, 3))
    ca, sa = np.cos(ang)[:, None], np.sin(ang)[:, None]
    P[..., 0] = ca * prof[None, :, 0]; P[..., 2] = sa * prof[None, :, 0]; P[..., 1] = prof[None, :, 1]
    N[..., 0] = ca * n2[None, :, 0]; N[..., 2] = sa * n2[None, :, 0]; N[..., 1] = n2[None, :, 1]
    I = grid_quads(m, n, closed_u=full)
    return P.reshape(-1, 3), N.reshape(-1, 3), I


def lathe_hard(profile, seg=24):
    """Lathe where each profile segment gets its own normals (crisp edges)."""
    Ps, Ns, Is = [], [], []
    base = 0
    for i in range(len(profile) - 1):
        P, N, I = lathe([profile[i], profile[i + 1]], seg)
        Ps.append(P); Ns.append(N); Is.append(I + base); base += len(P)
    return np.vstack(Ps), np.vstack(Ns), np.concatenate(Is)


def disc(r, seg=24, y=0.0, up=True):
    ang = np.radians(np.linspace(0, 360, seg, endpoint=False))
    P = np.vstack([[0, y, 0], np.stack([np.cos(ang) * r, np.full(seg, y), np.sin(ang) * r], 1)])
    N = np.tile([0, 1 if up else -1, 0], (seg + 1, 1)).astype(float)
    I = []
    for i in range(seg):
        I += [0, 1 + i, 1 + (i + 1) % seg]
    return P, N, np.array(I)


def cylinder(r, h, seg=16, caps=True, r2=None):
    r2 = r if r2 is None else r2
    P, N, I = lathe_hard([(r, 0), (r2, h)], seg)
    parts = [(P, N, I)]
    if caps:
        parts.append(disc(r, seg, 0, up=False))
        parts.append(disc(r2, seg, h, up=True))
    return combine(parts)


def sphere(r, seg=16, rings=10, sy=1.0):
    th = np.linspace(0, math.pi, rings + 1)
    prof = [(max(r * math.sin(a), 1e-5), -r * math.cos(a) * sy) for a in th]
    P, N, I = lathe(prof, seg)
    # exact ellipsoid normals
    N = P / np.array([r * r, r * r * sy * sy, r * r])
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
    return P, N, I


def torus(R, r, seg=24, rseg=10, a0=0, a1=360):
    th = np.linspace(0, 2 * math.pi, rseg + 1)[:-1]
    prof = [(R + r * math.cos(t), r * math.sin(t)) for t in th]
    full = abs(a1 - a0) >= 359.99
    m = seg if full else seg + 1
    ang = np.radians(np.linspace(a0, a1, seg + 1)[:m])
    P = np.zeros((m, rseg, 3)); N = np.zeros((m, rseg, 3))
    for i, a in enumerate(ang):
        ca, sa = math.cos(a), math.sin(a)
        for j, t in enumerate(th):
            rr = R + r * math.cos(t)
            P[i, j] = [ca * rr, r * math.sin(t), sa * rr]
            N[i, j] = [ca * math.cos(t), math.sin(t), sa * math.cos(t)]
    I = grid_quads(m, rseg, closed_u=full, closed_v=True)
    return P.reshape(-1, 3), N.reshape(-1, 3), I


def box(size):
    return rounded_box(size, 0.0)


def prism(poly, y0, y1, caps=True, top_only=False):
    """Extrude polygon [(x,z)...] (any orientation) between y0 and y1. Hard edges."""
    poly = np.array(poly, float)
    n = len(poly)
    Ps, Ns, Is = [], [], []
    base = 0
    # orientation
    area = 0.5 * np.sum(poly[:, 0] * np.roll(poly[:, 1], -1) - np.roll(poly[:, 0], -1) * poly[:, 1])
    ccw = area > 0  # in x/z plane, counter-clockwise seen from +y? (x right, z up on paper)
    if not top_only:
        for i in range(n):
            a, b = poly[i], poly[(i + 1) % n]
            d = b - a
            nrm = np.array([d[1], 0, -d[0]])
            if ccw:
                nrm = -nrm
            ln = np.linalg.norm(nrm)
            if ln < 1e-9:
                continue
            nrm /= ln
            P = np.array([[a[0], y0, a[1]], [b[0], y0, b[1]], [b[0], y1, b[1]], [a[0], y1, a[1]]])
            Ps.append(P); Ns.append(np.tile(nrm, (4, 1))); Is.append(np.array([0, 1, 2, 0, 2, 3]) + base); base += 4
    if caps:
        for y, up in ((y1, True), (y0, False)):
            if not up and top_only:
                continue
            P = np.array([[p[0], y, p[1]] for p in poly])
            tri = triangulate(poly)
            Ps.append(P); Ns.append(np.tile([0, 1 if up else -1, 0], (n, 1)).astype(float))
            Is.append(np.array(tri) + base); base += n
    return np.vstack(Ps), np.vstack(Ns), np.concatenate(Is)


def triangulate(poly):
    """Ear clipping for simple polygons [(x,z)]."""
    pts = [tuple(p) for p in poly]
    idx = list(range(len(pts)))
    area = 0.5 * sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    sign = 1 if area > 0 else -1
    out = []

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    def inside(p, a, b, c):
        d1, d2, d3 = cross(a, b, p) * sign, cross(b, c, p) * sign, cross(c, a, p) * sign
        return d1 > 1e-12 and d2 > 1e-12 and d3 > 1e-12

    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if cross(a, b, c) * sign <= 1e-12:
                continue
            if any(inside(pts[j], a, b, c) for j in idx if j not in (i0, i1, i2)):
                continue
            out += [i0, i1, i2]
            idx.pop(k)
            break
        else:
            break
    if len(idx) == 3:
        out += idx
    return out


def combine(parts):
    Ps, Ns, Is = [], [], []
    base = 0
    for P, N, I in parts:
        Ps.append(P); Ns.append(N); Is.append(np.asarray(I) + base); base += len(P)
    return np.vstack(Ps), np.vstack(Ns), np.concatenate(Is)


def place(prim, t=(0, 0, 0), r=(0, 0, 0), s=(1, 1, 1)):
    P, N, I = prim
    m = mat_trs(t, r, s)
    P2, N2 = xform(P, N, m)
    if np.linalg.det(m[:3, :3]) < 0:
        I = I.reshape(-1, 3)[:, [0, 2, 1]].reshape(-1)
    return P2, N2, I


def quad(a, b, c, d, n=None):
    P = np.array([a, b, c, d], float)
    if n is None:
        n = np.cross(P[1] - P[0], P[2] - P[0]); n /= np.linalg.norm(n)
    N = np.tile(n, (4, 1))
    return P, N, np.array([0, 1, 2, 0, 2, 3])


# --------------------------------------------------------------------------- pixel text
FONT = {
    'A': ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    'B': ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    'C': ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
    'Ç': ["01110", "10001", "10000", "10000", "10001", "01110", "00100"],
    'D': ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    'E': ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    'F': ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    'G': ["01110", "10001", "10000", "10111", "10001", "10001", "01111"],
    'Ğ': ["01110", "00000", "01111", "10000", "10111", "10001", "01111"],
    'H': ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    'I': ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
    'İ': ["00100", "00000", "01110", "00100", "00100", "00100", "01110"],
    'J': ["00111", "00010", "00010", "00010", "00010", "10010", "01100"],
    'K': ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    'L': ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    'M': ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    'N': ["10001", "10001", "11001", "10101", "10011", "10001", "10001"],
    'O': ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    'Ö': ["01010", "00000", "01110", "10001", "10001", "10001", "01110"],
    'P': ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    'R': ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    'S': ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    'Ş': ["01111", "10000", "01110", "00001", "11110", "00100", "01000"],
    'T': ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    'U': ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    'Ü': ["01010", "00000", "10001", "10001", "10001", "10001", "01110"],
    'V': ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    'Y': ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    'Z': ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    'W': ["10001", "10001", "10001", "10101", "10101", "10101", "01010"],
    'X': ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    '0': ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
    '1': ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    '2': ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
    '3': ["11111", "00010", "00100", "00010", "00001", "10001", "01110"],
    '4': ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    '5': ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    '6': ["00110", "01000", "10000", "11110", "10001", "10001", "01110"],
    '7': ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    '8': ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    '9': ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
    ' ': ["00000"] * 7,
    '-': ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    '.': ["00000", "00000", "00000", "00000", "00000", "01100", "01100"],
    '₺': ["01110", "00100", "01110", "00100", "01110", "00101", "01110"],
}


def text_width(text, px):
    return (len(text) * 6 - 1) * px


def pixel_text(text, px, depth=0.0, center=True):
    """Flat pixel-font text in the XY plane facing -Z (towards a viewer at -z), y up.
    Returns (P,N,I). Horizontal runs are merged into single quads."""
    Ps, Ns, Is = [], [], []
    base = 0
    w = text_width(text, px)
    x0 = -w / 2 if center else 0.0
    y0 = 3.5 * px if center else 7 * px
    for ci, ch in enumerate(text.upper() if ch_upper_ok(text) else text):
        g = FONT.get(ch, FONT[' '])
        for row in range(7):
            line = g[row]
            col = 0
            while col < 5:
                if line[col] == '1':
                    st = col
                    while col < 5 and line[col] == '1':
                        col += 1
                    xa = x0 + (ci * 6 + st) * px
                    xb = x0 + (ci * 6 + col) * px
                    ya = y0 - (row + 1) * px
                    yb = y0 - row * px
                    P = np.array([[xa, ya, -depth], [xa, yb, -depth], [xb, yb, -depth], [xb, ya, -depth]])
                    Ps.append(P); Ns.append(np.tile([0, 0, -1.0], (4, 1)))
                    Is.append(np.array([0, 1, 2, 0, 2, 3]) + base); base += 4
                else:
                    col += 1
    if not Ps:
        return np.zeros((0, 3)), np.zeros((0, 3)), np.zeros(0, np.int64)
    return np.vstack(Ps), np.vstack(Ns), np.concatenate(Is)


def ch_upper_ok(text):
    return True


# --------------------------------------------------------------------------- writer
def _str(s):
    b = s.encode('utf-8')
    return struct.pack('<H', len(b)) + b


def write_library(path, meshes):
    """TKM3 format (little endian):
    'TKM3' int meshCount, per mesh: str name, int vcount, int flags(bit0 = has uv),
    float3[v] pos, sbyte3[v] normal, [float2[v] uv], byte4[v] color, byte4[v] ext, byte4[v] ext2,
    int subCount, per sub: str material, int icount, int[icount], int anchorCount, per anchor: str, float3 pos, float3 euler."""
    out = bytearray(b'TKM3')
    out += struct.pack('<i', len(meshes))
    for m in meshes:
        P, N, UV, C, E, E2, subs = m.merged()
        v = len(P)
        has_uv = bool(v) and not np.allclose(UV, 0.5)
        out += _str(m.name)
        out += struct.pack('<ii', v, 1 if has_uv else 0)
        out += P.astype('<f4').tobytes()
        out += np.clip(np.round(N * 127), -127, 127).astype(np.int8).tobytes()
        if has_uv:
            out += UV.astype('<f4').tobytes()
        out += np.clip(np.round(C * 255), 0, 255).astype(np.uint8).tobytes()
        out += np.clip(np.round(E * 255), 0, 255).astype(np.uint8).tobytes()
        out += np.clip(np.round(E2 * 255), 0, 255).astype(np.uint8).tobytes()
        out += struct.pack('<i', len(subs))
        for mat, idx in subs.items():
            out += _str(mat)
            out += struct.pack('<i', len(idx))
            out += idx.astype('<i4').tobytes()
        out += struct.pack('<i', len(m.anchors))
        for nm, p, r in m.anchors:
            out += _str(nm)
            out += struct.pack('<6f', *p, *r)
    with open(path, 'wb') as f:
        f.write(out)
    return len(out)
