"""Builds the pub around the table: room, fireplace, bar, barrels, furniture, guests and the pint. Mid-poly and stylised:
flat faces, few of them, plain colours with a little pencil or wood texture. No ink lines, so the game board, which has
them, stays the thing you look at.

Run:  Blender -b --factory-startup -P BlenderSource/build_pub.py [-- name name ...]
Writes Assets/Art/Pub (FBX, textures, materials.json), pub.blend and preview_pub.png.

Unity import: scale 1, no rig, materials remapped by name. The menu "Mashed! > 5. Pub Ortamını Bağla" does it.
Axes and pivots: as in build_world.py. X/Y here is X/Z in the scene, scenery gets a 180 degree turn around Y. Everything
stands on Z = 0, which is the pub's floor. A grown-up is 10.5 tall and a table 5.4 high; Unity scales the whole pub. Guests look towards -Y here and +Z in Unity.
A guest is a set of loose parts, one FBX per guest. Each part has its pivot in the joint, so PubNpc.cs only has to turn it:
  base (seat and legs, never moves), body (hip), head (neck), arm_l/arm_r (shoulder), fore_l/fore_r (elbow),
  leg_l/leg_r (hip, only on guests that walk).  l and r are the guest's own left and right.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from potato_kit import *  # noqa: E402,F403
import potato_kit as kit  # noqa: E402
from build_world import PI, V, export, plank, prop, rad, raw, render, rock, wood_texture  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Pub")
ROOM = dict(x=46.0, back=42.0, front=-34.0, height=30.0)     # as modelled
SHIFT = -15.3       # moves the room towards the game table, so that its back wall stands at 26.7


def materials_for_pub():
    # A dim room: colours are darker than on the table.
    material("pub_wood", "A87C5C", texture="wood")
    material("pub_wood_dark", "6E4B38", texture="wood")
    material("pub_wood_light", "C79A70", texture="wood")
    material("pub_plaster", "A88F68")
    material("pub_stone", "6F6A66")
    material("pub_stone_dark", "504C4B")
    material("pub_stone_light", "8A8378")
    material("pub_iron", "3B3B42")
    material("pub_brass", "C7963A")
    material("pub_soot", "241C1A")
    material("pub_glass_green", "4E7A4A")
    material("pub_glass_blue", "46688A")
    material("pub_glass_red", "8E3B34")
    material("pub_night", "31507A", texture=None, glow=0.8)
    material("pub_flame", "FF8A2A", texture=None, glow=3.0)
    material("pub_flame_core", "FFD75A", texture=None, glow=4.0)
    material("pub_ember", "D8431A", texture=None, glow=1.8)
    material("pub_wax", "E3D3AC")
    material("pub_foam", "F6ECD6")
    material("pub_beer", "E09A2B", texture=None, glow=0.15)
    material("pub_rug", "7E2F2B")
    material("pub_rug_gold", "B98A3C")
    material("pub_leaf", "4F7A38")
    material("pub_ink", "1B1513", texture=None)


def box(c, center, size, mat, rotation=(0, 0, 0), bevel=0.0):
    return c.box(center, size, mat, rotation=rotation, outline=0, bevel=bevel)


def ball(c, center, radii, mat, segments=10, facing=None):
    return c.ellipsoid(center, radii, mat, facing=facing, outline=0, segments=segments)


def tube(c, points, radius, mat, sides=8, **more):
    return c.tube(points, radius, mat, sides=sides, outline=0, **more)


def beam(c, a, b, thickness, mat, rng):
    """Hand-hewn timber between two points."""
    a, b = V(a), V(b)
    d = b - a
    k = rng.uniform(0.94, 1.08)
    c.box((0, 0, 0), (thickness * k, thickness * k, d.length), mat, outline=0, bevel=thickness * 0.13)
    obj = c.parts[-1]
    obj.data.transform(Matrix.Translation((a + b) / 2) @ d.to_track_quat("Z", "X").to_matrix().to_4x4())


# ---------------------------------------------------------------- room

def pub_floor():
    c, rng = prop("pub_floor"), random.Random(3)
    x = -ROOM["x"]
    while x < ROOM["x"]:
        w = rng.uniform(2.6, 3.6)
        cuts = [ROOM["front"], rng.uniform(-14, -4), rng.uniform(10, 26), ROOM["back"] + 1]
        for a, b in zip(cuts, cuts[1:]):
            box(c, (x + w / 2, (a + b) / 2, -0.2 + rng.uniform(-0.05, 0.05)), (w - 0.1, b - a - 0.1, 0.4), rng.choice(["pub_wood", "pub_wood_dark", "pub_wood_dark"]), bevel=0.06)
        x += w
    box(c, (0, (ROOM["front"] + ROOM["back"]) / 2, -0.5), (ROOM["x"] * 2, ROOM["back"] - ROOM["front"], 0.3), "pub_soot")
    # Round rug in front of the fire.
    for r, mat, z in ((8.2, "pub_rug_gold", 0.05), (7.6, "pub_rug", 0.09), (4.6, "pub_rug_gold", 0.12), (4.1, "pub_rug", 0.15)):
        tube(c, [(-10, 29, 0), (-10, 29, z)], r, mat, sides=24)
    return c


def round_opening(c, x, y, z, r, rng, stones=16):
    for i in range(stones):
        a = 2 * PI * i / stones
        box(c, (x + math.cos(a) * r, y, z + math.sin(a) * r), (r * 0.37, 1.3, r * 0.27), rng.choice(["pub_stone", "pub_stone_light"]), rotation=(0, -a + PI / 2, 0), bevel=0.12)


def pub_walls():
    """Stone foot, plaster and timber. The back wall has round windows and a round green door."""
    c, rng = prop("pub_walls"), random.Random(5)
    X, back, front, H = ROOM["x"], ROOM["back"], ROOM["front"], ROOM["height"]
    box(c, (0, back + 1, H / 2), (X * 2 + 4, 1.4, H), "pub_plaster")
    for s in (-1, 1):
        box(c, (s * (X + 1), (back + front) / 2, H / 2), (1.4, back - front, H), "pub_plaster")
    # Stone foot.
    for row in range(3):
        z = 0.75 + row * 1.4
        x = -X + (row % 2) * 1.2
        while x < X:
            w = rng.uniform(2.0, 3.4)
            box(c, (x + w / 2, back + 0.15, z), (w - 0.12, 0.9 + rng.uniform(-0.15, 0.2), 1.3), rng.choice(["pub_stone", "pub_stone_dark", "pub_stone_light"]), bevel=0.16)
            x += w
        for s in (-1, 1):
            y = -8 + (row % 2) * 1.2
            while y < back:
                w = rng.uniform(2.2, 3.6)
                box(c, (s * (X + 0.15), y + w / 2, z), (0.9 + rng.uniform(-0.15, 0.2), w - 0.12, 1.3), rng.choice(["pub_stone", "pub_stone_dark"]), bevel=0.16)
                y += w
    # Timber frame.
    for i, x in enumerate((-45, -34, -21, 1, 13, 29, 45)):
        beam(c, (x, back - 0.1, 0), (x, back - 0.1, H), 1.5, "pub_wood_dark", rng)
        for s in (-1, 1):
            if abs(x + s * 5) < X:
                beam(c, (x, back - 0.1, 17.5), (x + s * 5, back - 0.1, 22.5), 0.9, "pub_wood_dark", rng)
    for z in (4.7, 22.8):
        beam(c, (-X, back - 0.2, z), (X, back - 0.2, z), 1.2, "pub_wood_dark", rng)
    for s in (-1, 1):
        for y in (-6, 8, 22, 36):
            beam(c, (s * X, y, 0), (s * X, y, H), 1.5, "pub_wood_dark", rng)
        beam(c, (s * X, front, 4.7), (s * X, back, 4.7), 1.2, "pub_wood_dark", rng)
    # Windows with the night behind them.
    for x in (-27.5, 7):
        tube(c, [(x, back + 0.4, 12), (x, back + 0.15, 12)], 3.0, "pub_night", sides=20)
        round_opening(c, x, back + 0.1, 12, 3.2, rng)
        beam(c, (x - 3, back - 0.05, 12), (x + 3, back - 0.05, 12), 0.35, "pub_wood_dark", rng)
        beam(c, (x, back - 0.05, 9), (x, back - 0.05, 15), 0.35, "pub_wood_dark", rng)
    # Door.
    x, r = -40, 5.2
    tube(c, [(x, back + 0.4, r), (x, back - 0.1, r)], r, material("pub_door", "3F6A3C", texture="wood"), sides=26)
    round_opening(c, x, back - 0.1, r, r + 0.5, rng, stones=22)
    for dx in (-2.6, 0, 2.6):
        box(c, (x + dx, back - 0.2, r), (0.12, 0.12, 9.2 - abs(dx)), "pub_wood_dark")
    ball(c, (x, back - 0.5, r), (0.5, 0.5, 0.5), "pub_brass")
    # Shields and antlers for the menu camera, which looks higher.
    for x, a, b in ((-3.5, "pub_glass_red", "pub_brass"), (21, "pub_glass_blue", "pub_iron")):
        tube(c, [(x, back - 0.4, 14), (x, back - 0.9, 14)], [2.1, 1.7], a, sides=16)
        c.ring((x, back - 0.8, 14), 2.1, 0.22, b, facing=FRONT, steps=18, sides=6)
        ball(c, (x, back - 1.0, 14), (0.55, 0.4, 0.55), b)
        for s in (-1, 1):
            beam(c, (x - s * 3, back - 0.35, 10.8), (x + s * 3, back - 0.35, 17.2), 0.26, "pub_wood_light", rng)
            tube(c, [(x + s * 3, back - 0.35, 17.2), (x + s * 3.7, back - 0.35, 18.0)], [0.42, 0.02], "pub_iron", sides=4)
    return c


def pub_beams():
    c, rng = prop("pub_beams"), random.Random(6)
    H = ROOM["height"]
    for y in (4, 16, 28, 40):
        beam(c, (-ROOM["x"], y, H - 5), (ROOM["x"], y, H - 5), 1.9, "pub_wood_dark", rng)
    for x in (-24, 0, 24):
        beam(c, (x, -8, H - 3.2), (x, ROOM["back"], H - 3.2), 1.5, "pub_wood_dark", rng)
    # Hams, onions and herbs hang from them.
    for i, x in enumerate((-30, -19, -8, 9, 19, 31)):
        y = 27.6
        tube(c, [(x, y, H - 6), (x, y, H - 8.6)], 0.08, "pub_wood_light", sides=5)
        if i % 3 == 0:
            tube(c, [(x, y, H - 8.4), (x, y, H - 9.4), (x, y, H - 11)], [0.25, 1.0, 0.65], material("pub_ham", "9A4A36"), sides=9, smooth=2)
        elif i % 3 == 1:
            for k in range(6):
                ball(c, (x + math.cos(k * 2.2) * 0.4, y + math.sin(k * 2.2) * 0.4, H - 8.6 - k * 0.42), (0.45, 0.45, 0.42), "pub_wax", 8)
        else:
            for k in range(7):
                tube(c, [(x, y, H - 8.4), (x + math.cos(k) * 0.7, y + math.sin(k) * 0.7, H - 10.6)], [0.06, 0.3], "pub_leaf", sides=5)
    return c


def pub_fireplace():
    """Stands against the back wall, its opening towards -Y. Pivot on the floor in the middle of the opening."""
    c, rng = prop("pub_fireplace"), random.Random(11)
    w, h, d = 5.0, 6.4, 3.6
    box(c, (0, d - 0.3, h / 2), (w * 2, 0.4, h + 2), "pub_soot")
    box(c, (0, 0.4, 0.25), (w * 2 + 6, d * 2 + 2.6, 0.5), "pub_stone_dark", bevel=0.15)
    for s in (-1, 1):
        for row in range(5):
            z = 0.5 + 1.35 * row + 0.65
            box(c, (s * (w + 1.0), 1.0, z), (2.6 + rng.uniform(-0.2, 0.2), d * 1.5, 1.28), rng.choice(["pub_stone", "pub_stone_light", "pub_stone_dark"]), rotation=(0, 0, rng.uniform(-0.03, 0.03)), bevel=0.18)
    stones = 11
    for i in range(stones):
        a = PI * i / (stones - 1)
        box(c, (math.cos(a) * (w + 0.7), 0.9, h - 1.2 + math.sin(a) * 2.6), (1.9, d * 1.45, 1.7), rng.choice(["pub_stone", "pub_stone_light"]), rotation=(0, PI / 2 - a, 0), bevel=0.18)
    box(c, (0, 0.6, h + 3.2), (w * 2 + 6, d * 1.7, 1.1), "pub_wood_dark", bevel=0.16)
    for row in range(8):
        z = h + 4.4 + row * 1.5
        k = 1 - row * 0.045
        for i in range(4):
            box(c, ((i - 1.5) * 3.1 * k + (row % 2) * 0.5, 1.6, z), (3.0 * k, d * 1.2, 1.42), rng.choice(["pub_stone", "pub_stone_dark", "pub_stone_light"]), bevel=0.17)
    # Things on the mantelpiece.
    for x, mat in ((-5.4, "pub_brass"), (-4.2, "pub_brass"), (4.6, "pub_glass_green")):
        tube(c, [(x, -1.2, h + 3.75), (x, -1.2, h + 4.6), (x, -1.2, h + 5.3)], [0.42, 0.42, 0.16], mat, sides=8)
    # Logs, embers and the fire itself.
    for i, (x, a) in enumerate(((-1.4, 0.2), (0.2, -0.25), (1.6, 0.1))):
        tube(c, [(x - 1.6, 0.6 + i * 0.35, 0.95), (x + 1.6, 0.6 + a + i * 0.35, 1.05)], 0.48, "pub_wood_dark", sides=8)
    tube(c, [(-1.9, 1.5, 1.6), (1.7, 0.7, 1.75)], 0.44, "pub_wood_dark", sides=8)
    for i in range(16):
        ball(c, (rng.uniform(-3, 3), rng.uniform(0, 2), 0.62), (0.34, 0.3, 0.2), "pub_ember", 6)
    for x, y, s in ((-1.6, 1.2, 0.8), (0.1, 1.1, 1.2), (1.6, 1.3, 0.9), (-0.7, 0.7, 0.6), (0.9, 0.6, 0.65)):
        tube(c, [(x, y, 1.3), (x + 0.1, y, 2.0 * s + 0.9), (x - 0.12, y, 2.9 * s + 1.0), (x + 0.1, y, 4.2 * s + 1.1)], [0.5 * s, 0.85 * s, 0.5 * s, 0.02], "pub_flame", sides=7, smooth=2)
        tube(c, [(x, y - 0.55 * s, 1.3), (x, y - 0.7 * s, 1.8 * s + 0.8), (x, y - 0.4 * s, 2.7 * s + 1.0)], [0.3 * s, 0.48 * s, 0.02], "pub_flame_core", sides=6, smooth=2)
    # Kettle on a hook.
    tube(c, [(3.0, 0.4, 6.2), (3.0, 0.4, 4.6)], 0.08, "pub_iron", sides=5)
    tube(c, [(3.0, 0.4, 2.7), (3.0, 0.4, 3.0), (3.0, 0.4, 3.8), (3.0, 0.4, 4.3)], [0.6, 1.0, 1.05, 0.75], "pub_iron", sides=10)
    return c


def barrel(c, x, y, z, r, h, lying=False, tap=False):
    """Lying barrels point their lid towards -Y."""
    axis = V((0, -1, 0)) if lying else UP
    base = V((x, y + h / 2, z + r)) if lying else V((x, y, z))
    n = 12
    stations = ((0, 0.84), (0.25, 0.97), (0.5, 1.0), (0.75, 0.97), (1, 0.84))
    tube(c, [base + axis * h * t for t, _ in stations], [r * k for _, k in stations], "pub_wood", sides=n)
    for t, k in ((0.06, 0.88), (0.3, 1.0), (0.7, 1.0), (0.94, 0.88)):
        tube(c, [base + axis * h * (t - 0.035), base + axis * h * (t + 0.035)], r * k * 1.035, "pub_iron", sides=n)
    end = base + axis * h
    tube(c, [end - axis * 0.02, end + axis * 0.03], r * 0.74, "pub_wood_light", sides=n)
    if tap:
        p = end - UP * r * 0.42
        tube(c, [p, p + axis * r * 0.4], r * 0.09, "pub_brass", sides=6)
        tube(c, [p + axis * r * 0.32, p + axis * r * 0.32 - UP * r * 0.22], r * 0.07, "pub_brass", sides=6)
        box(c, p + axis * r * 0.25 + UP * r * 0.16, (r * 0.3, r * 0.08, r * 0.08), "pub_brass")


def pub_barrels():
    """A rack of kegs with a few loose ones in front. Pivot on the floor, back to the wall."""
    c = prop("pub_barrels")
    for x in (-4.6, 0, 4.6):
        barrel(c, x, 0, 0.6, 2.2, 5.4, lying=True, tap=True)
    for x in (-2.3, 2.3):
        barrel(c, x, 0, 4.5, 2.2, 5.4, lying=True, tap=True)
    for x in (-7.2, 7.2):
        box(c, (x, 0, 0.9), (0.7, 5.6, 1.8), "pub_wood_dark", bevel=0.08)
    box(c, (0, 0, 0.3), (15, 4.6, 0.6), "pub_wood_dark", bevel=0.08)
    barrel(c, 8.6, -3.4, 0, 1.7, 4.4)
    barrel(c, -8.4, -3.0, 0, 1.5, 3.8)
    return c


def pub_bar():
    """Counter with a shelf wall behind it. Pivot on the floor in the middle of the counter; guests stand at -Y."""
    c, rng = prop("pub_bar"), random.Random(14)
    w = 11.0
    box(c, (0, 0, 2.9), (w * 2, 2.6, 5.8), "pub_wood_dark", bevel=0.1)
    for i in range(9):
        box(c, (-w + 1.25 + i * 2.44, -1.36, 2.9), (2.1, 0.2, 4.6), "pub_wood", bevel=0.08)
    box(c, (0, -0.15, 6.05), (w * 2 + 1, 3.6, 0.55), "pub_wood_light", bevel=0.12)
    tube(c, [(-w, -1.9, 0.9), (w, -1.9, 0.9)], 0.14, "pub_brass", sides=6)
    # Mugs, a loaf and a candle on the counter.
    for x in (-8.6, -7.5, -6.6, 5.2, 6.4):
        mug(c, V((x, rng.uniform(-0.9, 0.3), 6.32)), 0.75, foam=x < -7)
    ball(c, (2.2, -0.4, 6.75), (0.95, 0.6, 0.5), material("pub_bread", "A8713A"), 9)
    small_candle(c, V((0, -0.6, 6.32)), 0.9)
    # Shelves with bottles and jugs.
    y = 7.2
    for s in (-1, 1):
        box(c, (s * w, y, 7), (0.6, 1.9, 14), "pub_wood_dark", bevel=0.08)
    for row, z in enumerate((5.0, 8.4, 11.8)):
        box(c, (0, y, z), (w * 2, 1.9, 0.4), "pub_wood", bevel=0.06)
        x = -w + 1.2
        while x < w - 0.9:
            kind = rng.random()
            h, r = rng.uniform(1.4, 2.2), rng.uniform(0.32, 0.48)
            mat = rng.choice(["pub_glass_green", "pub_glass_blue", "pub_glass_red", "pub_brass", "pub_wax"])
            if kind < 0.7:
                tube(c, [(x, y, z + 0.2), (x, y, z + 0.2 + h * 0.55), (x, y, z + 0.2 + h * 0.72), (x, y, z + 0.2 + h)], [r, r, r * 0.34, r * 0.34], mat, sides=7)
            else:
                tube(c, [(x, y, z + 0.2), (x, y, z + 0.7), (x, y, z + 1.3), (x, y, z + 1.5)], [r * 0.9, r * 1.5, r * 1.1, r * 1.25], "pub_plaster", sides=8)
            x += rng.uniform(1.15, 1.9)
    return c


def small_candle(c, p, s=1.0):
    tube(c, [p, p + UP * 0.12 * s], 0.5 * s, "pub_brass", sides=9)
    tube(c, [p, p + UP * 1.1 * s], 0.24 * s, "pub_wax", sides=7)
    q = p + UP * 1.12 * s
    tube(c, [q, q + UP * 0.2 * s, q + UP * 0.62 * s], [0.06 * s, 0.16 * s, 0.01], "pub_flame_core", sides=6)


def mug(c, p, s=1.0, foam=True, handle=1):
    """Wooden pint: staves, two hoops, a handle and a head of foam. p is the middle of the bottom."""
    n = 9
    for i in range(n):
        a = 2 * PI * i / n
        d = V((math.cos(a), math.sin(a), 0))
        box(c, p + d * 0.46 * s + UP * 0.62 * s, (0.13 * s, 0.33 * s, 1.24 * s), "pub_wood_light" if i % 2 else "pub_wood", rotation=(0, 0, a), bevel=0.02 * s)
    tube(c, [p + UP * 0.02, p + UP * 0.12 * s], 0.46 * s, "pub_wood_dark", sides=n)
    for z in (0.26, 1.0):
        tube(c, [p + UP * (z - 0.06) * s, p + UP * (z + 0.06) * s], 0.56 * s, "pub_iron", sides=12)
    tube(c, [p + V((handle * 0.5, 0, 1.0)) * s, p + V((handle * 0.95, 0, 0.95)) * s, p + V((handle * 0.98, 0, 0.42)) * s, p + V((handle * 0.5, 0, 0.3)) * s], 0.09 * s, "pub_wood_dark", sides=6, smooth=2)
    if foam:
        for i in range(8):
            a, r = i * 2.4, 0.36 * math.sqrt(i / 8)
            ball(c, p + V((math.cos(a) * r, math.sin(a) * r, 1.24 + 0.05 * (i % 3))) * s, (0.24 * s, 0.24 * s, 0.17 * s), "pub_foam", 8)
        ball(c, p + V((-0.4, -0.38, 1.02)) * s, (0.1 * s, 0.08 * s, 0.2 * s), "pub_foam", 6)
    else:
        tube(c, [p + UP * 1.02 * s, p + UP * 1.06 * s], 0.42 * s, "pub_beer", sides=9)


def pub_pint():
    """The pint the server brings. Pivot in the middle of the bottom."""
    c = prop("pub_pint")
    mug(c, V((0, 0, 0)), 1.25)
    return c


def pub_table():
    c, rng = prop("pub_table"), random.Random(17)
    r = 4.3
    tube(c, [(0, 0, 5.0), (0, 0, 5.4)], r, "pub_wood_light", sides=16)
    c.ring((0, 0, 5.2), r, 0.17, "pub_iron", facing=UP, steps=16, sides=5)
    for x in (-2.1, -0.7, 0.7, 2.1):
        box(c, (x, 0, 5.405), (0.06, 2 * math.sqrt(r * r - x * x) - 0.3, 0.03), "pub_wood_dark")
    tube(c, [(0, 0, 0.5), (0, 0, 2.2), (0, 0, 5.0)], [0.8, 0.55, 0.9], "pub_wood_dark", sides=8)
    for i in range(3):
        a = 2 * PI * i / 3 + 0.4
        tube(c, [(0, 0, 0.9), (math.cos(a) * 2.6, math.sin(a) * 2.6, 0.25)], [0.42, 0.3], "pub_wood_dark", sides=6)
    small_candle(c, V((0.2, 0.3, 5.42)), 1.15)
    tube(c, [(-1.4, 1.5, 5.42), (-1.4, 1.5, 5.55)], [0.9, 1.05], "pub_iron", sides=11)
    ball(c, (-1.5, 1.5, 5.75), (0.55, 0.4, 0.32), material("pub_bread", "A8713A"), 8)
    mug(c, V((1.8, 1.2, 5.42)), 0.8, foam=False)
    return c


def pub_stool():
    c = prop("pub_stool")
    tube(c, [(0, 0, 2.85), (0, 0, 3.2)], [1.25, 1.35], "pub_wood", sides=11)
    for i in range(3):
        a = 2 * PI * i / 3 + 0.5
        tube(c, [(math.cos(a) * 0.7, math.sin(a) * 0.7, 2.9), (math.cos(a) * 1.25, math.sin(a) * 1.25, 0)], [0.2, 0.16], "pub_wood_dark", sides=6)
    return c


def pub_torch():
    """Wall torch. Pivot on the wall, the flame towards -Y."""
    c = prop("pub_torch")
    box(c, (0, -0.1, 0), (0.7, 0.2, 1.8), "pub_iron", bevel=0.05)
    tube(c, [(0, -0.1, -0.4), (0, -1.0, -0.5), (0, -1.3, 0.1)], 0.13, "pub_iron", sides=6)
    tube(c, [(0, -1.3, -0.9), (0, -1.3, 1.1)], [0.2, 0.32], "pub_wood_dark", sides=7)
    tube(c, [(0, -1.3, 0.8), (0, -1.3, 1.3)], [0.42, 0.5], "pub_iron", sides=8)
    tube(c, [(0, -1.3, 1.2), (0.05, -1.3, 1.9), (-0.08, -1.3, 2.7), (0.05, -1.3, 3.6)], [0.38, 0.62, 0.36, 0.02], "pub_flame", sides=7, smooth=2)
    tube(c, [(0, -1.6, 1.3), (0, -1.75, 1.8), (0, -1.5, 2.6)], [0.2, 0.32, 0.02], "pub_flame_core", sides=6, smooth=2)
    return c


# ---------------------------------------------------------------- guests

class Guest:
    """Parts of one guest around their joints. k scales a 10.5 high grown-up to the guest's height."""

    def __init__(self, name, height, width, skin_, hair, cloth, trousers, seated=True):
        self.name, self.k, self.w = name, height / 10.5, width
        self.seated = seated
        self.skin = material("npc_skin_" + skin_, skin_)
        self.hair = material("npc_hair_" + hair, hair)
        self.cloth = material("npc_cloth_" + cloth, cloth)
        self.trousers = material("npc_cloth_" + trousers, trousers)
        self.boots = material("npc_boots", "3A2A20")
        self.belt = material("npc_belt", "4A3222")
        self.hip = 3.55 if seated else 4.7 * self.k
        self.parts = {}

    def part(self, name, pivot):
        c = prop(f"{self.name}_{name}")
        self.parts[name] = (c, V(pivot))
        return c

    def build(self, face, extra=None):
        k, w = self.k, self.w
        shoulder_x, shoulder_z = 1.28 * k * w + 0.12, 2.95 * k
        base = self.part("base", (0, 0, 0))
        if self.seated:
            ball(base, (0, 0.05, self.hip - 0.05), (1.15 * k * w, 1.0 * k * w, 0.55 * k), self.trousers)
            for s in (-1, 1):
                knee = V((s * 0.72 * k * w, -2.25 * k, self.hip + 0.05))
                foot = V((s * 0.8 * k * w, -2.2 * k, 0.45))
                tube(base, [(s * 0.55 * k * w, -0.2, self.hip), knee], [0.62 * k, 0.5 * k], self.trousers, sides=7)
                tube(base, [knee, foot], [0.5 * k, 0.36 * k], self.trousers, sides=7)
                box(base, (foot.x, foot.y - 0.35 * k, 0.3), (0.72 * k, 1.5 * k, 0.6), self.boots, bevel=0.14)
        else:
            ball(base, (0, 0, self.hip), (1.0 * k * w, 0.85 * k * w, 0.6 * k), self.trousers)
            for name, s in (("leg_l", 1), ("leg_r", -1)):
                leg = self.part(name, (s * 0.52 * k * w, 0, self.hip))
                tube(leg, [(0, 0, 0), (0, -0.08, -2.2 * k), (0, 0, -self.hip + 0.5)], [0.6 * k, 0.45 * k, 0.36 * k], self.trousers, sides=7)
                box(leg, (0, -0.35 * k, -self.hip + 0.3), (0.72 * k, 1.5 * k, 0.6), self.boots, bevel=0.14)

        body = self.part("body", (0, 0, self.hip))
        tube(body, [(0, 0, -0.25 * k), (0, 0, 0.3 * k), (0, 0, 1.5 * k), (0, 0, 2.7 * k), (0, 0, 3.25 * k)],
             [1.02 * k * w, 1.2 * k * w, 1.22 * k * w, 1.02 * k * w, 0.42 * k], self.cloth, sides=9)
        tube(body, [(0, 0, 0.32 * k), (0, 0, 0.62 * k)], 1.27 * k * w, self.belt, sides=9)
        box(body, (0, -1.27 * k * w, 0.47 * k), (0.5 * k, 0.12, 0.42 * k), "pub_brass", bevel=0.03)
        tube(body, [(0, 0, 3.0 * k), (0, 0, 3.55 * k)], 0.4 * k, self.skin, sides=7)

        head = self.part("head", (0, 0, self.hip + 3.4 * k))
        self.head(head, face)

        for side, s in (("l", 1), ("r", -1)):  # Looking at -Y, the guest's left hand is at +X.
            arm = self.part("arm_" + side, (s * shoulder_x, 0, self.hip + shoulder_z))
            elbow = V((s * 0.12 * k, 0, -1.55 * k))
            ball(arm, (0, 0, -0.05 * k), (0.52 * k, 0.55 * k, 0.55 * k), self.cloth, 8)
            tube(arm, [(0, 0, 0), elbow], [0.46 * k, 0.38 * k], self.cloth, sides=7)
            fore = self.part("fore_" + side, V((s * shoulder_x, 0, self.hip + shoulder_z)) + elbow)
            tube(fore, [(0, 0, 0.08 * k), (0, 0, -1.25 * k)], [0.38 * k, 0.32 * k], self.cloth, sides=7)
            tube(fore, [(0, 0, -1.1 * k), (0, 0, -1.3 * k)], 0.38 * k, self.belt, sides=7)
            ball(fore, (0, -0.04 * k, -1.62 * k), (0.34 * k, 0.4 * k, 0.42 * k), self.skin, 8)
            ball(fore, (-s * 0.28 * k, -0.2 * k, -1.5 * k), (0.13 * k, 0.15 * k, 0.24 * k), self.skin, 6)
        if extra:
            extra(self, k, w)
        return self

    def head(self, c, face):
        k = self.k
        r = 1.08 * k
        m = V((0, -0.08 * k, 0.95 * k))
        ball(c, m, (r * 0.94, r, r * 1.05), self.skin, 11)
        for s in (-1, 1):
            ball(c, m + V((s * 0.36 * k, -r * 0.9, 0.16 * k)), (0.15 * k, 0.1 * k, 0.19 * k), "pub_foam", 8)
            ball(c, m + V((s * 0.35 * k, -r * 0.98, 0.15 * k)), (0.08 * k, 0.06 * k, 0.11 * k), "pub_ink", 6)
            box(c, m + V((s * 0.37 * k, -r * 0.94, 0.47 * k)), (0.42 * k, 0.16 * k, 0.12 * k), self.hair, rotation=(0, s * 0.18, 0))
            ears = face.get("ears", 0.2)
            tube(c, [m + V((s * r * 0.86, 0.02, 0.0)), m + V((s * (r * 0.95 + ears * k), 0.18 * k, (0.12 + ears) * k))], [0.24 * k, 0.04 if ears > 0.25 else 0.16 * k], self.skin, sides=6)
        nose = face.get("nose", 0.24)
        ball(c, m + V((0, -r - nose * 0.4 * k, -0.08 * k)), (nose * 0.85 * k, nose * k, nose * 0.95 * k), material("npc_nose", "C27C5C"), 8)
        style = face.get("hair", "short")
        if style != "bald":
            tube(c, [m + V((0, 0.1 * k, 0.28 * k)), m + V((0, 0.12 * k, 0.75 * k)), m + V((0, 0.1 * k, 1.18 * k))], [r * 1.05, r * 0.92, r * 0.25], self.hair, sides=10)
            ball(c, m + V((0, 0.42 * k, 0.05 * k)), (r * 0.95, r * 0.75, r * 0.95), self.hair, 9)
        if style == "curly":
            for i in range(11):
                a = 2 * PI * i / 11
                ball(c, m + V((math.cos(a) * r * 0.85, math.sin(a) * r * 0.75 + 0.12 * k, (0.62 + 0.25 * (i % 2)) * k)), (0.36 * k, 0.36 * k, 0.34 * k), self.hair, 7)
        if style == "long":
            for s in (-1, 1):
                tube(c, [m + V((s * r * 0.82, 0.05, 0.4 * k)), m + V((s * r * 1.0, 0.12, -0.6 * k)), m + V((s * r * 0.85, 0.05, -1.7 * k))], [0.3 * k, 0.34 * k, 0.06 * k], self.hair, sides=6)
            tube(c, [m + V((0, 0.62 * k, 0.4 * k)), m + V((0, 0.95 * k, -0.8 * k)), m + V((0, 0.8 * k, -2.0 * k))], [0.75 * k, 0.8 * k, 0.2 * k], self.hair, sides=8)
        if style == "bun":
            ball(c, m + V((0, 0.75 * k, 0.95 * k)), (0.5 * k, 0.5 * k, 0.48 * k), self.hair, 8)
        beard = face.get("beard", 0)
        if beard:
            tube(c, [m + V((0, -0.42 * k, -0.2 * k)), m + V((0, -0.66 * k, -0.62 * k)), m + V((0, -0.8 * k, (-0.7 - beard * 0.55) * k)), m + V((0, -0.85 * k, (-0.8 - beard) * k))],
                 [0.82 * k, 0.86 * k, 0.6 * k, 0.05 * k], self.hair, sides=8)
            for s in (-1, 1):
                tube(c, [m + V((0, -r * 1.02, -0.3 * k)), m + V((s * 0.45 * k, -r * 1.0, -0.36 * k)), m + V((s * 0.8 * k, -r * 0.85, -0.62 * k))], [0.17 * k, 0.17 * k, 0.03], self.hair, sides=6)
        else:
            tube(c, [m + V((-0.25 * k, -r * 0.93, -0.42 * k)), m + V((0, -r * 0.96, -0.5 * k)), m + V((0.25 * k, -r * 0.93, -0.42 * k))], 0.05 * k, "pub_ink", sides=5)
        hat = face.get("hat")
        if hat == "helmet":
            tube(c, [m + V((0, 0.05, 0.36 * k)), m + V((0, 0.05, 0.8 * k)), m + V((0, 0.05, 1.32 * k))], [r * 1.14, r * 1.02, 0.12 * k], "pub_iron", sides=10)
            c.ring(m + V((0, 0.05, 0.4 * k)), r * 1.13, 0.12 * k, "pub_brass", facing=UP, steps=12, sides=5)
        elif hat == "hood":
            hood = self.cloth
            tube(c, [m + V((0, 0.35 * k, -1.0 * k)), m + V((0, 0.32 * k, -0.2 * k)), m + V((0, 0.35 * k, 0.6 * k)), m + V((0, 0.55 * k, 1.35 * k))], [1.35 * k, 1.12 * k, 1.12 * k, 0.12 * k], hood, sides=10)
            c.ring(m + V((0, -0.55 * k, 0.12 * k)), 0.98 * k, 0.22 * k, hood, facing=V((0, -1, 0.1)), steps=14, sides=6)
        elif hat == "cap":
            tube(c, [m + V((0, 0.0, 0.5 * k)), m + V((0, 0.05, 0.75 * k)), m + V((0.25 * k, 0.1, 1.2 * k)), m + V((0.75 * k, 0.15, 1.45 * k))], [r * 1.12, r * 1.04, 0.55 * k, 0.05], material("npc_cap", "8E3B34"), sides=9)
            tube(c, [m + V((0.4 * k, -0.75 * k, 0.85 * k)), m + V((0.75 * k, -0.6 * k, 1.9 * k))], [0.09 * k, 0.02], "pub_foam", sides=5)

    def objects(self):
        out = []
        for name, (c, pivot) in self.parts.items():
            obj = c.finish()
            obj.data.shade_flat()
            obj.location = pivot
            out.append(obj)
        return out


def apron(guest, k, w):
    body, white = guest.parts["body"][0], material("npc_apron", "CFC2A4")
    tube(body, [(0, -0.2 * k, -1.9 * k), (0, -0.16 * k, 0.4 * k), (0, -0.14 * k, 1.6 * k), (0, -0.12 * k, 2.3 * k)], [1.2 * k * w, 1.2 * k * w, 1.14 * k * w, 0.9 * k * w], white, sides=9)


def skirt(guest, k, w):
    base = guest.parts["base"][0]
    tube(base, [(0, 0, guest.hip + 0.5 * k), (0, 0, guest.hip - 1.2 * k), (0, 0, 1.5 * k)], [1.1 * k * w, 1.55 * k * w, 1.95 * k * w], guest.trousers, sides=11)
    apron(guest, k, w)


def cloak(guest, k, w):
    body = guest.parts["body"][0]
    tube(body, [(0, 0.35 * k, -1.0 * k), (0, 0.3 * k, 1.4 * k), (0, 0.12 * k, 3.1 * k)], [1.7 * k * w, 1.5 * k * w, 0.75 * k], guest.trousers, sides=9)
    ball(body, (0, -0.72 * k, 2.95 * k), (0.2 * k, 0.12 * k, 0.2 * k), "pub_brass", 7)


def npc_dwarf():
    return Guest("npc_dwarf", 8.6, 1.28, "C98F68", "9A4A22", "5E3A34", "4A4038").build(dict(beard=2.0, nose=0.34, hat="helmet"))


def npc_greybeard():
    return Guest("npc_greybeard", 8.4, 1.2, "C08A6A", "A9A39A", "3F5148", "3E342C").build(dict(beard=2.5, nose=0.36, hair="bald"))


def npc_halfling():
    return Guest("npc_halfling", 7.4, 1.05, "D9A47C", "6B4226", "6E7A3A", "5A4630").build(dict(hair="curly", ears=0.3, nose=0.24))


def npc_ranger():
    return Guest("npc_ranger", 10.2, 0.96, "BE8F70", "2E241E", "3C4A36", "33302C").build(dict(hat="hood", beard=0.35, nose=0.22), cloak)


def npc_elf():
    return Guest("npc_elf", 10.4, 0.88, "E0B898", "D3B26A", "4C6478", "3D4A55").build(dict(hair="long", ears=0.6, nose=0.18), cloak)


def npc_farmer():
    return Guest("npc_farmer", 9.6, 1.12, "C98F6C", "7A4E2A", "8A6A3C", "4C4238").build(dict(beard=0.5, nose=0.3, hat="cap"))


def npc_barkeep():
    return Guest("npc_barkeep", 10.4, 1.3, "D09A76", "54392A", "7C6248", "443A34", seated=False).build(dict(beard=0.6, nose=0.32, hair="bald"), apron)


def npc_server():
    return Guest("npc_server", 9.8, 0.94, "D8A47E", "9C4E24", "73443C", "4B5A48", seated=False).build(dict(hair="bun", nose=0.2), skirt)


ALL = [pub_floor, pub_walls, pub_beams, pub_fireplace, pub_barrels, pub_bar, pub_table, pub_stool, pub_torch, pub_pint,
       npc_dwarf, npc_greybeard, npc_halfling, npc_ranger, npc_elf, npc_farmer, npc_barkeep, npc_server]


# ---------------------------------------------------------------- export and preview

def export_parts(objects, path):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    setup(os.path.join(out, "Textures"))
    wood_texture()
    materials_for_pub()
    built = {}
    for build in ALL:
        if wanted and build.__name__ not in wanted:
            continue
        made = build()
        if isinstance(made, Guest):
            objects = made.objects()
        else:
            obj = made.finish()
            obj.data.shade_flat()
            objects = [obj]
        name = build.__name__
        export_parts(objects, os.path.join(out, "Models", name + ".fbx"))
        built[name] = objects
        print("BUILT", name, "tris", sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons), "parts", len(objects))
    for settings in kit.materials.values():
        settings["lit"] = True  # Soft light instead of the board's toon bands.
    write_materials(os.path.join(out, "materials.json"))

    place = os.environ.get("POTATO_PREVIEW", HERE)

    def put(name, x, y, z=0.0, turn=0.0):
        """Copies, so that one model can stand in several places. The originals are hidden."""
        for obj in built.get(name, []):
            copy = obj.copy()
            copy.hide_render = False
            bpy.context.collection.objects.link(copy)
            copy.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Translation(obj.location)

    for objects in built.values():
        for obj in objects:
            obj.hide_render = True
    for name, x, y, turn in LAYOUT:
        put(name, x, y, 0, rad(turn))
        if name.startswith("npc_") and name not in ("npc_barkeep", "npc_server"):
            put("pub_stool", x, y)
    for x in (1, 13):
        put("pub_torch", x, ROOM["back"] + SHIFT - 1, 6.2)
    render(os.path.join(place, "preview_pub.png"), (0, -17.1, 14.2), (0, 12, 0), lens=30)
    guests = [n for n in built if n.startswith("npc_")]
    for i, name in enumerate(guests):
        put(name, -21 + i * 6, -60)
    render(os.path.join(place, "preview_guests.png"), (0, -92, 9), (0, -60, 5), size=(1800, 560), lens=26)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(place, "pub.blend"))


# Name, X, Y, turn in pub units. Same as in PubArt.cs, which builds this room in Unity 1.8 times as large around the game
# table. The origin is the floor under the middle of that table. Guests at 0 look towards it.
LAYOUT = [
    ("pub_floor", 0, SHIFT, 0), ("pub_walls", 0, SHIFT, 0), ("pub_beams", 0, SHIFT, 0),
    ("pub_fireplace", -11, 23.2, 0), ("pub_barrels", -27, 22.7, 0), ("pub_bar", 25, 17.8, 0),
    ("pub_table", -15.6, 12.2, 0), ("pub_table", 1.1, 17.8, 40), ("pub_table", 15.8, 11.1, 80),
    ("npc_dwarf", -20.6, 14.7, 60), ("npc_halfling", -16.1, 17.6, 5), ("npc_farmer", -10.2, 13.7, -72),
    ("npc_ranger", -2.2, 22.4, 34), ("npc_greybeard", 6.5, 18.9, -80),
    ("npc_elf", 11.2, 13.6, 55), ("npc_dwarf", 20.8, 12.6, -72),
    ("npc_barkeep", 17.5, 20.8, 0), ("npc_server", 9.5, 20.5, 40),
]


if __name__ == "__main__":
    main()
