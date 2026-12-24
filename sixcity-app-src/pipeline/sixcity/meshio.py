"""Growing triangle buffers, and the .tile file that Unity reads.

.tile layout, little-endian: b"SIXT", uint32 header length, JSON header, then each mesh as
position float32x3, normal int8x4, uv0 float32x2, uv1 float16x2, colour uint8x4, index uint32.
Coordinates are already Unity's: x east, y up, z north, relative to the tile corner.
"""
import json, struct
import numpy as np


class Buf:
    """Vertices in map axes (x east, y north, z up). Triangles are counter-clockwise seen from outside."""

    def __init__(self):
        self.p, self.n, self.u, self.w, self.c, self.i, self.count = [], [], [], [], [], [], 0

    def add(self, p, n, u, tri, w=None, c=None):
        p = np.asarray(p, "f8").reshape(-1, 3)
        k = len(p)
        if not k:
            return
        self.p.append(p)
        self.n.append(np.broadcast_to(np.asarray(n, "f4"), (k, 3)))
        self.u.append(np.asarray(u, "f4").reshape(-1, 2))
        self.w.append(np.broadcast_to(np.asarray(w if w is not None else (0, 0), "f4"), (k, 2)))
        self.c.append(np.broadcast_to(np.asarray(c if c is not None else (255, 255, 255, 255), "u1"), (k, 4)))
        self.i.append(np.asarray(tri, "u4").reshape(-1, 3) + self.count)
        self.count += k

    def quad(self, a, b, c, d, n, uv=((0, 0), (1, 0), (1, 1), (0, 1)), w=None, col=None):
        self.add([a, b, c, d], n, uv, [(0, 1, 2), (0, 2, 3)], w, col)

    def box(self, o, ax, ay, sx, sy, z0, z1, col=None, bottom=False):
        """A box from corner o, sx along unit vector ax and sy along ay (ay points out of the wall)."""
        o, ax, ay = np.asarray(o, "f8"), np.asarray(ax, "f8"), np.asarray(ay, "f8")
        c = [o, o + ax * sx, o + ax * sx + ay * sy, o + ay * sy]
        lo, hi = [(*q, z0) for q in c], [(*q, z1) for q in c]
        h = z1 - z0
        flip = ax[0] * ay[1] - ax[1] * ay[0] < 0
        for i, (nx, L) in enumerate(((-ay, sx), (ax, sy), (ay, sx), (-ax, sy))):
            j = (i + 1) % 4
            q = (lo[i], lo[j], hi[j], hi[i])
            uv = ((0, z0), (L, z0), (L, z0 + h), (0, z0 + h))
            self.quad(*(q if not flip else (q[1], q[0], q[3], q[2])), (*nx, 0), uv, col=col)
        self.quad(*(hi if not flip else hi[::-1]), (0, 0, 1), ((0, 0), (sx, 0), (sx, sy), (0, sy)), col=col)
        if bottom:
            self.quad(*(lo[::-1] if not flip else lo), (0, 0, -1), ((0, 0), (sx, 0), (sx, sy), (0, sy)), col=col)

    def arrays(self, ox, oy):
        p = np.concatenate(self.p) - (ox, oy, 0)
        n, c = np.concatenate(self.n), np.concatenate(self.c)
        n8 = np.zeros((len(p), 4), "i1")
        n8[:, :3] = np.round(n[:, [0, 2, 1]] * 127)
        tri = np.concatenate(self.i)[:, ::-1]  # swapping two axes mirrors the mesh, so the winding turns over
        return p[:, [0, 2, 1]].astype("<f4"), n8, np.concatenate(self.u).astype("<f4"), np.concatenate(self.w).astype("<f2"), c, tri.astype("<u4")


def write_tile(path, header, bufs, ox, oy):
    """bufs: {mesh name: {material: Buf}}. Each mesh gets one submesh per material."""
    blobs, meshes = [], []
    for mesh, mats in bufs.items():
        mats = {m: b for m, b in mats.items() if b.count}
        if not mats:
            continue
        parts, subs, v0, i0 = [], [], 0, 0
        for m, b in mats.items():
            a = b.arrays(ox, oy)
            parts.append(a[:5] + (a[5] + v0,))
            subs.append(dict(material=m, start=i0, count=int(a[5].size)))
            v0 += len(a[0])
            i0 += a[5].size
        for k in range(6):
            blobs.append(np.concatenate([q[k] for q in parts]).tobytes())
        meshes.append(dict(name=mesh, vertices=int(v0), indices=int(i0), submeshes=subs))
    head = json.dumps({**header, "meshes": meshes}, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    with open(path, "wb") as f:
        f.write(b"SIXT" + struct.pack("<I", len(head)) + head)
        for b in blobs:
            f.write(b)
    return meshes
