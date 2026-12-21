"""Builds every Seedverse model and exports one FBX per model for Unity.

Run:  blender --background --python build_models.py -- <fbx output folder>

All coordinates below are written in UNITY space (x right, y up, z forward), in metres.
Material names are looked up in ModelLibrary.cs / the factories, which give them their in-game colour.
Building pieces overlap their neighbours on the 4 m grid lines: posts, beams and corner caps are
centred on the grid line and symmetric, so two neighbours share exactly the same geometry.
"""
import math
import os
import random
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
    "Bark": (0.62, 0.45, 0.35), "Leaf": (0.55, 0.85, 0.48), "Leaf2": (0.68, 0.93, 0.58), "Berry": (0.95, 0.35, 0.55),
    "Sprig": (0.55, 0.84, 0.52), "Sprout": (0.5, 0.81, 0.42), "Sprout2": (0.66, 0.9, 0.5), "Ripe": (0.98, 0.85, 0.45), "Ripe2": (0.9, 0.7, 0.35),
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

    def tube(self, path, radii, mat, seg=9, smooth=True):
        """Bent, tapered trunk or branch."""
        bm = bmesh.new()
        rings = []
        for k, (c, r) in enumerate(zip(path, radii)):
            c = Vector(c)
            d = Vector(path[min(k + 1, len(path) - 1)]) - Vector(path[max(k - 1, 0)])
            q = d.to_track_quat("Z", "Y")
            rings.append([bm.verts.new(c + q @ Vector((math.cos(a) * r, math.sin(a) * r, 0)))
                          for a in (i / seg * 2 * math.pi for i in range(seg))])
        for a, b in zip(rings, rings[1:]):
            for i in range(seg):
                bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
        return self.add(bm, mat, smooth)

    def hull(self, points, mat, bevel=0.0, flat=0.12):
        """Faceted convex shape (rocks, crystals)."""
        bm = bmesh.new()
        for q in points:
            bm.verts.new(q)
        res = bmesh.ops.convex_hull(bm, input=list(bm.verts))
        junk = {e for e in res["geom_interior"] + res["geom_unused"] if isinstance(e, bmesh.types.BMVert) and e.is_valid}
        bmesh.ops.delete(bm, geom=list(junk), context="VERTS")
        bmesh.ops.dissolve_limit(bm, angle_limit=flat, verts=list(bm.verts), edges=list(bm.edges))
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type="OFFSET", segments=1, profile=0.5,
                            affect="EDGES", clamp_overlap=True)
        return self.add(bm, mat, False)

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


# ---------------------------------------------------------------- nature
# Collisions stay those of the first prototype (see IslandGenerator): trunk r 0.225, crown sphere at y 3.4,
# rock sphere r 0.7 at y 0.3, bush sphere r 0.65 at y 0.5. The shapes below are sized to match them.

def trunk(bend, height=3.0):
    m = Model("Trunk", (0, 1.4, 0))
    bx, bz = bend
    path = [(0, -0.25, 0), (0, 0.12, 0), (bx * 0.3, 0.7, bz * 0.3), (bx, 1.6, bz), (bx * 0.4, height, bz * 0.4)]
    m.tube(path, [0.40, 0.29, 0.21, 0.18, 0.13], "Bark")
    for i in range(4):  # roots
        a = i * math.pi / 2 + 0.5
        d = Vector((math.cos(a), 0, math.sin(a)))
        m.tube([d * 0.12 + Vector((0, 0.30, 0)), d * 0.32 + Vector((0, 0.09, 0)), d * 0.56 + Vector((0, -0.10, 0))],
               [0.11, 0.10, 0.04], "Bark", seg=6)
    return m


def tree(name, bend, puffs, tufts):
    t = trunk(bend)
    t.tube([(bend[0] * 0.9, 1.75, bend[1] * 0.9), (0.45, 2.25, 0.15), (0.75, 2.7, 0.25)], [0.09, 0.07, 0.05], "Bark", seg=6)
    crown = Model("Crown", (0, 3.4, 0))
    crown.cloud([(Vector((0, 3.4, 0)) + Vector(c), r) for c, r in puffs], "Leaf", 0.21, 2)
    crown.cloud([(Vector((0, 3.4, 0)) + Vector(c), r) for c, r in tufts], "Leaf2", 0.19, 2)
    export(name, [t, crown])


def trees():
    tree("Tree0", (0.10, 0.05),
         [((0, 0.1, 0), 1.15), ((0.85, -0.25, 0.2), 0.72), ((-0.75, -0.2, 0.45), 0.75), ((-0.15, -0.3, -0.9), 0.70), ((0.3, -0.25, 0.9), 0.62)],
         [((0.25, 0.85, 0.15), 0.62), ((-0.45, 0.62, -0.25), 0.52)])
    tree("Tree1", (-0.14, 0.08),
         [((0, -0.45, 0), 1.0), ((0.6, -0.55, -0.35), 0.72), ((-0.6, -0.5, 0.3), 0.75), ((0, 0.45, 0), 0.92), ((0.1, -0.5, 0.75), 0.6)],
         [((0.05, 1.15, 0), 0.62), ((0.45, 0.35, 0.55), 0.45), ((-0.55, 0.4, -0.35), 0.45)])
    tree("Tree2", (0.18, -0.10),
         [((0, -0.05, 0), 0.95), ((1.0, -0.2, 0.25), 0.72), ((-0.95, -0.15, -0.3), 0.75), ((0.2, -0.2, -1.0), 0.70), ((-0.25, -0.25, 1.0), 0.70)],
         [((0.65, 0.42, 0.1), 0.55), ((-0.5, 0.48, 0.1), 0.62), ((0.05, 0.55, -0.5), 0.5)])


def crystal(m, base, direction, length, r, mat, rng):
    """Six-sided shard growing from `base`."""
    q = Vector(direction).normalized().to_track_quat("Z", "Y")
    pts = []
    turn = rng.random()
    for h, k in ((0, 0.55), (0.62, 1.0)):
        for i in range(6):
            a = (i / 6 + turn) * 2 * math.pi
            pts.append(Vector((math.cos(a) * r * k, math.sin(a) * r * k, h * length)))
    pts.append(Vector((r * 0.15, 0, length)))
    m.hull([Vector(base) + q @ v for v in pts], mat, 0.025)


def crystal_trees():
    for n in range(3):
        rng = random.Random(40 + n)
        t = trunk(((0.12, 0.06), (-0.15, 0.1), (0.05, -0.16))[n], 3.2)
        crown = Model("Crown", (0, 3.4, 0))
        c = Vector((0, 3.05, 0))
        count = (13, 15, 14)[n]
        for i in range(count):
            y = 1 - 1.35 * (i + 0.5) / count
            a = i * math.pi * (3 - math.sqrt(5)) + n
            h = math.sqrt(max(0, 1 - y * y))
            d = Vector((math.cos(a) * h, y + 0.12, math.sin(a) * h))
            tall = (1.0, 1.25, 0.85)[n] if y > 0.5 else (1.0, 0.85, 1.15)[n]
            length = (1.45 + rng.random() * 0.35) * tall
            crystal(crown, c + d * 0.12, d, length, 0.40 + rng.random() * 0.10, "Leaf2" if i % 3 == 0 else "Leaf", rng)
        export(f"CrystalTree{n}", [t, crown])


def boulder(m, c, r, mat, rng, count=17, bevel=0.035):
    pts = []
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        a = i * math.pi * (3 - math.sqrt(5)) + rng.random() * 0.7
        h = math.sqrt(1 - y * y)
        k = 0.86 + rng.random() * 0.24
        pts.append(Vector(c) + Vector((math.cos(a) * h * r[0], max(-0.75, min(0.86, y)) * r[1], math.sin(a) * h * r[2])) * k)
    m.hull(pts, mat, bevel, flat=0.33)


def rocks():
    layouts = [
        [((0, 0.30, 0), (0.76, 0.76, 0.66), "Main"), ((0.58, 0.10, 0.36), (0.28, 0.27, 0.26), "Main2")],
        [((-0.16, 0.30, 0), (0.60, 0.80, 0.60), "Main"), ((0.36, 0.16, 0.14), (0.45, 0.50, 0.46), "Main2"), ((-0.1, 0.05, 0.62), (0.20, 0.20, 0.20), "Main")],
        [((0, 0.18, 0), (0.80, 0.58, 0.68), "Main"), ((-0.12, 0.62, -0.05), (0.48, 0.40, 0.42), "Main2"), ((-0.60, 0.08, 0.36), (0.24, 0.25, 0.22), "Main")],
    ]
    for n, layout in enumerate(layouts):
        rng = random.Random(7 + n)
        m = Model("Rock", (0, 0.3, 0))
        for c, r, mat in layout:
            boulder(m, c, r, mat, rng, 17 if r[0] > 0.4 else 11, 0.04 if r[0] > 0.4 else 0.02)
        export(f"Rock{n}", [m])


def bushes():
    from mathutils.bvhtree import BVHTree
    for n in range(3):
        rng = random.Random(90 + n)
        c = Vector((0, 0.46, 0))
        balls = [(c, 0.44)]
        for i in range(8):
            a = i / 8 * 2 * math.pi + n
            balls.append((c + Vector((math.cos(a) * 0.34, (-0.12, 0.14)[i % 2], math.sin(a) * 0.34)), 0.27 + rng.random() * 0.06))
        balls.append((c + Vector((0.05 * n - 0.05, 0.34, 0.04)), 0.30))
        m = Model("Bush", c)
        m.cloud(balls, "Leaf", 0.095, 2)
        surface = BVHTree.FromPolygons(m.verts, m.faces)
        # Little leaves poking out, then berries sitting on the surface in groups of two or three.
        for i in range(12):
            y = 0.95 - 1.1 * (i + 0.5) / 12
            a = i * 2.4 + n
            d = Vector((math.cos(a) * math.sqrt(1 - y * y), y, math.sin(a) * math.sqrt(1 - y * y)))
            hit = surface.ray_cast(c + d * 3, -d)[0]
            side = d.cross(Vector((0, 1, 0.01))).normalized()
            up = side.cross(d).normalized()
            tip = d * 0.20 + up * 0.13
            pts = [hit - d * 0.05, hit + tip, hit + tip * 0.45 + side * 0.085, hit + tip * 0.45 - side * 0.085, hit + tip * 0.5 + d * 0.02]
            m.hull(pts, "Sprig")
        for i in range(6):
            y = (0.55, 0.05, 0.32)[i % 3]
            a = i / 6 * 2 * math.pi + n * 0.5
            for k in range(3 if i % 2 == 0 else 2):
                b = a + (k - 1) * 0.24
                yy = y + (0.20 if k == 1 else 0)
                d = Vector((math.cos(b) * math.sqrt(1 - yy * yy), yy, math.sin(b) * math.sqrt(1 - yy * yy)))
                p = surface.ray_cast(c + d * 3, -d)[0] + d * 0.035
                r = 0.078 + rng.random() * 0.014
                m.ball(p, r, "Berry", seg=10, rings=7)
                m.ball(p + (d + Vector((0, 0.8, 0))).normalized() * r * 0.86, r * 0.24, "White", seg=6, rings=4)
        export(f"BerryBush{n}", [m])


# ---------------------------------------------------------------- farming
# One mesh per plot and per growth stage (0 sprout, 1 young, 2 tall, 3 ripe): Crop_<crop id><stage>.fbx.

SPOTS = [(x * 0.6, z * 0.6) for x in (-1, 0, 1) for z in (-1, 0, 1)]
SOIL_Y = 0.215


def farm_plot():
    rng = random.Random(3)
    f = Model("Frame", (0, 0.1, 0))
    for s in (-1, 1):
        lo, hi = sorted((s * 0.90, s * 0.98))
        f.box((-0.92, -0.30, lo), (0.92, 0.27, hi), "Wood" if s > 0 else "Wood2", 0.015)
        f.box((lo, -0.30, -0.92), (hi, 0.27, 0.92), "Wood2" if s > 0 else "Wood", 0.015)
        for t in (-1, 1):
            f.box((s * 0.94 - 0.06, -0.30, t * 0.94 - 0.06), (s * 0.94 + 0.06, 0.33, t * 0.94 + 0.06), "WoodDark", 0.02)
    soil = Model("Soil", (0, 0.1, 0))
    soil.box((-0.92, -0.30, -0.92), (0.92, 0.165, 0.92), "Main", 0)  # high enough to hide sloping ground
    for z in (-0.6, 0, 0.6):  # one rounded ridge per row of plants
        xs = [-0.92 + 1.84 * i / 12 for i in range(13)]
        soil.tube([Vector((x, -0.025, z + rng.uniform(-0.012, 0.012))) for x in xs],
                  [rng.uniform(0.243, 0.262) for _ in xs], "Main", seg=16)
    for _ in range(16):  # crumbs in the furrows
        x, z, r = rng.uniform(-0.82, 0.82), rng.choice((-0.3, 0.3)) + rng.uniform(-0.05, 0.05), rng.uniform(0.02, 0.04)
        soil.hull([Vector((x, 0.175, z)) + Vector((a, b * 0.7, c)) * r for a, b, c in
                   ((1, 0, 0), (-1, 0, 0.2), (0, 1, 0), (0, -1, 0), (0.2, 0, 1), (0, 0, -1))], "Main")
    export("FarmPlot", [f, soil])


def blade(m, base, yaw, length, lean, width, mat):
    """Thin bent leaf: two flat closed wedges."""
    out, side = Vector((math.sin(yaw), 0, math.cos(yaw))), Vector((math.cos(yaw), 0, -math.sin(yaw)))
    base = Vector(base)
    mid = base + Vector((0, length * 0.6, 0)) + out * lean * 0.35
    tip = base + Vector((0, length, 0)) + out * lean
    thick = out * width * 0.18
    m.hull([base - side * width * 0.3, base + side * width * 0.3, mid - side * width * 0.5, mid + side * width * 0.5, mid + thick, base + thick], mat)
    m.hull([mid - side * width * 0.5, mid + side * width * 0.5, mid + thick, tip], mat)


def wheat():
    for stage in range(4):
        rng = random.Random(11)
        m = Model("Plants", (0, 0.2, 0))
        for px, pz in SPOTS:
            c = Vector((px + rng.uniform(-0.04, 0.04), SOIL_Y, pz + rng.uniform(-0.03, 0.03)))
            turn = rng.uniform(0, 6.28)
            if stage < 2:
                n, size, width = ((3, 0.15, 0.045), (6, 0.36, 0.055))[stage]
                for i in range(n):
                    a = turn + i * 2.4
                    blade(m, c + Vector((math.sin(a), 0, math.cos(a))) * 0.03 * stage, a, size * rng.uniform(0.8, 1.1),
                          size * rng.uniform(0.25, 0.5), width, "Sprout2" if i % 3 == 0 else "Sprout")
                continue
            ripe = stage == 3
            stem, head = ("Ripe2", "Ripe") if ripe else ("Sprout", "Sprout2")
            for i in range(4):
                a = turn + i * 1.57 + rng.uniform(-0.3, 0.3)
                out = Vector((math.sin(a), 0, math.cos(a)))
                h = (0.50 if ripe else 0.42) * rng.uniform(0.88, 1.1)
                bend = 0.09 if ripe else 0.03
                p0, p1, p2 = c + out * 0.03, c + out * 0.06 + Vector((0, h * 0.6, 0)), c + out * (0.08 + bend * 0.5) + Vector((0, h, 0))
                m.tube([p0, p1, p2], [0.012, 0.011, 0.009], stem, seg=4)
                d = (out * (0.55 if ripe else 0.12) + Vector((0, 1, 0))).normalized()
                k, l = (1.0, 0.25) if ripe else (0.7, 0.17)
                radii = [0.012, 0.042, 0.030, 0.046, 0.032, 0.042, 0.026, 0.028, 0.004]
                m.tube([p2 + d * l * j / 8 - Vector((0, 1, 0)) * (0.05 * (j / 8) ** 2 if ripe else 0) for j in range(9)], [r * k for r in radii], head, seg=6, smooth=False)
                if i % 2 == 0:
                    blade(m, p0, a + 0.8, h * 0.75, 0.17, 0.05, stem if ripe else "Sprout")
        export(f"Crop_wheat{stage}", [m])


def carrot():
    for stage in range(4):
        rng = random.Random(23)
        m = Model("Plants", (0, 0.2, 0))
        for px, pz in SPOTS:
            c = Vector((px + rng.uniform(-0.03, 0.03), SOIL_Y, pz + rng.uniform(-0.03, 0.03)))
            turn = rng.uniform(0, 6.28)
            if stage == 0:
                m.tube([c, c + Vector((0, 0.08, 0))], [0.012, 0.010], "Sprout", seg=5)
                for s in (0, math.pi):
                    d = Vector((math.sin(turn + s), 0.45, math.cos(turn + s)))
                    m.ball(c + Vector((0, 0.085, 0)) + d * 0.045, (0.032, 0.012, 0.058), "Sprout2", rot=(-0.35, turn + s, 0), seg=8, rings=5)
                continue
            top = c.copy()
            if stage == 3:  # the orange shoulder shows above the ground
                r = rng.uniform(0.085, 0.10)
                m.tube([c + Vector((0, y, 0)) for y in (-0.10, 0.02, 0.075, 0.105, 0.110)], [r * 0.8, r, r * 0.86, r * 0.5, r * 0.2], "Ripe", seg=10)
                m.tube([c + Vector((0, y, 0)) for y in (0.028, 0.036, 0.044)], [r * 0.99, r * 1.03, r * 0.96], "Ripe2", seg=10)
                top.y += 0.10
            n, size = ((4, 0.21), (6, 0.36), (6, 0.42))[stage - 1]
            for i in range(n):
                a = turn + i * 2 * math.pi / n + rng.uniform(-0.2, 0.2)
                out, side = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
                l = size * rng.uniform(0.85, 1.1)
                at = lambda t: top + out * l * (0.12 * t + 0.42 * t * t) + Vector((0, l * (1.05 * t - 0.2 * t * t), 0))
                m.tube([at(0), at(0.5), at(0.95)], [0.011, 0.008, 0.004], "Sprout", seg=4)
                for t, w in ((0.4, 0.75), (0.62, 1.0), (0.82, 0.75)):
                    p, along = at(t), (at(t + 0.1) - at(t)).normalized()
                    w *= l * 0.27
                    for s in (-1, 1):
                        e = p + side * s * w + along * w * 0.75
                        mid = (p + e) / 2
                        q = along * w * 0.33
                        m.hull([p, e, mid + q, mid - q, mid + out.cross(side) * -0.008], "Sprout2" if t > 0.6 else "Sprout")
                e = at(0.9)
                along = (at(1.0) - at(0.9)).normalized()
                w = l * 0.09
                m.hull([e, e + along * w * 2.6, e + along * w + side * w, e + along * w - side * w, e + along * w + out * 0.01], "Sprout2")
        export(f"Crop_carrot{stage}", [m])


bpy.ops.wm.read_factory_settings(use_empty=True)
for build in (foundation, wall, doorway, door, ceiling, moumou, picoti, trees, crystal_trees, rocks, bushes, farm_plot, wheat, carrot):
    build()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "SeedverseModels.blend"))
