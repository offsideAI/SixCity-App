"""Shared headless Blender helpers. Everything is Z-up metres until export()."""
import math

import bpy
from mathutils import Matrix


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def mesh_object(name, verts, faces, mats=(), face_mats=None, uvs=None, smooth=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for m in mats:
        me.materials.append(material(m))
    if face_mats is not None:
        me.polygons.foreach_set("material_index", face_mats)
    if uvs is not None:
        layer = me.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", [c for uv in uvs for c in uv])
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    me.validate()
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def tube(pts, radius, n=8, caps=True):
    """Vertices and faces of a round tube through pts. radius may be a list."""
    from mathutils import Vector
    pts = [Vector(p) for p in pts]
    r = radius if isinstance(radius, (list, tuple)) else [radius] * len(pts)
    v, f, up = [], [], None
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = up.cross(d).normalized() if up and abs(d.dot(up)) < .99 else d.orthogonal().normalized()
        b = d.cross(a).normalized()
        up = b
        for k in range(n):
            t = 2 * math.pi * k / n
            v.append(tuple(p + (a * math.cos(t) + b * math.sin(t)) * r[i]))
    for i in range(len(pts) - 1):
        for k in range(n):
            j = (k + 1) % n
            f.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
    if caps:
        f += [tuple(range(n))[::-1], tuple((len(pts) - 1) * n + k for k in range(n))]
    return v, f


def lathe(profile, n=24, center=(0, 0)):
    """Spin (radius, z) pairs round the vertical axis."""
    v, f = [], []
    for r, z in profile:
        for k in range(n):
            t = 2 * math.pi * k / n
            v.append((center[0] + r * math.cos(t), center[1] + r * math.sin(t), z))
    for i in range(len(profile) - 1):
        for k in range(n):
            j = (k + 1) % n
            f.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
    return v, f


class Model:
    """Collects simple shapes by material and turns them into one object."""

    def __init__(self, name):
        self.name, self.v, self.f, self.m, self.s, self.mats = name, [], [], [], [], []

    def add(self, vf, mat, smooth=False):
        if mat not in self.mats:
            self.mats.append(mat)
        k = len(self.v)
        self.v += [tuple(p) for p in vf[0]]
        for q in vf[1]:
            self.f.append(tuple(i + k for i in q))
            self.m.append(self.mats.index(mat))
            self.s.append(smooth)
        return self

    def box(self, c, size, mat, bevel=0.0, rot=None, taper=1.0):
        import bmesh
        from mathutils import Euler
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for q in bm.verts:
            t = taper if q.co.z > 0 else 1
            q.co.x *= size[0] * t
            q.co.y *= size[1] * t
            q.co.z *= size[2]
        if bevel:
            bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=3, profile=.6, affect="EDGES")
        R = Euler(rot or (0, 0, 0)).to_matrix()
        bm.verts.index_update()
        v = [tuple(R @ q.co + Matrix.Translation(c).translation) for q in bm.verts]
        f = [tuple(q.index for q in p.verts) for p in bm.faces]
        bm.free()
        return self.add((v, f), mat, bool(bevel))

    def build(self, location=(0, 0, 0), uv=1.0, recalc=True):
        ob = mesh_object(self.name, self.v, self.f, self.mats, self.m)
        me = ob.data
        me.polygons.foreach_set("use_smooth", self.s)
        me.set_sharp_from_angle(angle=math.radians(38))
        layer = me.uv_layers.new(name="UVMap")
        for p in me.polygons:  # box projection in metres
            n = p.normal
            for li in p.loop_indices:
                c = me.vertices[me.loops[li].vertex_index].co
                layer.data[li].uv = ((c.x, c.y) if abs(n.z) > .7 else (c.y, c.z) if abs(n.x) > abs(n.y) else (c.x, c.z))
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(me)
        if recalc:
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        ob.location = location
        return ob


def lod(ob, name, ratio):
    """A decimated copy."""
    c = ob.copy()
    c.data = ob.data.copy()
    c.name = name
    bpy.context.collection.objects.link(c)
    m = c.modifiers.new("d", "DECIMATE")
    m.ratio = ratio
    return c


def export(path):
    """The one place where Z-up becomes Unity's Y-up: x east, y up, z north.

    Unity normalises the FBX axis metadata and ends up facing the other way, so the data is turned half a circle."""
    turn = Matrix.Rotation(math.pi, 4, "Z")
    bpy.context.view_layer.update()  # new objects have no world matrix until this runs
    for ob in bpy.context.scene.objects:
        if ob.parent is None:
            ob.matrix_world = turn @ ob.matrix_world
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(filepath=str(path), object_types={"MESH", "EMPTY"}, axis_forward="-Z", axis_up="Y",
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, colors_type="LINEAR")
