"""Builds every Seedverse model and exports one FBX per model for Unity.

Run:  blender --background --python build_models.py -- <fbx output folder>

All coordinates below are written in UNITY space (x right, y up, z forward), in metres.
Material names are looked up in ModelLibrary.cs / the factories, which give them their in-game colour.
Building pieces overlap their neighbours on the 4 m grid lines: posts, beams and corner caps are
centred on the grid line and symmetric, so two neighbours share exactly the same geometry.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)

PREVIEW = {
    "Main": (0.88, 0.68, 0.50), "Main2": (0.82, 0.62, 0.45), "Dark": (0.65, 0.48, 0.36),
    "Wood": (0.84, 0.64, 0.47), "Wood2": (0.79, 0.59, 0.43), "WoodDark": (0.62, 0.45, 0.34),
    "Accent": (0.75, 0.68, 0.90), "AccentDark": (0.55, 0.48, 0.70), "Light": (1, 0.95, 0.9),
    "Eye": (0.12, 0.12, 0.18), "White": (1, 1, 1), "Pink": (1, 0.65, 0.7), "Metal": (0.45, 0.45, 0.55),
}


def to_blender(v):
    return Vector((-v[0], -v[2], v[1]))


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.diffuse_color = (*PREVIEW[name], 1)
    return m


class Model:
    """One exported object: gathers parts, then becomes a mesh whose origin is `pivot`."""

    def __init__(self, name, pivot):
        self.name, self.pivot = name, Vector(pivot)
        self.verts, self.faces, self.mats, self.smooth, self.slots = [], [], [], [], []

    def add(self, bm, mat, smooth):
        if mat not in self.slots:
            self.slots.append(mat)
        base = len(self.verts)
        bm.verts.index_update()
        self.verts += [v.co.copy() for v in bm.verts]
        for f in bm.faces:
            self.faces.append([base + v.index for v in f.verts])
            self.mats.append(self.slots.index(mat))
            self.smooth.append(smooth)
        bm.free()
        return self

    # ----- shapes (unity space) -----
    def box(self, lo, hi, mat, bevel=0.02, rot=None):
        lo, hi = Vector(lo), Vector(hi)
        c, s = (lo + hi) / 2, hi - lo
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            v.co = Vector((v.co.x * s.x, v.co.y * s.y, v.co.z * s.z))
        b = min(bevel, min(s) * 0.45)
        if b > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=b, offset_type="OFFSET", segments=1, profile=0.5, affect="EDGES")
        m = Matrix.Translation(c) @ (Euler(rot).to_matrix().to_4x4() if rot else Matrix())
        bm.transform(m)
        return self.add(bm, mat, False)

    def ball(self, c, r, mat, rot=None, seg=16, rings=10, taper=0.0):
        """Ellipsoid. taper > 0 narrows the top (+y)."""
        r = (r, r, r) if isinstance(r, (int, float)) else r
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1)
        for v in bm.verts:
            x, y, z = v.co.x, v.co.z, v.co.y
            k = 1 - taper * y
            v.co = Vector((x * r[0] * k, y * r[1], z * r[2] * k))
        bm.transform(Matrix.Translation(Vector(c)) @ (Euler(rot).to_matrix().to_4x4() if rot else Matrix()))
        return self.add(bm, mat, True)

    def cone(self, a, b, ra, rb, mat, seg=10, smooth=True):
        a, b = Vector(a), Vector(b)
        d = b - a
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=ra, radius2=rb, depth=d.length)
        bm.transform(Matrix.Translation((a + b) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4())
        return self.add(bm, mat, smooth)

    def cloud(self, balls, mat, voxel, smooth=6):
        """Welds several balls into one soft lumpy surface."""
        tmp = Model("tmp", (0, 0, 0))
        for c, r in balls:
            tmp.ball(c, r, mat, seg=20, rings=14)
        o = tmp.build(convert=False)
        mod = o.modifiers.new("r", "REMESH")
        mod.mode, mod.voxel_size = "VOXEL", voxel
        mod = o.modifiers.new("s", "SMOOTH")
        mod.factor, mod.iterations = 0.5, smooth
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        bm = bmesh.new()
        bm.from_mesh(ev.to_mesh())
        bpy.data.objects.remove(o)
        return self.add(bm, mat, True)

    def build(self, convert=True):
        me = bpy.data.meshes.new(self.name)
        co = [to_blender(v - self.pivot) if convert else v for v in self.verts]
        me.from_pydata(co, [], self.faces)
        for s in self.slots:
            me.materials.append(material(s))
        me.polygons.foreach_set("material_index", self.mats)
        me.polygons.foreach_set("use_smooth", self.smooth)
        if convert:
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()
        o = bpy.data.objects.new(self.name, me)
        if convert:
            o.location = to_blender(self.pivot)
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        return o


def export(filename, models):
    objs = [m.build() for m in models]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, filename + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="OFF", bake_anim=False, add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    print(f"SEEDVERSE {filename}: {tris} tris, {[o.name for o in objs]}")
    col = bpy.data.collections.new(filename)
    bpy.context.scene.collection.children.link(col)
    for o in objs:
        o.name = f"{filename}.{o.name}"
        bpy.context.scene.collection.objects.unlink(o)
        col.objects.link(o)


# ---------------------------------------------------------------- building pieces

H = 2.0        # half grid
RIM = 0.22     # half width of the beams centred on the grid lines
POST = 0.18    # half width of the wall posts
IN = H - RIM   # inner field


def rim(m, y0, y1, beam, cap):
    for s in (-1, 1):
        m.box((-IN, y0, s * H - RIM), (IN, y1, s * H + RIM), beam, 0.025)
        m.box((s * H - RIM, y0, -IN), (s * H + RIM, y1, IN), beam, 0.025)
        for t in (-1, 1):
            m.box((s * H - RIM, y0, t * H - RIM), (s * H + RIM, y1, t * H + RIM), cap, 0.025)


def planks(m, y0, y1, count, a, b):
    w = 2 * IN / count
    for i in range(count):
        m.box((-IN, y0, -IN + i * w), (IN, y1, -IN + (i + 1) * w), a if i % 2 else b, 0.015)


def foundation():
    m = Model("Foundation", (0, -2, 0))
    rim(m, -0.30, 0, "WoodDark", "Wood2")
    planks(m, -0.10, 0, 8, "Wood", "Wood2")
    m.box((-1.9, -4, -1.9), (1.9, -0.06, 1.9), "Dark", 0)
    row = 0.55
    for r in range(5):
        y1 = -0.30 - r * row
        y0 = y1 - row
        k = 0.20 if r % 2 else 0.17
        for sx in (-1, 1):
            for sz in (-1, 1):
                m.box((sx * H - k, y0, sz * H - k), (sx * H + k, y1, sz * H + k), "Main2" if r % 2 else "Main", 0.035)
        cuts = [-1.84, -0.7, 0.55, 1.84] if r % 2 else [-1.84, -1.15, 0.05, 1.2, 1.84]
        for i in range(len(cuts) - 1):
            a, b, mat = cuts[i], cuts[i + 1], "Main" if (i + r) % 2 else "Main2"
            for s in (-1, 1):
                m.box((s * a if s > 0 else -b, y0, s * H - 0.13), (b if s > 0 else -a, y1, s * H + 0.13), mat, 0.035)
                m.box((s * H - 0.13, y0, -b if s > 0 else a), (s * H + 0.13, y1, -a if s > 0 else b), mat, 0.035)
    low = -0.30 - 5 * row
    m.box((-H - 0.12, -4, -H - 0.12), (H + 0.12, low, H + 0.12), "Main2", 0)
    export("Foundation", [m])


def posts(m):
    for s in (-1, 1):
        m.box((s * H - POST, 0, -POST), (s * H + POST, 3, POST), "Dark", 0.035)


ROWS = [0.2 + i * 2.6 / 6 for i in range(7)]


def wall():
    m = Model("Wall", (0, 1.5, 0))
    e = H - POST
    posts(m)
    m.box((-e, 0, -0.14), (e, 0.2, 0.14), "Dark", 0.02)
    m.box((-e, 2.8, -0.14), (e, 3, 0.14), "Dark", 0.02)
    for i in range(6):
        m.box((-e, ROWS[i], -0.10), (e, ROWS[i + 1], 0.10), "Main" if i % 2 else "Main2", 0.025)
    export("Wall", [m])


def doorway():
    m = Model("Doorway", (0, 1.5, 0))
    e = H - POST
    posts(m)
    m.box((-e, 2.8, -0.14), (e, 3, 0.14), "Dark", 0.02)
    for s in (-1, 1):
        lo, hi = sorted((s * 0.98, s * e))
        m.box((lo, 0, -0.14), (hi, 0.2, 0.14), "Dark", 0.02)
        for i in range(6):
            m.box((lo, ROWS[i], -0.10), (hi, ROWS[i + 1], 0.10), "Main" if i % 2 else "Main2", 0.025)
        lo, hi = sorted((s * 0.8, s * 0.98))
        m.box((lo, 0, -0.17), (hi, 2.2, 0.17), "Dark", 0.02)
    m.box((-1.06, 2.2, -0.19), (1.06, 2.42, 0.19), "Dark", 0.03)
    m.box((-0.98, 2.42, -0.10), (0.98, 2.8, 0.10), "Main", 0.025)
    export("Doorway", [m])


def door():
    x0, x1, y0, y1 = -0.78, 0.78, 0.03, 2.17
    m = Model("Leaf", (x0, 0, 0))
    w = (x1 - x0) / 5
    for i in range(5):
        m.box((x0 + i * w, y0, -0.035), (x0 + (i + 1) * w, y1, 0.035), "Main" if i % 2 else "Main2", 0.012)
    for s in (-1, 1):
        lo, hi = sorted((s * 0.03, s * 0.065))
        for y in (0.32, 1.72):
            m.box((x0 + 0.06, y, lo), (x1 - 0.06, y + 0.16, hi), "Dark", 0.012)
        dx, dy = 1.2, 1.24
        length, ang = math.hypot(dx, dy) - 0.05, math.atan2(dy, dx)
        c = Vector((0, 1.10, (lo + hi) / 2))
        half = Vector((length / 2, 0.065, 0.015))
        m.box(c - half, c + half, "Dark", 0.01, rot=(0, 0, ang))
        for y in (0.40, 1.80):
            lo2, hi2 = sorted((s * 0.06, s * 0.08))
            m.box((x0, y - 0.035, lo2), (x0 + 0.42, y + 0.035, hi2), "Metal", 0.008)
        m.cone((0.62, 1.05, s * 0.03), (0.62, 1.05, s * 0.11), 0.022, 0.022, "Metal")
        m.ball((0.62, 1.05, s * 0.135), 0.05, "Metal", seg=12, rings=8)
    export("Door", [m])


def ceiling():
    m = Model("Ceiling", (0, 0.125, 0))
    rim(m, 0, 0.25, "Dark", "Main2")
    planks(m, 0.11, 0.25, 8, "Main", "Main2")
    for x in (-0.9, 0, 0.9):
        m.box((x - 0.09, 0.01, -IN), (x + 0.09, 0.14, IN), "Dark", 0.02)
    export("Ceiling", [m])


# ---------------------------------------------------------------- creatures (facing +z)

def eye(name, c, r, side):
    m = Model(name, c)
    c = Vector(c)
    m.ball(c, (r * 0.85, r, r * 0.6), "Eye", seg=14, rings=10)
    m.ball(c + Vector((0.28 * r, 0.38 * r, 0.42 * r)), r * 0.34, "White", seg=8, rings=6)
    m.ball(c + Vector((-0.25 * r, -0.35 * r, 0.45 * r)), r * 0.17, "White", seg=8, rings=6)
    return m


def moumou():
    parts = []
    # Woolly cloud: golden-angle puffs around an egg-shaped core.
    c, r = Vector((0, 0.80, -0.04)), Vector((0.44, 0.36, 0.55))
    balls = [(c, (0.50, 0.41, 0.61))]
    n = 26
    for i in range(n):
        y = 1 - 2 * (i + 0.5) / n
        a = i * math.pi * (3 - math.sqrt(5))
        h = math.sqrt(1 - y * y)
        d = Vector((math.cos(a) * h * r.x, y * r.y, math.sin(a) * h * r.z))
        balls.append((c + d, 0.205 + 0.04 * math.sin(i * 2.4)))
    body = Model("Body", c)
    body.cloud(balls, "Main", 0.06, 2)
    parts.append(body)

    # Head
    hc = Vector((0, 0.98, 0.74))
    head = Model("Head", (0, 0.95, 0.52))
    head.ball(hc, (0.27, 0.27, 0.26), "Accent", seg=22, rings=16, taper=0.10)
    head.ball(hc + Vector((0, -0.09, 0.19)), (0.155, 0.10, 0.10), "Light", seg=16, rings=10)
    head.ball(hc + Vector((0, -0.045, 0.285)), (0.04, 0.026, 0.02), "Pink", seg=10, rings=8)
    for s in (-1, 1):
        head.ball(hc + Vector((s * 0.195, -0.055, 0.165)), (0.05, 0.035, 0.03), "Pink", rot=(0, s * 0.8, 0), seg=10, rings=8)
        # Smile: two small arcs under the nose.
        prev = None
        for k in range(5):
            t = k / 4 * math.pi
            p = hc + Vector((s * (0.028 - 0.028 * math.cos(t)), -0.098 - 0.022 * math.sin(t), 0.292 - 0.012 * k / 4))
            if prev is not None:
                head.cone(prev, p, 0.008, 0.008, "Eye", seg=6)
            prev = p
    wool = [(hc + Vector(p), q) for p, q in (((0, 0.23, -0.04), 0.15), ((0.13, 0.19, -0.05), 0.12), ((-0.13, 0.19, -0.05), 0.12),
                                            ((0, 0.24, 0.09), 0.10), ((0.08, 0.27, 0.02), 0.09), ((-0.09, 0.26, 0.03), 0.10))]
    head.cloud(wool, "Main", 0.032, 3)
    parts.append(head)
    for s, n in ((-1, "L"), (1, "R")):
        ear = Model("Ear" + n, hc + Vector((s * 0.21, 0.11, -0.02)))
        ear.ball(hc + Vector((s * 0.33, 0.045, -0.02)), (0.15, 0.055, 0.085), "Accent", rot=(0, 0, -s * 0.5), seg=14, rings=10)
        ear.ball(hc + Vector((s * 0.335, 0.035, 0.018)), (0.10, 0.032, 0.058), "Pink", rot=(0, 0, -s * 0.5), seg=12, rings=8)
        parts.append(ear)
        parts.append(eye("Eye" + n, hc + Vector((s * 0.125, 0.045, 0.205)), 0.062, s))

    for sx, nx in ((-1, "L"), (1, "R")):
        for z, nz in ((0.32, "F"), (-0.38, "B")):
            x = sx * 0.27
            leg = Model("Leg" + nz + nx, (x, 0.46, z))
            leg.cone((x, 0.50, z), (x, 0.09, z), 0.115, 0.095, "Accent", seg=14)
            leg.ball((x, 0.09, z + 0.015), (0.115, 0.09, 0.13), "AccentDark", seg=14, rings=10)
            parts.append(leg)

    tail = Model("Tail", (0, 0.92, -0.68))
    tail.cloud([((0, 0.95, -0.80), 0.13), ((0.07, 0.99, -0.86), 0.09), ((-0.07, 0.98, -0.86), 0.09), ((0, 0.92, -0.90), 0.09)], "Main", 0.035, 3)
    parts.append(tail)
    export("Moumou", parts)


def picoti():
    parts = []
    c = Vector((0, 0.47, 0))
    body = Model("Body", c)
    body.ball(c, (0.36, 0.35, 0.36), "Main", seg=28, rings=20, taper=0.10)
    body.ball(c + Vector((0, -0.07, 0.075)), (0.275, 0.245, 0.30), "Light", seg=22, rings=16)
    for s in (-1, 1):
        body.ball(c + Vector((s * 0.215, 0.03, 0.262)), (0.05, 0.034, 0.024), "Pink", rot=(0, s * 0.68, 0), seg=10, rings=8)
    # Beak: upper and lower halves, a bit open for a cheeky smile.
    b = c + Vector((0, 0.065, 0.32))
    body.cone(b, b + Vector((0, -0.012, 0.155)), 0.075, 0.012, "Accent", seg=12)
    body.cone(b + Vector((0, -0.05, -0.01)), b + Vector((0, -0.065, 0.085)), 0.048, 0.010, "AccentDark", seg=10)
    parts.append(body)

    for s, n in ((-1, "L"), (1, "R")):
        parts.append(eye("Eye" + n, c + Vector((s * 0.135, 0.135, 0.268)), 0.062, s))
        w = Model("Wing" + n, c + Vector((s * 0.33, 0.07, 0.02)))
        w.ball(c + Vector((s * 0.375, -0.04, -0.03)), (0.045, 0.15, 0.17), "Main2", rot=(0.35, 0, s * 0.16), seg=16, rings=12)
        w.ball(c + Vector((s * 0.385, -0.10, -0.13)), (0.034, 0.075, 0.10), "Accent", rot=(0.5, 0, s * 0.16), seg=12, rings=8)
        parts.append(w)
        x = s * 0.135
        f = Model("Leg" + n, (x, 0.18, 0))
        f.cone((x, 0.22, 0), (x, 0.03, 0), 0.028, 0.024, "Accent", seg=8)
        for a in (-0.5, 0, 0.5):
            d = Vector((math.sin(a), 0, math.cos(a)))
            f.ball(Vector((x, 0.024, 0.02)) + d * 0.06, (0.028, 0.024, 0.075), "Accent", rot=(0, a, 0), seg=10, rings=6)
        f.ball((x, 0.022, -0.045), (0.022, 0.02, 0.04), "Accent", seg=8, rings=6)
        parts.append(f)

    crest = Model("Crest", c + Vector((0, 0.33, 0.02)))
    for a, l in ((0.1, 0.12), (-0.45, 0.10), (-0.95, 0.075)):
        d = Vector((0, math.cos(a), math.sin(a)))
        crest.ball(c + Vector((0, 0.32, 0.03)) + d * l * 0.85, (0.035, l, 0.045), "Accent", rot=(a, 0, 0), seg=10, rings=8)
    parts.append(crest)
    tail = Model("Tail", c + Vector((0, 0.04, -0.32)))
    for a in (-0.45, 0, 0.45):
        tail.ball(c + Vector((math.sin(a) * 0.09, 0.115 - abs(a) * 0.05, -0.40)), (0.042, 0.13, 0.035), "Main2", rot=(-0.65, 0, -a), seg=10, rings=8)
    parts.append(tail)
    export("Picoti", parts)


bpy.ops.wm.read_factory_settings(use_empty=True)
for build in (foundation, wall, doorway, door, ceiling, moumou, picoti):
    build()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "SeedverseModels.blend"))
