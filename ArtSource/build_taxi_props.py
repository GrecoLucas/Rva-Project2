"""
Arcane Restoration - taxi, newspaper, newspaper stand and tablet.

Reuses the palette and MeshBuilder of build_props.py and exports to Resources/Props, where the scripts load them.

Run (Blender 4.2+):
    blender --background --factory-startup --python ArtSource/build_taxi_props.py

Coordinates in this file are Unity's (x right, y up, z forward), in metres; U() converts them to Blender.
"""
import math
import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, "build_props.py")
with open(SOURCE, encoding="utf-8") as f:
    code = f.read()
# Everything but the final main() call, which would rebuild the other props.
lib = {"__file__": SOURCE, "__name__": "build_props"}
exec(compile(code[:code.rindex("\nmain()")], SOURCE, "exec"), lib)
MeshBuilder = lib["MeshBuilder"]
OUT = os.path.join(lib["PROJECT"], "Assets", "_Project", "Resources", "Props")
lib["MODELS_DIR"] = OUT


def U(x, y, z):
    return (-x, -z, y)


class Builder(MeshBuilder):
    def ubox(self, center, size, colour, pitch=0.0):
        self.box(U(*center), (size[0], size[2], size[1]), colour, rot=(math.radians(pitch), 0, 0))


def taxi():
    b = Builder("Taxi")
    yellow, trim = "eco_yellow", "dark_grey"
    b.ubox((0, 0.28, 0), (1.72, 0.08, 4.2), trim)
    # Bonnet, boot and sides
    b.ubox((0, 0.66, 1.65), (1.78, 0.68, 1.10), yellow)
    b.ubox((0, 0.66, -1.86), (1.78, 0.68, 0.68), yellow)
    for s in (-1, 1):
        b.ubox((s * 0.86, 0.62, -0.21), (0.06, 0.64, 2.62), yellow)
        b.ubox((s * 0.80, 0.94, -0.21), (0.10, 0.05, 2.60), trim)
        # Checker band along the doors
        for row in range(2):
            for i in range(20):
                if (i + row) % 2 == 0:
                    b.ubox((s * 0.893, 0.74 + row * 0.07, -1.40 + i * 0.125), (0.008, 0.07, 0.125), "black")
        for z in (0.05, -1.05):
            b.ubox((s * 0.90, 0.62, z + 0.35), (0.03, 0.03, 0.16), "metal")
        # Pillars
        b.ubox((s * 0.82, 1.33, 0.98), (0.07, 0.80, 0.07), yellow, pitch=-10)
        b.ubox((s * 0.82, 1.33, -0.12), (0.06, 0.76, 0.09), yellow)
        b.ubox((s * 0.82, 1.33, -1.46), (0.07, 0.76, 0.14), yellow)
        # Wheels
        for z in (1.40, -1.50):
            b.cyl(U(s * 0.89, 0.33, z), 0.33, 0.33, 0.16, "black", seg=16, rot=(0, math.radians(90), 0))
            b.cyl(U(s * 0.975, 0.33, z), 0.18, 0.18, 0.02, "metal", seg=12, rot=(0, math.radians(90), 0))
        b.ubox((s * 0.62, 0.78, 2.205), (0.30, 0.17, 0.02), "cream")
        b.ubox((s * 0.68, 0.80, -2.205), (0.24, 0.14, 0.02), "red")
        b.ubox((s * 0.98, 1.02, 0.85), (0.16, 0.12, 0.06), trim)
    b.ubox((0, 1.73, -0.29), (1.72, 0.07, 2.50), yellow)
    b.ubox((0, 1.685, -0.29), (1.60, 0.015, 2.40), "cream")
    b.ubox((0, 0.74, 2.205), (0.70, 0.13, 0.02), trim)
    b.ubox((0, 0.42, 2.23), (1.74, 0.14, 0.10), trim)
    b.ubox((0, 0.42, -2.23), (1.74, 0.14, 0.10), trim)
    b.ubox((0, 0.60, -2.205), (0.46, 0.11, 0.015), "white")
    # Roof sign: the text is added in Unity
    b.ubox((0, 1.79, -0.10), (0.62, 0.05, 0.24), "black")
    b.ubox((0, 1.90, -0.10), (0.56, 0.18, 0.18), "white")
    # Dashboard and steering wheel (left-hand drive)
    b.ubox((0, 0.94, 1.00), (1.64, 0.16, 0.26), trim)
    b.ubox((-0.40, 1.04, 0.95), (0.34, 0.08, 0.10), "black")
    b.ubox((0, 0.97, 0.865), (0.26, 0.10, 0.01), "plastic_blue")
    b.cyl(U(-0.40, 1.00, 0.76), 0.17, 0.17, 0.025, "black", seg=14, rot=(math.radians(65), 0, 0))
    b.cyl(U(-0.40, 1.008, 0.744), 0.11, 0.11, 0.02, "grey", seg=12, rot=(math.radians(65), 0, 0))
    # Seats
    for x in (-0.42, 0.42):
        b.ubox((x, 0.52, 0.38), (0.54, 0.20, 0.50), "wood_dark")
        b.ubox((x, 0.90, 0.12), (0.54, 0.64, 0.12), "wood_dark")
        b.ubox((x, 1.29, 0.12), (0.28, 0.14, 0.08), "wood_dark")
    b.ubox((0, 0.50, -1.10), (1.62, 0.24, 0.56), "wood_dark")
    b.ubox((0, 0.92, -1.42), (1.62, 0.62, 0.12), "wood_dark")
    return b


def newspaper():
    """Open, lying flat: the print faces +Y and the top of the page is +Z. Origin at the centre of the print."""
    b = Builder("Newspaper")
    b.ubox((0, -0.004, 0), (0.66, 0.006, 0.44), "white")
    b.ubox((0.006, -0.010, -0.005), (0.67, 0.005, 0.445), "light_grey")
    b.ubox((-0.005, -0.015, 0.004), (0.66, 0.005, 0.45), "white")
    return b


def newspaper_stand():
    """A front page on a wooden stand. The print faces -Z; its centre is at y = 1.30. Origin on the ground."""
    b = Builder("NewspaperStand")
    b.ubox((0, 1.30, 0.030), (0.80, 1.00, 0.03), "wood")
    b.ubox((0, 1.30, 0.006), (0.72, 0.92, 0.012), "white")
    b.ubox((0, 0.80, -0.02), (0.80, 0.05, 0.10), "wood_dark")
    for x in (-0.30, 0.30):
        b.ubox((x, 0.42, 0.04), (0.06, 0.84, 0.05), "wood_dark")
        b.ubox((x, 0.03, 0.04), (0.08, 0.06, 0.46), "wood_dark")
    return b


def tablet():
    """Lying flat: the screen faces +Y and its top is +Z. Origin at the centre of the screen."""
    b = Builder("Tablet")
    b.ubox((0, -0.010, 0), (0.240, 0.016, 0.370), "dark_grey")
    b.ubox((0, -0.0015, 0), (0.222, 0.002, 0.352), "black")
    b.ubox((0, -0.030, -0.09), (0.06, 0.026, 0.12), "eco_yellow")
    return b


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    # The palette texture is already in the project; the material only needs its name.
    mat = bpy.data.materials.new("ArcanePalette")
    for make in (taxi, newspaper, newspaper_stand, tablet):
        obj = make().build(mat, "keep")
        lib["export_fbx"]([obj], obj.name + ".fbx")
        print("EXPORTED", obj.name, sum(len(p.vertices) - 2 for p in obj.data.polygons), "triangles")


main()
