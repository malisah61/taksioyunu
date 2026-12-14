"""Minimal GLB (glTF 2.0 binary) reader -> list of primitives with world-space numpy arrays."""
import json, struct
import numpy as np

COMP = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NCOMP = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}

def read_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    magic, ver, length = struct.unpack_from('<4sII', data, 0)
    assert magic == b'glTF', path
    off = 12; js = None; binc = b''
    while off < length:
        clen, ctype = struct.unpack_from('<I4s', data, off); off += 8
        chunk = data[off:off + clen]; off += clen
        if ctype == b'JSON': js = json.loads(chunk)
        elif ctype == b'BIN\x00': binc = chunk
    return js, binc

def accessor(js, binc, idx):
    acc = js['accessors'][idx]
    bv = js['bufferViews'][acc['bufferView']]
    dt = COMP[acc['componentType']]; n = NCOMP[acc['type']]
    start = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
    count = acc['count']
    stride = bv.get('byteStride', 0)
    itemsize = np.dtype(dt).itemsize * n
    if stride and stride != itemsize:
        raw = np.frombuffer(binc, dtype=np.uint8, count=stride * (count - 1) + itemsize, offset=start)
        out = np.empty((count, n), dtype=dt)
        for i in range(count):
            out[i] = np.frombuffer(raw[i*stride:i*stride+itemsize].tobytes(), dtype=dt)
        arr = out
    else:
        arr = np.frombuffer(binc, dtype=dt, count=count * n, offset=start).reshape(count, n)
    if acc.get('normalized'):
        arr = arr.astype(np.float32) / np.iinfo(dt).max
    return arr.astype(np.float32) if dt == np.float32 else arr

def quat_to_mat(q):
    x, y, z, w = q
    return np.array([
        [1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
        [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
        [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]], dtype=np.float64)

def node_matrix(node):
    if 'matrix' in node:
        return np.array(node['matrix'], dtype=np.float64).reshape(4, 4).T
    m = np.eye(4)
    s = node.get('scale', [1, 1, 1]); r = node.get('rotation', [0, 0, 0, 1]); t = node.get('translation', [0, 0, 0])
    m[:3, :3] = quat_to_mat(r) * np.array(s)[None, :]
    m[:3, 3] = t
    return m

def load_primitives(path):
    """Returns list of dict(name, node, pos, nrm, uv, col, idx, material) in glTF (right-handed, Y up) model space,
    with node transforms applied. Also returns per-node local matrices for nodes that own a mesh."""
    js, binc = read_glb(path)
    prims = []
    scene = js['scenes'][js.get('scene', 0)]
    def walk(ni, parent):
        node = js['nodes'][ni]
        local = node_matrix(node)
        world = parent @ local
        if 'mesh' in node:
            mesh = js['meshes'][node['mesh']]
            for p in mesh['primitives']:
                a = p['attributes']
                pos = accessor(js, binc, a['POSITION']).astype(np.float64)
                nrm = accessor(js, binc, a['NORMAL']).astype(np.float64) if 'NORMAL' in a else None
                uv = accessor(js, binc, a['TEXCOORD_0']).astype(np.float64) if 'TEXCOORD_0' in a else np.zeros((len(pos), 2))
                col = None
                if 'COLOR_0' in a:
                    col = accessor(js, binc, a['COLOR_0']).astype(np.float64)
                    if col.shape[1] == 3: col = np.hstack([col, np.ones((len(col), 1))])
                idx = accessor(js, binc, p['indices']).reshape(-1).astype(np.int64) if 'indices' in p else np.arange(len(pos))
                pw = (world[:3, :3] @ pos.T).T + world[:3, 3]
                nw = None
                if nrm is not None:
                    nm = np.linalg.inv(world[:3, :3]).T
                    nw = (nm @ nrm.T).T
                    nw /= np.maximum(np.linalg.norm(nw, axis=1, keepdims=True), 1e-9)
                mat = js['materials'][p['material']]['name'] if 'material' in p else None
                prims.append(dict(name=node.get('name', ''), pos=pw, nrm=nw, uv=uv, col=col, idx=idx, material=mat,
                                  local=local, world=world))
        for c in node.get('children', []):
            walk(c, world)
    for ni in scene['nodes']:
        walk(ni, np.eye(4))
    return prims
