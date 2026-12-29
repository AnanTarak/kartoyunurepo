"""Builds the potato field where a run begins, seen with the player's own eyes: field, fence, house, trees, hills and mountains.
It is the lower end of the campaign map (house on the left, field with a scarecrow), so it borrows its things and its colours.

Run:  Blender -b --factory-startup -P BlenderSource/build_farm.py
Writes Assets/Art/Farm (FBX, textures, materials.json) and preview_farm.png.

Unity: scale 1, scenery is placed with a 180 degree turn around Y. "FarmSceneBuilder" does it, and has the same numbers for
fence, house and Joe. Axes: X/Y here is X/Z in the scene. The player starts at START and looks along +Y.
Vertex colours as in build_campaign.py: rgb is the square root of the paint, alpha 1 minus the crevice.
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import potato_kit as kit  # noqa: E402
import build_campaign as map_kit  # noqa: E402
import build_valley as valley  # noqa: E402
from build_campaign import Bag, LEAVES, PI, Prop, barrel, bush, fbm, flower, gable, lerp, linear, near, pine, rock, scarecrow, three, to_object, window  # noqa: E402
from build_world import export, render  # noqa: E402
from ink_kit import mix, noise, rgb, smooth  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Farm")

# ---- the plan. Fence, house, gate, start and Joe are also in Editor/FarmSceneBuilder.cs.
YARD = (-9.5, 8.5, -10.0, 10.0)                 # x0, x1, y0, y1 of the fence
HOUSE, HOUSE_TURN, HOUSE_SCALE = (-9.6, 6.2), 0.85, 2.05
START, JOE = (1.0, -8.0), (2.6, 2.4)
GATE = (0.0, -10.0)
SOIL = (-2.6, 7.4, -4.2, 8.4)
NEAR = (-15.0, 14.0, -15.0, 14.0)               # painted in detail
LAND = 118.0                                    # half the width of the hills around
ROW = 1.15                                      # from one row of potatoes to the next
PATH = map_kit.even(map_kit.curve(np.array([(-7.7, 4.5), (-6.3, 2.7), (-5.0, -0.8), (-3.4, -4.4), (-1.3, -7.4), (0.0, -10.0), (0.6, -13.0), (3.0, -20.0)]), 24), 0.2)


def on_soil(x, y):
    """1 inside the ploughed field, ragged at its edge."""
    a, b, c, d = SOIL
    wob = (fbm(x, y, 0.8, 2, 48) - 0.5) * 0.9
    return smooth(-0.1, 0.35, np.minimum(np.minimum(x - a, b - x), np.minimum(y - c, d - y)) + wob) * smooth(1.0, 1.5, near(x, y, PATH)[0])


def ridge(x, y):
    """0 in the furrow, 1 on top of the row."""
    return 0.5 + 0.5 * np.cos((x + (fbm(x, y, 0.35, 2, 49) - 0.5) * 0.25) * 2 * PI / ROW)


def height(x, y):
    """Level where the player walks, hills far away."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    outside = np.maximum(np.maximum(YARD[0] - x, x - YARD[1]), np.maximum(YARD[2] - y, y - YARD[3]))
    away = np.hypot(np.maximum(np.abs(x) - 9, 0), np.maximum(np.abs(y) - 10, 0))
    z = (fbm(x, y, 0.5, 2, 9) - 0.5) * 0.12 * smooth(0.0, 1.5, outside)
    z = z + (fbm(x, y, 0.11, 3, 3) - 0.45) * 2.2 * smooth(3, 16, away)
    z = z + (fbm(x, y, 0.03, 3, 5) - 0.32) * 19 * smooth(18, 80, away) * lerp(0.75, 1.0, smooth(0, 40, np.abs(x)))
    soil = on_soil(x, y)
    return z + soil * (ridge(x, y) - 0.45) * 0.15 - 0.05 * smooth(0.85, 0.5, near(x, y, PATH)[0]) * smooth(0.5, 0, outside)


# ---------------------------------------------------------------- things

def put(bag, prop, x, y, turn=0.0, scale=1.0, z=None, tilt=0.0, haze=0.0):
    """haze: share of the evening air in front of it."""
    m = np.array(Matrix.Rotation(turn, 3, "Z") @ Matrix.Rotation(tilt, 3, "X"))
    z = float(height(x, y)) if z is None else z
    air = linear("DDC39A")
    for mat, v, f, c, n in prop.parts:
        if haze:
            c = c.copy()
            c[:, :3] = c[:, :3] * (1 - haze) + air * haze
        bag.add(mat, v @ m.T * scale + (x, y, z), f, c, n @ m.T)


def tree(seed, leaf, h=5.4):
    """Like the round trees of the map, with more leaves: one stands right below it here."""
    p = Prop(seed)
    r = p.rng
    lean = r.uniform(-0.5, 0.5)
    p.tube([(0, 0, -0.3), (0.02, 0, 0.3), (lean * 0.3, 0.05, h * 0.26), (lean * 0.8, 0, h * 0.5)], [0.52, 0.31, 0.22, 0.16], "6E4A30", "wood", 11, ink=0.03, shade=0.3)
    for k in range(4):
        a = k * 1.6 + r.random()
        p.tube([(math.cos(a) * 0.12, math.sin(a) * 0.12, 0.34), (math.cos(a) * 0.62, math.sin(a) * 0.62, -0.12)], [0.17, 0.06], "5E3F2A", "wood", 7, ink=0.02)
    for a in (0.5, 3.4):
        p.tube([(lean * 0.4, 0, h * 0.32), (lean * 0.6 + math.cos(a) * h * 0.2, math.sin(a) * h * 0.14, h * 0.52)], [0.11, 0.06], "6E4A30", "wood", 7, ink=0.022)
    low, top = LEAVES[leaf]
    p.blob((lean, 0, h * 0.74), (h * 0.33, h * 0.32, h * 0.27), low, "leaf", 3, clumps=34, seed=seed, ink=0.04, top=top)
    for k in range(4):
        a = seed * 1.7 + k * 1.75
        s = h * r.uniform(0.15, 0.22)
        p.blob((lean + math.cos(a) * h * 0.27, math.sin(a) * h * 0.25, h * r.uniform(0.54, 0.68)), (s, s, s * 0.8), low, "leaf", 3, clumps=17, seed=seed + k + 5, ink=0.035, top=top)
    return p


def plant(seed, big=1.0):
    """A potato plant: long bent stems with leaves on both sides, and now and then a flower."""
    p = Prop(seed)
    r = p.rng
    for k in range(7):
        a = k * 0.9 + seed + r.uniform(-0.2, 0.2)
        d = np.array([math.cos(a), math.sin(a), 0.0])
        side = np.array([-d[1], d[0], 0.0])
        reach, tall = r.uniform(0.16, 0.34) * big, r.uniform(0.28, 0.5) * big
        way = [np.array([0, 0, 0.0]) + d * 0.03, d * reach * 0.45 + (0, 0, tall * 0.75), d * reach + (0, 0, tall)]
        p.tube(way, [0.014, 0.011, 0.007], "5E8A35", "leaf", 4, caps=False)
        v, f, c = [], [], []
        for t, s in ((0.45, 1), (0.6, -1), (0.75, 1), (0.88, -1), (1.0, 0)):
            q = way[1] + (way[2] - way[1]) * (t * 2 - 1) if t > 0.5 else way[0] + (way[1] - way[0]) * t * 2
            out = side * s * 0.9 + d * (0.45 if s else 1) + (0, 0, 0.15 if s else -0.1)
            out /= np.linalg.norm(out)
            across = np.cross(out, (0, 0, 1.0))
            across /= np.linalg.norm(across)
            size = r.uniform(0.11, 0.16) * big
            i = len(v)
            v += [q, q + out * size * 0.5 + across * size * 0.36 + (0, 0, 0.02), q + out * size + (0, 0, -0.03), q + out * size * 0.5 - across * size * 0.36 + (0, 0, 0.02)]
            tone = linear("4E8233") * r.uniform(0.8, 1.15)
            c += [tone * 0.55, tone, linear("B4D25C"), tone * 1.15]
            f.append((i, i + 1, i + 2, i + 3))
        n = len(v)
        up = np.tile([0.0, 0.0, 1.0], (n, 1)) * 0.8 + np.array(v) * 0.6
        up /= np.linalg.norm(up, axis=1)[:, None]
        p.add("leaf", np.array(v + v), f + [tuple(n + q for q in g[::-1]) for g in f], np.concatenate([np.array(c), np.array(c) * 0.62]), normals=np.concatenate([up, up]))
    if seed % 4 == 0:
        for k in range(3):
            a = k * 2.1 + seed
            p.blob((math.cos(a) * 0.07, math.sin(a) * 0.07, 0.5 * big), (0.035, 0.035, 0.02), "F6E9F4", detail=1)
            p.blob((math.cos(a) * 0.07, math.sin(a) * 0.07, 0.52 * big), (0.012, 0.012, 0.014), "F2C23E", detail=1)
    return p


def panel(length, seed):
    """One field of the fence, waist high, along X."""
    p = Prop(seed)
    r = p.rng
    for x in (-length / 2,):
        p.tube([(x, 0, -0.3), (x + r.uniform(-0.03, 0.03), 0, 0.6), (x + r.uniform(-0.04, 0.04), 0, 1.12)], [0.085, 0.08, 0.07], "8A6444", "wood", 7, ink=0.014, shade=0.3)
    for z in (0.42, 0.84):
        sag = r.uniform(-0.05, 0.05)
        p.box((0, -0.075, z), (length + 0.16, 0.05, 0.13), "A37B53", "wood", turn=(0, sag / length * 2, 0), bevel=0.02, ink=0.013, jitter=0.1)
    n = max(3, int(round(length / 0.62)))
    for i in range(n):
        x = -length / 2 + (i + 0.5) * length / n
        h = r.uniform(0.96, 1.16)
        lean = r.uniform(-0.05, 0.05)
        shape = [(-0.075, 0.12), (0.075, 0.12), (0.075, h - 0.08), (0.0, h), (-0.075, h - 0.08)]
        v = [(x + a + lean * z, y, z) for y in (-0.145, -0.105) for a, z in shape]
        f = [(4, 3, 2, 1, 0)[::-1], (5, 6, 7, 8, 9)[::-1]] + [(q, q + 5, (q + 1) % 5 + 5, (q + 1) % 5) for q in range(5)]
        p.add("wood", np.array(v), f, ("B78C60", "A67D55", "C29A6C")[(i + seed) % 3], ink=0.012, jitter=0.1, shade=0.22)
    return p


def fence_line(bag, a, b, seed):
    a, b = np.array(a, float), np.array(b, float)
    length = np.linalg.norm(b - a)
    n = max(1, int(round(length / 2.3)))
    turn = math.atan2(b[1] - a[1], b[0] - a[0])
    for i in range(n):
        x, y = a + (b - a) * (i + 0.5) / n
        put(bag, panel(length / n, seed + i), x, y, turn=turn, z=0)
    p = Prop(seed)
    p.tube([(0, 0, -0.3), (0, 0, 1.12)], [0.085, 0.07], "8A6444", "wood", 7, ink=0.014, shade=0.3)
    put(bag, p, *b, z=0)


def gate(seed):
    """Closed: the way out of the field."""
    p = Prop(seed)
    for s in (-1, 1):
        p.tube([(s * 0.95, 0, -0.3), (s * 0.95, 0, 1.42)], [0.12, 0.1], "6B4A30", "wood", 8, ink=0.016, shade=0.3)
        p.blob((s * 0.95, 0, 1.46), (0.13, 0.13, 0.09), "8A6444", "wood", detail=2, ink=0.014)
    for z in (0.32, 0.62, 0.94):
        p.box((0, -0.06, z), (1.72, 0.05, 0.13), "B78C60", "wood", bevel=0.02, ink=0.013, jitter=0.1)
    p.box((0, -0.1, 0.63), (1.78, 0.045, 0.11), "A37B53", "wood", turn=(0, -0.36, 0), bevel=0.02, ink=0.013)
    p.box((0.72, -0.12, 0.62), (0.12, 0.06, 0.2), "4A484E", bevel=0.02, ink=0.01)
    return p


def clay_pot(seed, s=1.0):
    p = Prop(seed)
    p.lathe([(0.13 * s, 0), (0.17 * s, 0.13 * s), (0.2 * s, 0.26 * s)], "B9653A", sides=14, ink=0.008, shade=0.25)
    p.lathe([(0.21 * s, 0.24 * s), (0.225 * s, 0.27 * s), (0.225 * s, 0.33 * s), (0.18 * s, 0.335 * s), (0.17 * s, 0.29 * s)], "D07E4C", sides=14, ink=0.008)
    p.lathe([(0.185 * s, 0.27 * s), (0.16 * s, 0.31 * s), (0.05 * s, 0.33 * s)], "4A2F1D", sides=12)
    for k in range(3):  # Something is coming up.
        a = k * 2.1 + seed
        p.tube([(0, 0, 0.3 * s), (math.cos(a) * 0.05, math.sin(a) * 0.05, 0.42 * s)], [0.012, 0.007], "6E9C3C", "leaf", 4)
        p.blob((math.cos(a) * 0.075, math.sin(a) * 0.075, 0.44 * s), (0.045, 0.03, 0.018), "4E8233", "leaf", detail=1, top="B4D25C")
    return p


def farmhouse():
    """The house with the red roof from the map, in the size of a player who stands at its door. Front towards -Y."""
    p = Prop(3)
    r = p.rng
    p.box((0, 0, 0.12), (3.04, 2.24, 0.62), "8D877B", "stone", bevel=0.06, ink=0.014, shade=0.35)
    for k in range(34):  # Field stones in the base.
        side = k % 2
        a = r.uniform(-1.45, 1.45) if not side else r.uniform(-1.05, 1.05)
        z = r.uniform(0.02, 0.36)
        at = (a, -1.12, z) if not side else (1.52, a, z)
        s = r.uniform(0.09, 0.16)
        p.blob(at, (s if not side else 0.04, 0.04 if not side else s, s * 0.7), "6F6A64", "stone", 2, lumps=0.3, seed=k, top="B3AD9E", ink=0.007)
    p.box((0, 0, 1.05), (2.84, 2.04, 1.32), "EBD9B2", bevel=0.03, ink=0.014, shade=0.22, jitter=0.08)
    dark = "6B452C"
    for x in (-1.4, -0.56, 0.56, 1.4):
        p.box((x, -1.02, 1.05), (0.12, 0.09, 1.3), dark, "wood", bevel=0.02, ink=0.009, jitter=0.12)
    for z in (0.46, 1.66):
        p.box((0, -1.03, z), (2.95, 0.11, 0.12), dark, "wood", bevel=0.02, ink=0.009, jitter=0.12)
    for s in (-1, 1):
        p.box((s * 0.98, -1.015, 0.62), (0.72, 0.07, 0.07), dark, "wood", turn=(0, s * 0.35, 0), bevel=0.015, ink=0.007)
        for y in (-1.0, 0.0, 1.0):
            p.box((s * 1.42, y, 1.05), (0.09, 0.12, 1.3), dark, "wood", bevel=0.02, ink=0.009, jitter=0.12)
        for z in (0.46, 1.1, 1.66):
            p.box((s * 1.43, 0, z), (0.1, 2.0, 0.1), dark, "wood", bevel=0.02, ink=0.009, jitter=0.12)
        p.add("paint", np.array([(s * 1.4, -1.0, 1.66), (s * 1.4, 1.0, 1.66), (s * 1.4, 0, 2.72)]), [(0, 1, 2) if s > 0 else (2, 1, 0)], "EBD9B2")
        p.box((s * 1.43, 0, 2.12), (0.08, 0.1, 0.9), dark, "wood", bevel=0.02, ink=0.008)
    gable(p, 2.84, 2.04, 1.68, 1.15, "8C3F26", sag=0.12, over=0.3, thick=0.12)
    shingles(p, 2.84, 2.04, 1.68, 1.15, 0.12, 0.3)

    # Door: planks under a round lintel, a step, a lantern beside it.
    arch = [(math.cos(a) * 0.36, 0.8 + math.sin(a) * 0.36) for a in np.linspace(0, PI, 13)] + [(-0.36, 0.2), (0.36, 0.2)]
    frame = [(x * 1.24, 0.8 + (z - 0.8) * 1.2 if z > 0.8 else z) for x, z in arch]
    n = len(arch)
    p.add("wood", np.array([(x, -1.085, z) for x, z in frame] + [(x, -1.0, z) for x, z in frame]), [tuple(range(n))] + [(i + n, (i + 1) % n + n, (i + 1) % n, i) for i in range(n)], "4B3020", ink=0.009)
    p.add("wood", np.array([(x, -1.1, z) for x, z in arch]), [tuple(range(n))], "8A4630")
    for x in (-0.215, -0.07, 0.07, 0.215):
        top = 0.8 + math.sqrt(0.36 ** 2 - x * x)
        p.box((x, -1.107, (0.2 + top) / 2), (0.012, 0.014, top - 0.2), "4B2417", "wood", bevel=0.003, ink=0)
    for z in (0.42, 0.86):
        p.box((-0.12, -1.118, z), (0.44, 0.02, 0.055), "34313C", bevel=0.006, ink=0.006)
    p.blob((0.25, -1.14, 0.64), (0.032, 0.032, 0.032), "E3B33F", detail=2, ink=0.007)
    p.box((0, -1.32, 0.02), (0.98, 0.46, 0.14), "A5A094", "stone", bevel=0.04, ink=0.012)
    p.box((0, -1.2, 0.12), (0.8, 0.26, 0.14), "B3AD9E", "stone", bevel=0.03, ink=0.01)
    p.box((0.62, -1.16, 1.24), (0.03, 0.26, 0.03), "34313C", bevel=0.005, ink=0.006)
    p.box((0.62, -1.27, 1.12), (0.1, 0.1, 0.14), "FFFFFF", "glow", bevel=0.015, ink=0)
    p.lathe([(0.09, 1.19), (0.05, 1.24), (0.01, 1.27)], "34313C", center=(0.62, -1.27, 0), sides=8, ink=0.006)
    p.box((0.62, -1.27, 1.04), (0.13, 0.13, 0.03), "34313C", bevel=0.006, ink=0.006)

    # Windows with shutters and flowers.
    for x in (-0.98, 0.98):
        window(p, (x, -1.05, 1.16), 0.36)
        for s in (-1, 1):
            p.box((x + s * 0.32, -1.085, 1.16), (0.17, 0.035, 0.5), "4F7F78", "wood", bevel=0.01, ink=0.008, jitter=0.12)
            for z in (1.0, 1.32):
                p.box((x + s * 0.32, -1.105, z), (0.15, 0.015, 0.035), "3B625D", "wood", bevel=0.004, ink=0)
        p.box((x, -1.15, 0.87), (0.56, 0.17, 0.12), "8A6444", "wood", bevel=0.015, ink=0.009)
        for k in range(9):
            q = (x - 0.24 + k * 0.06, -1.16 + 0.04 * (k % 2), 0.95 + 0.03 * (k % 3))
            p.blob(q, (0.05, 0.05, 0.05), "3F6B2C", "leaf", detail=1, top="8FBF45")
            if k % 2 == 0:
                p.blob((q[0], q[1] - 0.045, q[2] + 0.03), (0.03, 0.02, 0.03), ("E8505B", "F6CB45", "F0A0A6")[k // 2 % 3], detail=1)

    # Chimney of field stones.
    p.box((0.85, 0.35, 2.75), (0.42, 0.42, 1.05), "8D877B", "stone", bevel=0.04, ink=0.014, shade=0.2, jitter=0.12)
    for k in range(14):
        z, s = 2.45 + (k // 2) * 0.12, r.uniform(0.06, 0.09)
        at = (0.72 + (k % 2) * 0.24 + r.uniform(-0.03, 0.03), 0.13, z) if k % 4 < 2 else (0.63, 0.25 + (k % 2) * 0.2, z)
        p.blob(at, (s, 0.03, s * 0.6) if k % 4 < 2 else (0.03, s, s * 0.6), "6F6A64", "stone", 1, lumps=0.3, seed=k, top="B3AD9E")
    p.box((0.85, 0.35, 3.3), (0.54, 0.54, 0.12), "77726A", "stone", bevel=0.03, ink=0.012)
    # Ivy at the corner that one sees first.
    for k in range(46):
        t = k / 45
        q = (1.44 + 0.03 * math.sin(k), -1.06 + 0.26 * noise(np.array(t * 9), np.array(0.0), 4) - 0.06, 0.15 + 1.5 * t + 0.08 * math.sin(k * 2.1))
        q = (q[0] - 0.34 * float(noise(np.array(t * 7), np.array(3.0), 8)) * (1 - t), -1.09, q[2]) if k % 2 else q
        p.blob(q, (0.075, 0.05, 0.065), "2F5A2C", "leaf", detail=1, seed=k, lumps=0.2, top="8FBF45")
    return p


def shingles(p, w, d, z, h, sag, over):
    """Rows of clay tiles that follow the sagging roof of gable()."""
    rows, tiles = 9, 17
    for side in (-1, 1):
        for j in range(rows):
            for i in range(tiles):
                u = (i + (0.5 if j % 2 else 0.0)) / tiles * 2 - 1 + 0.5 / tiles
                u = max(-0.99, min(0.99, u))

                def at(t):
                    return np.array([u * (w / 2 + over), side * (1 - t) * (d / 2 + over), z + h * (t ** 0.86) - over * h / d * 2 * (1 - t) * 0.6 - sag * (1 - u * u) * t])
                a, b = at(max(0.0, (j - 0.12) / rows)), at(min(1.0, (j + 1.05) / rows))
                run = b - a
                length, pitch = np.linalg.norm(run), math.atan2(run[2], abs(run[1]))
                tone = linear("B5562F") * p.rng.uniform(0.74, 1.24) * (0.9 + 0.12 * j / rows)
                before = len(p.parts)
                p.box((0, 0, 0), ((w + 2 * over) / tiles * 0.97, length, 0.045), "B5562F", "wood", bevel=0.016, ink=0)
                part = p.parts[before]
                m = np.array(Matrix.Rotation(-side * pitch + p.rng.uniform(-0.03, 0.03), 3, "X"))
                part[1] = part[1] @ m.T + (a + b) / 2 + (0, 0, 0.05 + (j % 2) * 0.004)
                part[4] = part[4] @ m.T
                part[3][:, :3] = tone * (0.9 + 0.2 * (part[1][:, 2:3] > part[1][:, 2].mean()))


def bench():
    """Seven pots on a board by the wall, as Joe is about to be told."""
    p = Prop(11)
    p.box((0, 0, 0.42), (2.9, 0.42, 0.07), "A37B53", "wood", bevel=0.02, ink=0.012, jitter=0.1)
    for x in (-1.2, 0, 1.2):
        p.box((x, 0, 0.2), (0.1, 0.34, 0.4), "6B4A30", "wood", bevel=0.02, ink=0.012)
    parts = p.parts
    for k in range(7):
        pot = clay_pot(20 + k, 0.92 + 0.1 * (k % 3))
        for mat, v, f, c, n in pot.parts:
            parts.append([mat, v + (-1.23 + k * 0.41, 0.02 * (-1) ** k, 0.455), f, c, n])
    return p


def loose_potato():
    """What the player picks up. Lies on the ground, half a handful of earth on it."""
    p = Prop(4)
    p.blob((0, 0, 0.085), (0.155, 0.112, 0.098), "9A6A36", detail=3, lumps=0.34, seed=6, ink=0.007, top="E2BC7C", jitter=0.09)
    r = np.random.default_rng(5)
    for k in range(9):
        a, b = r.uniform(0, 2 * PI), r.uniform(0.1, 1.2)
        q = np.array([math.cos(a) * math.cos(b) * 0.152, math.sin(a) * math.cos(b) * 0.11, math.sin(b) * 0.095 + 0.085])
        p.blob(q, (0.012, 0.009, 0.007), "6E4A22", detail=1)
    for k in range(5):
        a = r.uniform(0, 2 * PI)
        p.blob((math.cos(a) * 0.12, math.sin(a) * 0.09, 0.03), (0.035, 0.03, 0.02), "5C3B24", detail=1, lumps=0.3, seed=k)
    return p


# ---------------------------------------------------------------- the ground and what grows on it

TREES = []          # x, y, radius of the crown


def meadow(x, y):
    """Colour of the grass, the same strokes as on the first stretch of the map."""
    patches = fbm(x, y, 0.42, 3, 40)
    dabs = noise((x + 0.5 * y) * 6.5, (y - 0.4 * x) * 1.7, 41) * 0.6 + noise((x + 0.3 * y) * 13, y * 3.4, 42) * 0.4
    return three((patches - 0.5) * 1.5 + 0.5 + (dabs - 0.5) * 0.55, "3D6A2E", "6B9C3C", "A3BF4F"), patches, dabs


def ground_texture(size=2048):
    x0, x1, y0, y1 = NEAR
    x, y = np.meshgrid((np.arange(size) + 0.5) / size * (x1 - x0) + x0, (np.arange(size) + 0.5) / size * (y1 - y0) + y0)
    x, y = x.astype(np.float32), y.astype(np.float32)
    color, patches, dabs = meadow(x, y)
    fine = noise(x * 21, y * 21, 55) * 0.6 + noise(x * 43, y * 43, 56) * 0.4

    soil = on_soil(x, y)
    top = ridge(x, y)
    earth = three(top * 0.62 + dabs * 0.25 + fine * 0.25, "4A2F1D", "6F4A2D", "8E6540")
    crumbs = noise(x * 15, y * 15, 57)
    earth = earth * (1 + 0.2 * smooth(0.7, 0.78, crumbs) - 0.22 * smooth(0.28, 0.2, crumbs))[..., None]
    color = mix(color, earth, soil)

    way = map_kit.bilinear(near(*np.meshgrid((np.arange(512) + 0.5) / 512 * (x1 - x0) + x0, (np.arange(512) + 0.5) / 512 * (y1 - y0) + y0), PATH)[0], size, size)
    edge = way - 0.72 + (fbm(x, y, 1.5, 3, 49) - 0.5) * 0.5
    trail = three(dabs * 0.55 + patches * 0.3 + fine * 0.25, "B98F58", "DDB87C", "F2D9A2")
    pebble = noise(x * 8, y * 8, 50)
    trail = trail * (1 - 0.18 * smooth(0.72, 0.78, pebble) + 0.12 * smooth(0.8, 0.84, pebble))[..., None]
    trail = trail * lerp(0.86, 1.04, smooth(0.0, -0.4, edge))[..., None]
    color = color * (1 - 0.32 * smooth(0.4, 0.02, edge))[..., None]
    color = mix(color, trail, smooth(0.06, -0.06, edge))

    # Darker where something stands. The sun's own shadows come from Unity.
    shade = np.ones_like(x)
    c, s = math.cos(HOUSE_TURN), math.sin(HOUSE_TURN)
    hx, hy = (x - HOUSE[0]) * c + (y - HOUSE[1]) * s, -(x - HOUSE[0]) * s + (y - HOUSE[1]) * c
    wall = np.maximum(np.abs(hx) - 1.5 * HOUSE_SCALE, np.abs(hy) - 1.1 * HOUSE_SCALE)
    shade *= 1 - 0.45 * smooth(0.9, 0.0, wall + (dabs - 0.5) * 0.3)
    for tx, ty, r in TREES:
        if x0 - 2 < tx < x1 + 2 and y0 - 2 < ty < y1 + 2:
            shade *= 1 - 0.38 * smooth(1.1, 0.2, np.hypot(x - tx, y - ty) / r + (dabs - 0.5) * 0.3)
    color = color * np.stack([shade ** 1.15, shade ** 1.02, shade ** 0.82], -1)
    kit.save_texture("farm_ground", color * (0.92 + 0.1 * dabs + 0.07 * fine)[..., None])


def sheet(x, y, z):
    ny, nx = x.shape
    e = 0.05
    n = np.stack([height(x - e, y) - height(x + e, y), height(x, y - e) - height(x, y + e), np.full_like(x, 2 * e)], -1)
    n /= np.linalg.norm(n, axis=-1)[..., None]
    i, j = np.meshgrid(np.arange(nx - 1), np.arange(ny - 1))
    a = (j * nx + i).ravel()
    return np.stack([x, y, z], -1).reshape(-1, 3), list(zip(a, a + 1, a + nx + 1, a + nx)), n.reshape(-1, 3)


def ground():
    bag = Bag()
    x0, x1, y0, y1 = NEAR
    x, y = np.meshgrid(np.linspace(x0, x1, 212), np.linspace(y0, y1, 146))
    v, f, n = sheet(x, y, height(x, y))
    uv = np.stack([(x - x0) / (x1 - x0), (y - y0) / (y1 - y0)], -1).reshape(-1, 2)
    bag.add("farm_ground", v, f, np.ones((len(v), 4)), n, uv)
    return bag


def land():
    """Hills all around, with the evening haze painted in. A hole where the field is."""
    bag = Bag()
    steps = np.concatenate([np.linspace(-LAND, -30, 30), np.linspace(-30, 30, 61)[1:-1], np.linspace(30, LAND, 30)])
    x, y = np.meshgrid(steps, steps)
    v, f, n = sheet(x, y, height(x, y) - 0.04)
    x0, x1, y0, y1 = NEAR
    middle = np.array([v[list(q)].mean(0) for q in f])
    hole = (middle[:, 0] > x0 + 0.6) & (middle[:, 0] < x1 - 0.6) & (middle[:, 1] > y0 + 0.6) & (middle[:, 1] < y1 - 0.6)
    color, patches, _ = meadow(v[:, 0] * 0.4, v[:, 1] * 0.4)
    color = color ** 2.2
    # Fields and hedges on the slopes.
    field = noise(v[:, 0] * 0.055, v[:, 1] * 0.075, 71)
    far = np.hypot(v[:, 0], v[:, 1])
    color = color * (1 - smooth(0.6, 0.66, field) * 0.6)[:, None] + linear("C9A64C") * (smooth(0.6, 0.66, field) * 0.6 * smooth(24, 40, far))[:, None] + color * (smooth(0.6, 0.66, field) * 0.6 * (1 - smooth(24, 40, far)))[:, None]
    haze = np.clip(smooth(20, 125, far) * 0.72, 0, 1)[:, None]
    color = color * (1 - haze) + linear("DDC39A") * haze
    bag.add("land", v, [q for q, h in zip(f, hole) if not h], np.concatenate([color, np.ones((len(v), 1))], 1), n)
    return bag


def inside(x, y, margin=0.0):
    return YARD[0] - margin < x < YARD[1] + margin and YARD[2] - margin < y < YARD[3] + margin


def trees():
    """In front a loose row that lets the mountains through, on the right and behind a curtain."""
    bag = Bag()
    r = random.Random(12)
    leaves = ("green", "lime", "olive", "gold", "green", "lime", "rose", "teal")
    placed = []

    def stand(x, y, kind, size):
        rad_ = (1.7 if kind == "round" else 1.1) * size
        if any(math.hypot(x - a, y - b) < (rad_ + c) * 0.72 for a, b, c in placed):
            return False
        placed.append((x, y, rad_))
        TREES.append((x, y, rad_ * 1.1))
        k = len(placed)
        if kind == "round":
            put(bag, tree(k, leaves[k * 5 % len(leaves)], 5.4 * size), x, y, turn=r.uniform(0, 6))
        else:
            put(bag, pine(k, "teal" if k % 3 else "green", 3.4), x, y, turn=r.uniform(0, 6), scale=1.75 * size)
        return True

    # Opposite: from left to right, the tallest at the sides.
    for x, y, kind, size in ((-3.2, 14.2, "round", 0.84), (0.6, 17.0, "round", 0.74), (3.6, 14.6, "round", 0.7), (6.6, 16.4, "pine", 0.95), (9.4, 13.6, "round", 0.96),
                             (-6.6, 17.8, "pine", 1.0), (12.6, 17.0, "round", 1.1), (-10.8, 15.6, "round", 0.95), (-14.5, 13.0, "pine", 1.1), (-15.8, 6.6, "round", 1.0)):
        stand(x, y, kind, size)
    # The curtain: two staggered rows and what fills the gaps.
    for k in range(9):
        stand(11.6 + r.uniform(-0.4, 0.5), -12 + k * 2.9 + r.uniform(-0.4, 0.4), "round" if k % 3 else "pine", r.uniform(0.95, 1.15))
    for k in range(9):
        stand(-13 + k * 3.0 + r.uniform(-0.4, 0.4), -13.6 + r.uniform(-0.5, 0.3), "round" if k % 3 != 1 else "pine", r.uniform(0.95, 1.15))
    for _ in range(420):
        side = r.random() < 0.5
        x, y = (r.uniform(12.5, 22), r.uniform(-20, 16)) if side else (r.uniform(-20, 16), r.uniform(-23, -15))
        stand(x, y, "pine" if r.random() < 0.45 else "round", r.uniform(1.0, 1.35))
    for k in range(5):
        stand(-13.2 + r.uniform(-1.5, 0.5), -10 + k * 2.7, "round" if k % 2 else "pine", r.uniform(0.7, 0.9))
    for k in range(30):  # Bushes close the curtain from below.
        x, y = (10.4 + r.uniform(0, 0.9), -11 + k * 1.45) if k < 15 else (-10.5 + (k - 15) * 1.5, -12.0 + r.uniform(-0.6, 0.2))
        if abs(x - 0.6) < 1.3 and y < -11:
            continue
        put(bag, bush(k, ("green", "olive", "lime")[k % 3], 0.75), x, y, turn=r.uniform(0, 6), scale=r.uniform(0.9, 1.3))
    return bag


def woods():
    """Small and pale on the hills."""
    bag = Bag()
    r = random.Random(5)
    made = 0
    while made < 170:
        a, d = r.uniform(-PI, PI), r.uniform(28, 96)
        x, y = math.sin(a) * d, math.cos(a) * d
        if fbm(np.float64(x), np.float64(y), 0.06, 2, 33) < 0.5 + (0.1 if abs(a) < 0.5 and d < 45 else 0):
            continue
        made += 1
        haze = 0.12 + 0.62 * float(smooth(25, 110, d))
        p = Prop(made)
        low, top = LEAVES[("green", "teal", "olive", "lime", "gold")[made * 3 % 5]]
        if made % 3 == 0:
            p.tube([(0, 0, 0.5), (0, 0, 5.6)], [1.35, 0.05], low, "leaf", 7, shade=0.3)
        else:
            p.blob((0, 0, 3.0), (1.9, 1.9, 1.7), low, "leaf", 2, lumps=0.28, seed=made, top=top)
            p.tube([(0, 0, -0.4), (0, 0, 2.0)], [0.3, 0.2], "6E4A30", "wood", 5)
        put(bag, p, x, y, turn=a, scale=r.uniform(0.8, 1.35), haze=haze)
    return bag


def yard():
    """Fence and house: what holds the player."""
    bag = Bag()
    x0, x1, y0, y1 = YARD
    fence_line(bag, (x0, 2.2), (x0, y0), 10)
    fence_line(bag, (x0, y0), (GATE[0] - 1.0, y0), 30)
    fence_line(bag, (GATE[0] + 1.0, y0), (x1, y0), 50)
    fence_line(bag, (x1, y0), (x1, y1), 70)
    fence_line(bag, (x1, y1), (x0 + 0.6, y1), 90)
    put(bag, gate(8), *GATE, z=0)
    put(bag, farmhouse(), *HOUSE, turn=HOUSE_TURN, scale=HOUSE_SCALE, z=0)
    c, s = math.cos(HOUSE_TURN), math.sin(HOUSE_TURN)

    def by_house(lx, ly):  # In metres along the front, and out of it.
        return HOUSE[0] + c * lx + s * ly, HOUSE[1] + s * lx - c * ly
    put(bag, bench(), *by_house(2.0, 2.62), turn=HOUSE_TURN, z=0, scale=0.82)
    put(bag, barrel(1), *by_house(-1.5, 2.72), z=0, scale=1.35)
    put(bag, barrel(2), *by_house(-2.4, 2.75), z=0, scale=1.2)
    return bag


def plants():
    """Everything small: rows of potatoes, scarecrow, stones, flowers."""
    bag = Bag()
    r = random.Random(21)
    a, b, c, d = SOIL
    k = 0
    first = math.ceil(a / ROW)
    for i in range(first, int(b / ROW) + 1):
        y = c + 0.5
        while y < d - 0.2:
            x = i * ROW + r.uniform(-0.05, 0.05)
            y += r.uniform(0.66, 0.92)
            free = math.hypot(x - JOE[0], y - JOE[1]) > 1.15 and math.hypot(x - 5.75, y - 5.6) > 0.7
            # He sees Joe from afar: nothing tall between them.
            free = free and not (abs(x - lerp(START[0], JOE[0], (y - START[1]) / (JOE[1] - START[1]))) < 0.5 and y < JOE[1])
            if not free or float(on_soil(np.array([x]), np.array([y]))[0]) < 0.8 or r.random() < 0.12:
                continue
            k += 1
            put(bag, plant(k, r.uniform(0.75, 1.05)), x, y, turn=r.uniform(0, 6))
    put(bag, scarecrow(), 5.75, 5.6, turn=-0.35, scale=1.28)
    for k, (x, y, s) in enumerate(((-3.9, 8.6, 0.42), (7.7, -6.6, 0.36), (-8.4, -4.4, 0.5), (3.6, -9.3, 0.28), (-7.9, -8.9, 0.4), (-4.2, 8.1, 0.24), (7.9, 9.2, 0.45), (-8.9, -4.9, 0.26))):
        put(bag, rock(300 + k, ("moss", "warm", "grey")[k % 3], s), x, y, turn=k * 1.3)
    colors = ("F6F0E4", "F6CB45", "E8505B", "7FA0E0", "F0A0A6")
    made = 0
    while made < 150:
        x, y = r.uniform(-14, 13), r.uniform(-12, 13)
        if float(fbm(np.float64(x), np.float64(y), 0.4, 2, 77)) < 0.52 or taken(x, y, 0.3):
            continue
        made += 1
        put(bag, flower(made, colors[made * 7 % 5]), x, y, turn=r.uniform(0, 6), scale=r.uniform(0.7, 1.0), tilt=r.uniform(-0.15, 0.15))
    return bag


def in_house(x, y, margin):
    c, s = math.cos(HOUSE_TURN), math.sin(HOUSE_TURN)
    lx, ly = (x - HOUSE[0]) * c + (y - HOUSE[1]) * s, -(x - HOUSE[0]) * s + (y - HOUSE[1]) * c
    return abs(lx) < 1.5 * HOUSE_SCALE + margin and abs(ly) < 1.1 * HOUSE_SCALE + margin


def taken(x, y, margin):
    return in_house(x, y, margin) or float(on_soil(np.array([x]), np.array([y]))[0]) > 0.15 or float(near(np.array([x]), np.array([y]), PATH)[0][0]) < 0.8 + margin


def grass(count=5200, tall=0.27, seed=1):
    """Blades for the wind shader: red is the height along the blade, green a phase per tuft, blue the brightness."""
    rng = random.Random(seed)
    verts, faces, colors = [], [], []
    made = 0
    while made < count:
        x, y = rng.uniform(-15, 14), rng.uniform(-14, 16)
        # Taller and thicker along the fence, short where one walks.
        rim = min(abs(x - YARD[0]), abs(x - YARD[1]), abs(y - YARD[2]), abs(y - YARD[3]))
        thick = float(fbm(np.float64(x), np.float64(y), 0.4, 2, 70))
        if rng.random() > (thick - 0.28) * 2.6 + (0.5 if rim < 0.5 else 0) or taken(x, y, 0.05):
            continue
        made += 1
        phase, z = rng.random(), float(height(x, y))
        size = tall * (1.45 if rim < 0.35 or not inside(x, y) else 0.85)
        for _ in range(rng.randint(5, 8)):
            base = np.array([x + rng.gauss(0, 0.1), y + rng.gauss(0, 0.1), z - 0.03])
            h, w, a = size * rng.uniform(0.6, 1.3), rng.uniform(0.013, 0.022), rng.uniform(0, PI)
            side = np.array([math.cos(a), math.sin(a), 0]) * w
            lean = np.array([rng.gauss(0, 0.33), rng.gauss(0, 0.33), 0]) * h
            light, i = rng.random(), len(verts)
            verts += [base - side, base + side, base + lean * 0.3 + (0, 0, h * 0.55) + side * 0.7, base + lean + (0, 0, h), base + lean * 0.3 + (0, 0, h * 0.55) - side * 0.7]
            colors += [(0, phase, light, 1), (0, phase, light, 1), (0.55, phase, light, 1), (1, phase, light, 1), (0.55, phase, light, 1)]
            faces.append((i, i + 1, i + 2, i + 3, i + 4))
    bag = Bag()
    v = np.array(verts)
    bag.add("grass", v, faces, np.array(colors), np.tile([0.0, 0, 1], (len(v), 1)))
    return bag


# ---------------------------------------------------------------- sky and mountains, after the valley behind the menu

SKY = dict(az=PI, low=math.radians(-8), high=math.radians(88), radius=420.0)
RANGE_AZ, TALLER = math.radians(108), 1.42


def sky_texture(w=2048, h=1024):
    valley.SKY.update(SKY)
    x, y = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    color = valley.sky_colors(x, y)
    # The clouds do not know that the sky is round: behind the player one end fades into the other.
    n = w // 10
    other = valley.sky_colors(x[:, :n] + 1, y[:, :n])
    t = smooth(0, 1, np.arange(n) / n)[None, :, None]
    color[:, :n] = other * (1 - t) + color[:, :n] * t
    kit.save_texture("farm_sky", color)


def face_in(verts, faces):
    p = verts[list(faces[len(faces) // 2])]
    toward = np.array([START[0], START[1], 1.5]) - p.mean(0)
    return faces if np.cross(p[1] - p[0], p[2] - p[0]) @ toward > 0 else [q[::-1] for q in faces]


def sky():
    bag = Bag()
    columns, rows = 64, 24
    u, t = np.meshgrid(np.linspace(0, 1, columns + 1), np.linspace(0, 1, rows + 1))
    az, el = (u * 2 - 1) * SKY["az"], SKY["low"] + t * (SKY["high"] - SKY["low"])
    v = np.stack([np.sin(az) * np.cos(el), np.cos(az) * np.cos(el), np.sin(el)], -1).reshape(-1, 3) * SKY["radius"]
    f = [(j * (columns + 1) + i, j * (columns + 1) + i + 1, (j + 1) * (columns + 1) + i + 1, (j + 1) * (columns + 1) + i) for j in range(rows) for i in range(columns)]
    bag.add("farm_sky", v, face_in(v, f), np.ones((len(v), 4)), np.tile([0.0, 0, 1], (len(v), 1)), np.stack([u, t], -1).reshape(-1, 2))
    columns, rows = 220, 14
    for k in range(len(valley.RANGES)):
        u, t = np.meshgrid(np.linspace(0, 1, columns + 1), np.linspace(0, 1, rows + 1))
        x, y, z = valley.range_shape(k, u, t)
        v = np.stack([x, y, z * TALLER], -1).reshape(-1, 3)
        f = [(j * (columns + 1) + i, j * (columns + 1) + i + 1, (j + 1) * (columns + 1) + i + 1, (j + 1) * (columns + 1) + i) for j in range(rows) for i in range(columns)]
        uv = np.stack([u, (k + 0.01 + 0.98 * t) / len(valley.RANGES)], -1).reshape(-1, 2)
        bag.add("farm_ranges", v, face_in(v, f), np.ones((len(v), 4)), np.tile([0.0, 0, 1], (len(v), 1)), uv)
    return bag


def ranges_texture():
    valley.RANGE_AZ = RANGE_AZ
    keep, valley.save_texture = valley.save_texture, lambda name, color: kit.save_texture("farm_ranges", color)
    valley.ranges_texture()
    valley.save_texture = keep


# ---------------------------------------------------------------- out

def materials():
    map_kit.materials()
    kit.material("land", texture=None)
    for name in ("land",):
        m = bpy.data.materials[name]
        nodes, links = m.node_tree.nodes, m.node_tree.links
        paint, square = nodes.new("ShaderNodeVertexColor"), nodes.new("ShaderNodeVectorMath")
        paint.layer_name, square.operation = "Paint", "MULTIPLY"
        shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        for k in (0, 1):
            links.new(paint.outputs[0], square.inputs[k])
        links.new(square.outputs[0], shader.inputs["Base Color"])
    for unused in ("water", "fog", "glow_cool"):
        kit.materials.pop(unused, None)
    kit.material("farm_ground", texture="farm_ground")
    kit.material("farm_sky", texture="farm_sky", unlit=True)
    kit.material("farm_ranges", texture="farm_ranges", unlit=True)


def main():
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    kit.setup(os.path.join(out, "Textures"))
    os.remove(os.path.join(out, "Textures", "pencil.png"))
    for d in (1, 2, 3):
        map_kit.SPHERES[d] = map_kit.sphere(d)
    built = [("farm_trees", trees()), ("farm_yard", yard()), ("farm_plants", plants()), ("farm_woods", woods()), ("farm_land", land()), ("farm_ground", ground()), ("farm_sky", sky())]
    ground_texture()
    ranges_texture()
    sky_texture()
    materials()
    one = Bag()
    put(one, loose_potato(), 0, 0, z=0)
    objects = [to_object(name, bag) for name, bag in built]
    objects += [to_object("farm_grass", grass(), True), to_object("farm_potato", one)]
    for obj in objects:
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
    kit.write_materials(os.path.join(out, "materials.json"))
    render(os.path.join(os.environ.get("POTATO_PREVIEW", HERE), "preview_farm.png"), (START[0], START[1], 1.55), (START[0] - 0.6, START[1] + 8, 1.75), lens=18)


if __name__ == "__main__":
    main()
