"""Builds the tavern table, the grassy arena, the 3D card, the table furniture and the spell models.

Run:  Blender -b --factory-startup -P BlenderSource/build_world.py [-- name name ...]
Writes Assets/Art/World (FBX, textures, materials.json), dunya.blend and preview_world.png.

Unity import: scale 1 (1 Blender metre = 1 Unity unit), no rig, no animation, materials remapped by name. The menu
"Mashed! > 4. Dünya ve Efektleri Bağla" does all of that.
Axes: scenery is laid out in Unity's X/Z on Blender's X/Y, with the player at -Y. Because the exporter faces -Y towards
Unity's +Z (like the potatoes), scenery is placed in the scene with a 180 degree turn around Y. Spell models need no
turn: they look, or fly, towards -Y here and +Z in Unity.
Pivots: scenery and furniture on the ground, card in its centre, projectiles in their centre, cast models at the bottom.
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from potato_kit import *  # noqa: E402,F403
import potato_kit as kit  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "World")
PI = math.pi
V = Vector

# Must match MatchSceneBuilder: slot centres in the arena.
SLOT_X = [-4.95, -1.65, 1.65, 4.95]
SLOT_Y = [-5.0, 4.6]
MIDDLE = -0.2             # where the path crosses the arena
ARENA = (7.2, 8.25)       # half size: a little wider than the four slots need, and long
UNIT_SCALE = 1.45         # size of the potatoes, their slots and the furniture made for them
TABLE_TOP = -0.35
TABLE = dict(half=15.8, front=-17.2, back=15.6)
CARD = (1.5, 2.1, 0.035)


def rad(d):
    return math.radians(d)


def prop(name, seed=1):
    """A character without a body: only the shape helpers, standing on Z = 0."""
    return Character(name, (1, 1, 1), ground=-1, seed=seed)


def raw(c, verts, faces, mat, uv=None, outline=0.0, smooth=False):
    """Mesh with its own UVs (a function of the vertex position), kept out of the kit's box mapping."""
    uvs = [[uv(V(verts[i])) for i in f] for f in faces] if uv else None
    obj = c._mesh(verts, faces, mat, uvs)
    if not smooth:
        obj.data.shade_flat()
    return c._add(obj, outline)


def pixels(w, h):
    x, y = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    return x, y


def field(x, y, sx, sy, seed=0):
    return noise(np.stack([x * sx, y * sy, np.zeros_like(x)], -1), (1, 1, 1), seed)


# ---------------------------------------------------------------- textures

def wood_texture():
    """Grain runs along U. Eight different bands along V, so every plank can pick its own."""
    x, y = pixels(1024, 1024)
    band = np.floor(y * 8)
    rings = field(x + band * 3.1, y, 3, 60, 1) + 0.5 * field(x + band * 5.7, y, 9, 170, 2)
    wave = np.sin((y * 90 + 2.2 * field(x + band * 2.3, y, 2.5, 10, 3)) * 2 * PI) * 0.5 + 0.5
    t = np.clip(rings / 1.5 * 0.65 + wave * 0.35, 0, 1)
    color = mix(rgb("8F5D35"), rgb("BE8A55"), t)
    lines = step(0.72, 0.8, field(x + band * 1.7, y, 4, 130, 4))
    color = mix(color, rgb("5F3A20"), lines * 0.55)
    rng = random.Random(4)
    for i in range(10):
        cx, cy = rng.random(), (rng.randrange(8) + rng.uniform(0.3, 0.7)) / 8
        r = np.hypot((x - cx) * 1.0, (y - cy) * 2.4)
        size = rng.uniform(0.012, 0.024)
        color = mix(color, rgb("5A3519"), step(size * 1.2, size * 0.7, r) * 0.8)
        color = mix(color, rgb("6E4526"), step(0.004, 0.001, np.abs(r - size * 1.9)) * 0.6)
    save_texture("wood", color)


def grass_texture():
    x, y = pixels(2048, 2048)
    wx, wy = (x - 0.5) * 2 * (ARENA[0] + 0.2), (y - 0.5) * 2 * (ARENA[1] + 0.2)
    patches = field(wx, wy, 0.7, 0.9, 5) * 0.6 + field(wx, wy, 2.3, 2.6, 6) * 0.4
    color = mix(rgb("4F7F2C"), rgb("8DB548"), step(0.25, 0.75, patches))
    strokes = field(wx + wy * 0.35, wy, 30, 6, 7)
    color = color * (0.86 + 0.28 * strokes)[..., None]
    dirt = mix(rgb("9A7443"), rgb("C39A62"), field(wx, wy, 5, 6, 8)) * (0.92 + 0.16 * field(wx, wy, 26, 26, 9))[..., None]
    edge = (field(wx, wy, 2.6, 2.6, 10) - 0.5) * 0.3 + (field(wx, wy, 11, 11, 11) - 0.5) * 0.1
    path = np.minimum(np.abs(wy - MIDDLE - 0.3 * np.sin(wx * 0.6)) * 0.62, np.abs(wx - 0.35 * np.sin(wy * 0.8)) * 0.95 + step(5.2, 6.4, np.abs(wy)) * 2) + edge
    color = mix(color, rgb("3E6424"), step(0.42, 0.3, path) * 0.5)
    color = mix(color, dirt, step(0.33, 0.27, path))
    for sx in SLOT_X:
        for sy in SLOT_Y:
            r = np.hypot(wx - sx, wy - sy) + edge * 0.6
            color = mix(color, dirt * 0.92, step(1.42, 1.26, r))
    save_texture("arena_ground", color)


def card_textures():
    # Back: dark red with a cream border, diamonds and Joe's face.
    w, h = 512, 716
    x, y = pixels(w, h)
    px, py = (x - 0.5) * CARD[0], (y - 0.5) * CARD[1]
    inset = np.minimum(CARD[0] / 2 - np.abs(px), CARD[1] / 2 - np.abs(py))
    cream, red, dark = rgb("EADBB8"), rgb("8E2F2A"), rgb("6E211F")
    color = np.broadcast_to(cream, (h, w, 3)).copy()
    color = mix(color, red, step(0.085, 0.092, inset))
    diamonds = np.abs(((px + py) / 0.2) % 1 - 0.5) + np.abs(((px - py) / 0.2) % 1 - 0.5)
    color = mix(color, dark, step(0.42, 0.36, diamonds) * step(0.13, 0.135, inset))
    color = mix(color, rgb("D9AE5C"), step(0.012, 0.007, np.abs(inset - 0.125)))
    r = np.hypot(px, py)
    color = mix(color, rgb("D9AE5C"), step(0.475, 0.468, r))
    color = mix(color, rgb("5A1B1A"), step(0.445, 0.438, r))
    lump = 1 + 0.03 * np.sin(3 * np.arctan2(py, px) + 1)
    color = mix(color, rgb("2A1712"), step(0.345, 0.338, np.hypot(px / 1.03, py) / lump))
    color = mix(color, rgb("DDB06A") * (0.94 + 0.1 * field(px, py, 40, 9, 3))[..., None], step(0.325, 0.318, np.hypot(px / 1.03, py) / lump))
    for s, size, look in ((-1, 0.1, -0.02), (1, 0.115, 0.03)):
        e = np.hypot(px - s * 0.145, py - 0.06)
        color = mix(color, rgb("2A1712"), step(size + 0.016, size + 0.01, e))
        color = mix(color, rgb("FFFDF6"), step(size, size - 0.006, e))
        color = mix(color, rgb("17120F"), step(0.055, 0.05, np.hypot(px - s * 0.145 - look, py - 0.06)))
    color = mix(color, rgb("2A1712"), step(0.011, 0.006, np.abs(py + 0.1)) * step(0.05, 0.045, np.abs(px)))
    save_texture("card_back", color)
    x, y = pixels(256, 256)
    paper = np.broadcast_to(rgb("F1E6CC"), (256, 256, 3)) * (0.96 + 0.06 * field(x, y, 40, 40, 2))[..., None]
    save_texture("card_paper", paper)


def common_materials():
    material("wood_light", "FFFFFF", texture="wood")
    material("wood_mid", "C9A58C", texture="wood")
    material("wood_deep", "8D6A58", texture="wood")
    material("iron", "4B4C52")
    material("iron_light", "7D7F87")
    material("stone", "9B978C")
    material("stone_dark", "77736B")
    material("stone_light", "B9B4A5")
    material("soil", "7B5231")
    material("soil_dark", "573820")
    material("moss", "7FA63F")
    material("leaf", "5E9A35")
    material("leaf_light", "95C24B")
    material("wax", "F2E6C4")
    material("flame_in", "FFD75A", texture=None, glow=1.6)
    material("flame_out", "FF8A2A", texture=None, glow=1.2)
    material("gold", "E3B33F")
    material("cream", "F4EAD2")
    material("eye_white", "FFFDF6", texture=None)


# ---------------------------------------------------------------- table

def plank(c, x0, x1, y0, y1, top, thickness, mat, rng, gap=0.02, chamfer=0.035):
    x0, x1, y0, y1 = x0 + gap, x1 - gap, y0 + gap, y1 - gap
    lift = rng.uniform(-0.012, 0.012)
    a, b = top + lift, top - thickness
    k = chamfer
    v = [(x0 + k, y0 + k, a), (x1 - k, y0 + k, a), (x1 - k, y1 - k, a), (x0 + k, y1 - k, a),
         (x0, y0, a - k), (x1, y0, a - k), (x1, y1, a - k), (x0, y1, a - k),
         (x0, y0, b), (x1, y0, b), (x1, y1, b), (x0, y1, b)]
    f = [(0, 1, 2, 3)]
    for i in range(4):
        j = (i + 1) % 4
        f += [(4 + i, 4 + j, j, i), (8 + i, 8 + j, 4 + j, 4 + i)]
    band, shift = rng.randrange(8), rng.random()
    height = max(0.01, y1 - y0)
    raw(c, v, f, mat, lambda p: (p.x / 8 + shift, (band + 0.04 + 0.92 * min(1, max(0, (p.y - y0) / height + (a - p.z) * 0.2))) / 8))


def tavern_table():
    """Heavy pub table: thick planks, iron straps, a carved frame and trestle legs."""
    c, rng = prop("tavern_table"), random.Random(8)
    half, front, back = TABLE["half"], TABLE["front"], TABLE["back"]
    middle, depth_all = (front + back) / 2, back - front
    y, row = front, 0
    while y < back - 0.4:
        depth = min(rng.uniform(2.0, 2.6), back - y)
        if back - (y + depth) < 1.0:
            depth = back - y
        cuts = [-half] + ([rng.uniform(-7, 7)] if row % 2 else sorted([rng.uniform(-11, -5), rng.uniform(5, 11)])) + [half]
        for a, b in zip(cuts, cuts[1:]):
            plank(c, a, b, y, y + depth, TABLE_TOP, 1.0, rng.choice(["wood_light", "wood_mid", "wood_mid"]), rng, gap=0.03, chamfer=0.07)
            for x in (a + 0.3, b - 0.3):
                for yy in (y + 0.4, y + depth - 0.4):
                    c.tube([(x, yy, TABLE_TOP - 0.01), (x, yy, TABLE_TOP + 0.022)], 0.085, "wood_deep", sides=7, outline=0)
        y, row = y + depth, row + 1
    c.box((0, middle, TABLE_TOP - 0.7), (half * 2 - 0.1, depth_all - 0.1, 0.6), "soil_dark", outline=0)
    # Frame, with carved diamonds along the front and the back.
    top = TABLE_TOP + 0.1
    for yy in (front - 0.35, back + 0.35):
        plank(c, -half - 0.7, half + 0.7, yy - 0.4, yy + 0.4, top, 1.5, "wood_deep", rng, chamfer=0.1)
        for i in range(15):
            x = -half + 1.0 + i * (half * 2 - 2) / 14
            c.plate([(0.0, -0.17), (0.34, 0.0), (0.0, 0.17), (-0.34, 0.0)], (x, yy, top + 0.005), UP, "wood_light" if i % 2 else "iron_light", thickness=0.02, outline=0.01)
    for s in (-1, 1):
        c.box((s * (half + 0.35), middle, top - 0.75), (0.8, depth_all + 0.1, 1.5), "wood_deep", outline=0, bevel=0.1)
        # Straps over the whole depth, bent down over the front edge.
        x = s * (half - 1.1)
        c.box((x, middle, TABLE_TOP + 0.035), (0.62, depth_all, 0.07), "iron", outline=0.014, bevel=0.02)
        for i in range(13):
            c.ellipsoid((x, front + 0.8 + i * (depth_all - 1.6) / 12, TABLE_TOP + 0.075), (0.12, 0.12, 0.07), "iron_light", outline=0.012, segments=8)
        c.box((x, front - 0.8, top - 0.7), (0.62, 0.08, 1.5), "iron", outline=0.014, bevel=0.02)
        c.ring((x, front - 0.95, top - 0.95), 0.32, 0.055, "iron_light", facing=FRONT, outline=0.012, steps=18, sides=6)
        for yy in (front, back):
            d = 1 if yy < 0 else -1
            c.box((s * (half + 0.12), yy - d * 0.12, top + 0.02), (1.5, 1.5, 0.09), "iron", outline=0.014, bevel=0.03)
            for dx, dy in ((-0.45, -0.45), (0.45, -0.45), (-0.45, 0.45), (0.45, 0.45)):
                c.ellipsoid((s * (half + 0.12) + dx, yy - d * 0.12 + dy, top + 0.07), (0.12, 0.12, 0.08), "iron_light", outline=0.012, segments=8)
        # Trestle: two posts, a foot and a brace.
        x = s * (half - 3.2)
        for yy in (front + 3, back - 3):
            c.box((x, yy, TABLE_TOP - 3.7), (1.5, 1.5, 5.6), "wood_deep", outline=0, bevel=0.14)
        c.box((x, middle, TABLE_TOP - 6.25), (2.0, depth_all - 2, 0.8), "wood_deep", outline=0, bevel=0.14)
        c.box((x, middle, TABLE_TOP - 3.4), (0.8, depth_all - 6, 1.1), "wood_mid", outline=0, bevel=0.1)
    # Rings left by mugs and a few knife marks.
    for x, yy, r in ((-13.0, 7.4, 0.62), (12.4, -9.4, 0.6), (13.1, -8.9, 0.6), (-9.4, 9.9, 0.6), (-11.7, -11.4, 0.62)):
        c.ring((x, yy, TABLE_TOP + 0.014), r, 0.022, "soil_dark", facing=UP, steps=32, sides=4)
    for x, yy, a in ((-12.6, -9.2, 0.5), (-12.2, -8.8, 0.7), (9.6, 8.6, -0.6), (10.4, -12.2, 0.2)):
        d = V((math.cos(a), math.sin(a), 0)) * 0.6
        c.tube([V((x, yy, TABLE_TOP + 0.01)) - d, V((x, yy, TABLE_TOP + 0.01)) + d], [0.004, 0.03], "soil_dark", sides=5, outline=0)
    return c


# ---------------------------------------------------------------- arena

def arena_edge(a, grow=0.0):
    """Rounded rectangle with a hand-cut edge."""
    ca, sa = math.cos(a), math.sin(a)
    r = (abs(ca) ** 7 + abs(sa) ** 7) ** (-1 / 7)
    wobble = 0.07 * math.sin(a * 5 + 1) + 0.05 * math.sin(a * 11) + 0.03 * math.sin(a * 23 + 2)
    return V((ca * r * (ARENA[0] + grow) + ca * wobble, sa * r * (ARENA[1] + grow) + sa * wobble, 0))


def rock(c, center, size, mat, rng, moss=False):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    obj = bpy.context.object
    turn = Matrix.Rotation(rng.uniform(0, PI * 2), 4, "Z") @ Matrix.Rotation(rng.uniform(-0.3, 0.3), 4, "X")
    off = V((rng.random() * 9, rng.random() * 9, rng.random() * 9))
    for v in obj.data.vertices:
        n = float(noise(np.array(v.co + off)[None], (1.7, 1.7, 1.7), 3)[0])
        v.co *= 0.75 + 0.5 * n
    obj.data.transform(Matrix.Translation(center) @ turn @ Matrix.Diagonal((*size, 1)))
    c._finish(obj, mat, 0.016, smooth=False)
    if moss:
        c.ellipsoid(V(center) + V((0, 0, size[2] * 0.78)), (size[0] * 0.55, size[1] * 0.5, size[2] * 0.28), "moss", outline=0.01, segments=10)


def grass_arena():
    c, rng = prop("grass_arena"), random.Random(12)
    n, rows = 150, 18
    verts, faces = [V((0, 0, 0.04))], []
    for j in range(1, rows + 1):
        for i in range(n):
            p = arena_edge(2 * PI * i / n) * (j / rows)
            bump = 0.05 * (float(noise(np.array([[p.x, p.y, 0]]), (0.8, 0.8, 1), 2)[0]))
            p.z = bump if j < rows else -0.05
            verts.append(p)
    faces += [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    for j in range(rows - 1):
        for i in range(n):
            k = (i + 1) % n
            faces.append((1 + j * n + i, 1 + (j + 1) * n + i, 1 + (j + 1) * n + k, 1 + j * n + k))
    ground = material("arena_ground", texture="arena_ground")
    raw(c, verts, faces, ground, lambda p: (p.x / (2 * (ARENA[0] + 0.2)) + 0.5, p.y / (2 * (ARENA[1] + 0.2)) + 0.5), smooth=True)
    # Sod edge: overhanging turf, then soil going down to the table.
    for mat, levels in (("moss", ((0.02, -0.05), (0.07, -0.1), (0.04, -0.17))), ("soil", ((0.0, -0.14), (0.06, -0.25), (0.13, TABLE_TOP - 0.02)))):
        ring = []
        for grow, z in levels:
            for i in range(n):
                p = arena_edge(2 * PI * i / n, grow)
                p.z = z + (0.05 * math.sin(i * 2.4) * (mat == "moss") if z == levels[-1][1] else 0)
                ring.append(p)
        f = [(j * n + i, (j + 1) * n + i, (j + 1) * n + (i + 1) % n, j * n + (i + 1) % n) for j in range(2) for i in range(n)]
        obj = c._mesh(ring, f, mat)
        c._finish(obj, mat, 0, smooth=True)
    # Dry-stone border, lower in front so that it never hides the front row.
    i = 0
    a = 0.0
    while a < 2 * PI - 0.02:
        p = arena_edge(a, 0.17)
        size = rng.uniform(0.2, 0.33)
        front = p.y < -7
        tall = rng.uniform(0.13, 0.19) if front else rng.uniform(0.2, 0.32)
        rock(c, (p.x, p.y, TABLE_TOP + tall * 0.7), (size, size * 0.85, tall), rng.choice(["stone", "stone_light", "stone_dark"]), rng, moss=not front and i % 4 == 0)
        a += (size * 1.75) / max(1.5, p.length)
        i += 1
    # Bigger rocks in the corners.
    for sx, sy in ((-1, 1), (1, 1), (-1, -1), (1, -1)):
        for k in range(4):
            s = rng.uniform(0.3, 0.6) * (0.65 if sy < 0 else 1)
            rock(c, (sx * (6.55 - k * 0.55 + rng.uniform(-0.1, 0.1)), sy * (7.6 - (k % 2) * 0.3), s * 0.25), (s, s * 0.9, s * 0.8), rng.choice(["stone", "stone_light"]), rng, moss=k == 0)
    # The long middle: old standing stones on both sides of the path, a stump and a bit of fence.
    for x, y, h, tilt in ((-6.3, 1.6, 1.5, 0.12), (-5.7, 2.3, 1.0, -0.1), (6.2, 1.9, 1.25, -0.14), (6.35, -1.9, 0.9, 0.1), (-6.4, -1.7, 1.05, -0.06)):
        c.box((x, y, h * 0.42), (h * 0.42, h * 0.3, h), rng.choice(["stone", "stone_light"]), rotation=(tilt * 0.6, tilt, rng.uniform(-0.5, 0.5)), outline=0.018, bevel=0.07)
        c.ellipsoid((x + tilt * h * 0.5, y, h * 0.9), (h * 0.24, h * 0.18, 0.09), "moss", outline=0.01, segments=10)
        rock(c, (x + 0.4, y - 0.3, 0.05), (0.2, 0.17, 0.13), "stone_dark", rng)
    c.tube([(4.6, 1.5, -0.02), (4.6, 1.5, 0.1), (4.6, 1.5, 0.42)], [0.5, 0.36, 0.33], "wood_deep", sides=11, wobble=0.05, outline=0.016)
    c.tube([(4.6, 1.5, 0.41), (4.6, 1.5, 0.44)], [0.31, 0.3], "wood_light", sides=11, outline=0)
    for r_ in (0.1, 0.2):
        c.ring((4.6, 1.5, 0.442), r_, 0.01, "wood_deep", facing=UP, steps=14, sides=4)
    for i in range(4):
        x = -4.9 + i * 0.62
        c.box((x, 2.0 + i * 0.05, 0.3), (0.13, 0.1, 0.72), "wood_mid", rotation=(0, rng.uniform(-0.14, 0.14), 0.08), outline=0.013, bevel=0.02)
    for z in (0.22, 0.46):
        c.box((-3.97, 2.0, z), (2.2, 0.07, 0.1), "wood_light", rotation=(0, 0.03, 0.08), outline=0.012, bevel=0.015)
    # Pebbles along the path.
    for k in range(64):
        x = rng.uniform(-6.6, 6.6)
        y = MIDDLE + 0.3 * math.sin(x * 0.6) + rng.choice((-1, 1)) * rng.uniform(0.35, 0.6)
        if k % 3 == 0:
            y = rng.uniform(-5.4, 5.0)
            x = 0.35 * math.sin(y * 0.8) + rng.choice((-1, 1)) * rng.uniform(0.25, 0.4)
        s = rng.uniform(0.05, 0.12)
        c.ellipsoid((x, y, 0.035), (s, s * 0.8, s * 0.6), rng.choice(["stone", "stone_light"]), outline=0.007, segments=8)
    # Flowers and mushrooms at the rim.
    white, yellow, pink = material("petal_white", "FFF8EA"), material("petal_yellow", "F6CB45"), material("petal_pink", "EE8FA6")
    for k in range(80):
        p = free_spot(rng, 1.6)
        h = rng.uniform(0.2, 0.4)
        top = V((p.x + rng.uniform(-0.04, 0.04), p.y, h))
        c.tube([(p.x, p.y, 0), top], 0.012, "leaf", sides=5, outline=0)
        petal = rng.choice([white, pink, yellow])
        for q in range(5):
            b = 2 * PI * q / 5
            c.ellipsoid(top + V((math.cos(b) * 0.045, math.sin(b) * 0.045, 0.005)), (0.034, 0.034, 0.016), petal, outline=0, segments=6)
        c.ellipsoid(top + V((0, 0, 0.018)), (0.024, 0.024, 0.02), yellow if petal != yellow else "soil", outline=0, segments=8)
    cap = material("mushroom", "D2503C")
    for x, y in ((-6.3, 5.9), (-6.6, 5.5), (6.4, 3.4), (5.9, -7.2), (0.9, 7.2), (4.2, 1.1), (3.9, 1.35), (-6.2, -3.2), (-3.1, 1.5)):
        s = rng.uniform(1.1, 1.7)
        c.tube([(x, y, 0), (x, y, 0.13 * s)], [0.045 * s, 0.035 * s], "cream", sides=8, outline=0.008)
        c.ellipsoid((x, y, 0.15 * s), (0.11 * s, 0.11 * s, 0.075 * s), cap, outline=0.01, segments=14)
        for q in range(4):
            b = q * 1.7
            c.ellipsoid((x + math.cos(b) * 0.065 * s, y + math.sin(b) * 0.065 * s, 0.2 * s), (0.017 * s, 0.017 * s, 0.01), "cream", outline=0, segments=6)
    return c


def free_spot(rng, clearance, margin=0.25):
    while True:
        x, y = rng.uniform(-ARENA[0], ARENA[0]), rng.uniform(-ARENA[1], ARENA[1])
        edge = arena_edge(math.atan2(y / ARENA[1], x / ARENA[0]))
        if math.hypot(x, y) > edge.length - margin:
            continue
        if min(math.hypot(x - sx, y - sy) for sx in SLOT_X for sy in SLOT_Y) < clearance:
            continue
        if abs(y - MIDDLE - 0.3 * math.sin(x * 0.6)) < 0.62 or (abs(y) < 5.8 and abs(x - 0.35 * math.sin(y * 0.8)) < 0.42):
            continue
        return V((x, y, 0))


def grass_blades():
    """One mesh for all blades. Vertex colour: R = height along the blade (how far the wind may push it),
    G = random phase per tuft, B = brightness. The WindGrass shader reads them."""
    rng = random.Random(21)
    verts, faces, colors = [], [], []
    for _ in range(1500):
        spot_ = free_spot(rng, 1.42, 0.12)
        phase = rng.random()
        rim = spot_.y > 7.2 or abs(spot_.x) > 6.4
        front = spot_.y < -6.4
        for _ in range(rng.randint(5, 9)):
            base = spot_ + V((rng.gauss(0, 0.07), rng.gauss(0, 0.07), -0.01))
            h = rng.uniform(0.3, 0.62) if rim and not front else rng.uniform(0.15, 0.32)
            w = rng.uniform(0.026, 0.044)
            a = rng.uniform(0, 2 * PI)
            side = V((math.cos(a), math.sin(a) * 0.35, 0)) * w      # mostly facing the camera
            lean = V((rng.gauss(0, 0.3), rng.gauss(0, 0.3), 0)) * h
            light = rng.random()
            k = len(verts)
            for t, width in ((0, 1.0), (0.5, 0.8)):
                mid = base + lean * t * t + UP * h * t
                for s in (-1, 1):
                    verts.append(mid + side * s * width)
                    colors.append((t, phase, light, 1))
            verts.append(base + lean + UP * h * 0.95)
            colors.append((1, phase, light, 1))
            faces += [(k, k + 1, k + 3, k + 2), (k + 2, k + 3, k + 4)]
    mesh = bpy.data.meshes.new("grass_blades")
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    layer = mesh.color_attributes.new("Sway", "BYTE_COLOR", "POINT")
    layer.data.foreach_set("color", np.array(colors, np.float32).ravel())
    material("grass_blades", "79A83C", texture=None)
    mesh.materials.append(bpy.data.materials["grass_blades"])
    obj = bpy.data.objects.new("grass_blades", mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def slot_stone():
    c, rng = prop("slot_stone"), random.Random(6)
    c.tube([(0, 0, -0.17), (0, 0, -0.03), (0, 0, 0)], [0.76, 0.75, 0.71], "stone", sides=22, outline=0.018, wobble=0.012)
    for r, count, twist in ((0.5, 7, 0.0), (0.22, 1, 0)):
        if count == 1:
            c.ring((0, 0, 0.002), 0.24, 0.007, "stone_dark", facing=UP, steps=14, sides=4)
            continue
        c.ring((0, 0, 0.002), r, 0.007, "stone_dark", facing=UP, steps=24, sides=4)
        for i in range(count):
            a = 2 * PI * i / count + rng.uniform(-0.15, 0.15)
            d = V((math.cos(a), math.sin(a), 0))
            c.tube([d * 0.24 + UP * 0.002, d * 0.5 + UP * 0.002], 0.007, "stone_dark", sides=4, outline=0)
            b = a + PI / count
            e = V((math.cos(b), math.sin(b), 0))
            c.tube([e * 0.5 + UP * 0.002, e * 0.7 + UP * 0.002], 0.007, "stone_dark", sides=4, outline=0)
    return c


# ---------------------------------------------------------------- cards and furniture

def rounded(w, h, r, steps=6):
    out = []
    for cx, cy, start in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        out += [(cx + r * math.cos(rad(start + 90 * i / steps)), cy + r * math.sin(rad(start + 90 * i / steps))) for i in range(steps + 1)]
    return out


def flat_card(name, grow, thickness, front, back, edge):
    """Lies flat, face up, top of the card at +Y. Pivot in the middle."""
    c = prop(name)
    w, h = CARD[0] + grow * 2, CARD[1] + grow * 2
    shape = rounded(w, h, 0.1 + grow)
    n, t = len(shape), thickness / 2
    verts = [V((x, y, t)) for x, y in shape] + [V((x, y, -t)) for x, y in shape]
    raw(c, verts, [tuple(range(n))], front, lambda p: (p.x / w + 0.5, p.y / h + 0.5))
    # Mirrored, so that the back reads correctly when the card is turned over its long side.
    raw(c, verts, [tuple(range(2 * n - 1, n - 1, -1))], back, lambda p: (0.5 - p.x / w, p.y / h + 0.5))
    raw(c, verts, [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)], edge, lambda p: (p.x, p.y))
    return c


def card():
    material("card_paper", texture="card_paper")
    material("card_back", texture="card_back")
    material("card_edge", "D8C49A", texture=None)
    return flat_card("card", 0, CARD[2], "card_paper", "card_back", "card_edge")


def card_rim():
    """Slightly larger plate under a card: the highlight colour shows around the edge."""
    material("rim", "FFD640", texture=None, unlit=True)
    return flat_card("card_rim", 0.075, 0.012, "rim", "rim", "rim")


REST_TILT, REST_HEIGHT = 30, 0.75


def card_rest():
    """Wooden stand that leans a card towards the camera. The card's centre is at REST_HEIGHT above the table."""
    c, rng = prop("card_rest"), random.Random(5)
    w, d = 0.86, 1.13
    s = math.tan(rad(REST_TILT))
    top = lambda y: REST_HEIGHT - 0.035 + y * s
    v = [(-w, -d, 0), (w, -d, 0), (w, d, 0), (-w, d, 0), (-w, -d, top(-d)), (w, -d, top(-d)), (w, d, top(d)), (-w, d, top(d))]
    f = [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    raw(c, v, f, "wood_deep", lambda p: ((p.x + p.y * 0.2) / 5, 0.31 + (p.y * 0.5 + p.z) * 0.045), outline=0.016)
    # Lip at the front and slim side rails.
    c.box((0, -d - 0.02, top(-d) * 0.5 + 0.05), (w * 2 + 0.1, 0.1, top(-d) + 0.12), "wood_mid", outline=0.012, bevel=0.02)
    for side in (-1, 1):
        c.ellipsoid((side * (w - 0.08), -d - 0.075, top(-d) * 0.5 + 0.05), (0.035, 0.035, 0.035), "iron_light", outline=0.006, segments=8)
    return c


def deck_tray():
    c = prop("deck_tray")
    w, h = 0.98, 1.28
    c.box((0, 0, 0.04), (w * 2, h * 2, 0.08), "wood_deep", outline=0.014, bevel=0.03)
    for s in (-1, 1):
        c.box((s * w, 0, 0.12), (0.12, h * 2 + 0.12, 0.24), "wood_mid", outline=0.012, bevel=0.03)
        c.box((0, s * h, 0.12), (w * 2 - 0.1, 0.12, 0.24), "wood_mid", outline=0.012, bevel=0.03)
        for t in (-1, 1):
            c.ellipsoid((s * w, t * h, 0.25), (0.1, 0.1, 0.06), "gold", outline=0.01, segments=12)
    return c


def graveyard():
    """Plot of soil with a headstone at the back. Cards lie on the soil."""
    c, rng = prop("graveyard"), random.Random(9)
    n = 40
    for grow, z, mat in ((0.0, 0.07, "soil_dark"),):
        pts = []
        for i in range(n):
            a = 2 * PI * i / n
            r = (abs(math.cos(a)) ** 5 + abs(math.sin(a)) ** 5) ** (-0.2) * (1 + 0.03 * math.sin(a * 7))
            pts.append(V((math.cos(a) * r * 1.2, math.sin(a) * r * 1.4, 0)))
        verts = [p + UP * z for p in pts] + [p * 1.06 for p in pts]
        obj = c._mesh(verts, [tuple(range(n))] + [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)], mat)
        c._finish(obj, mat, 0.012, smooth=False)
    a = 0.0
    while a < 2 * PI - 0.1:
        r = (abs(math.cos(a)) ** 5 + abs(math.sin(a)) ** 5) ** -0.2
        x, y = math.cos(a) * r * 1.3, math.sin(a) * r * 1.5
        s = rng.uniform(0.13, 0.2)
        rock(c, (x, y, s * 0.4), (s, s * 0.9, s * 0.65), rng.choice(["stone", "stone_dark", "stone_light"]), rng)
        a += s * 1.9 / math.hypot(x, y)
    y = 1.72
    c.box((0, y, 0.09), (1.2, 0.5, 0.18), "stone_dark", outline=0.014, bevel=0.04)
    arch = [(-0.45, 0), (0.45, 0), (0.45, 0.55)] + [(0.45 * math.cos(b), 0.55 + 0.4 * math.sin(b)) for b in (PI * i / 10 for i in range(1, 10))] + [(-0.45, 0.55)]
    c.plate(arch, (0, y, 0.18), FRONT, "stone", thickness=0.12, outline=0.016)
    # A sleeping potato instead of a skull.
    c.ellipsoid((0, y - 0.12, 0.72), (0.23, 0.05, 0.21), "stone_light", outline=0.008, segments=18)
    for s in (-1, 1):
        for t in (-1, 1):
            c.tube([(s * 0.095 - 0.035, y - 0.175, 0.755 - t * 0.035), (s * 0.095 + 0.035, y - 0.175, 0.755 + t * 0.035)], 0.009, INK, sides=5, outline=0)
    c.tube([(-0.05, y - 0.175, 0.64), (0, y - 0.177, 0.655), (0.05, y - 0.175, 0.64)], 0.008, INK, sides=5, outline=0)
    c.ellipsoid((-0.33, y - 0.02, 1.0), (0.16, 0.13, 0.07), "moss", outline=0.008, segments=10)
    for x in (-0.75, 0.78):
        c.tube([(x, y - 0.1, 0.0), (x, y - 0.12, 0.26)], 0.014, "leaf", sides=5, outline=0)
        for q in range(5):
            b = 2 * PI * q / 5
            c.ellipsoid((x + math.cos(b) * 0.06, y - 0.12 + math.sin(b) * 0.06, 0.27), (0.045, 0.045, 0.02), "cream", outline=0.006, segments=8)
        c.ellipsoid((x, y - 0.12, 0.29), (0.03, 0.03, 0.025), "gold", outline=0, segments=8)
    return c


def candle(c, x, y, h, r=0.3):
    c.tube([(x, y, 0), (x, y, 0.05), (x, y, 0.09)], [r * 2, r * 2.1, r * 1.7], "iron", sides=18, outline=0.012)
    c.tube([(x, y, 0.05), (x, y, h * 0.6), (x, y, h)], [r * 1.04, r, r * 0.94], "wax", sides=16, outline=0.012, wobble=0.02)
    for a, l in ((0.4, 0.4), (2.2, 0.25), (-1.4, 0.55), (4.0, 0.3)):
        d = V((math.cos(a), math.sin(a), 0)) * r * 0.97
        p = V((x, y, h)) + d
        c.tube([p + UP * 0.0, p - UP * h * l * 0.7, p - UP * h * l], [0.035, 0.045, 0.055], "wax", sides=7, outline=0)
    k = r / 0.3
    c.tube([(x, y, h - 0.02), (x + 0.01, y, h + 0.1 * k)], 0.012 * k, INK, sides=5, outline=0)
    f = V((x, y, h + 0.08 * k))
    c.tube([f, f + UP * 0.09 * k, f + UP * 0.2 * k, f + V((0.02, 0, 0.36)) * k], [0.03 * k, 0.085 * k, 0.06 * k, 0], "flame_out", sides=9, outline=0, smooth=3)
    c.tube([f + V((0, -0.05, 0.03)) * k, f + V((0, -0.065, 0.09)) * k, f + V((0.01, -0.03, 0.2)) * k], [0.02 * k, 0.045 * k, 0], "flame_in", sides=8, outline=0, smooth=3)


def table_props():
    """Everything lying around, in table coordinates (Z = 0 is the table top). As large as on the guests' tables; the
    far corners stay free for the server's pints."""
    c, rng = prop("table_props"), random.Random(2)
    candle(c, -13.4, 8.4, 2.3, 0.5)
    candle(c, -11.9, 7.4, 1.4, 0.44)
    candle(c, 13.5, 8.0, 2.0, 0.48)
    candle(c, 13.9, -0.9, 1.1, 0.4)
    # A plate with bread and cheese.
    x, y = 12.5, 4.3
    c.tube([(x, y, 0.0), (x, y, 0.06), (x, y, 0.2)], [0.95, 1.3, 1.5], "iron_light", sides=22, outline=0.014)
    crust, cheese = material("crust", "C98A45"), material("cheese", "F2C84B")
    c.ellipsoid((x - 0.33, y + 0.14, 0.56), (0.85, 0.57, 0.46), crust, outline=0.016, segments=14)
    for k in (-0.34, 0, 0.34):
        c.tube([(x - 0.33 + k - 0.1, y - 0.2, 0.94), (x - 0.33 + k + 0.1, y + 0.42, 0.97)], 0.04, "cream", sides=5, outline=0)
    c.plate([(0, 0), (0.85, 0.0), (0.68, 0.4), (0.0, 0.6)], (x + 0.4, y - 0.58, 0.45), UP, cheese, thickness=0.21, outline=0.014)
    # Coins.
    for i, (dx, dy) in enumerate(((0, 0), (0, 0), (0.01, 0), (-0.55, -0.18), (0.3, -0.6), (0.64, 0.09))):
        z = 0.04 + i * 0.08 if i < 3 else 0.04
        c.tube([(-13.4 + dx, -6.6 + dy, z - 0.035), (-13.4 + dx, -6.6 + dy, z + 0.035)], 0.24, "gold", sides=16, outline=0.013)
    # Rolled map.
    c.tube([(13.0, -7.4, 0.19), (13.9, -5.2, 0.19)], 0.19, "cream", sides=14, outline=0.016)
    c.tube([(13.35, -6.5, 0.19), (13.53, -6.1, 0.19)], 0.21, material("ribbon", "A5342C"), sides=14, outline=0.013)
    return c


# ---------------------------------------------------------------- what units throw. They fly towards -Y, pivot in the middle.

def shot_balta():
    c = prop("shot_balta")
    c.tube([(0, 0, -0.42), (0, 0, 0.42)], 0.04, "wood_deep", sides=8)
    blade = [(0.02, 0.1), (0.2, 0.0), (0.36, -0.06), (0.4, 0.2), (0.36, 0.46), (0.2, 0.4), (0.02, 0.3)]
    for s in (-1, 1):
        c.plate([(u * s, v) for u, v in (blade if s > 0 else blade[::-1])], (0, 0, 0.05), V((1, 0, 0)), "iron_light", thickness=0.025, outline=0.012)
    c.tube([(0, 0, 0.12), (0, 0, 0.36)], 0.07, "iron", sides=8)
    return c


def shot_dirgen():
    c = prop("shot_dirgen")
    c.tube([(0, 0.75, 0), (0, -0.25, 0)], 0.035, "wood_mid", sides=8)
    c.tube([(-0.2, -0.27, 0), (0.2, -0.27, 0)], 0.035, "iron", sides=8)
    for x in (-0.2, 0, 0.2):
        c.tube([(x, -0.27, 0), (x, -0.6, 0), (x, -0.78, 0)], [0.03, 0.028, 0.004], "iron_light", sides=8)
    return c


def shot_shuriken():
    c = prop("shot_shuriken")
    points = []
    for i in range(8):
        a, r = PI / 4 * i, 0.34 if i % 2 == 0 else 0.11
        points.append((math.cos(a) * r, math.sin(a) * r))
    c.plate(points, (0, 0, 0), UP, "iron_light", thickness=0.022, outline=0.012)
    c.ring((0, 0, 0.025), 0.06, 0.016, INK, facing=UP, steps=12, sides=5)
    return c


def shot_gulle():
    c = prop("shot_gulle")
    c.ellipsoid((0, 0, 0), (0.24, 0.24, 0.24), "iron", segments=14)
    c.ellipsoid((-0.09, -0.1, 0.14), (0.06, 0.06, 0.05), "iron_light", outline=0, segments=8)
    return c


def shot_bomba():
    c = prop("shot_bomba")
    for i in range(3):
        a = 2 * PI * i / 3
        x, z = math.cos(a) * 0.1, math.sin(a) * 0.1
        c.tube([(x, 0.26, z), (x, -0.26, z)], 0.095, material("dynamite", "C8372D"), sides=10)
    c.tube([(0, 0.05, 0), (0, -0.05, 0)], 0.215, INK, sides=14, outline=0)
    c.tube([(0, 0.26, 0), (0.03, 0.4, 0.08), (0, 0.5, 0.05)], 0.02, "cream", sides=6, smooth=3)
    c.ellipsoid((0, 0.52, 0.05), (0.09, 0.09, 0.09), "flame_in", outline=0, segments=8)
    return c


def shot_kalp():
    c = prop("shot_kalp")
    pink = material("heart_pink", "FF6FA8", texture=None, glow=0.5)
    for x in (-1, 1):
        c.ellipsoid((x * 0.13, 0, 0.1), (0.19, 0.12, 0.18), pink, outline=0.02, segments=16)
        c.tube([(x * 0.16, 0, 0.06), (x * 0.09, 0, -0.12), (0, 0, -0.32)], [0.145, 0.12, 0.01], pink, sides=12, outline=0.02)
    c.ellipsoid((-0.15, -0.09, 0.14), (0.05, 0.02, 0.035), "eye_white", outline=0, segments=8)
    return c


def shot_yag():
    c = prop("shot_yag")
    oil = material("hot_oil", "F2B52B", texture=None, glow=0.5)
    c.tube([(0, -0.24, 0), (0, -0.18, 0), (0, 0.05, 0), (0, 0.4, 0)], [0.06, 0.2, 0.19, 0], oil, sides=12, smooth=3)
    for x, y, z, r in ((0.2, 0.2, 0.08, 0.06), (-0.17, 0.3, -0.05, 0.05), (0.02, 0.34, 0.18, 0.045)):
        c.ellipsoid((x, y, z), (r, r, r), oil, segments=8)
    return c


def shot_pasta():
    """The clown's cream pie."""
    c = prop("shot_pasta")
    c.tube([(0, 0.1, 0), (0, -0.04, 0)], [0.24, 0.33], material("crust", "C98A45"), sides=16)
    for i in range(8):
        a = 2 * PI * i / 8
        c.ellipsoid((math.cos(a) * 0.2, -0.08, math.sin(a) * 0.2), (0.1, 0.08, 0.1), "cream", outline=0.01, segments=10)
    c.ellipsoid((0, -0.12, 0), (0.16, 0.1, 0.16), "cream", outline=0.01, segments=12)
    c.ellipsoid((0, -0.24, 0), (0.07, 0.07, 0.07), "ketchup" if "ketchup" in kit.materials else material("ketchup", "D6312B"), outline=0.01, segments=10)
    return c


def shot_tava():
    c = prop("shot_tava")
    c.tube([(0, 0, -0.05), (0, 0, 0.06)], [0.27, 0.33], "iron", sides=18)
    c.tube([(0, 0, 0.055), (0, 0, 0.065)], [0.28, 0.28], "stone_dark", sides=18, outline=0)
    c.tube([(0, 0.3, 0.02), (0, 0.8, 0.06)], [0.045, 0.055], "wood_deep", sides=8)
    return c


# ---------------------------------------------------------------- spells

def ketcap_roketi():
    """Ketchup bottle flying nozzle first towards -Y."""
    c = prop("ketcap_roketi")
    red, deep, white = material("ketchup", "D6312B"), material("ketchup_deep", "9E1F1E"), material("label", "FBF3E0")
    c.tube([(0, 0.42, 0), (0, 0.38, 0), (0, 0.05, 0), (0, -0.16, 0), (0, -0.3, 0), (0, -0.36, 0)], [0.17, 0.215, 0.22, 0.2, 0.12, 0.1], red, sides=20, smooth=3)
    c.tube([(0, -0.34, 0), (0, -0.44, 0), (0, -0.47, 0), (0, -0.66, 0)], [0.125, 0.12, 0.07, 0.018], white, sides=16)
    c.tube([(0, 0.24, 0), (0, 0.0, 0)], 0.232, white, sides=20, outline=0.006)
    # Tomato badge on top of the label, where the camera looks.
    c.ellipsoid((0, 0.12, 0.225), (0.085, 0.085, 0.03), red, outline=0.008, segments=14)
    for q in range(5):
        b = 2 * PI * q / 5
        c.ellipsoid((math.cos(b) * 0.03, 0.16 + math.sin(b) * 0.02, 0.255), (0.024, 0.014, 0.008), "leaf", outline=0, segments=6)
    for i in range(4):
        a = PI / 4 + PI / 2 * i
        d = V((math.cos(a), 0, math.sin(a)))
        n = V((-math.sin(a), 0, math.cos(a)))
        verts = [d * 0.19 + V((0, 0.12, 0)), d * 0.43 + V((0, 0.42, 0)), d * 0.43 + V((0, 0.58, 0)), d * 0.17 + V((0, 0.42, 0))]
        both = [v + n * 0.02 for v in verts] + [v - n * 0.02 for v in verts]
        obj = c._mesh(both, [(0, 1, 2, 3), (7, 6, 5, 4)] + [(k, k + 4, (k + 1) % 4 + 4, (k + 1) % 4) for k in range(4)], deep)
        c._finish(obj, deep, 0.011, smooth=False)
    c.tube([(0, 0.41, 0), (0, 0.5, 0)], [0.11, 0.14], "iron", sides=14)
    c.tube([(0, 0.5, 0), (0, 0.62, 0), (0, 0.95, 0)], [0.1, 0.12, 0], "flame_out", sides=9, outline=0, smooth=3)
    c.tube([(0, 0.5, 0), (0, 0.58, 0.02), (0, 0.78, 0.03)], [0.07, 0.08, 0], "flame_in", sides=8, outline=0, smooth=3)
    return c


def tuz_firtinasi():
    """Salt shaker in a whirl of salt. Centred on its pivot."""
    c, rng = prop("tuz_firtinasi"), random.Random(7)
    glass, salt = material("glass", "BFE0E6"), material("salt", "FFFFFF", texture=None, glow=0.25)
    c.tube([(0, 0, -0.42), (0, 0, -0.38), (0, 0, 0.02), (0, 0, 0.12)], [0.2, 0.235, 0.18, 0.165], glass, sides=8)
    c.tube([(0, 0, -0.35), (0, 0, -0.1)], [0.242, 0.212], salt, sides=8, outline=0)
    c.tube([(0, 0, 0.1), (0, 0, 0.17), (0, 0, 0.3), (0, 0, 0.37)], [0.2, 0.205, 0.17, 0.05], "iron_light", sides=18, smooth=2)
    for q in range(6):
        b = 2 * PI * q / 6
        c.ellipsoid((math.cos(b) * 0.09, math.sin(b) * 0.09, 0.35), (0.018, 0.018, 0.02), INK, outline=0, segments=6)
    # T for tuz.
    c.box((0, -0.215, -0.06), (0.14, 0.02, 0.035), INK, rotation=(rad(-8), 0, 0), outline=0)
    c.box((0, -0.22, -0.14), (0.035, 0.02, 0.15), INK, rotation=(rad(-8), 0, 0), outline=0)
    swirl = material("swirl", "E8F6FA", texture=None, glow=0.2)
    for start, z0, r0 in ((0, -0.35, 0.36), (PI, -0.12, 0.44)):
        path = [V((math.cos(start + t * 4.2) * (r0 + t * 0.08), math.sin(start + t * 4.2) * (r0 + t * 0.08), z0 + t * 0.32)) for t in (i / 14 for i in range(15))]
        c.tube(path, [0.034 * math.sin(PI * i / 14) for i in range(15)], swirl, sides=6, outline=0.009)
    for i in range(20):
        a, r = rng.uniform(0, 2 * PI), rng.uniform(0.34, 0.6)
        s = rng.uniform(0.035, 0.075)
        c.box((math.cos(a) * r, math.sin(a) * r, rng.uniform(-0.4, 0.42)), (s, s, s), salt, rotation=[rng.uniform(0, 3) for _ in range(3)], outline=0.008)
    return c


def leaf_shape(length, width):
    return [(0, 0), (width * 0.7, length * 0.3), (width, length * 0.55), (width * 0.55, length * 0.85), (0, length), (-width * 0.55, length * 0.85), (-width, length * 0.55), (-width * 0.7, length * 0.3)]


def sprout(c, base, height, size=1.0, mat="leaf_light"):
    base = V(base)
    top = base + V((0.02, 0, height))
    c.tube([base, base + V((-0.03, 0, height * 0.5)), top], 0.022 * size, "leaf", sides=6, outline=0.007, smooth=3)
    for s in (-1, 1):
        c.plate(leaf_shape(0.3 * size, 0.1 * size), top - UP * 0.02, V((s * 0.25, -1, 0.35)), mat, thickness=0.014, outline=0.009, spin=-s * rad(58))
    return top


def sifali_kompost():
    c, rng = prop("sifali_kompost"), random.Random(4)
    pot = material("clay", "C4693F")
    c.tube([(0, 0, 0), (0, 0, 0.03), (0, 0, 0.42)], [0.26, 0.29, 0.38], pot, sides=22)
    c.tube([(0, 0, 0.4), (0, 0, 0.53)], [0.43, 0.44], pot, sides=22)
    c.ellipsoid((0, 0, 0.52), (0.39, 0.39, 0.13), "soil_dark", segments=20)
    for i in range(9):
        a, r = i * 2.4, 0.3 * math.sqrt((i + 0.5) / 9)
        c.ellipsoid((math.cos(a) * r, math.sin(a) * r, 0.61), (0.06, 0.05, 0.04), rng.choice(["soil", "leaf", "petal_peel"]) if "petal_peel" in kit.materials else "soil", outline=0.007, segments=8)
    sprout(c, (0, 0, 0.6), 0.32, 1.15)
    # Healing cross on the pot.
    cross = [(0.045, 0.045), (0.13, 0.045), (0.13, -0.045), (0.045, -0.045), (0.045, -0.13), (-0.045, -0.13), (-0.045, -0.045), (-0.13, -0.045), (-0.13, 0.045), (-0.045, 0.045), (-0.045, 0.13), (0.045, 0.13)]
    c.plate(list(reversed(cross)), (0, -0.35, 0.22), V((0, -1, -0.25)), "cream", thickness=0.02, outline=0.009)
    return c


def toprak_ana():
    """A sleeping hill with leaves for hair."""
    c = Character("toprak_ana", (0.55, 0.47, 0.42), ground=-0.1, seed=5, lumps=0.05)
    d, az, lat = sphere_grid()
    earth = mix(rgb("9A6A3E"), rgb("6A4224"), step(0.4, -0.9, d[..., 2]) * 0.6 + 0.4 * noise(d, (6, 6, 6), 4)) * pencil(d, 5)[..., None]
    c.body(painted("skin_earth", earth))
    turf = mix(rgb("6FA33A"), rgb("98C450"), noise(d, (5, 5, 5), 2)) * pencil(d, 6)[..., None]
    c.shell(lambda a: rad(26) + rad(6) * math.sin(a * 6), lambda a: PI / 2, painted("skin_turf", turf), 1.06)
    for s in (-1, 1):
        c.stroke([(s * 0.21 - 0.09, 0.05), (s * 0.21 - 0.05, 0.015), (s * 0.21, 0.0), (s * 0.21 + 0.05, 0.015), (s * 0.21 + 0.09, 0.05)], 0.013)
        p, n = c.on_body(s * 0.32, -0.08)
        c.ellipsoid(p, (0.06, 0.04, 0.012), material("cheek", "D98B62"), facing=n, outline=0)
    c.stroke([(-0.07, -0.08), (-0.03, -0.105), (0.03, -0.105), (0.07, -0.08)], 0.011)
    top = V((0, 0, 0.42))
    for a, tilt in ((-1.0, 0.7), (-0.5, 0.35), (0.5, 0.35), (1.0, 0.7)):
        c.plate(leaf_shape(0.34, 0.1), top + V((a * 0.1, -0.02, 0.0)), V((0, -1, 0.3)), "leaf_light" if abs(a) < 0.8 else "leaf", thickness=0.014, outline=0.009, spin=-a * tilt * 1.5)
    pink = "petal_pink" if "petal_pink" in kit.materials else material("petal_pink", "EE8FA6")
    f = top + V((0, -0.06, 0.1))
    for q in range(6):
        b = 2 * PI * q / 6
        c.ellipsoid(f + V((math.cos(b) * 0.09, -0.02, math.sin(b) * 0.09)), (0.062, 0.03, 0.062), pink, outline=0.008, segments=10)
    c.ellipsoid(f + V((0, -0.05, 0)), (0.055, 0.03, 0.055), "gold", outline=0.007, segments=10)
    return c


def wisp(c, base, height, width, mat, n=22):
    """Wavy line of steam, thick in the middle."""
    path = [base + V((0.036 * math.sin(k / n * 3.2 * PI + base.x * 5), 0, height * k / n)) for k in range(n + 1)]
    c.tube(path, [0.003 + width * math.sin(PI * k / n) for k in range(n + 1)], mat, sides=6, outline=0.006)


def gubre_takviyesi():
    """Three-tier swirl of dung with a curled tip, steaming, visited by two flies."""
    c = prop("gubre_takviyesi")
    dung, shade, shine = material("dung", "7A4A2A"), material("dung_dark", "54301A"), material("dung_shine", "B98256", texture=None, glow=0.15)
    # One coil from the ground to the tip. Each turn: radius of the coil, its height and its thickness.
    keys = [(0.0, 0.30, 0.150, 0.150), (1.0, 0.285, 0.165, 0.158), (1.45, 0.21, 0.30, 0.135), (2.0, 0.175, 0.40, 0.125), (2.4, 0.135, 0.475, 0.112),
            (2.75, 0.085, 0.565, 0.10), (3.05, 0.045, 0.655, 0.082), (3.25, 0.03, 0.735, 0.056), (3.42, 0.055, 0.80, 0.030), (3.55, 0.10, 0.845, 0.0)]
    steps, points, radii = 110, [], []
    turns = [k[0] for k in keys]
    for i in range(steps + 1):
        t = turns[-1] * i / steps
        r, z, w = (float(np.interp(t, turns, [k[q] for k in keys])) for q in (1, 2, 3))
        a = t * 2 * PI + 1.1
        points.append(V((math.cos(a) * r, math.sin(a) * r, z)))
        radii.append(w * (1 + 0.025 * math.sin(i * 1.3)))
    # Rounded start of the coil.
    first, way = points[0], (points[0] - points[1]).normalized()
    points = [first + way * 0.13, first + way * 0.1, first + way * 0.05] + points
    radii = [0.02, 0.085, 0.13] + radii
    c.tube(points, radii, dung, sides=14)
    c.ellipsoid((0, 0, 0.16), (0.24, 0.24, 0.16), shade, outline=0)
    c.tube([V((math.cos(2 * PI * i / 24) * 0.42, math.sin(2 * PI * i / 24) * 0.42, 0.012)) for i in range(24)], [0.042 + 0.016 * math.sin(i * 1.9) for i in range(24)], shade, closed=True, sides=8, outline=0.01)
    # Wet highlights, drawn like the pencil's untouched paper.
    for t, length, lift in ((0.62, 0.17, 0.75), (0.86, 0.05, 0.75), (1.66, 0.15, 0.7), (1.87, 0.04, 0.7), (2.62, 0.13, 0.62), (0.3, 0.1, 0.9)):
        path = []
        for k in range(9):
            u = t + length * k / 8
            r, z, w = (float(np.interp(u, turns, [q[m] for q in keys])) for m in (1, 2, 3))
            a = u * 2 * PI + 1.1
            out = V((math.cos(a), math.sin(a), 0)) * math.cos(lift) + UP * math.sin(lift)
            path.append(V((math.cos(a) * r, math.sin(a) * r, z)) + out * (w + 0.002))
        c.tube(path, [0.002 + 0.0125 * math.sin(PI * k / 8) for k in range(9)], shine, sides=6, outline=0)
    # Stink.
    fume = material("stink", "6E5A35", texture=None)
    for x, y, z, h in ((-0.4, -0.05, 0.52, 0.36), (0.02, 0.05, 0.98, 0.28), (0.4, -0.05, 0.56, 0.34)):
        wisp(c, V((x, y, z)), h, 0.0135, fume)
    # Flies.
    wing = material("fly_wing", "DCE6E4", texture=None)
    for o, s in ((V((-0.24, -0.22, 0.66)), 1), (V((0.34, -0.2, 0.5)), -1)):
        c.ellipsoid(o, (0.036, 0.026, 0.024), INK, outline=0, segments=10)
        c.ellipsoid(o + V((-s * 0.038, -0.004, 0.006)), (0.019, 0.019, 0.019), INK, outline=0, segments=8)
        for k in (-1, 1):
            c.ellipsoid(o + V((s * 0.02 + k * 0.012, 0, 0.036)), (0.034, 0.012, 0.018), wing, facing=V((0, -1, 0.3)), spin=k * 0.7 + s * 0.3, outline=0.005, segments=10)
        c.ring(o + V((-s * 0.1, 0, -0.015)), 0.012, 0.004, INK, steps=8, sides=4)
        c.ring(o + V((s * 0.09, 0.0, -0.03)), 0.009, 0.0035, INK, steps=8, sides=4)
    return c


def shield_outline(w, top, tip, n=10):
    """Right half of a heater shield, from the notch at the top to the point: (x, z)."""
    out = [(0.0, top + 0.035), (w * 0.35, top - 0.012), (w * 0.72, top + 0.0), (w * 0.97, top + 0.038)]
    for i in range(1, n + 1):
        t = i / n
        out.append((w * (1 - t ** 2.3) ** 0.72 if t < 1 else 0.0, top + 0.038 + (tip - top - 0.038) * t))
    return out


def koruma_kalkani():
    """Heater shield in two halves, steel and blue, with a riveted rim. Slightly domed, faces -Y."""
    c = prop("koruma_kalkani")
    steel, blue = material("shield_steel", "A6AAB0"), material("shield_blue", "6F92C8")
    rim, rivet = material("shield_rim", "5B5E66"), material("shield_rivet", "C9CCD0")
    w, top, tip = 0.4, 0.93, 0.03
    dome = lambda x, z: -0.13 * (1 - (x / w) ** 2 * 0.8) * (1 - ((z - 0.56) / 0.6) ** 2 * 0.55)
    half = shield_outline(w, top, tip, 14)
    for s, mat in ((-1, steel), (1, blue)):
        # Rows from the outline to the centre line, so that the plate follows the dome.
        columns, n = 6, len(half)
        front = [V((s * x * k / columns, dome(x * k / columns, z), z)) for x, z in half for k in range(columns + 1)]
        back = [p + V((0, 0.05, 0)) for p in front]
        q = columns + 1
        faces = [(j * q + k, j * q + k + 1, (j + 1) * q + k + 1, (j + 1) * q + k) for j in range(n - 1) for k in range(columns)]
        m = len(front)
        edge = [k for k in range(q)] + [j * q + columns for j in range(1, n)] + [(n - 1) * q + k for k in range(columns - 1, -1, -1)] + [j * q for j in range(n - 2, 0, -1)]
        solid = faces + [tuple(i + m for i in reversed(f)) for f in faces] + [(a, b, b + m, a + m) for a, b in zip(edge, edge[1:] + edge[:1])]
        c._finish(c._mesh(front + back, solid, mat), mat, 0, smooth=True)
        # Bevelled inner line, a lighter reflection and a scratch or two.
        inner = [(x * 0.8, top - 0.075 + (z - top) * 0.82) for x, z in half]
        c.tube([V((s * x, dome(x, z) - 0.004, z)) for x, z in inner], 0.0075, "shield_rim", sides=6, outline=0)
    path = [V((x, dome(x, z) + 0.012, z)) for x, z in half] + [V((-x, dome(x, z) + 0.012, z)) for x, z in reversed(half[1:-1])]
    c.tube(path, 0.036, rim, closed=True, sides=10, outline=0.013)
    ridge = [V((0, dome(0, z) - 0.006, z)) for z in np.linspace(top + 0.02, tip + 0.02, 12)]
    c.tube(ridge, 0.02, rim, sides=8, outline=0.008)
    for i in range(0, len(path), 3):
        p = path[i]
        c.ellipsoid(p + V((0, -0.034, 0)), (0.016, 0.016, 0.012), rivet, facing=FRONT, outline=0.005, segments=8)
    # Boss: an eight-pointed star, as elven smiths would put it.
    z = 0.6
    c.ellipsoid((0, dome(0, z) - 0.012, z), (0.085, 0.085, 0.04), rim, facing=FRONT, outline=0.01, segments=16)
    c.plate(star(8, 0.068, 0.027), (0, dome(0, z) - 0.05, z), FRONT, rivet, 0.01, 0.005)
    glint = material("shield_glint", "F4F9FF", texture=None, glow=0.3)
    for x, a, b in ((-0.29, 0.83, 0.55), (-0.245, 0.8, 0.68), (0.1, 0.5, 0.36)):
        c.tube([V((x + 0.02 * k, dome(x, a + (b - a) * k / 5) - 0.006, a + (b - a) * k / 5)) for k in range(6)], [0.001, 0.008, 0.011, 0.011, 0.008, 0.001], glint, sides=5, outline=0)
    # Leather straps behind.
    for z in (0.72, 0.42):
        c.tube([(-0.2, 0.0, z), (-0.1, 0.08, z), (0.1, 0.08, z), (0.2, 0.0, z)], 0.026, "soil_dark", sides=8, outline=0.008, smooth=3)
    return c


def zehir_sisesi():
    """Glass flask, two thirds full of dark crimson poison, with a skull tag on a string and fumes at the open neck."""
    c, rng = prop("zehir_sisesi"), random.Random(13)
    glass = material("flask_glass", "D9ECEA", texture=None, alpha=0.14)
    rim = material("flask_rim", "A9C6C4", texture=None, alpha=0.75)
    poison, surface_, bubble = material("poison", "6E0D20", glow=0.1), material("poison_top", "A81E37", glow=0.25), material("poison_bubble", "D9425C", texture=None, glow=0.4)

    def boxy(z, r, n=3.0, count=32):  # Rounded square cross-section, like the drawing.
        out = []
        for i in range(count):
            a = 2 * PI * i / count
            k = r * (abs(math.cos(a)) ** n + abs(math.sin(a)) ** n) ** (-1 / n)
            out.append(V((math.cos(a) * k, math.sin(a) * k * 0.86, z)))
        return out

    def lathe(rows, mat, outline):
        verts = [p for z, r, n in rows for p in boxy(z, r, n)]
        q, k = 32, len(rows)
        faces = [(j * q + i, j * q + (i + 1) % q, (j + 1) * q + (i + 1) % q, (j + 1) * q + i) for j in range(k - 1) for i in range(q)]
        faces += [tuple(reversed(range(q))), tuple((k - 1) * q + i for i in range(q))]
        return c._finish(c._mesh(verts, faces, mat), mat, outline)
    body = [(0.0, 0.25, 3), (0.012, 0.285, 3), (0.05, 0.31, 3), (0.2, 0.318, 3), (0.42, 0.312, 3), (0.52, 0.28, 2.8), (0.59, 0.2, 2.4), (0.635, 0.13, 2), (0.68, 0.106, 2), (0.82, 0.1, 2), (0.85, 0.1, 2)]
    inner = [(0.03, 0.24, 3), (0.045, 0.272, 3), (0.08, 0.288, 3), (0.2, 0.294, 3), (0.405, 0.29, 3)]
    lathe(inner, poison, 0)
    lathe([(0.4, 0.292, 3), (0.412, 0.288, 3)], surface_, 0)
    for i in range(9):
        a, r = rng.uniform(0, 2 * PI), rng.uniform(0.05, 0.22)
        s = rng.uniform(0.014, 0.034)
        c.ellipsoid((math.cos(a) * r, math.sin(a) * r * 0.86, 0.412 + s * 0.2), (s, s, s * 0.8), bubble, outline=0, segments=8)
    # Seen from outside, the ink line's far side would darken the empty glass: a pale wall hides it.
    wall = lathe([(z, r * 0.985, n) for z, r, n in body], material("flask_back", "C4D8D3", texture=None), 0)
    wall.data.flip_normals()
    lathe(body, glass, OUTLINE)
    c.ring((0, 0, 0.862), 0.112, 0.03, rim, facing=UP, outline=0.011, steps=22, sides=8)
    # Reflections on the glass.
    glint = material("shield_glint", "F4F9FF", texture=None, glow=0.3)
    for x, y, z0, z1, w in ((-0.235, -0.248, 0.46, 0.13, 0.013), (-0.2, -0.262, 0.44, 0.33, 0.008), (0.245, -0.246, 0.2, 0.09, 0.009), (-0.06, -0.092, 0.8, 0.7, 0.009)):
        c.tube([(x, y, z0 + (z1 - z0) * k / 4) for k in range(5)], [0.001, w, w, w, 0.001], glint, sides=6, outline=0)
    # String round the neck and the bone tag.
    string, bone = material("string", "B99A66"), material("bone", "EFE6CE")
    c.ring((0, 0, 0.69), 0.112, 0.012, string, facing=UP, outline=0.006, steps=20, sides=6)
    c.tube([(0.09, -0.075, 0.69), (0.13, -0.2, 0.62), (0.14, -0.3, 0.5)], 0.009, string, sides=6, outline=0.005, smooth=3)
    o = V((0.14, -0.315, 0.4))
    c.ellipsoid(o, (0.078, 0.03, 0.072), bone, outline=0.01, segments=16)
    c.box(o + V((0, -0.002, -0.068)), (0.082, 0.045, 0.05), bone, outline=0.009, bevel=0.012)
    for s in (-1, 1):
        c.ellipsoid(o + V((s * 0.03, -0.026, -0.004)), (0.02, 0.01, 0.022), INK, outline=0, segments=10)
    c.cone(o + V((0, -0.03, -0.024)), o + V((0, -0.034, -0.046)), 0.009, INK, sides=6, outline=0)
    for k in (-1, 0, 1):
        c.tube([o + V((k * 0.02, -0.0265, -0.055)), o + V((k * 0.02, -0.0265, -0.09))], 0.004, INK, sides=4, outline=0)
    # Fumes.
    fume = material("poison_fume", "B0304A", texture=None, glow=0.2)
    for x, z, h in ((-0.05, 0.9, 0.3), (0.05, 0.93, 0.4)):
        wisp(c, V((x, 0, z)), h, 0.016, fume)
    return c


def kalkan_balonu():
    """Plain smooth sphere, radius 1, centred: the bubble round a shielded unit. Its shader brings the rim light."""
    c = prop("kalkan_balonu")
    c.ellipsoid((0, 0, 0), (1, 1, 1), material("shield_bubble", "5FB4F2", texture=None, alpha=0.3), outline=0, segments=40)
    return c


ALL = [tavern_table, grass_arena, grass_blades, slot_stone, card, card_rim, card_rest, deck_tray, graveyard,
       table_props, ketcap_roketi, tuz_firtinasi, sifali_kompost, toprak_ana, gubre_takviyesi,
       koruma_kalkani, zehir_sisesi, kalkan_balonu,
       shot_balta, shot_dirgen, shot_shuriken, shot_gulle, shot_bomba, shot_kalp, shot_yag, shot_pasta, shot_tava]


# ---------------------------------------------------------------- export and preview

def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def render(path, position, look, size=(1600, 900), lens=50):
    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else engines[0]
    scene.view_settings.view_transform = "Standard"
    if not scene.camera:
        scene.world = bpy.data.worlds.new("World")
        scene.world.use_nodes = True
        scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.74, 0.62, 1)
        scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy = 2.2
        sun.rotation_euler = (rad(35), rad(-25), 0)
        scene.collection.objects.link(sun)
        scene.camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
        scene.collection.objects.link(scene.camera)
    scene.camera.data.lens = lens
    scene.camera.data.clip_end = 1000
    scene.camera.location = position
    scene.camera.rotation_euler = (V(look) - V(position)).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    setup(os.path.join(out, "Textures"))
    wood_texture()
    grass_texture()
    card_textures()
    common_materials()
    built = {}
    for build in ALL:
        if wanted and build.__name__ not in wanted:
            continue
        obj = build()
        obj = obj.finish() if isinstance(obj, Character) else obj
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
        built[obj.name] = obj
        print("BUILT", obj.name, "tris", sum(len(p.vertices) - 2 for p in obj.data.polygons), "size", [round(v, 2) for v in obj.dimensions])
    write_materials(os.path.join(out, "materials.json"))
    place = os.environ.get("POTATO_PREVIEW", HERE)
    # Lay everything out like the Unity scene, with the spells and everything that is thrown in front on the table.
    big = UNIT_SCALE
    where = {"deck_tray": (-11.6, -2.5, TABLE_TOP), "graveyard": (11.6, -2.5, TABLE_TOP), "table_props": (0, 0, TABLE_TOP),
             "card_rest": (1.65, -10.3, TABLE_TOP), "slot_stone": (1.65, SLOT_Y[0], 0.2), "card": (-1.65, -10.3, 0.1), "card_rim": (-1.65, -10.3, 0.06)}
    small = [n for n in built if n in ("ketcap_roketi", "tuz_firtinasi", "sifali_kompost", "toprak_ana", "gubre_takviyesi") or n.startswith("shot_")]
    for i, name in enumerate(small):
        where[name] = (-9 + i * 1.4, -14.6, 0.4 if name.startswith(("shot_", "ketcap", "tuz")) else TABLE_TOP)
    for name, obj in built.items():
        obj.location = where.get(name, (0, 0, 0))
        if name in ("deck_tray", "graveyard", "card_rest", "slot_stone", "card", "card_rim"):
            obj.scale = (big, big, big)
    render(os.path.join(place, "preview_world.png"), (0, -35.9, 19.5), (0, 0, -0.4), lens=29)
    render(os.path.join(place, "preview_spells.png"), (0, -24, 5.5), (0, -14.6, 0.3), size=(1800, 500), lens=26)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(place, "dunya.blend"))


if __name__ == "__main__":
    main()
