"""Builds the empty bottle that decides who begins, and the barrel lid it is spun on.

Run:  Blender -b --factory-startup -P BlenderSource/build_bottle.py
Writes Assets/Art/Battle (Models/bottle.fbx, Models/barrel_lid.fbx, Textures, materials.json) and preview_bottle.png.

The bottle lies on its side, neck towards -Y here and +Z in Unity, label up. It turns around its origin, which is on the
ground below its middle. The lid lies flat, top at Z = 0, so that the bottle can stand at the same place.
The label is the pub's own: a potato in front of crossed forks.
"""
import math
import os
import random
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_world as world  # noqa: E402
from build_world import V, prop, raw  # noqa: E402
from ink_kit import Canvas, blob, move, noise as grain, ramp, rgb, smooth, stroke  # noqa: E402
from potato_kit import INK, OUTLINE, UP, material, save_texture, setup, write_materials  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Battle")
RADIUS = 0.66
LID = 2.75


def label_texture():
    """Yellowed paper with a double border, a smiling potato in front of two forks, and three stars."""
    w, h = 512, 512
    c = Canvas(w, h, w / 2.4, (-1.2, -1.2), 2)
    where, x, y = c.window([np.array([(-1.2, -1.2), (1.2, -1.2), (1.2, 1.2), (-1.2, 1.2)])])
    stains = grain(x * 1.7, y * 1.7, 3) * 0.6 + grain(x * 9, y * 9, 5) * 0.4
    paper = ramp(stains, (0, "C9A768"), (0.5, "E8D2A0"), (1, "F6E8C4"))
    c.paint(where, np.ones_like(x), paper)

    def frame(outer, inner, color):
        c.fill([np.array([(-outer, -outer), (outer, -outer), (outer, outer), (-outer, outer)]), np.array([(-inner, -inner), (inner, -inner), (inner, inner), (-inner, inner)])], color)
    frame(1.12, 1.03, "7A1E16")
    frame(0.98, 0.95, "7A1E16")
    c.fill(blob(0.80, 0.80), "7A1E16")
    c.fill(blob(0.74, 0.74), "F0DBA8")
    # Two crossed forks behind the potato.
    for turn in (-0.8, 0.8):
        fork = [np.array([(-0.045, -0.95), (0.045, -0.95), (0.04, 0.42), (0.15, 0.52), (0.15, 0.92), (0.085, 0.92), (0.075, 0.6), (0.035, 0.6), (0.03, 0.92), (-0.03, 0.92),
                          (-0.035, 0.6), (-0.075, 0.6), (-0.085, 0.92), (-0.15, 0.92), (-0.15, 0.52), (-0.04, 0.42)])]
        c.fill(move(fork, turn=turn), "3A1A10")
    c.fill(blob(0.50, 0.43, rough=0.05, seed=4), "2A1712")
    body = blob(0.465, 0.395, rough=0.05, seed=4)
    where, x, y = c.window(body)
    c.paint(where, c.inside(body, x, y), ramp(grain(x * 8, y * 8, 2) * 0.35 + 0.6 - x * 0.35 + y * 0.4, (0, "A8743A"), (0.6, "D9A95E"), (1, "F0CE8C")))
    for s, r in ((-1, 0.125), (1, 0.14)):
        c.fill(blob(r + 0.02, r + 0.025, x=s * 0.17, y=0.07), "2A1712")
        c.fill(blob(r, r, x=s * 0.17, y=0.07), "FFFDF6")
        c.fill(blob(0.06, 0.065, x=s * 0.17 + 0.02, y=0.05), "17120F")
    c.fill(stroke([(-0.14, -0.15), (-0.06, -0.21), (0.06, -0.21), (0.14, -0.15)], [0.02, 0.035, 0.035, 0.02]), "2A1712")
    for k in range(3):
        t = math.pi / 2 + np.arange(10) * math.pi / 5
        r = np.where(np.arange(10) % 2 == 0, 0.12, 0.05)
        c.fill([np.stack([(k - 1) * 0.28 + np.cos(t) * r, (-0.62 if k != 1 else -0.66) + np.sin(t) * r], -1)], "7A1E16")
    picture = c.image()[::-1, :, :3] / 255.0
    save_texture("bottle_label", picture)


def bottle():
    c, rng = prop("bottle"), random.Random(5)
    glass = material("bottle_glass", "3F7A3A", texture=None, alpha=0.8)
    z = RADIUS
    outline = [(2.06, 0.36), (2.1, 0.5), (2.06, 0.6), (1.94, RADIUS), (0.6, RADIUS), (0.0, 0.655), (-0.3, 0.61), (-0.58, 0.49), (-0.8, 0.345), (-1.0, 0.25), (-1.3, 0.21), (-2.12, 0.19)]
    c.tube([(0, y, z) for y, _ in outline], [r for _, r in outline], glass, sides=36, outline=0.028)
    lip = material("bottle_lip", "5E9A4E", texture=None)
    c.tube([(0, y, z) for y in (-2.08, -2.12, -2.3, -2.36)], [0.22, 0.265, 0.265, 0.225], lip, sides=24, outline=0.024)
    c.tube([(0, -2.35, z), (0, -2.372, z)], [0.15, 0.15], INK, sides=20, outline=0)

    label = material("bottle_label", texture="bottle_label")
    n, low, high, reach = 22, 0.12, 1.62, math.radians(66)
    verts = []
    for i in range(n + 1):
        a = -reach + 2 * reach * i / n
        for y in (high, low):
            wave = 0.006 * math.sin(i * 1.7 + y)
            verts.append(V((math.sin(a) * (RADIUS + 0.012 + wave), y, z + math.cos(a) * (RADIUS + 0.012 + wave))))
    faces = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)]

    def uv(p):
        a = math.atan2(p.x, p.z - z)
        return a / (2 * reach) + 0.5, (high - p.y) / (high - low)
    raw(c, verts, faces, label, uv, smooth=True)
    for y in (high, low):  # The torn edge of the paper as a pen line.
        c.tube([V((math.sin(a) * (RADIUS + 0.018), y, z + math.cos(a) * (RADIUS + 0.018))) for a in np.linspace(-reach, reach, 16)], 0.013, INK, sides=5, outline=0)
    for s in (-1, 1):
        a = s * reach
        c.tube([V((math.sin(a) * (RADIUS + 0.018), y, z + math.cos(a) * (RADIUS + 0.018))) for y in (low, high)], 0.013, INK, sides=5, outline=0)

    # String round the neck, with the cork that came out of it.
    string, cork = material("bottle_string", "C9A86A"), material("bottle_cork", "C98F55")
    for k in range(3):
        c.ring((0, -1.16 - 0.055 * k, z), 0.232, 0.032, string, facing=(0, 1, 0), outline=0.012, steps=26, sides=6)
    c.tube([(0.2, -1.2, z + 0.1), (0.4, -1.28, z - 0.1), (0.52, -1.42, 0.24), (0.62, -1.55, 0.17)], 0.022, string, sides=6, outline=0.01, smooth=4)
    c.tube([(0.62, -1.42, 0.17), (0.66, -1.8, 0.17)], [0.15, 0.125], cork, sides=14, outline=0.02)
    # What is left of the wax.
    wax = material("bottle_wax", "A3231C")
    c.ring((0, -2.05, z), 0.215, 0.045, wax, facing=(0, 1, 0), outline=0.014, steps=24, sides=8)
    for a, length in ((0.5, 0.26), (2.1, 0.4), (3.4, 0.2), (4.9, 0.32)):
        x, up = math.sin(a) * 0.215, z + math.cos(a) * 0.215
        c.tube([(x, -2.02, up), (x, -2.02 + length * 0.7, up), (x, -2.02 + length, up)], [0.04, 0.036, 0.046], wax, sides=7, outline=0.01)
    return c


def barrel_lid():
    c, rng = prop("barrel_lid"), random.Random(8)
    count, thick = 7, 0.2
    width = 2 * LID / count
    for i in range(count):
        x0, x1 = -LID + i * width + 0.016, -LID + (i + 1) * width - 0.016
        drop = rng.uniform(0, 0.012)
        points = []
        for x in np.linspace(x0, x1, 7):
            points.append((x, math.sqrt(max(0.0004, LID ** 2 - x ** 2))))
        ring = [(x, -y) for x, y in points] + [(x, y) for x, y in reversed(points)]
        n = len(ring)
        verts = [V((x, y, -drop)) for x, y in ring] + [V((x, y, -thick)) for x, y in ring]
        band, shift = rng.randrange(8), rng.uniform(0.45, 0.55)
        raw(c, verts, [tuple(range(n))] + [(k, k + n, (k + 1) % n + n, (k + 1) % n) for k in range(n)], ("wood_light", "wood_mid")[i % 2],
            lambda p: (p.y / 6.6 + shift, (band + 0.06 + 0.86 * (p.x - x0) / (x1 - x0)) / 8), outline=0.0)
    under = [V((math.cos(a) * (LID - 0.01), math.sin(a) * (LID - 0.01), -0.05)) for a in np.linspace(0, 2 * math.pi, 48, endpoint=False)]
    raw(c, under, [tuple(range(48))], INK)  # Dark joints between the boards.
    # Iron hoop with rivets.
    iron = material("iron", "4B4C52")
    profile = [(LID - 0.02, 0.05), (LID + 0.13, 0.05), (LID + 0.13, -thick - 0.03), (LID - 0.02, -thick - 0.03)]
    steps = 64
    verts = [V((math.cos(2 * math.pi * k / steps) * r, math.sin(2 * math.pi * k / steps) * r, z)) for k in range(steps) for r, z in profile]
    faces = [(k * 4 + j, ((k + 1) % steps) * 4 + j, ((k + 1) % steps) * 4 + (j + 1) % 4, k * 4 + (j + 1) % 4) for k in range(steps) for j in range(4)]
    c._finish(c._mesh(verts, faces, iron), iron, 0.035, smooth=False)
    for k in range(16):
        a = 2 * math.pi * (k + 0.5) / 16
        c.ellipsoid((math.cos(a) * (LID + 0.055), math.sin(a) * (LID + 0.055), 0.055), (0.052, 0.052, 0.035), material("iron_light", "7D7F87"), outline=0.012, segments=8)
    # Burnt into the wood: a ring, and a mark towards each player.
    burnt = material("burnt", "F0D8A0")  # Ring and arrows: light, to be read on the dark wood.
    c.ring((0, 0, 0.0), 2.28, 0.03, burnt, facing=UP, squash=1, steps=56, sides=6)
    for s in (-1, 1):
        c.plate([(0, 0.26), (-0.3, -0.2), (0, -0.08), (0.3, -0.2)], (0, s * 2.2, 0.0), UP, burnt, thickness=0.012, outline=0, spin=(0 if s > 0 else math.pi))
    return c


def main():
    os.makedirs(os.path.join(OUT, "Models"), exist_ok=True)
    setup(os.path.join(OUT, "Textures"))
    world.wood_texture()
    label_texture()
    material("wood_light", "FFFFFF", texture="wood")
    material("wood_mid", "C9A58C", texture="wood")
    built = [build().finish() for build in (bottle, barrel_lid)]
    for obj in built:
        world.export(obj, os.path.join(OUT, "Models", obj.name + ".fbx"))
        print("BUILT", obj.name, "tris", sum(len(p.vertices) - 2 for p in obj.data.polygons), "size", [round(v, 2) for v in obj.dimensions])
    write_materials(os.path.join(OUT, "materials.json"))
    built[0].rotation_euler = (0, 0, 0.5)
    world.render(os.path.join(os.environ.get("POTATO_PREVIEW", HERE), "preview_bottle.png"), (0, -10, 6.4), (0, 0, 0.1), size=(1200, 700), lens=60)


if __name__ == "__main__":
    main()
