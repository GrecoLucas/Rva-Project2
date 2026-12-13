"""
Arcane Restoration - procedural low-poly props.

Builds every custom prop with bmesh, colours faces through a shared palette
texture (one material for everything = good batching on the Quest), exports one
FBX per prop into the Unity project and saves the .blend next to this script.

Run (Blender 4.2+):
    blender --background --factory-startup --python ArtSource/build_props.py
Only some props (leaves the other models and the .blend alone):
    blender --background --factory-startup --python ArtSource/build_props.py -- Playground_Swing

Conventions: Blender Z-up, 1 unit = 1 m, the "front" of a prop faces +Y.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import noise
import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
MODELS_DIR = os.path.join(PROJECT, "Assets", "_Project", "Art", "Models")
TEXTURES_DIR = os.path.join(PROJECT, "Assets", "_Project", "Art", "Textures")
BLEND_PATH = os.path.join(HERE, "ArcaneProps.blend")

random.seed(7)

PALETTE = [
    ("white", (0.95, 0.95, 0.93)),
    ("light_grey", (0.78, 0.78, 0.78)),
    ("grey", (0.55, 0.56, 0.58)),
    ("dark_grey", (0.30, 0.31, 0.33)),
    ("black", (0.09, 0.09, 0.10)),
    ("stone", (0.84, 0.80, 0.72)),
    ("stone_dark", (0.64, 0.60, 0.54)),
    ("metal", (0.62, 0.65, 0.70)),
    ("wood", (0.66, 0.45, 0.26)),
    ("wood_dark", (0.44, 0.29, 0.17)),
    ("cardboard", (0.74, 0.56, 0.35)),
    ("cream", (0.96, 0.91, 0.76)),
    ("eco_yellow", (0.99, 0.80, 0.10)),
    ("eco_yellow_dark", (0.85, 0.64, 0.05)),
    ("eco_blue", (0.13, 0.42, 0.86)),
    ("eco_blue_dark", (0.08, 0.30, 0.66)),
    ("eco_green", (0.16, 0.62, 0.27)),
    ("eco_green_dark", (0.10, 0.46, 0.19)),
    ("eco_brown", (0.50, 0.32, 0.17)),
    ("eco_brown_dark", (0.36, 0.22, 0.11)),
    ("eco_grey", (0.42, 0.44, 0.47)),
    ("eco_grey_dark", (0.28, 0.30, 0.33)),
    ("red", (0.86, 0.16, 0.16)),
    ("orange", (0.96, 0.56, 0.16)),
    ("banana", (0.99, 0.86, 0.26)),
    ("banana_tip", (0.36, 0.25, 0.10)),
    ("leaf_green", (0.32, 0.66, 0.26)),
    ("glass_green", (0.27, 0.66, 0.37)),
    ("glass_clear", (0.76, 0.89, 0.92)),
    ("plastic_blue", (0.56, 0.80, 0.96)),
    ("water_murky", (0.33, 0.36, 0.24)),
    ("water_clean", (0.24, 0.60, 0.78)),
    ("awning_red", (0.82, 0.22, 0.20)),
    ("sign_blue", (0.10, 0.32, 0.72)),
    ("play_red", (0.90, 0.26, 0.22)),
    ("play_yellow", (0.99, 0.78, 0.18)),
    ("play_blue", (0.20, 0.52, 0.90)),
    ("crystal", (0.62, 0.86, 1.00)),
    ("plastic_light", (0.74, 0.90, 0.98)),
    ("glass_dark", (0.10, 0.34, 0.18)),
    ("glass_shine", (0.52, 0.82, 0.58)),
    ("paper", (0.90, 0.88, 0.81)),
    ("paper_shade", (0.76, 0.74, 0.68)),
    ("ink", (0.22, 0.22, 0.24)),
    ("banana_inner", (1.00, 0.95, 0.74)),
    ("apple_flesh", (0.98, 0.92, 0.70)),
    ("apple_dark", (0.66, 0.10, 0.12)),
    ("cardboard_dark", (0.55, 0.39, 0.23)),
    ("tape", (0.86, 0.74, 0.52)),
    ("bag_shine", (0.21, 0.22, 0.25)),
    ("gold", (0.88, 0.70, 0.30)),
    ("coffee", (0.62, 0.43, 0.25)),
]
INDEX = {name: i for i, (name, _) in enumerate(PALETTE)}
CELLS = 8
CELL_PX = 4
TEX_SIZE = CELLS * CELL_PX


def palette_uv(name):
    i = INDEX[name]
    cx, cy = i % CELLS, i // CELLS
    return ((cx + 0.5) / CELLS, (cy + 0.5) / CELLS)


def build_palette_image():
    img = bpy.data.images.new("ArcanePalette", TEX_SIZE, TEX_SIZE, alpha=False)
    px = [0.0] * (TEX_SIZE * TEX_SIZE * 4)
    for i, (_, rgb) in enumerate(PALETTE):
        cx, cy = i % CELLS, i // CELLS
        for y in range(cy * CELL_PX, (cy + 1) * CELL_PX):
            for x in range(cx * CELL_PX, (cx + 1) * CELL_PX):
                o = (y * TEX_SIZE + x) * 4
                px[o:o + 4] = [rgb[0], rgb[1], rgb[2], 1.0]
    img.pixels = px
    os.makedirs(TEXTURES_DIR, exist_ok=True)
    img.filepath_raw = os.path.join(TEXTURES_DIR, "ArcanePalette.png")
    img.file_format = "PNG"
    img.save()
    return img


def build_palette_material(img):
    mat = bpy.data.materials.new("ArcanePalette")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    return mat


class MeshBuilder:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.colours = []
        self.smooth_angle = None  # Degrees: edges sharper than this stay hard. None: everything is flat.

    def _assign(self, verts, colour):
        if colour not in INDEX:
            raise KeyError(colour)
        if colour not in self.colours:
            self.colours.append(colour)
        idx = self.colours.index(colour)
        faces = {f for v in verts for f in v.link_faces}
        for f in faces:
            f.material_index = idx
        return verts

    @staticmethod
    def _matrix(center, rot=(0, 0, 0), scale=(1, 1, 1)):
        return (Matrix.Translation(Vector(center))
                @ Euler(rot).to_matrix().to_4x4()
                @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0)))

    def box(self, center, size, colour, rot=(0, 0, 0)):
        r = bmesh.ops.create_cube(self.bm, size=1.0, matrix=self._matrix(center, rot, size))
        return self._assign(r["verts"], colour)

    def cyl(self, center, r1, r2, depth, colour, seg=12, rot=(0, 0, 0)):
        r = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=seg,
                                  radius1=r1, radius2=r2, depth=depth,
                                  matrix=self._matrix(center, rot))
        return self._assign(r["verts"], colour)

    def sphere(self, center, radius, colour, subdiv=1, scale=(1, 1, 1), jitter=0.0):
        r = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=radius,
                                       matrix=self._matrix(center, (0, 0, 0), scale))
        if jitter:
            for v in r["verts"]:
                v.co += Vector((random.uniform(-jitter, jitter),
                                random.uniform(-jitter, jitter),
                                random.uniform(-jitter, jitter)))
        return self._assign(r["verts"], colour)

    def tube(self, z, r_in, r_out, height, colour, seg=24):
        """Ring with walls and top/bottom (a basin wall)."""
        rings = []
        for (rad, zz) in ((r_out, z), (r_out, z + height), (r_in, z + height), (r_in, z)):
            ring = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                ring.append(self.bm.verts.new((math.cos(a) * rad, math.sin(a) * rad, zz)))
            rings.append(ring)
        new_verts = [v for ring in rings for v in ring]
        for k in range(4):
            ra, rb = rings[k], rings[(k + 1) % 4]
            for i in range(seg):
                j = (i + 1) % seg
                self.bm.faces.new((ra[i], ra[j], rb[j], rb[i]))
        return self._assign(new_verts, colour)

    def bar(self, start, end, radius, colour, seg=8):
        """A round bar between two points."""
        start, end = Vector(start), Vector(end)
        way = end - start
        rot = way.to_track_quat("Z", "Y").to_euler()
        return self.cyl((start + end) / 2, radius, radius, way.length, colour, seg=seg, rot=tuple(rot))

    def ribbon(self, path, x0, x1, low, high, colour):
        """A solid strip along a path of (y, z) points, from x0 to x1, between z + low and z + high."""
        rings = [[self.bm.verts.new((x, y, z + dz)) for x, dz in ((x0, low), (x1, low), (x1, high), (x0, high))]
                 for y, z in path]
        for ra, rb in zip(rings, rings[1:]):
            for i in range(4):
                j = (i + 1) % 4
                self.bm.faces.new((ra[i], ra[j], rb[j], rb[i]))
        self.bm.faces.new(rings[0])
        self.bm.faces.new(rings[-1])
        return self._assign([v for ring in rings for v in ring], colour)

    def plate(self, outline, y0, y1, colour):
        """A flat plate facing y, with an outline of (x, z) points."""
        front = [self.bm.verts.new((x, y1, z)) for x, z in outline]
        back = [self.bm.verts.new((x, y0, z)) for x, z in outline]
        self.bm.faces.new(front)
        self.bm.faces.new(back)
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            self.bm.faces.new((front[i], front[j], back[j], back[i]))
        return self._assign(front + back, colour)

    def faces(self, items):
        """Makes faces from (verts, colour) pairs."""
        for verts, colour in items:
            if colour not in INDEX:
                raise KeyError(colour)
            if colour not in self.colours:
                self.colours.append(colour)
            self.bm.faces.new(verts).material_index = self.colours.index(colour)

    def lathe(self, profile, colours, seg=16, shape=None, matrix=None):
        """
        A turned shape. The profile is a list of (radius, z) points from bottom to top, and colours has one entry for each
        band between two points: a name, or a function of the segment index. shape(angle, z) multiplies the radius, for
        dents. A radius of 0 closes the shape.
        """
        matrix = matrix or Matrix.Identity(4)
        rings = []
        for r, z in profile:
            if r == 0:
                rings.append([self.bm.verts.new(matrix @ Vector((0, 0, z)))])
                continue
            ring = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                k = r * (shape(a, z) if shape else 1.0)
                ring.append(self.bm.verts.new(matrix @ Vector((math.cos(a) * k, math.sin(a) * k, z))))
            rings.append(ring)
        items = []
        for k, (ra, rb) in enumerate(zip(rings, rings[1:])):
            colour = colours[k]
            for i in range(seg):
                j = (i + 1) % seg
                quad = [ra[i % len(ra)], ra[j % len(ra)], rb[j % len(rb)], rb[i % len(rb)]]
                verts = [v for n, v in enumerate(quad) if v not in quad[:n]]
                if len(verts) > 2:
                    items.append((verts, colour(i) if callable(colour) else colour))
        self.faces(items)

    def pipe(self, path, radii, colour, seg=6):
        """A closed tube through the points of a path."""
        path = [Vector(p) for p in path]
        rings = []
        side = None
        for n, p in enumerate(path):
            way = (path[min(n + 1, len(path) - 1)] - path[max(n - 1, 0)]).normalized()
            if side is None:
                side = way.orthogonal().normalized()
            side = (side - way * side.dot(way)).normalized()
            up = way.cross(side)
            r = radii[n] if isinstance(radii, (list, tuple)) else radii
            rings.append([self.bm.verts.new(p + (side * math.cos(2 * math.pi * i / seg)
                                                 + up * math.sin(2 * math.pi * i / seg)) * r) for i in range(seg)])
        items = [(rings[0], colour), (rings[-1], colour)]
        for ra, rb in zip(rings, rings[1:]):
            items += [([ra[i], ra[(i + 1) % seg], rb[(i + 1) % seg], rb[i]], colour) for i in range(seg)]
        self.faces(items)

    def crumple(self, center, scale, amount, freq, colour, crease, seed, subdiv=3, shape=None):
        """A crumpled ball: sharp folds from ridged noise, with the deepest faces in the crease colour."""
        r = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=1.0)
        offset = Vector((seed * 7.3, seed * 3.1, seed * 5.7))
        depth = {}
        for v in r["verts"]:
            way = v.co.normalized()
            fold = 1.0 - abs(noise.noise(way * freq + offset)) * 2.0
            fold = fold * 0.7 + (noise.noise(way * freq * 2.1 - offset) * 0.5 + 0.5) * 0.3
            depth[v] = fold
            k = 1.0 - amount * (1.0 - fold)
            co = Vector((way.x * scale[0], way.y * scale[1], way.z * scale[2])) * k
            v.co = Vector(center) + (shape(co, way) if shape else co)
        self._assign(r["verts"], colour)
        if crease not in self.colours:
            self.colours.append(crease)
        limit = sorted(depth.values())[len(depth) // 3]
        for f in {f for v in r["verts"] for f in v.link_faces}:
            if sum(depth[v] for v in f.verts) / len(f.verts) < limit:
                f.material_index = self.colours.index(crease)
        return r["verts"]

    def build(self, palette_mat, origin="base"):
        bm = self.bm
        bm.normal_update()
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        uv = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            u, v = palette_uv(self.colours[f.material_index])
            for loop in f.loops:
                loop[uv].uv = (u, v)
            f.material_index = 0
            f.smooth = self.smooth_angle is not None
        xs = [v.co.x for v in bm.verts]
        ys = [v.co.y for v in bm.verts]
        zs = [v.co.z for v in bm.verts]
        cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
        cz = min(zs) if origin == "base" else (min(zs) + max(zs)) / 2
        if origin != "keep":
            bmesh.ops.translate(bm, verts=bm.verts, vec=(-cx, -cy, -cz))
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        if self.smooth_angle is not None:
            mesh.set_sharp_from_angle(angle=math.radians(self.smooth_angle))
        mesh.materials.append(palette_mat)
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def ecoponto(colour):
    """Portuguese ecoponto container. Intake hole on the front (+Y)."""
    b = MeshBuilder(f"Ecoponto_{colour.split('_')[1].capitalize()}")
    dark = colour + "_dark"
    b.box((0, 0, 0.05), (1.32, 1.32, 0.10), "dark_grey")
    b.cyl((0, 0, 0.85), 0.86, 0.79, 1.50, colour, seg=4, rot=(0, 0, math.radians(45)))
    b.cyl((0, 0, 1.70), 0.80, 0.58, 0.20, dark, seg=4, rot=(0, 0, math.radians(45)))
    b.cyl((0, 0.565, 1.22), 0.22, 0.22, 0.03, "dark_grey", seg=12, rot=(math.radians(90), 0, 0))
    b.cyl((0, 0.585, 1.22), 0.17, 0.17, 0.03, "black", seg=12, rot=(math.radians(90), 0, 0))
    b.box((0, 0.585, 0.72), (0.56, 0.02, 0.30), "white")
    b.box((0, 0.597, 0.80), (0.46, 0.01, 0.05), dark)
    return b


def dent(angle, height, depth, width=0.9, tall=0.03):
    """A dent for lathe(): how much the radius shrinks around one spot."""
    def shape(a, z):
        d = math.atan2(math.sin(a - angle), math.cos(a - angle)) / width
        return 1.0 - depth * math.exp(-d * d - ((z - height) / tall) ** 2)
    return shape


def garbage_bag(b, center, size, seed, drawstring=True):
    """A full bag, with pleats that run into a tied neck."""
    off = Vector((seed * 3.7, seed * 1.9, 0))
    seg = 24

    def shape(a, z):
        lumps = noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, z * 2.4)) + off) * 0.17
        pleat = (0.5 + 0.5 * math.cos(a * 12)) * 0.16 * max(0.0, min(1.0, (z - 0.45) / 0.5))
        return 1.0 + lumps - pleat

    profile = [(0, 0.02), (0.55, 0.0), (0.86, 0.10), (0.98, 0.28), (1.0, 0.48), (0.94, 0.70), (0.78, 0.92),
               (0.52, 1.10), (0.26, 1.22), (0.13, 1.30), (0.12, 1.34), (0.24, 1.46), (0.30, 1.52), (0.10, 1.44), (0, 1.40)]

    def stripe(i):
        return "bag_shine" if i % 8 in (2, 3) else "black"

    colours = ["black", "black", "black", "black", stripe, stripe, stripe, stripe, stripe,
               "black", "black", "black", "black", "black"]
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((size, size * 0.97, size, 1.0))
    b.lathe(profile, colours, seg=seg, shape=shape, matrix=m)
    if drawstring:
        ring = [m @ Vector((math.cos(t) * 0.15, math.sin(t) * 0.15, 1.32)) for t in
                (2 * math.pi * k / 10 for k in range(11))]
        b.pipe(ring, 0.028 * size, "eco_yellow", seg=5)
        for side in (-1, 1):
            b.pipe([m @ Vector(q) for q in ((0.14, 0, 1.32), (0.30, side * 0.14, 1.36), (0.42, side * 0.20, 1.22),
                                             (0.46, side * 0.18, 1.04))], 0.024 * size, "eco_yellow", seg=5)


def open_box(b, center, size, turn=0.0, seed=0):
    """An open cardboard box with four loose flaps, tape and arrows."""
    w, d, h = size
    t = 0.010
    first = len(b.bm.verts)
    b.box((0, 0, t / 2), (w, d, t), "cardboard_dark")
    for side in (-1, 1):
        b.box((0, side * (d / 2 - t / 2), h / 2), (w, t, h), "cardboard")
        b.box((side * (w / 2 - t / 2), 0, h / 2), (t, d - 2 * t, h), "cardboard")
        # The inside is in shadow.
        b.box((0, side * (d / 2 - t - 0.001), h / 2), (w - 2 * t, 0.002, h - 0.01), "cardboard_dark")
        b.box((side * (w / 2 - t - 0.001), 0, h / 2), (0.002, d - 2 * t, h - 0.01), "cardboard_dark")
        # Flaps: the long ones hang outwards, the short ones stand up at different angles.
        a = math.radians(38 if side > 0 else 14)
        n = d * 0.27
        b.box((0, side * (d / 2 + math.cos(a) * n / 2), h + math.sin(a) * n / 2), (w - 0.01, n, 0.007), "cardboard",
              rot=(side * a, 0, 0))
        a = math.radians(68 if side > 0 else 120)
        n = w * 0.22
        b.box((side * (w / 2 + math.cos(a) * n / 2), 0, h + math.sin(a) * n / 2), (n, d - 0.03, 0.007), "cardboard",
              rot=(0, -side * a, 0))
    # Tape over the bottom seam, a label, and two "this way up" arrows.
    for side in (-1, 1):
        b.box((side * w / 2, 0, h * 0.22), (0.003, 0.055, h * 0.44), "tape")
    y = d / 2
    b.box((-w * 0.22, y, h * 0.50), (w * 0.34, 0.003, h * 0.40), "white")
    for k in range(3):
        b.box((-w * 0.22 - (0.02 if k == 2 else 0), y + 0.001, h * (0.60 - k * 0.09)),
              (w * (0.26 if k < 2 else 0.17), 0.003, h * 0.035), "ink")
    for x in (w * 0.16, w * 0.32):
        b.box((x, y, h * 0.42), (w * 0.035, 0.003, h * 0.28), "cardboard_dark")
        b.plate([(x - w * 0.055, h * 0.55), (x + w * 0.055, h * 0.55), (x, h * 0.72)], y, y + 0.0015, "cardboard_dark")
    move = Matrix.Translation(Vector(center)) @ Matrix.Rotation(turn, 4, "Z")
    for v in list(b.bm.verts)[first:]:
        v.co = move @ v.co


def trash_items():
    items = []

    # A crushed water bottle: ribs, a wrapped label, a neck ring and a screw cap.
    b = MeshBuilder("Trash_PlasticBottle")
    b.smooth_angle = 40
    profile = [(0, 0.012), (0.030, 0.0), (0.045, 0.005), (0.050, 0.022), (0.050, 0.050), (0.045, 0.057), (0.050, 0.064),
               (0.050, 0.082), (0.045, 0.089), (0.050, 0.096), (0.0515, 0.098), (0.0515, 0.112), (0.0515, 0.150),
               (0.0515, 0.164), (0.050, 0.166), (0.050, 0.180), (0.045, 0.187), (0.050, 0.194), (0.048, 0.214),
               (0.038, 0.240), (0.022, 0.262), (0.0165, 0.272), (0.0165, 0.278), (0.0215, 0.279), (0.0215, 0.283),
               (0.0165, 0.284), (0.0165, 0.287), (0.0195, 0.288), (0.0195, 0.306), (0.0165, 0.310), (0, 0.310)]

    def water(i):
        return "plastic_light" if i % 8 in (1, 2) else "plastic_blue"

    colours = [water] * 10 + ["eco_blue", lambda i: "white" if i % 9 < 6 else "eco_blue", "eco_blue"] + [water] * 7 \
        + ["plastic_blue", "plastic_light", "plastic_light", "plastic_light", "plastic_blue", "plastic_blue"] + ["eco_blue"] * 4
    b.lathe(profile, colours, seg=18, shape=dent(0.6, 0.125, 0.30))
    items.append(b)

    # A dented drink can with an open tab.
    b = MeshBuilder("Trash_Can")
    b.smooth_angle = 40
    profile = [(0, 0.010), (0.030, 0.008), (0.034, 0.0), (0.038, 0.003), (0.046, 0.018)] \
        + [(0.046, 0.018 + 0.136 * k / 8) for k in range(1, 9)] \
        + [(0.040, 0.170), (0.0415, 0.174), (0.0405, 0.179), (0.0375, 0.179), (0.036, 0.172), (0, 0.172)]

    def wave(k):
        return lambda i: "white" if (i + k) % 9 in (0, 1, 2) else "apple_dark" if (i + k) % 9 == 3 else "red"

    colours = ["metal", "metal", "light_grey", "metal"] + ["apple_dark"] + [wave(k) for k in range(6)] + ["apple_dark"] \
        + ["light_grey", "light_grey", "white", "metal", "metal", "light_grey"]
    b.lathe(profile, colours, seg=18, shape=dent(3.6, 0.085, 0.24, width=0.7, tall=0.035))
    b.cyl((0.016, 0, 0.1725), 0.011, 0.011, 0.002, "black", seg=10)
    b.box((-0.006, 0, 0.176), (0.026, 0.015, 0.002), "light_grey", rot=(0, math.radians(14), 0))
    items.append(b)

    # A thin shopping bag, half collapsed, with its two handles up.
    b = MeshBuilder("Trash_PlasticBag")
    b.smooth_angle = 28

    def slump(co, way):
        k = 1.0 - 0.30 * max(0.0, way.z)
        return Vector((co.x * k, co.y * k, max(co.z, -0.058)))

    b.crumple((0, 0, 0), (0.155, 0.125, 0.085), 0.34, 1.9, "white", "light_grey", 4, shape=slump)
    for side in (-1, 1):
        b.pipe([(-0.055, side * 0.028, 0.050), (-0.052, side * 0.040, 0.095), (-0.026, side * 0.052, 0.124),
                (0.012, side * 0.054, 0.126), (0.040, side * 0.044, 0.098), (0.048, side * 0.030, 0.050)],
               [0.014, 0.009, 0.007, 0.007, 0.009, 0.014], "white", seg=5)
    items.append(b)

    # A folded newspaper, slightly curled, with a headline, a photo and columns.
    b = MeshBuilder("Trash_Newspaper")

    def curl(y, level):
        return level + 0.10 * max(0.0, y - 0.02) ** 1.5 + 0.12 * max(0.0, -y - 0.09) ** 1.5

    def sheet(y0, y1, x0, x1, level, thick, colour, steps=8):
        b.ribbon([(y0 + (y1 - y0) * k / steps, curl(y0 + (y1 - y0) * k / steps, level)) for k in range(steps + 1)],
                 x0, x1, 0.0, thick, colour)

    for k in range(5):
        shift = (0.0, 0.006, -0.004, 0.003, 0.0)[k]
        sheet(-0.138, 0.134 - 0.004 * k, -0.182 + shift, 0.182 + shift, k * 0.0062, 0.0046,
              "paper" if k % 2 == 0 else "paper_shade")
    b.bar((-0.181, -0.138, 0.0146), (0.181, -0.138, 0.0146), 0.0146, "paper_shade", seg=8)
    top = 4 * 0.0062 + 0.0044
    sheet(0.086, 0.114, -0.150, 0.150, top, 0.0012, "ink", 2)
    sheet(0.074, 0.078, -0.168, 0.168, top, 0.0012, "ink", 1)
    sheet(-0.040, 0.060, -0.168, -0.010, top, 0.0012, "eco_grey", 3)
    sheet(-0.030, 0.000, -0.150, -0.030, top + 0.0004, 0.0012, "leaf_green", 1)
    b.cyl((-0.052, 0.036, curl(0.036, top) + 0.0014), 0.012, 0.012, 0.0010, "eco_yellow", seg=8)
    for k in range(6):
        y = 0.052 - k * 0.018
        sheet(y - 0.007, y, 0.010, 0.168 - (0.04 if k == 5 else 0), top, 0.0010, "stone_dark", 1)
    for x0, x1 in ((-0.168, -0.066), (-0.050, 0.052), (0.068, 0.168)):
        for k in range(3):
            y = -0.062 - k * 0.018
            sheet(y - 0.007, y, x0, x1 - (0.03 if k == 2 else 0), top, 0.0010, "stone_dark", 1)
    items.append(b)

    b = MeshBuilder("Trash_CardboardBox")
    open_box(b, (0, 0, 0), (0.42, 0.34, 0.29))
    items.append(b)

    # A green wine bottle: streaks of light on the glass, a paper label and gold foil.
    b = MeshBuilder("Trash_GlassBottle")
    b.smooth_angle = 40

    def glass(i):
        return "glass_shine" if i in (3, 4) else "glass_green" if i in (2, 5, 12) else "glass_dark"

    profile = [(0, 0.020), (0.028, 0.004), (0.036, 0.0), (0.045, 0.006), (0.045, 0.060), (0.0462, 0.061), (0.0462, 0.074),
               (0.0462, 0.132), (0.0462, 0.145), (0.045, 0.146), (0.045, 0.215), (0.042, 0.238), (0.030, 0.262),
               (0.019, 0.282), (0.0165, 0.300), (0.0180, 0.301), (0.0175, 0.365), (0.0165, 0.366), (0.0200, 0.368),
               (0.0200, 0.380), (0.0170, 0.385), (0.0120, 0.385), (0.0115, 0.350), (0, 0.350)]
    colours = [glass] * 5 + ["gold", lambda i: "eco_green_dark" if i % 16 in (2, 3, 4, 5) else "cream", "gold"] + [glass] * 6 \
        + ["gold", "gold", "gold"] + [glass] * 4 + ["black", "black"]
    b.lathe(profile, colours, seg=16)
    items.append(b)

    # A jam jar with leftovers, a fruit label and a metal lid.
    b = MeshBuilder("Trash_GlassJar")
    b.smooth_angle = 40

    def clear(i):
        return "white" if i in (4, 5) else "glass_clear"

    profile = [(0, 0.006), (0.046, 0.003), (0.052, 0.0), (0.059, 0.008), (0.060, 0.024), (0.060, 0.034), (0.0612, 0.035),
               (0.0612, 0.084), (0.060, 0.085), (0.060, 0.100), (0.054, 0.113), (0.050, 0.118), (0.050, 0.123), (0, 0.123)]
    colours = ["red", "red", "red", "red", lambda i: "red" if i % 5 else "apple_dark", clear, "cream", clear, clear, clear,
               clear, clear, clear]
    b.lathe(profile, colours, seg=20)
    for a in (0.0, math.pi):
        turn = Matrix.Rotation(a, 4, "Z")
        for (dx, dz, r, colour) in ((-0.008, 0.056, 0.011, "red"), (0.010, 0.054, 0.010, "apple_dark"), (0.002, 0.071, 0.006, "leaf_green")):
            at = turn @ Vector((dx, 0.0605, dz))
            b.cyl(at, r, r, 0.004, colour, seg=8, rot=(math.radians(90), 0, a))
    lid = Matrix.Translation((0.002, 0, 0.126)) @ Matrix.Rotation(math.radians(4), 4, "Y")
    b.lathe([(0, 0.0), (0.055, 0.0), (0.057, 0.003), (0.057, 0.017), (0.054, 0.021), (0.048, 0.021), (0.046, 0.019), (0, 0.019)],
            ["light_grey", "red", lambda i: "red" if i % 2 else "apple_dark", "red", "white", "red", "red"], seg=24, matrix=lid)
    items.append(b)

    # A banana peel: four strips that fall open around the stem, yellow outside and cream inside.
    b = MeshBuilder("Trash_BananaPeel")
    b.smooth_angle = 50
    for k, (length, turn) in enumerate(((0.175, 0.1), (0.150, 1.75), (0.180, 3.2), (0.140, 4.75))):
        steps = 8
        top, under = [], []
        for n in range(steps + 1):
            t = n / steps
            r = 0.012 + length * math.sin(t * 1.35) / math.sin(1.35)
            z = 0.052 * (1 - t) ** 1.6 + 0.018 * math.sin(t * math.pi) + 0.030 * max(0.0, t - 0.72) / 0.28 * (k % 2)
            half = 0.030 * math.sin(math.pi * (0.16 + 0.80 * t)) + 0.002
            a = turn + 0.25 * t * (1 if k % 2 else -1)
            for row, down in ((top, 0.0), (under, 0.005)):
                row.append([b.bm.verts.new((math.cos(a) * r - math.sin(a) * half * u, math.sin(a) * r + math.cos(a) * half * u,
                                            z - abs(u) * 0.010 - down)) for u in (-1, 0, 1)])
        skin = []
        for n in range(steps):
            spot = "banana_tip" if n == steps - 1 else "eco_yellow_dark" if (n * 3 + k) % 7 == 2 else "banana"
            for u in range(2):
                skin.append(([top[n][u], top[n][u + 1], top[n + 1][u + 1], top[n + 1][u]], spot if u else "banana" if n < steps - 1 else spot))
                skin.append(([under[n][u], under[n][u + 1], under[n + 1][u + 1], under[n + 1][u]], "banana_inner"))
            for u in (0, 2):
                skin.append(([top[n][u], top[n + 1][u], under[n + 1][u], under[n][u]], "banana_inner"))
        for n in (0, steps):
            skin.append(([top[n][0], top[n][1], top[n][2], under[n][2], under[n][1], under[n][0]], "banana_tip" if n else "banana"))
        b.faces(skin)
    b.pipe([(0, 0, 0.030), (0, 0, 0.058), (0.004, 0, 0.078), (0.012, 0, 0.100)], [0.024, 0.017, 0.009, 0.008], "banana", seg=8)
    b.pipe([(0.0115, 0, 0.098), (0.016, 0, 0.109)], [0.0085, 0.0095], "banana_tip", seg=8)
    items.append(b)

    # An eaten apple: bites around the core, two seeds, a stem and a leaf.
    b = MeshBuilder("Trash_AppleCore")
    b.smooth_angle = 45

    def bites(a, z):
        middle = math.exp(-((z - 0.062) / 0.026) ** 2)
        return 1.0 - middle * 0.24 * abs(math.sin(a * 2.5 + z * 18))

    profile = [(0, 0.010), (0.014, 0.004), (0.026, 0.0), (0.040, 0.010), (0.045, 0.024), (0.041, 0.034), (0.030, 0.044), (0.023, 0.058),
               (0.023, 0.070), (0.031, 0.082), (0.043, 0.092), (0.045, 0.104), (0.039, 0.118), (0.025, 0.125), (0.010, 0.118), (0, 0.112)]

    colours = ["apple_dark"] + ["red"] * 4 + ["apple_flesh"] * 5 + ["red"] * 4 + ["apple_dark"]
    b.lathe(profile, colours, seg=20, shape=bites)
    for a in (0.5, 2.6, 4.4):
        b.sphere((math.cos(a) * 0.0195, math.sin(a) * 0.0195, 0.064), 0.0055, "wood_dark", subdiv=1, scale=(0.8, 0.8, 1.6))
    b.pipe([(0, 0, 0.110), (0.001, 0, 0.130), (0.006, 0, 0.150), (0.013, 0, 0.162)], [0.003, 0.0026, 0.0026, 0.0034], "wood_dark", seg=6)
    leaf = [b.bm.verts.new(q) for q in ((0.004, 0, 0.142), (-0.008, 0.012, 0.150), (-0.030, 0.006, 0.147), (-0.010, -0.011, 0.146))]
    low = [b.bm.verts.new(v.co - Vector((0, 0, 0.0015))) for v in leaf]
    b.faces([(leaf, "leaf_green"), (low, "leaf_green")]
            + [([leaf[k], leaf[(k + 1) % 4], low[(k + 1) % 4], low[k]], "leaf_green") for k in range(4)])
    items.append(b)

    # A stubbed-out cigarette: cork filter, a gold ring, wrinkled paper and ash.
    b = MeshBuilder("Trash_CigaretteButt")
    b.smooth_angle = 40
    along = Matrix.Rotation(math.radians(90), 4, "Y")

    def wrinkle(a, z):
        return 1.0 + (0.10 * math.sin(a * 2 + z * 420) if z > 0.018 else 0.0)

    b.lathe([(0, -0.044), (0.0115, -0.044), (0.013, -0.042), (0.013, -0.024), (0.013, -0.006), (0.013, 0.006), (0.0133, 0.0065), (0.0133, 0.010),
             (0.0128, 0.0105), (0.0125, 0.020), (0.0125, 0.028), (0.0122, 0.035), (0.0118, 0.039), (0.0105, 0.043), (0.006, 0.048), (0, 0.049)],
            ["cream", "cream", lambda i: "orange" if i % 4 else "coffee", lambda i: "orange" if (i + 2) % 4 else "coffee", "orange", "gold", "gold", "gold",
             "white", "white", "white", lambda i: "coffee" if i % 3 else "black", "black", "dark_grey", "grey"],
            seg=12, shape=wrinkle, matrix=along)
    items.append(b)

    # A used napkin, crumpled, with a coffee stain.
    b = MeshBuilder("Trash_Napkin")
    verts = b.crumple((0, 0, 0), (0.086, 0.074, 0.054), 0.42, 2.3, "white", "paper_shade", 9)
    if "coffee" not in b.colours:
        b.colours.append("coffee")
    for f in {f for v in verts for f in v.link_faces}:
        if (f.calc_center_median() - Vector((0.035, 0.02, 0.045))).length < 0.030:
            f.material_index = b.colours.index("coffee")
    items.append(b)

    b = MeshBuilder("Trash_GarbageBag")
    b.smooth_angle = 50
    garbage_bag(b, (0, 0, 0), 0.285 * 1.65, 2)
    for v in b.bm.verts:
        v.co.x *= 0.60
        v.co.y *= 0.62
    items.append(b)

    return items


def fountain():
    stone = MeshBuilder("Fountain")
    stone.tube(0.0, 2.0, 2.3, 0.55, "stone", seg=24)
    stone.tube(0.55, 1.95, 2.42, 0.08, "stone_dark", seg=24)
    stone.cyl((0, 0, 0.05), 2.0, 2.0, 0.10, "stone_dark", seg=24)
    stone.cyl((0, 0, 0.70), 0.30, 0.26, 1.40, "stone", seg=12)
    stone.cyl((0, 0, 1.45), 0.25, 0.90, 0.30, "stone", seg=16)
    stone.tube(1.55, 0.80, 0.95, 0.10, "stone_dark", seg=16)
    stone.cyl((0, 0, 1.80), 0.10, 0.08, 0.40, "stone_dark", seg=8)
    stone.sphere((0, 0, 2.05), 0.14, "stone", subdiv=1)
    water = MeshBuilder("Fountain_Water")
    water.cyl((0, 0, 0.42), 1.99, 1.99, 0.02, "water_murky", seg=24)
    water.cyl((0, 0, 1.58), 0.80, 0.80, 0.02, "water_murky", seg=16)
    return stone, water


def canal_segment():
    """8 x 8 m tile: walkways on both sides, railings, a 5 m wide channel."""
    c = MeshBuilder("Canal_Segment")
    for s in (-1, 1):
        c.box((0, s * 3.4, -0.02), (8.0, 1.2, 0.36), "stone")
        c.box((0, s * 2.65, 0.10), (8.0, 0.30, 0.12), "stone_dark")
        c.box((0, s * 2.65, -0.62), (8.0, 0.30, 1.32), "stone_dark")
        for x in (-3.0, -1.0, 1.0, 3.0):
            c.cyl((x, s * 2.95, 0.66), 0.03, 0.03, 1.0, "metal", seg=6)
        c.box((0, s * 2.95, 1.16), (8.0, 0.05, 0.05), "metal")
        c.box((0, s * 2.95, 0.66), (8.0, 0.03, 0.03), "metal")
    c.box((0, 0, -1.30), (8.0, 5.0, 0.20), "dark_grey")
    water = MeshBuilder("Canal_Water")
    water.box((0, 0, -0.55), (8.0, 5.0, 0.02), "water_murky")
    return c, water


def market_stall():
    # Customers stand on the +y side. HolidayLightArt hangs lights on the awning's edges and CockroachManager uses
    # the counter, so update them if those move.
    b = MeshBuilder("Market_Stall")

    # Counter: a planked front between a dark foot and a dark top.
    b.box((0, 0.395, 0.06), (2.86, 0.70, 0.12), "wood_dark")
    b.box((0, 0.385, 0.53), (2.90, 0.76, 0.84), "wood_dark")
    for k in range(8):
        b.box((-1.2775 + k * 0.365, 0.78, 0.53), (0.345, 0.03, 0.82), "wood")
    b.box((0, 0.395, 0.98), (3.06, 0.90, 0.06), "wood_dark")

    # Frame: every post ends at the awning, on a rail.
    def roof(y):
        return 2.53 - 0.206 * y

    for x in (-1.48, 1.48):
        for y in (-0.92, 0.92):
            b.box((x, y, roof(y) / 2), (0.08, 0.08, roof(y)), "wood_dark")
        b.ribbon([(-1.0, roof(-1.0)), (1.0, roof(1.0))], x - 0.03, x + 0.03, -0.07, 0.0, "wood_dark")
    for y in (-0.92, 0.0, 0.92):
        b.box((0, y, roof(y) - 0.035), (2.96, 0.06, 0.07), "wood_dark")

    # Striped awning with a scalloped edge on the customers' side.
    stripes, width = 8, 3.1 / 8
    for k in range(stripes):
        x0 = -1.55 + k * width
        colour = "awning_red" if k % 2 == 0 else "white"
        b.ribbon([(-1.05, roof(-1.05)), (1.05, roof(1.05))], x0, x0 + width, 0.0, 0.035, colour)
        top, mid = roof(1.05) + 0.035, roof(1.05) - 0.10
        curve = [(x0 + width / 2 + math.cos(a) * width / 2, mid - math.sin(a) * 0.09)
                 for a in (math.pi * i / 6 for i in range(7))]
        b.plate([(x0, top), (x0 + width, top)] + curve, 1.03, 1.05, colour)

    # Crates of produce, tilted towards the customers.
    tilt = math.radians(-14)
    for x, colour in ((-0.96, "red"), (0.0, "orange"), (0.96, "leaf_green")):
        first = len(b.bm.verts)
        b.box((x, 0.26, 1.04), (0.80, 0.52, 0.03), "wood")
        for side in (-1, 1):
            b.box((x + side * 0.39, 0.26, 1.11), (0.03, 0.52, 0.16), "wood")
            for z in (1.075, 1.16):
                b.box((x, 0.26 + side * 0.25, z), (0.80, 0.025, 0.06), "wood")
        for i in range(4):
            for j in range(3):
                b.sphere((x + (i - 1.5) * 0.18, 0.26 + (j - 1) * 0.155, 1.15), 0.088, colour, subdiv=2,
                                  scale=(1, 1, 0.9))
        # Price tag on the front board.
        b.box((x, 0.53, 1.12), (0.20, 0.015, 0.13), "cream")
        bmesh.ops.rotate(b.bm, verts=list(b.bm.verts)[first:], cent=(x, 0.52, 1.03), matrix=Euler((tilt, 0, 0)).to_matrix())
        # The wedge that holds the back of the crate up.
        b.box((x, 0.06, 1.06), (0.70, 0.05, 0.12), "wood_dark")
    return b


def bus_shelter():
    b = MeshBuilder("Bus_Shelter")
    b.box((0, -0.75, 1.15), (4.0, 0.05, 2.0), "glass_clear")
    b.box((2.0, 0, 1.15), (0.05, 1.45, 2.0), "glass_clear")
    for x in (-2.0, 2.0):
        for y in (-0.75, 0.75):
            b.box((x, y, 1.25), (0.08, 0.08, 2.5), "dark_grey")
    b.box((0, 0, 2.56), (4.4, 1.9, 0.12), "dark_grey")
    b.box((0, -0.45, 0.48), (2.4, 0.42, 0.06), "wood")
    for x in (-1.0, 1.0):
        b.box((x, -0.45, 0.23), (0.06, 0.36, 0.46), "metal")
    b.cyl((-2.6, 0.6, 1.4), 0.04, 0.04, 2.8, "metal", seg=8)
    b.cyl((-2.6, 0.62, 2.7), 0.26, 0.26, 0.04, "sign_blue", seg=12, rot=(math.radians(90), 0, 0))
    b.box((-2.6, 0.645, 2.7), (0.30, 0.01, 0.07), "white")
    return b


def bench():
    b = MeshBuilder("Bench")
    for y in (-0.14, 0.0, 0.14):
        b.box((0, y, 0.45), (1.8, 0.12, 0.04), "wood")
    for z in (0.66, 0.82):
        b.box((0, -0.24, z), (1.8, 0.10, 0.04), "wood", rot=(math.radians(-12), 0, 0))
    for x in (-0.75, 0.75):
        b.box((x, 0, 0.22), (0.06, 0.45, 0.44), "dark_grey")
        b.box((x, -0.22, 0.62), (0.06, 0.05, 0.45), "dark_grey", rot=(math.radians(-12), 0, 0))
    return b


def slide():
    # CockroachManager walks on the bed and on the platform, so update it if they move.
    b = MeshBuilder("Playground_Slide")
    deck, back, front = 1.54, -1.10, -0.34

    # Platform with a railing on both sides.
    b.box((0, (back + front) / 2, deck - 0.035), (0.88, front - back, 0.07), "play_yellow")
    for x in (-0.41, 0.41):
        for y in (back + 0.04, front - 0.04):
            b.cyl((x, y, 1.12), 0.04, 0.04, 2.24, "play_blue", seg=8)
            b.cyl((x, y, 0.03), 0.08, 0.065, 0.06, "dark_grey", seg=8)
            b.sphere((x, y, 2.25), 0.055, "play_yellow", subdiv=2)
        b.bar((x, back + 0.04, 2.12), (x, front - 0.04, 2.12), 0.03, "play_blue")
        b.box((x, (back + front) / 2, 1.82), (0.03, front - back - 0.14, 0.34), "play_red")
        b.bar((x, back + 0.04, 0.75), (x, front - 0.04, 0.75), 0.025, "play_blue", seg=6)
    b.bar((-0.41, front - 0.04, 2.12), (0.41, front - 0.04, 2.12), 0.03, "play_blue")

    # The slide starts at the platform and levels out before the ground.
    path = [(front - 0.02, deck + 0.005), (front + 0.06, deck - 0.03), (1.12, 0.395), (1.26, 0.315), (1.48, 0.28)]
    b.ribbon(path, -0.28, 0.28, -0.05, 0.0, "play_red")
    for x in (-0.30, 0.30):
        b.ribbon(path, x - 0.025, x + 0.025, -0.07, 0.15, "play_yellow")
    for y, top in ((0.75, 0.63), (1.36, 0.25)):
        for x in (-0.24, 0.24):
            b.bar((x, y, 0.0), (x, y, top), 0.03, "play_blue")
        b.bar((-0.24, y, top * 0.5), (0.24, y, top * 0.5), 0.02, "play_blue", seg=6)

    # Ladder: it leans on the platform.
    foot, head = -1.46, back - 0.02
    for x in (-0.28, 0.28):
        b.bar((x, foot, 0.0), (x, head, deck), 0.032, "play_blue")
    for k in range(1, 6):
        t = k / 6
        y = foot + (head - foot) * t
        b.box((0, y, deck * t), (0.56, 0.10, 0.035), "play_yellow")
    return b


def swing():
    b = MeshBuilder("Playground_Swing")
    for x in (-1.5, 1.5):
        for s in (-1, 1):
            # An A-frame: the legs are apart on the ground and meet at the top bar.
            b.cyl((x, s * 0.44, 1.2), 0.055, 0.055, 2.5, "play_blue", seg=8,
                  rot=(s * math.radians(20), 0, 0))
            b.cyl((x, s * 0.86, 0.03), 0.11, 0.09, 0.06, "dark_grey", seg=8)
        b.cyl((x, 0, 0.85), 0.035, 0.035, 1.14, "play_yellow", seg=6, rot=(math.radians(90), 0, 0))
    b.cyl((0, 0, 2.38), 0.07, 0.07, 3.2, "play_red", seg=8, rot=(0, math.radians(90), 0))
    for x in (-0.7, 0.7):
        for dx in (-0.2, 0.2):
            b.cyl((x + dx, 0, 1.45), 0.014, 0.014, 1.86, "metal", seg=5)
            b.cyl((x + dx, 0, 2.38), 0.085, 0.085, 0.05, "metal", seg=8, rot=(0, math.radians(90), 0))
        b.box((x, 0, 0.52), (0.54, 0.24, 0.05), "play_yellow")
    return b


def trash_pile():
    b = MeshBuilder("Trash_Pile")
    b.smooth_angle = 50
    for n, (x, y, z, size) in enumerate(((0.02, 0.10, 0, 0.36), (0.50, 0.16, 0, 0.29), (-0.44, 0.24, 0, 0.30), (0.12, -0.36, 0, 0.25), (0.04, 0.16, 0.38, 0.27))):
        garbage_bag(b, (x, y, z), size, n * 5 + 1, drawstring=n % 2 == 0)
    open_box(b, (-0.50, -0.34, 0), (0.40, 0.30, 0.26), turn=0.5)
    open_box(b, (0.60, -0.36, 0), (0.28, 0.22, 0.16), turn=-0.35)
    return b


def wand():
    """Wand pointing along -Y (Unity +Z). Origin at the butt of the handle.
    The crystal tip is a separate object so it can get its own glowing material."""
    along = (math.radians(90), 0, 0)
    b = MeshBuilder("Wand")
    b.cyl((0, -0.005, 0), 0.016, 0.016, 0.012, "metal", seg=8, rot=along)
    b.cyl((0, -0.10, 0), 0.013, 0.015, 0.18, "wood_dark", seg=8, rot=along)
    b.cyl((0, -0.195, 0), 0.016, 0.016, 0.014, "metal", seg=8, rot=along)
    b.cyl((0, -0.255, 0), 0.006, 0.010, 0.11, "wood", seg=8, rot=along)
    b.cyl((0, -0.31, 0), 0.011, 0.011, 0.008, "metal", seg=8, rot=along)
    tip = MeshBuilder("Wand_Tip")
    tip.sphere((0, -0.33, 0), 0.016, "crystal", subdiv=1, scale=(1, 1.5, 1))
    return b, tip


def finale_plinth():
    b = MeshBuilder("Finale_Plinth")
    b.cyl((0, 0, 0.10), 1.8, 1.8, 0.20, "stone_dark", seg=8)
    b.cyl((0, 0, 0.30), 1.4, 1.4, 0.20, "stone", seg=8)
    b.cyl((0, 0, 1.00), 0.60, 0.45, 1.20, "stone", seg=8)
    b.cyl((0, 0, 1.64), 0.55, 0.55, 0.08, "stone_dark", seg=8)
    b.sphere((0, 0, 2.05), 0.42, "crystal", subdiv=1, scale=(1, 1, 1.35))
    return b


def export_fbx(objects, filename):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODELS_DIR, filename),
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )


def main():
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(MODELS_DIR, exist_ok=True)
    image = build_palette_image()
    mat = bpy.data.materials.new("ArcanePalette") if only else build_palette_material(image)

    exported = []
    for colour in ("eco_yellow", "eco_blue", "eco_green", "eco_brown", "eco_grey"):
        obj = ecoponto(colour).build(mat, "base")
        exported.append(([obj], f"Ecoponto/{obj.name}.fbx"))
    for b in trash_items():
        obj = b.build(mat, "center")
        exported.append(([obj], f"Waste/{obj.name}.fbx"))

    f_stone, f_water = fountain()
    exported.append(([f_stone.build(mat, "keep"), f_water.build(mat, "keep")], "Environment/Fountain.fbx"))
    c_stone, c_water = canal_segment()
    exported.append(([c_stone.build(mat, "keep"), c_water.build(mat, "keep")], "Environment/Canal_Segment.fbx"))
    w_body, w_tip = wand()
    exported.append(([w_body.build(mat, "keep"), w_tip.build(mat, "keep")], "Magic/Wand.fbx"))
    for fn in (market_stall, bus_shelter, bench, slide, swing, trash_pile, finale_plinth):
        obj = fn().build(mat, "base")
        exported.append(([obj], f"Environment/{obj.name}.fbx"))

    if only:
        exported = [e for e in exported if e[0][0].name in only]
    for objs, rel in exported:
        os.makedirs(os.path.dirname(os.path.join(MODELS_DIR, rel)), exist_ok=True)
        export_fbx(objs, rel)
        print("EXPORTED", rel, sum(len(o.data.polygons) for o in objs), "faces", *(round(v, 4) for v in objs[0].dimensions))

    if only:
        return
    x = 0.0
    for objs, _ in exported:
        for o in objs:
            o.location.x = x
        x += 3.0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("SAVED", BLEND_PATH)


main()
