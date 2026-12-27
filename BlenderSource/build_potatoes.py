"""Builds the 24 hand-drawn potatoes and exports them to Unity.

Run:  Blender -b -P BlenderSource/build_potatoes.py [-- name name ...]
Writes Assets/Art/Potatoes (FBX, textures, materials.json), patatesler.blend and preview.png.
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

OUT = os.path.join(HERE, "..", "Assets", "Art", "Potatoes")
PI = math.pi


def rad(degrees):
    return math.radians(degrees)


def mouth(c, x=0.0, z=0.0, w=0.022):
    c.stroke([(x - w, z), (x + w, z + 0.004)], 0.009)


def opening(center, half_width, half_height, power=2.0):
    """Upper and lower latitude curves of a face hole, for a pair of shells."""
    def half(az):
        t = min(1.0, abs(az) / half_width)
        return half_height * (1 - t ** power) ** (1 / power)
    return (lambda az: center + half(az)), (lambda az: center - half(az))


# ---------------------------------------------------------------- characters, in the drawing's order

def patates_joe():
    c = Character("patates_joe", (0.5, 0.47, 0.48), seed=2)
    c.body(painted("skin_joe", skin(seed=2)))
    c.eye(-0.3, 0.09, 0.125, 0.125, (-0.45, -0.2), 0.62)
    c.eye(0.22, 0.14, 0.155, 0.145, (0.5, 0.15), 0.5)
    mouth(c, -0.04, -0.02)
    c.limbs()
    return c


def buyucu():
    c = Character("buyucu", (0.5, 0.47, 0.48), seed=3)
    c.body(painted("skin_wizard", skin(seed=3)))
    c.eye(-0.21, 0.09, 0.165, 0.18, (-0.1, 0.0), 0.62)
    c.eye(0.24, 0.1, 0.16, 0.175, (0.25, 0.1), 0.62)
    c.limbs(arm_z=0.05)

    purple, dark = material("hat_purple", "4A3A96"), material("hat_band", "33276B")
    yellow = material("star_yellow", "F2DC6B")
    c.tube([(0, 0, 0.36), (0, 0, 0.395), (0, 0, 0.42)], [0.7, 0.72, 0.43], purple, sides=40)
    hat = c.tube([(0, 0, 0.33), (0.0, 0, 0.45), (0.03, 0, 0.62), (0.09, 0, 0.8), (0.17, 0, 0.93), (0.29, 0, 0.98), (0.38, 0, 0.88), (0.42, 0, 0.78)],
                 [0.47, 0.42, 0.33, 0.23, 0.155, 0.1, 0.055, 0.0], purple, sides=28, smooth=4)
    c.tube([(0, 0, 0.41), (0, 0, 0.47)], [0.455, 0.42], dark, sides=32, outline=0)
    for x, z, size, y in ((-0.08, 0.72, 0.05, -2), (0.2, 0.62, 0.055, -2), (0.03, 0.5, 0.045, -2), (0.12, 0.86, 0.035, -2),
                          (-0.15, 0.55, 0.055, 2), (0.12, 0.7, 0.055, 2), (0.2, 0.5, 0.045, 2)):
        p, n = hit(hat, (x, y, z), (x, 0, z))
        c.plate(star(4, size, size * 0.4), p, n, yellow, 0.008, 0.006)
    moon = [(0.07 * math.cos(a), 0.07 * math.sin(a)) for a in (rad(50 + 26 * i) for i in range(11))]
    moon += [(0.03 + 0.055 * math.cos(a), 0.055 * math.sin(a)) for a in (rad(300 - 24 * i) for i in range(11))]
    for y, x in ((-2, -0.2), (2, 0.0)):
        p, n = hit(hat, (x, y, 0.56), (x, 0, 0.56))
        c.plate(moon, p, n, yellow, 0.008, 0.006)

    gray, light = material("beard_gray", "8E8B88"), material("beard_light", "B9B5B0")
    for i in range(9):
        t = (i - 4) / 4
        x = 0.02 + t * 0.075
        top, n = c.on_body(x, -0.02 - abs(t) * 0.05)
        low = Vector((0.04 + t * 0.075, -0.45, -0.5 + abs(t) * 0.13 + 0.03 * (i % 2)))
        middle = Vector(((top.x + low.x) / 2 + t * 0.035, -0.53, -0.24))
        c.tube([top, middle, low], [0.028, 0.034, 0.003], gray if i % 2 else light, sides=7, outline=0.007, smooth=3)
    p, n = c.on_body(0.02, -0.02)
    c.ring(p + n * 0.05, 0.028, 0.012, light, n, 0.8, outline=0.006)

    wood, crystal = material("wood_dark", "6B4A35"), material("crystal_pink", "E777B4", glow=0.5)
    path = [(-0.72 + 0.018 * math.sin(i * 1.9), -0.05 + 0.012 * math.cos(i * 2.3), -0.58 + i * 0.128) for i in range(11)]
    c.tube(path, [0.032 + 0.008 * (i % 2) for i in range(11)], wood, sides=8, wobble=0.12)
    top = Vector(path[-1])
    for i in range(5):
        a = i * 2 * PI / 5
        out = Vector((math.cos(a), math.sin(a), 0))
        c.tube([top - Vector((0, 0, 0.08)), top + out * 0.085 + Vector((0, 0, 0.05)), top + out * 0.07 + Vector((0, 0, 0.16))], [0.03, 0.028, 0.006], wood, sides=6)
    for x, h, r in ((0, 0.2, 0.05), (-0.09, 0.12, 0.034), (0.09, 0.12, 0.034)):
        base = top + Vector((x * 0.7, 0, 0.06))
        c.tube([base, base + Vector((x * 0.3, 0, h * 0.5)), base + Vector((x * 0.7, 0, h))], [r * 0.6, r, 0], crystal, sides=5, outline=0.008)
    return c


def cyborg():
    d, az, lat = sphere_grid()
    color = skin(seed=4)
    metal = mix(rgb("8D9093"), rgb("B9BCBE"), noise(d, (4, 4, 4), 8)) * pencil(d, 9)[..., None]
    plates = ((az > 0.12) & (lat > -0.2)) | ((az < -0.45) & (lat < -0.28)) | ((az > 0.75) & (lat < -0.2)) | (abs(az) > 2.1)
    color = np.where(plates[..., None], metal, color)
    for a in (0.12, 0.72, -0.45, 1.6, 2.3, -2.1, -2.7):  # Seams with rivets on both sides.
        region = (lat > -0.2) if a in (0.12, 0.72) else np.ones_like(lat, bool)
        color = mix(color, rgb("231D1A"), step(0.02, 0.008, abs(az - a) * np.cos(lat)) * region)
        for l in np.arange(-1.1, 1.2, 0.2):
            if a in (0.12, 0.72) and l < -0.15:
                continue
            color = spot(color, d, a + 0.075 / max(0.3, math.cos(l)), l, 0.017, rgb("2B2522"))
    for l, a0, a1 in ((-0.2, 0.12, PI), (-0.28, -2.1, -0.45), (0.35, 2.1, PI), (0.35, -PI, -2.1)):
        color = mix(color, rgb("231D1A"), step(0.02, 0.008, abs(lat - l)) * (az > a0) * (az < a1))

    c = Character("cyborg", (0.58, 0.47, 0.44), seed=4)
    c.body(painted("skin_cyborg", color))
    steel, dark = material("steel", "9DA1A5"), material("iron_dark", "4A4B4E")
    p, n = c.on_body(-0.33, 0.1)
    c.ellipsoid(p, (0.13, 0.155, 0.05), steel, facing=n)
    c.eye(-0.35, 0.11, 0.085, 0.11, (-0.2, 0), 0.8)
    p, n = c.on_body(0.27, 0.11)
    c.ellipsoid(p, (0.165, 0.165, 0.05), steel, facing=n)
    c.ring(p + n * 0.045, 0.115, 0.022, dark, n, outline=0.006)
    c.ellipsoid(p + n * 0.035, (0.1, 0.1, 0.05), material("eye_red", "E0241C", None, glow=1.6), facing=n, outline=0)
    c.plate(star(4, 0.06, 0.025), p + n * 0.09, n, material("eye_core", "FFD9C8", None, glow=1.6), 0.004, 0)
    mouth(c, 0.0, -0.1)
    # Arm cannon.
    a, b = Vector((-0.5, -0.1, 0.02)), Vector((-0.78, -0.26, 0.16))
    c.tube([a, a.lerp(b, 0.7), a.lerp(b, 0.72), b], [0.075, 0.085, 0.105, 0.115], steel, sides=16)
    c.ellipsoid(b, (0.09, 0.09, 0.012), INK, facing=b - a, outline=0)
    for t in (0.35, 0.55):
        c.ring(a.lerp(b, t), 0.085, 0.011, dark, b - a)
    c.box((0.5, -0.12, 0.05), (0.1, 0.16, 0.18), steel, (0, 0, rad(35)), bevel=0.02)
    c.limbs(arm_sides=(1,))
    return c


def fritoz():
    c = Character("fritoz", (0.5, 0.4, 0.45), ground=0.0)
    wire, steel = material("wire", "55575A"), material("basket_steel", "A9ABAC")
    rng = random.Random(7)
    lx, ly, z0, z1 = 0.56, 0.3, -0.36, 0.1  # Half length, half width, bottom, top.

    def wall_point(side, t, z):
        grow = 1 + 0.12 * (z - z0) / (z1 - z0)
        x, y = [(-lx + 2 * lx * t, -ly), (lx, -ly + 2 * ly * t), (lx - 2 * lx * t, ly), (-lx, ly - 2 * ly * t)][side]
        return Vector((x * grow, y * grow, z))

    c.box((0, 0, (z0 + z1) / 2 - 0.05), (lx * 2, ly * 2, z1 - z0 - 0.1), steel, outline=0)
    for side in range(4):
        count = 13 if side % 2 == 0 else 7
        for i in range(count):
            c.tube([wall_point(side, i / count, z0), wall_point(side, i / count, z1)], 0.0075, wire, sides=4, outline=0)
    for i in range(7):
        z = z0 + (z1 - z0) * i / 6
        c.tube([wall_point(s, t, z) for s in range(4) for t in (0, 0.5)], 0.0075 if 0 < i < 6 else 0.02, wire if 0 < i < 6 else steel,
               sides=4 if 0 < i < 6 else 8, outline=0 if 0 < i < 6 else 0.009, closed=True)
    fries = [material("fry_a", "F0C648"), material("fry_b", "E2AE36"), material("fry_c", "F7D871")]
    for i in range(58):
        x, y = rng.uniform(-0.46, 0.46), rng.uniform(-0.2, 0.2)
        lift = 0.1 * (1 - (x / 0.56) ** 2) + rng.uniform(-0.05, 0.05)
        c.box((x, y, z1 - 0.02 + lift), (0.05, 0.05, rng.uniform(0.26, 0.4)), fries[i % 3],
              (rng.uniform(-1.2, 1.2), rng.uniform(-1.3, 1.3), rng.uniform(0, 3)), outline=0.007)
    for x in (-0.42, 0.42):
        for y in (-0.27, 0.27):
            c.tube([(x, y - 0.03, z0 - 0.035), (x, y + 0.03, z0 - 0.035)], 0.055, INK, sides=14, outline=0)
    # Long looped handle at the viewer's right.
    c.tube([(0.6, 0, 0.1), (0.7, 0, 0.26), (0.78, 0, 0.3)], 0.022, steel, outline=0.008)
    dark = material("handle_black", "2C2A2A")
    axis, side = Vector((0.84, 0, 0.54)), Vector((0, 1, 0))
    start = Vector((0.78, 0, 0.3))
    loop = [start + axis * (0.22 + 0.22 * math.cos(a)) + side * (0.065 * math.sin(a)) for a in (2 * PI * i / 20 for i in range(20))]
    c.tube(loop, 0.026, dark, closed=True)
    return c


def dinozor():
    c = Character("dinozor", (0.5, 0.47, 0.48), ground=0.1, seed=6)
    c.body(painted("skin_dino", skin(seed=6)))
    d, az, lat = sphere_grid()
    green = mix(rgb("9A9550"), rgb("6A6A34"), np.clip(noise(d, (5, 5, 5), 3) * 0.7 + step(0.2, -1, d[..., 2]) * 0.4, 0, 1)) * pencil(d, 6)[..., None]
    rng = random.Random(4)
    for _ in range(40):
        green = spot(green, d, rng.uniform(-PI, PI), rng.uniform(-0.6, 1.3), rng.uniform(0.03, 0.07), rgb("565828"), strength=0.7, wobble=0.3)
    suit = painted("dino_suit", green)
    top, low = opening(rad(3), rad(64), rad(29))
    c.shell(top, lambda a: PI / 2, suit, 1.13, bulge=lambda a, l: 0.05 * math.sin(max(0, l)))
    c.shell(lambda a: -PI / 2, low, suit, 1.13)
    white = material("tooth", "FBF6E6", None)
    for curve, sign in ((top, -1), (low, 1)):
        for i in range(-5, 6):
            a = i * rad(11)
            base = c.surface(a, curve(a), 1.12)
            tip = c.surface(a, curve(a) + sign * rad(11), 1.13)
            c.cone(base, tip, 0.042, white, sides=6, outline=0.007)
    c.eye(-0.22, 0.06, 0.135, 0.15, (-0.35, -0.1), 0.62)
    c.eye(0.22, 0.06, 0.135, 0.15, (0.35, -0.1), 0.62)
    for s in (-1, 1):  # Sad lids.
        p, n = c.on_body(s * 0.22, 0.06)
        c.tube([p + Vector((-s * 0.1, -0.075, 0.13)), p + Vector((s * 0.03, -0.09, 0.115)), p + Vector((s * 0.15, -0.055, 0.03))], 0.013, INK, outline=0)
    mouth(c, 0, -0.06)
    dark = material("dino_dark", "4C4E22")
    for s in (-1, 1):  # Bumps with the costume's own eyes.
        c.ellipsoid((s * 0.33, -0.05, 0.52), (0.15, 0.1, 0.16), material("dino_plain", "8C8746"))
        c.ellipsoid((s * 0.34, -0.135, 0.54), (0.075, 0.03, 0.085), INK, outline=0)
        c.ellipsoid((s * 0.31, -0.165, 0.57), (0.018, 0.01, 0.02), white, outline=0)
        c.tube([(s * 0.42, -0.25, -0.12), (s * 0.36, -0.46, -0.25), (s * 0.19, -0.57, -0.27)], [0.08, 0.08, 0.07], "dino_plain", smooth=3)
        c.ellipsoid((s * 0.22, -0.2, -0.5), (0.13, 0.17, 0.085), "dino_plain")
        for i in (-1, 0, 1):
            c.cone((s * 0.22 + i * 0.07, -0.33, -0.53), (s * 0.22 + i * 0.085, -0.42, -0.56), 0.025, INK, sides=5, outline=0)
    cream = material("hands", "E8CB90")
    for i in range(3):
        c.tube([(-0.2, -0.63, -0.21 - i * 0.052), (0, -0.66, -0.205 - i * 0.052), (0.2, -0.63, -0.21 - i * 0.052)], 0.03, cream, outline=0.007)
    for i in range(8):  # Spikes from the forehead down the back.
        l = rad(66 + i * 23)
        base = Vector((0, -math.cos(l) * 0.53, math.sin(l) * 0.55))
        size = 0.2 if i in (1, 2, 3) else 0.15
        c.cone(base * 0.97, base * (1 + size * 2) + Vector((0, 0.03, 0)), 0.075, dark, sides=5)
    tail = [Vector((0.25, 0.32, -0.32)), Vector((0.5, 0.42, -0.4)), Vector((0.72, 0.36, -0.42)), Vector((0.9, 0.22, -0.34)), Vector((1.0, 0.1, -0.22))]
    c.tube(tail, [0.2, 0.16, 0.11, 0.06, 0.0], "dino_plain", sides=14, smooth=4)
    for i in range(4):
        p = tail[i].lerp(tail[i + 1], 0.3)
        r = (0.18, 0.14, 0.09, 0.05)[i]
        c.cone(p + Vector((0, 0, r * 0.8)), p + Vector((0.03, 0, r + 0.12)), 0.05, dark, sides=5)
    return c


def keskin_nisanci():
    c = Character("keskin_nisanci", (0.5, 0.46, 0.46), seed=7)
    c.body(painted("skin_sniper", skin(seed=7)))
    c.eye(-0.26, 0.09, 0.165, 0.18, (-0.35, 0.0), 0.6)
    c.eye(0.2, 0.09, 0.15, 0.155, (0.35, 0.05), 0.5)
    mouth(c, -0.02, -0.06)
    d, az, lat = sphere_grid()
    bands = np.floor((lat + 0.05 * np.sin(az * 5) + 0.06 * noise(d, (6, 6, 6), 2)) / 0.13).astype(int) % 4
    camo = np.array([rgb("5E6B45"), rgb("8C8F62"), rgb("7A5A44"), rgb("B7867C")])[bands] * pencil(d, 12)[..., None]
    c.shell(lambda a: rad(37) + 0.03 * math.sin(a * 3), lambda a: PI / 2, painted("camo", camo), 1.06)
    # Monocle scope on the right eye.
    p, n = c.on_body(0.36, 0.05)
    c.ring(p + n * 0.09, 0.062, 0.016, material("brass", "7B8A7A"), n, outline=0.006)
    c.ellipsoid(p + n * 0.09, (0.055, 0.055, 0.012), material("lens", "BFE3DC", None, glow=0.3), facing=n, outline=0)
    c.tube([p + n * 0.05 + Vector((0.05, 0, 0)), p + Vector((0.12, 0.05, 0.08))], 0.018, INK, outline=0)

    metal, black, wood = material("gun_metal", "56575B"), material("gun_black", "2E2E31"), material("gun_wood", "6A3F33")
    x, y = -0.78, -0.12
    c.tube([(x, y, 0.1), (x, y, 0.95)], 0.03, metal)
    c.tube([(x, y, 0.88), (x, y, 1.17), (x, y, 1.18)], [0.062, 0.068, 0.05], black, sides=14)
    c.box((x, y, 0.08), (0.12, 0.09, 0.62), wood, bevel=0.015)
    c.box((x - 0.02, y, 0.5), (0.15, 0.1, 0.16), black, bevel=0.015)
    c.box((x + 0.05, y, 0.0), (0.05, 0.1, 0.5), metal)
    c.tube([(x + 0.13, y - 0.02, 0.52), (x + 0.13, y - 0.02, 0.82)], 0.048, black, sides=14)
    c.ellipsoid((x + 0.13, y - 0.02, 0.825), (0.035, 0.035, 0.01), "lens", facing=UP, outline=0)
    c.tube([(x - 0.05, y, 0.2), (x - 0.16, y, 0.15), (x - 0.21, y, 0.22)], [0.045, 0.045, 0.035], black, sides=8)
    c.tube([(x - 0.04, y, -0.03), (x - 0.15, y, -0.09), (x - 0.24, y, 0.0)], [0.06, 0.055, 0.02], black, sides=8)
    stock = [(-0.05, 0.2), (0.05, 0.2), (0.09, -0.02), (0.16, 0.0), (0.16, -0.2), (-0.15, -0.2), (-0.15, -0.03), (-0.06, -0.03)]
    c.plate(stock, (x, y, -0.39), FRONT, wood, 0.05, OUTLINE)
    p, _ = c.on_body(-0.46, 0.02)
    c.tube([p, (-0.62, -0.16, 0.03), (x + 0.05, y - 0.05, 0.12)], 0.017, INK, outline=0)
    c.limbs(arm_sides=(1,))
    return c


def alev_topu():
    d, az, lat = sphere_grid()
    heat = np.clip(noise(d, (4, 4, 7), 1) * 0.6 + noise(d, (11, 11, 15), 2) * 0.5, 0, 1)
    color = mix(rgb("F6D66A"), rgb("E8722A"), heat)
    char = noise(d, (7, 7, 9), 9) * 0.7 + step(0.1, -0.9, d[..., 2]) * 0.35
    color = mix(color, rgb("5A2A14"), step(0.62, 0.8, char)) * pencil(d, 3)[..., None]
    c = Character("alev_topu", (0.47, 0.45, 0.46), seed=8)
    c.body(painted("skin_fire", color, glow=0.35))
    c.eye(-0.2, 0.05, 0.115, 0.145, (-0.1, 0.1), 0.62)
    c.eye(0.22, 0.15, 0.155, 0.16, (0.2, 0.25), 0.55)
    mouth(c, 0.02, -0.04)
    flames = [material("flame_red", "EE5A2B", None, glow=0.9), material("flame_orange", "F9A03A", None, glow=0.9), material("flame_pink", "F48F7C", None, glow=0.7)]
    rng = random.Random(3)
    total = 64
    for i in range(total):  # Even spread over the sphere, leaving the face free.
        z = 1 - 2 * (i + 0.5) / total
        a = i * 2.39996
        r = math.sqrt(1 - z * z)
        n = Vector((r * math.cos(a), r * math.sin(a), z))
        if n.y < -0.55 and -0.75 < n.z < 0.75:
            continue
        p = c.body_tree.ray_cast(n * 2, -n)[0]
        size = rng.uniform(0.75, 1.25) * (1.15 if n.z > 0 else 0.7)
        up = (n * 0.55 + UP * 0.75).normalized()
        sway = Vector((rng.uniform(-0.06, 0.06), rng.uniform(-0.06, 0.06), 0))
        c.tube([p - n * 0.04, p + n * 0.05 * size + up * 0.05 * size, p + up * 0.17 * size + sway, p + up * 0.31 * size - sway * 0.6],
               [0.085 * size, 0.08 * size, 0.042 * size, 0], flames[i % 3], sides=8, outline=0.009, smooth=3)
    for x, y, z in ((-0.5, 0, 0.62), (0.52, 0.1, 0.58), (-0.2, 0.1, 0.86), (0.25, -0.1, 0.85)):
        c.tube([(x, y, z), (x + 0.02, y, z + 0.05), (x - 0.01, y, z + 0.13)], [0.004, 0.026, 0], flames[1], sides=6, outline=0.007, smooth=3)
    c.limbs(arms=False)
    return c


def sevimli():
    c = Character("sevimli", (0.6, 0.5, 0.5), seed=9)
    c.body(painted("skin_cute", skin("ECCB8E", "B98548", seed=9)))
    for s in (-1, 1):
        p, f = c.eye(s * 0.29, 0.14, 0.2, 0.205, (s * -0.05 - 0.15 * (s < 0) + 0.2 * (s > 0), 0.0), 0.66)
        for i in range(4):
            x = s * 0.33 + (i - 1.5) * 0.045
            c.stroke([(x + 0.012, -0.1), (x - 0.012, -0.155)], 0.012, material("blush", "E98A8A", None))
    mouth(c, 0, 0.0)
    p, n = c.on_body(0.0, -0.22)
    c.ring(p + n * 0.005, 0.034, 0.011, INK, n, 1.15)
    yellow = material("star_yellow", "F2DC6B")
    for s in (-1, 1):
        c.plate(star(4, 0.115, 0.035), (s * 0.55, -0.1, 0.5), FRONT, yellow, 0.014, 0.01, spin=s * 0.15)
    c.limbs(arm_z=0.1)
    return c


def zombi():
    d, az, lat = sphere_grid()
    color = mix(rgb("C3CDA0"), rgb("8C9C6C"), np.clip(noise(d, (3, 3, 3), 5) * 0.8 + step(0.1, -1, d[..., 2]) * 0.4, 0, 1)) * pencil(d, 5)[..., None]
    rng = random.Random(8)
    for _ in range(34):
        color = spot(color, d, rng.uniform(-PI, PI), rng.uniform(-1.1, 1.1), rng.uniform(0.03, 0.1), rgb("56643E"), 1.4, 0.75, 0.6, _)
    c = Character("zombi", (0.51, 0.46, 0.47), ground=0.16, seed=10)
    c.body(painted("skin_zombie", color))
    c.eye(-0.26, 0.06, 0.13, 0.14, (0.0, -0.1), 0.62)
    c.eye(0.3, 0.12, 0.115, 0.13, (0.25, 0.0), 0.68)
    for x, z in ((-0.27, -0.1), (0.31, -0.03)):  # Bags under the eyes.
        for k in range(3):
            c.stroke([(x - 0.09 + k * 0.01, z - k * 0.025 + 0.015), (x, z - k * 0.025 - 0.012), (x + 0.09 - k * 0.01, z - k * 0.025 + 0.015)], 0.006)
    mouth(c, 0.03, -0.06, 0.045)

    pink, deep = material("brain_pink", "EE8FA6"), material("brain_deep", "D06A86")

    def brain(center, radius, lobes, seed):
        r = random.Random(seed)
        c.ellipsoid(center, (radius, radius * 0.85, radius * 0.72), deep)
        for i in range(lobes):
            z = 1 - 1.25 * (i + 0.5) / lobes
            a = i * 2.39996
            q = math.sqrt(1 - z * z)
            p = center + Vector((q * math.cos(a) * radius, q * math.sin(a) * radius * 0.85, z * radius * 0.72))
            s = radius * r.uniform(0.26, 0.34)
            c.ellipsoid(p, (s * 1.25, s, s), pink if i % 3 else deep, outline=0.008, segments=10, spin=r.uniform(0, 3))

    brain(Vector((0.19, -0.04, 0.4)), 0.24, 26, 1)
    for x, z in ((0.03, 0.3), (0.12, 0.24), (0.3, 0.27)):  # Drips over the edge.
        p, n = c.on_body(x, z)
        c.ellipsoid(p, (0.04, 0.075, 0.03), pink, facing=n, outline=0.008, segments=10)
    p, _ = c.on_body(-0.47, -0.05)
    c.tube([p, (-0.62, -0.12, -0.13), (-0.72, -0.16, 0.0)], 0.018, INK, outline=0)
    brain(Vector((-0.76, -0.17, 0.09)), 0.115, 12, 2)
    c.tube([(0.48, -0.05, -0.05), (0.58, -0.08, -0.14), (0.58, -0.1, -0.28)], 0.018, INK, outline=0)
    for i in (-1, 0, 1):
        c.tube([(0.58, -0.1, -0.27), (0.58 + i * 0.03, -0.12, -0.34)], 0.01, INK, sides=6, outline=0)
    for x, z in ((-0.35, 0.36), (-0.2, 0.44), (0.47, 0.3)):  # Stray hairs.
        c.tube([(x * 0.95, 0, z * 0.95), (x * 1.18, 0, z * 1.15)], 0.007, INK, sides=5, outline=0)
    c.limbs(arms=False, feet=True)
    return c


def canli_kalkan():
    c = Character("canli_kalkan", (0.5, 0.47, 0.5), ground=0.15, seed=11, lumps=0.02)
    c.body(painted("skin_shield", skin(seed=11)))
    c.eye(-0.23, 0.1, 0.125, 0.145, (-0.2, 0.0), 0.66)
    c.eye(0.22, 0.1, 0.155, 0.155, (0.3, 0.05), 0.58)
    mouth(c, 0.0, -0.03)
    d, az, lat = sphere_grid()
    steel = mix(rgb("3B3C40"), rgb("55575C"), noise(d, (5, 5, 5), 2)) * pencil(d, 11)[..., None]
    for line in (abs(az) * np.cos(lat), abs(abs(az) - PI) * np.cos(lat), abs(lat + 0.62)):
        steel = mix(steel, rgb("121214"), step(0.022, 0.01, line))
    armor = painted("armor_black", steel)
    top, low = opening(rad(7), rad(60), rad(21), power=5)
    c.shell(top, lambda a: PI / 2, armor, 1.12)
    c.shell(lambda a: -PI / 2, low, armor, 1.12)
    c.shell(lambda a: rad(-33), lambda a: rad(-20), armor, 1.17, rows=4)
    iron, rivet = material("armor_edge", "34353A"), material("rivet", "8A8D92")
    for curve in (top, low):  # Raised frame around the visor.
        c.tube([c.surface(a, curve(a), 1.15) for a in (rad(-60 + i * 4) for i in range(31))], 0.03, iron, sides=8)
    for s in (-1, 1):
        c.box((s * 0.55, -0.06, 0.1), (0.1, 0.34, 0.3), iron, (0, s * 0.06, 0), bevel=0.03)
        for y in (-0.14, 0.02):
            c.ellipsoid((s * 0.605, y, 0.18), (0.018, 0.018, 0.018), rivet, outline=0, segments=8)
    for a, l in [(s * 0.13 + o, l) for o in (0, PI) for s in (-1, 1) for l in (0.95, 1.12, -0.42, -0.75, -0.95)] + \
                [(a, l) for a in (-1.2, 1.2, -2.0, 2.0) for l in (0.75, -0.45, -0.8)]:
        c.ellipsoid(c.surface(a, l, 1.18 if -0.6 < l < -0.35 else 1.13), (0.02, 0.02, 0.02), rivet, outline=0.005, segments=8)
    c.tube([c.surface(o, l, 1.13) for o, ls in ((0, range(32, 90, 8)), (PI, range(82, -80, -8))) for l in map(rad, ls)], 0.018, iron, sides=6)
    c.limbs(feet=True, arm_z=-0.1)
    return c


def sovalye():
    c = Character("sovalye", (0.48, 0.46, 0.47), seed=12)
    c.body(painted("skin_knight", skin(seed=12)))
    c.eye(-0.21, 0.06, 0.165, 0.165, (-0.3, -0.1), 0.55)
    c.eye(0.25, 0.08, 0.165, 0.165, (0.35, 0.05), 0.55)
    mouth(c, 0.0, -0.09)
    d, az, lat = sphere_grid()
    steel = mix(rgb("8B8D90"), rgb("BDBFC1"), noise(d, (4, 4, 4), 6)) * pencil(d, 13)[..., None]
    helmet = painted("helmet_steel", steel)
    weave = mix(rgb("D9CDB4"), rgb("A89C86"), noise(d, (5, 5, 5), 4)) * pencil(d, 14)[..., None]
    for sign in (-1, 1):
        phase = ((az * 5.0 + sign * lat * 6.0) / PI) % 1.0
        weave = mix(weave, rgb("4A2F22"), step(0.1, 0.05, abs(phase - 0.5)))
    c.shell(lambda a: -PI / 2, lambda a: rad(-17) - 0.05 * math.cos(a), painted("chain_weave", weave), 1.09)

    def rim(a):
        return rad(16) + rad(24) * max(0, math.cos(a)) ** 0.8 if math.cos(a) > 0 else rad(16) + rad(22) * math.cos(a)
    c.shell(rim, lambda a: PI / 2, helmet, 1.1, bulge=lambda a, l: 0.13 * max(0, math.sin(l)) ** 6)
    c.tube([c.surface(a, rim(a) + 0.03, 1.13) for a in (rad(i * 8 - 180) for i in range(45))], 0.026, material("steel", "9DA1A5"), closed=True, sides=8)
    slot = material("slot_dark", "3E3A38")
    for i in range(-4, 5):  # Vents along the visor.
        a = i * rad(19)
        p = c.surface(a, rim(a) + rad(15), 1.13)
        c.ellipsoid(p, (0.022, 0.065, 0.02), slot, facing=direction(a, rad(20)), outline=0, segments=10)
    # Lance with a spiral stripe.
    x, y = -0.76, -0.14
    c.tube([(x, y, -0.32), (x, y, 0.12)], 0.03, material("wood_dark", "6B4A35"))
    c.tube([(x, y, 0.06), (x, y, 0.09), (x, y, 0.5), (x, y, 1.15)], [0.215, 0.2, 0.1, 0.0], material("lance", "CDBB93"), sides=20)
    spiral = []
    for i in range(50):
        z = 0.12 + i * 0.0195
        r = 0.195 - (z - 0.09) * 0.232 if z < 0.5 else 0.1 * (1.15 - z) / 0.65
        spiral.append((x + (r + 0.004) * math.cos(i * 0.42), y + (r + 0.004) * math.sin(i * 0.42), z))
    c.tube(spiral, 0.011, slot, sides=5, outline=0)
    p, _ = c.on_body(-0.45, -0.03)
    c.tube([p, (-0.62, -0.16, -0.08), (x, y, 0.0)], 0.017, INK, outline=0)
    c.limbs(arm_sides=(1,))
    return c


def canli_bomba():
    c = Character("canli_bomba", (0.53, 0.48, 0.46), shape=lambda z: 1 - 0.12 * max(0, z) ** 1.5, seed=13)
    c.body(painted("skin_bomb", skin(seed=13)))
    c.eye(-0.25, 0.12, 0.12, 0.135, (-0.1, -0.05), 0.68)
    c.eye(0.23, 0.13, 0.13, 0.13, (0.3, -0.1), 0.6)
    mouth(c, -0.02, -0.03)
    c.tube([c.surface(a, rad(-24) - rad(10) * math.cos(a), 1.02) for a in (rad(i * 9) for i in range(40))], 0.022, material("rope", "3A2A20"), closed=True, sides=7, outline=0)

    red, band, spark = material("dynamite_red", "B7322B"), material("tape", "2E2826"), material("spark", "FFC23A", None, glow=1.5)

    def fuse(base, tip):
        base, tip = Vector(base), Vector(tip)
        c.tube([base, base.lerp(tip, 0.5) + Vector((0.03, 0, 0.01)), tip], 0.01, INK, sides=6, outline=0)
        c.plate(star(6, 0.05, 0.02), tip + Vector((0, -0.01, 0.02)), FRONT, spark, 0.01, 0.007)

    for angle, count in ((0, 3), (PI, 5)):  # Bundle on the belly, bigger one on the back.
        n = direction(angle, rad(-26))
        middle = c.surface(angle, rad(-26), 1.0) + n * 0.06
        side = Vector((math.cos(angle), math.sin(angle), 0))
        for i in range(count):
            p = middle + side * ((i - (count - 1) / 2) * 0.09)
            c.tube([p - Vector((0, 0, 0.12)), p + Vector((0, 0, 0.12))], 0.048, red, sides=12)
        half = side * (count * 0.047)
        c.tube([middle - half + n * 0.045, middle + half + n * 0.045], 0.02, band, sides=6, outline=0)
        fuse(middle + Vector((0, 0, 0.12)), middle + n * 0.03 + Vector((0.03, 0, 0.25)))

    p, n = c.on_body(0.34, -0.17)
    p += n * 0.06
    c.ellipsoid(p, (0.095, 0.095, 0.095), material("bomb_gray", "6E7276"))
    c.tube([p + Vector((0.05, 0, 0.07)), p + Vector((0.075, 0, 0.11))], 0.032, band)
    fuse(p + Vector((0.075, 0, 0.11)), p + Vector((0.13, -0.02, 0.2)))
    p, n = c.on_body(-0.3, -0.17)
    p += n * 0.05
    sack = material("grenade_brown", "7A5548")
    c.ellipsoid(p + Vector((-0.03, 0, 0)), (0.095, 0.07, 0.07), sack)
    c.tube([p + Vector((0.04, 0, 0.01)), p + Vector((0.08, 0, 0.02)), p + Vector((0.14, 0, 0.05))], [0.045, 0.03, 0.07], sack)
    c.stroke([(-0.42, -0.12), (-0.3, -0.13)], 0.008)
    c.limbs(arm_z=0.06)
    return c


def palyaco():
    d, az, lat = sphere_grid()
    color = mix(rgb("F7F0E2"), rgb("E3D3C0"), noise(d, (4, 4, 4), 3)) * pencil(d, 15)[..., None]
    rng = random.Random(12)
    for i in range(40):
        z = 1 - 2 * (i + 0.5) / 40
        a = (i * 2.39996 + PI) % (2 * PI) - PI
        color = spot(color, d, a, math.asin(z), rng.uniform(0.06, 0.11), rgb("EC9A93"), strength=0.85, wobble=0.15, seed=i)
    c = Character("palyaco", (0.52, 0.47, 0.47), shape=lambda z: 1 - 0.2 * max(0, -z) ** 1.6, seed=14)
    c.body(painted("skin_clown", color))
    for s in (-1, 1):
        c.eye(s * 0.25, 0.1, 0.145, 0.185, (s * 0.12 - 0.1, -0.05), 0.68)
        for z, h in ((0.32, 0.07), (-0.115, 0.045)):  # Painted diamonds above and below.
            p, n = c.on_body(s * 0.25, z)
            c.plate([(0, h), (0.02, 0), (0, -h), (-0.02, 0)], p + n * 0.01, n, INK, 0.012, 0)
    p, n = c.on_body(0.0, 0.08)
    c.ellipsoid(p + n * 0.03, (0.065, 0.07, 0.065), material("nose_red", "A9262B"))
    c.stroke([(-0.03, -0.055), (0, -0.065), (0.03, -0.055)], 0.013, material("lip_red", "C4473F", None))
    hair = [material("hair_coral", "EC8478"), material("hair_coral_dark", "D9695F")]
    for s in (-1, 1):
        for i, (x, y, z, r) in enumerate(((0.4, 0, 0.34, 0.11), (0.5, -0.03, 0.28, 0.095), (0.48, 0.06, 0.4, 0.1), (0.38, 0.08, 0.45, 0.09),
                                          (0.56, 0.06, 0.33, 0.08), (0.45, 0.14, 0.32, 0.1), (0.55, 0.02, 0.2, 0.07))):
            c.ellipsoid((s * x, y, z), (r, r, r), hair[i % 2], outline=0.011, segments=12)
    ruffle = material("ruffle", "D9D7D2")
    waves, columns = 17, 17 * 8
    for level, (drop, reach) in enumerate(((rad(-19), 0.23), (rad(-27), 0.17))):
        verts, faces = [], []
        for i in range(columns):
            a = 2 * PI * i / columns - PI
            wave = math.sin(a * waves + level * 1.5)
            inner, out = c.surface(a, drop, 0.97), direction(a, 0)
            for t in (0, 0.5, 1):
                verts.append(inner + out * (reach * t) + Vector((0, 0, wave * 0.06 * t - 0.07 * t * t)))
        for i in range(columns):
            j = (i + 1) % columns
            for t in (0, 1):
                faces.append((i * 3 + t, j * 3 + t, j * 3 + t + 1, i * 3 + t + 1))
        obj = c._mesh(verts, faces, ruffle)
        solid = obj.modifiers.new("solid", "SOLIDIFY")
        solid.thickness = 0.018
        kit._apply(obj)
        c._finish(obj, ruffle, 0.01)
    c.limbs(arm_z=0.12)
    return c


def magara_adami():
    c = Character("magara_adami", (0.51, 0.47, 0.46), seed=15)
    c.body(painted("skin_cave", skin("DDB377", "96622F", seed=15)))
    c.eye(-0.24, 0.08, 0.155, 0.165, (-0.15, 0.05), 0.66)
    c.eye(0.26, 0.09, 0.155, 0.155, (0.3, 0.05), 0.6)
    mouth(c, 0.01, -0.07)
    d, az, lat = sphere_grid()
    cloth = mix(rgb("EFC552"), rgb("CF9A34"), noise(d, (5, 5, 5), 7)) * pencil(d, 16)[..., None]
    rng = random.Random(6)
    for i in range(150):
        a, l, r = rng.uniform(-PI, PI), rng.uniform(-1.2, 0.0), rng.uniform(0.035, 0.065)
        cloth = spot(cloth, d, a, l, r, rgb("2A1C14"), 1.3, 1, 0.7, i)
        cloth = spot(cloth, d, a, l, r * 0.45, rgb("8A5A26"), 1.3, 1, 0.5, i)

    def hem(a):  # Torn edge.
        k = a / (2 * PI) * 22 % 1
        return rad(-58) + rad(13) * abs(k - 0.5) * 2 + rad(4) * math.sin(a * 5)
    c.shell(hem, lambda a: rad(-15) + rad(3) * math.sin(a * 2), painted("leopard", cloth), 1.09, columns=176, rows=8)
    c.tube([c.surface(a, l, 1.06) for a, l in ((rad(-60), rad(-16)), (rad(-72), rad(2)), (rad(-95), rad(20)), (rad(-130), rad(20)), (rad(-160), rad(-14)))], 0.02, material("strap", "3B2A1E"), sides=6, outline=0)

    hair = [material("hair_dark", "35251C"), material("hair_brown", "573D2C")]
    c.shell(lambda a: rad(38), lambda a: PI / 2, hair[0], 1.04)
    c.tube([c.surface(a, rad(35), 1.03) for a in (rad(i * 9) for i in range(40))], 0.024, "strap", closed=True, sides=7, outline=0)
    rng = random.Random(2)
    for i in range(170):
        z = 1 - 0.42 * (i + 0.5) / 170
        a = i * 2.39996
        n = Vector((math.sqrt(1 - z * z) * math.sin(a), -math.sqrt(1 - z * z) * math.cos(a), z))
        p = c.surface(math.atan2(n.x, -n.y), math.asin(z), 1.03)
        way = (n + Vector((n.x * 1.1, n.y * 1.1, 0)) + Vector((rng.uniform(-0.45, 0.45), rng.uniform(-0.45, 0.45), 0.1))).normalized()
        c.cone(p, p + way * rng.uniform(0.15, 0.27), 0.024, hair[i % 2], sides=4, outline=0)

    wood = material("club_wood", "7B5A48")
    c.tube([(-0.66, -0.16, -0.1), (-0.69, -0.17, 0.12), (-0.72, -0.17, 0.3), (-0.75, -0.17, 0.44), (-0.75, -0.17, 0.58), (-0.73, -0.17, 0.66)],
           [0.045, 0.05, 0.07, 0.125, 0.14, 0.07], wood, sides=11, wobble=0.1)
    for x, z in ((-0.86, 0.6), (-0.64, 0.64), (-0.85, 0.45)):
        c.ellipsoid((x, -0.17, z), (0.06, 0.06, 0.07), wood)
    p, _ = c.on_body(-0.48, 0.0)
    c.tube([p, (-0.58, -0.14, 0.06), (-0.67, -0.17, 0.02)], 0.018, INK, outline=0)
    c.limbs(arm_sides=(1,), arm_z=0.08)
    return c


def korsan():
    c = Character("korsan", (0.5, 0.47, 0.48), seed=16)
    c.body(painted("skin_pirate", skin(seed=16)))
    c.eye(-0.24, 0.08, 0.17, 0.175, (-0.25, -0.05), 0.6)
    mouth(c, 0.02, -0.03)
    d, az, lat = sphere_grid()
    stripes = noise(np.stack([d[..., 0] * 0.6, d[..., 1] * 0.6, lat * 9], -1), (2, 2, 4), 3)
    cloth = mix(rgb("9C6F5C"), rgb("5A382D"), step(0.3, 0.75, stripes)) * pencil(d, 18)[..., None]
    c.shell(lambda a: rad(33) + rad(5) * math.cos(a), lambda a: PI / 2, painted("bandana", cloth), 1.05)
    brown = material("bandana_plain", "7E5445")
    knot = c.surface(rad(100), rad(28), 1.08)
    c.ellipsoid(knot, (0.06, 0.06, 0.06), brown)
    for dx, dz in ((0.2, 0.1), (0.18, -0.09)):
        c.tube([knot, knot + Vector((dx * 0.6, 0.02, dz * 0.4)), knot + Vector((dx, 0.03, dz)), knot + Vector((dx * 1.25, 0.03, dz * 0.9))], [0.025, 0.055, 0.045, 0.0], brown, sides=8, smooth=3)
    # Patch and its strap all the way round.
    p, n = c.on_body(0.24, 0.08)
    patch = material("patch_black", "26221F")
    c.ellipsoid(p + n * 0.015, (0.125, 0.115, 0.045), patch, facing=n, segments=9, outline=0.008)
    c.stroke([(-0.25, 0.4), (-0.02, 0.2), (0.24, 0.08), (0.44, -0.02)], 0.016, patch, lift=0.012)
    c.stroke([(0.44, -0.02), (0.0, 0.17), (-0.25, 0.4)], 0.016, patch, lift=0.03, back=True)

    red, wing, beak = material("parrot_red", "D5564B"), material("parrot_wing", "8A4657"), material("parrot_beak", "E9BE3E")
    o = Vector((-0.64, -0.08, 0.2))
    c.ellipsoid(o, (0.085, 0.085, 0.14), red, segments=16)
    c.ellipsoid(o + Vector((-0.02, -0.02, 0.17)), (0.08, 0.08, 0.078), red)
    c.tube([o + Vector((-0.07, -0.05, 0.19)), o + Vector((-0.13, -0.08, 0.17)), o + Vector((-0.125, -0.08, 0.1))], [0.045, 0.036, 0.0], beak, sides=9, outline=0.009, smooth=3)
    for s in (-1, 1):
        c.ellipsoid(o + Vector((0.02 + 0.06 * (s > 0), s * 0.07, 0.0)), (0.05, 0.035, 0.12), wing, segments=12, outline=0.009)
        c.ellipsoid(o + Vector((-0.045, s * 0.065 - 0.02, 0.19)), (0.02, 0.018, 0.022), "eye_white", outline=0.006, segments=10)
        c.ellipsoid(o + Vector((-0.055, s * 0.08 - 0.02, 0.19)), (0.01, 0.01, 0.012), INK, outline=0, segments=8)
    for i in (-1, 0, 1):
        c.cone(o + Vector((0.0, i * 0.02, 0.22)), o + Vector((0.03 + 0.03 * i, i * 0.03, 0.34)), 0.026, red, sides=5, outline=0.008)
        c.tube([o + Vector((0.01, i * 0.025, -0.1)), o + Vector((0.03, i * 0.04, -0.33))], [0.028, 0.012], wing if i else red, sides=6, outline=0.008)
    p, _ = c.on_body(-0.47, 0.03)
    c.tube([p, (-0.58, -0.08, 0.02), (-0.7, -0.09, 0.07)], 0.018, INK, outline=0)
    c.limbs(arm_sides=(1,), arm_z=0.08)
    return c


def viking():
    c = Character("viking", (0.5, 0.47, 0.48), seed=17)
    c.body(painted("skin_viking", skin("E2B878", "A06A36", seed=17)))
    c.eye(-0.23, 0.07, 0.175, 0.18, (-0.55, -0.1), 0.58)
    c.eye(0.25, 0.1, 0.17, 0.165, (0.55, 0.15), 0.58)
    c.limbs(arm_sides=(-1,))

    dark, band, rivet = material("helm_dark", "55565A"), material("helm_band", "97989B"), material("helm_rivet", "C9CACC")
    dome = [(0.3, 0.462), (0.42, 0.45), (0.56, 0.405), (0.68, 0.32), (0.77, 0.2), (0.815, 0.08), (0.82, 0.0)]
    c.tube([(0, 0, z) for z, _ in dome], [r for _, r in dome], dark, sides=40, smooth=3)
    c.tube([(0, 0, 0.275), (0, 0, 0.29), (0, 0, 0.39), (0, 0, 0.405)], [0.465, 0.488, 0.482, 0.455], band, sides=40)

    ridge = [Vector((0, -(r + 0.012), z + 0.012 * (z > 0.7))) for z, r in dome[1:-1]]
    ridge = ridge + [Vector((0, 0, 0.842))] + [Vector((0, -p.y, p.z)) for p in reversed(ridge)]
    for a, b in zip(ridge, ridge[1:]):  # Flat strip over the crown, piece by piece.
        way = (b - a).normalized()
        normal = Vector((0, way.z, -way.y)) * -1
        c.box((a + b) / 2, (0.12, (b - a).length + 0.035, 0.035), band, (math.atan2(way.z, way.y), 0, 0), outline=0.009, bevel=0.008)
        if (a + b).y < 0.02:
            if normal.z < 0:
                normal = -normal
            c.ellipsoid((a + b) / 2 + normal * 0.02, (0.03, 0.036, 0.016), rivet, facing=normal, outline=0.007, segments=12)
    for i in range(-6, 7):
        if i:
            a = i * rad(24)
            c.ellipsoid(direction(a, 0) * 0.486 + UP * 0.34, (0.026, 0.026, 0.014), rivet, facing=direction(a, 0), outline=0.007, segments=12)

    c.ellipsoid((0, -0.49, 0.34), (0.034, 0.042, 0.018), rivet, facing=FRONT, outline=0.008)
    horn, tip = material("horn", "EDE3BE"), material("horn_shade", "CDBE86")
    for s, lift in ((-1, 0.0), (1, 0.06)):
        c.tube([(s * 0.43, 0, 0.42), (s * 0.58, 0, 0.43), (s * 0.74, -0.01, 0.55 + lift), (s * 0.83, -0.02, 0.74 + lift), (s * 0.85, -0.03, 0.96 + lift)],
               [0.095, 0.092, 0.07, 0.042, 0.0], horn, sides=16, smooth=4)
        c.tube([(s * 0.44, 0, 0.42), (s * 0.49, 0, 0.418)], [0.112, 0.106], tip, sides=16, outline=0.01)

    blond, shade = material("hair_blond", "E5BE3C"), material("hair_blond_dark", "B98D22")
    # Beard: strands hanging from below the mouth, longest in the middle.
    root = c.on_body(0.01, -0.06)[0]
    for row, y in ((0, -0.012), (1, -0.045)):
        for i in range(7 - row):
            x = (i - (6 - row) / 2) * 0.034
            p = c.on_body(0.01 + x, -0.05 - abs(x) * 0.2)[0]
            length = 0.36 - abs(x) * 1.1 + 0.03 * ((i * 5 + row * 3) % 3 - 1) - row * 0.05
            c.tube([p + Vector((0, 0.01, 0)), p + Vector((x * 0.12, y - 0.025, -length * 0.4)), p + Vector((x * 0.2, y, -length * 0.8)), p + Vector((x * 0.1, y + 0.02, -length))],
                   [0.026, 0.031, 0.024, 0.0], blond if (i + row) % 3 else shade, sides=8, outline=0.008, smooth=3)
    for s in (-1, 1):  # Moustache.
        p = root + Vector((0, -0.045, 0.035))
        c.tube([p, p + Vector((s * 0.055, -0.004, 0.012)), p + Vector((s * 0.105, 0.012, -0.045))], [0.026, 0.028, 0.0], blond, sides=8, outline=0.008, smooth=3)
    c.ellipsoid(root + Vector((0, -0.06, -0.018)), (0.026, 0.012, 0.011), INK, outline=0, segments=10)

    for s in (-1, 1):  # Braids.
        path = [Vector((s * 0.47, -0.14, 0.27)), Vector((s * 0.535, -0.17, 0.08)), Vector((s * 0.53, -0.18, -0.12)), Vector((s * 0.5, -0.18, -0.3))]
        for i in range(14):  # Leaning strands, left and right in turn.
            t = i / 13 * 3
            k = min(2, int(t))
            side = (-1) ** i
            p = path[k].lerp(path[k + 1], t - k) + Vector((side * 0.02, 0, 0))
            c.ellipsoid(p, (0.032, 0.056, 0.043), blond if i % 4 < 2 else shade, facing=FRONT, spin=side * rad(-38), outline=0.008, segments=12)
        end = path[-1]
        c.ring(end + UP * -0.045, 0.026, 0.014, material("strap", "3B2A1E"), UP)
        for i in (-1, 0, 1):
            c.tube([end + Vector((i * 0.012, 0, -0.05)), end + Vector((i * 0.04, -0.005, -0.1)), end + Vector((i * 0.035, 0, -0.16))], [0.018, 0.032, 0.0], blond, sides=8, outline=0.008, smooth=3)

    # Axe at the viewer's right, blade outwards.
    wood, steel, edge = material("axe_wood", "7A4128"), material("axe_steel", "75777B"), material("axe_edge", "C3C6C9")
    low, high = Vector((0.8, -0.16, -0.42)), Vector((0.71, -0.16, 0.3))
    c.tube([low, high], 0.034, wood, sides=12)
    c.box((0.7, -0.16, 0.24), (0.13, 0.095, 0.13), steel, (0, rad(-7), 0), bevel=0.012)
    c.plate([(-0.02, 0.055), (0.1, 0.075), (0.2, 0.17), (0.235, 0.05), (0.235, -0.07), (0.19, -0.2), (0.1, -0.075), (-0.02, -0.055)], (0.75, -0.16, 0.235), FRONT, steel, 0.026, 0.012, spin=rad(7))
    c.plate([(0.195, 0.175), (0.215, 0.205), (0.262, 0.09), (0.27, 0.0), (0.262, -0.09), (0.205, -0.235), (0.185, -0.205), (0.222, -0.08), (0.228, 0.05)], (0.75, -0.16, 0.235), FRONT, edge, 0.014, 0.01, spin=rad(7))
    p, _ = c.on_body(0.47, -0.02)
    c.tube([p, (0.62, -0.13, 0.02), (0.755, -0.17, -0.02)], 0.018, INK, outline=0)
    return c


def kovboy():
    c = Character("kovboy", (0.5, 0.46, 0.46), seed=18)
    d, az, lat = sphere_grid()
    color = skin("E3BC78", "A8713A", seed=18)
    # Shirt panel in the middle, painted; the vest is a separate shell on top.
    shirt = rgb("BE7440") * pencil(d, 21)[..., None]
    color = mix(color, shirt, step(rad(-33), rad(-34.5), lat) * 1.0)
    c.body(painted("skin_cowboy", color))
    c.eye(-0.24, 0.05, 0.165, 0.17, (-0.6, -0.1), 0.6)
    c.eye(0.25, 0.09, 0.165, 0.16, (0.6, 0.1), 0.6)
    mouth(c, 0.02, -0.07, 0.014)
    c.stroke([(-0.33, -0.255), (0.33, -0.255)], 0.008)
    c.stroke([(0.0, -0.26), (0.005, -0.44)], 0.008)
    for z in (-0.3, -0.35, -0.4):
        p, n = c.on_body(0.045, z)
        c.ellipsoid(p, (0.019, 0.019, 0.012), material("button_tan", "E2B07A"), facing=n, outline=0.007, segments=12)

    # Vest: covers the lower body except for the open front, which gets wider towards the top.
    leather, fur = material("vest_brown", "9C5230"), material("vest_fur", "2B1D18")
    rng = random.Random(5)
    fronts = {-1: [(-0.21, -0.415), (-0.22, -0.31), (-0.29, -0.21), (-0.39, -0.16), (-0.485, -0.13)],
              1: [(0.13, -0.43), (0.12, -0.31), (0.17, -0.21), (0.31, -0.1), (0.44, -0.01), (0.488, 0.05)]}

    def on_sphere(x, z):  # Drawing position to azimuth and latitude.
        rx, ry, rz = c.radii
        y = ry * math.sqrt(max(1e-4, 1 - (x / rx) ** 2 - (z / rz) ** 2))
        return math.atan2(x, y), math.atan2(z, math.hypot(x, y))
    for s, front in fronts.items():
        path, _ = kit._curve([Vector((x, 0, z)) for x, z in front], [0] * len(front), 7)
        points = [on_sphere(p.x, p.z) for p in path]
        hem, top = points[0][1], points[-1][1]
        verts, faces, uvs = [], [], []
        columns, rows = len(points), 9
        for j in range(rows + 1):
            for a, l in points:
                v = j / rows
                verts.append(c.surface(a + (s * rad(180.5) - a) * v, l + (hem + (rad(-4) - hem) * (l - hem) / (top - hem) - l) * v, 1.05))
        for j in range(rows):
            for i in range(columns - 1):
                q = (j * columns + i, j * columns + i + 1, (j + 1) * columns + i + 1, (j + 1) * columns + i)
                faces.append(q)
        obj = c._mesh(verts, faces, leather)
        solid = obj.modifiers.new("solid", "SOLIDIFY")
        solid.thickness, solid.offset = 0.03, 0
        kit._apply(obj)
        c._finish(obj, leather, OUTLINE)
        c.tube([c.surface(a, l, 1.075) for a, l in points], 0.036, fur, sides=9, outline=0, wobble=0.1)
        for i in range(90):  # Tufts.
            a, l = rng.choice(points)
            p = c.surface(a, l, 1.08)
            n = direction(a, l)
            way = (n + Vector([rng.uniform(-0.9, 0.9) for _ in range(3)])).normalized()
            c.cone(p, p + way * rng.uniform(0.045, 0.07), 0.014, fur, sides=4, outline=0)
    # Sheriff's star.
    p = c.surface(rad(50), rad(-29), 1.085)
    n = direction(rad(40), rad(-22))
    silver = material("badge_silver", "D3CDB6")
    c.plate(star(5, 0.092, 0.042), p, n, silver, 0.014, 0.009, spin=0.15)
    x = UP.cross(n).normalized()
    y = n.cross(x)
    for i in range(5):
        a = 2 * PI * i / 5 - 0.15
        c.ellipsoid(p + (x * math.sin(a) + y * math.cos(a)) * 0.098, (0.019, 0.019, 0.017), silver, facing=n, outline=0.007, segments=10)

    # Hat, tipped a little.
    felt, crease = material("hat_brown", "8A4A2C"), material("hat_brown_dark", "3F2418")
    turn = Matrix.Rotation(rad(-3), 4, "Y")
    rings, around = 7, 48
    verts, faces = [], []
    for j in range(rings + 1):
        r = 0.2 + 0.26 * j / rings
        for i in range(around):
            a = 2 * PI * i / around
            curl = max(0.0, abs(math.cos(a)) - 0.45) / 0.55
            verts.append(turn @ Vector((math.cos(a) * r * (1.0 - 0.06 * curl * j / rings), math.sin(a) * r * 0.92, 0.4 + 0.19 * curl * (j / rings) ** 2.2 - 0.02 * (1 - curl) * j / rings)))
    for j in range(rings):
        for i in range(around):
            k = (i + 1) % around
            faces.append((j * around + i, j * around + k, (j + 1) * around + k, (j + 1) * around + i))
    brim = c._mesh(verts, faces, felt)
    solid = brim.modifiers.new("solid", "SOLIDIFY")
    solid.thickness, solid.offset = 0.045, 0
    kit._apply(brim)
    c._finish(brim, felt, OUTLINE)
    verts, faces = [], []
    levels = [(0.38, 0.25), (0.47, 0.24), (0.56, 0.225), (0.65, 0.205), (0.72, 0.18), (0.745, 0.13), (0.74, 0.06), (0.735, 0.004)]
    for z, r in levels:
        for i in range(around):
            a = 2 * PI * i / around
            px, py = math.cos(a) * r, math.sin(a) * r * 0.88
            dent = 0.12 * math.exp(-(px / 0.06) ** 2) * step(0.56, 0.74, np.array(z)) + 0.03 * step(0.6, 0.74, np.array(z)) * max(0, -py / 0.2)
            verts.append(turn @ Vector((px, py, z - float(dent))))
    n = len(levels)
    for j in range(n - 1):
        for i in range(around):
            k = (i + 1) % around
            faces.append((j * around + i, j * around + k, (j + 1) * around + k, (j + 1) * around + i))
    faces.append(tuple((n - 1) * around + i for i in range(around)))
    c._finish(c._mesh(verts, faces, felt), felt, OUTLINE)
    c.tube([turn @ Vector((0, 0, z)) for z in (0.4, 0.405, 0.465, 0.47)], [0.25, 0.262, 0.257, 0.24], crease, sides=40, outline=0.008)

    # Revolver at the viewer's right, muzzle up and out.
    metal, black = material("gun_metal", "56575B"), material("gun_black", "2E2E31")
    o = Vector((0.76, -0.16, 0.16))
    ax = Vector((math.cos(rad(38)), 0, math.sin(rad(38))))
    up = Vector((-ax.z, 0, ax.x))
    at = lambda u, v, w=0.0: o + ax * u + up * v + Vector((0, w, 0))
    c.tube([at(0.05, 0.05), at(0.31, 0.05)], 0.028, metal, sides=12, outline=0.011)
    c.ellipsoid(at(0.312, 0.05), (0.016, 0.016, 0.006), INK, facing=ax, outline=0, segments=10)
    c.tube([at(0.07, 0.012), at(0.25, 0.012)], 0.015, black, sides=8, outline=0.009)
    c.box(at(0.3, 0.085), (0.03, 0.014, 0.03), black, (0, rad(-38), 0), outline=0.007)
    c.tube([at(-0.07, 0.03), at(0.06, 0.03)], 0.062, metal, sides=6, outline=0.012)
    for w in (-0.063,):
        for v in (0.0, 0.032, 0.06):
            c.tube([at(-0.045, v, w + abs(v - 0.03) * 0.3), at(0.035, v, w + abs(v - 0.03) * 0.3)], 0.007, INK, sides=5, outline=0)
    c.box(at(-0.09, 0.03), (0.06, 0.07, 0.15), metal, (0, rad(-38), 0), bevel=0.014, outline=0.011)
    c.tube([at(-0.1, 0.09), at(-0.14, 0.135)], [0.02, 0.012], black, sides=8, outline=0.009)
    c.tube([at(-0.085, -0.02), at(-0.12, -0.1), at(-0.16, -0.2), at(-0.165, -0.215)], [0.042, 0.046, 0.055, 0.04], black, sides=10, smooth=2)
    c.ring(at(-0.015, -0.055), 0.042, 0.011, metal, FRONT, outline=0.008)
    c.tube([at(-0.02, -0.03), at(-0.03, -0.07)], 0.009, black, sides=6, outline=0)
    p, _ = c.on_body(0.47, 0.03)
    c.tube([p, (0.58, -0.12, 0.05), at(-0.12, -0.1)], 0.018, INK, outline=0)
    c.limbs(arm_sides=(-1,))
    return c


def ciftci():
    c = Character("ciftci", (0.5, 0.46, 0.49), seed=19)
    c.body(painted("skin_farmer", skin("E8C07A", "B47F3E", seed=19)))
    c.eye(-0.25, 0.08, 0.17, 0.18, (-0.55, -0.1), 0.56)
    c.eye(0.25, 0.12, 0.175, 0.165, (0.55, 0.15), 0.58)
    mouth(c, 0.0, -0.03, 0.016)

    d, az, lat = sphere_grid()
    denim = mix(rgb("4F86BE"), rgb("35649A"), np.clip(noise(d, (4, 4, 4), 4) * 0.7 + noise(d, (50, 50, 12), 9) * 0.4, 0, 1)) * pencil(d, 22)[..., None]
    cloth = painted("denim", denim)

    def top(a):  # Bib in front, lower at the sides and back.
        return rad(-15) if abs(a) < rad(48) else rad(-15) - rad(17) * float(step(rad(46), rad(78), np.array(abs(a))))
    c.shell(lambda a: rad(-86), top, cloth, 1.055, columns=96, rows=12)
    plain = material("denim_plain", "44779F")
    on = lambda a, l, s=1.075: c.surface(rad(a), rad(l), s)
    stitch = material("stitch", "1C2C44", None)
    for a0, a1 in ((-42, -9), (11, 42)):
        n = 6
        for i in range(n):
            t = a0 + (a1 - a0) * i / n
            c.tube([on(t, -19), on(t + (a1 - a0) / n * 0.55, -19)], 0.006, stitch, sides=5, outline=0)
    for a in (-43, 43):
        for i in range(5):
            c.tube([on(a, -23 - i * 7), on(a, -27 - i * 7)], 0.006, stitch, sides=5, outline=0)
    for a in (-6.5, -3):
        c.tube([on(a, l, 1.07) for l in range(-16, -72, -5)], 0.0075, INK, sides=5, outline=0)
    brass = material("button_brass", "D9B45A")
    for l in (-20, -28, -36, -44, -52):
        c.ellipsoid(on(4, l), (0.021, 0.021, 0.013), brass, facing=direction(rad(4), rad(l)), outline=0.008, segments=12)
    for s, z in ((-1, 0), (1, 3)):  # Straps, over the shoulders and down the back.
        path = [(38, -17), (50, -6), (64, 7 + z), (80, 20), (100, 27), (125, 20), (146, 0), (158, -28)]
        c.tube([c.surface(s * rad(a), rad(l), 1.045) for a, l in path], 0.03, plain, sides=8, outline=0.01, smooth=4)
        c.ellipsoid(on(s * 38, -18, 1.09), (0.034, 0.034, 0.014), brass, facing=direction(rad(s * 38), rad(-18)), outline=0.008, segments=12)

    # Pitchfork at the viewer's left.
    iron, wood = material("fork_iron", "85868A"), material("fork_wood", "4A3427")
    x, y = -0.72, -0.14
    c.tube([(x, y, -0.6), (x, y, 0.42)], 0.027, wood, sides=10)
    for i in range(11):
        z = -0.55 + i * 0.085
        c.tube([(x - 0.026, y - 0.016, z), (x + 0.0, y - 0.03, z + 0.022), (x + 0.026, y - 0.016, z + 0.044)], 0.0045, INK, sides=4, outline=0)
    c.tube([(x, y, 0.36), (x, y, 0.43), (x, y, 0.47)], [0.036, 0.04, 0.03], iron, sides=12)
    for s in (-1, 1):
        c.tube([(x, y, 0.45), (x + s * 0.08, y, 0.47), (x + s * 0.14, y, 0.55), (x + s * 0.145, y, 0.72), (x + s * 0.125, y, 0.9)], [0.034, 0.036, 0.034, 0.028, 0.0], iron, sides=10, smooth=4)
    c.tube([(x, y, 0.45), (x, y, 0.6), (x, y, 0.92)], [0.034, 0.03, 0.0], iron, sides=10)
    p, _ = c.on_body(-0.47, 0.03)
    c.tube([p, (-0.6, -0.13, 0.03), (x, y - 0.03, 0.07)], 0.018, INK, outline=0)
    c.limbs(arm_sides=(1,), arm_z=0.06)
    return c


def boksor():
    c = Character("boksor", (0.5, 0.47, 0.48), seed=20)
    c.body(painted("skin_boxer", skin("E8C489", "B8803F", seed=20)))
    c.eye(-0.2, 0.05, 0.15, 0.165, (-0.5, -0.1), 0.6)
    c.eye(0.22, 0.08, 0.15, 0.155, (0.5, 0.1), 0.6)
    mouth(c, 0.0, -0.09, 0.014)

    d, az, lat = sphere_grid()
    hatch = noise(np.stack([az * 0.5, lat * 0.08, lat * 0 + 1], -1), (55, 9, 1), 6)
    leather = mix(rgb("BC2A35"), rgb("6E121C"), np.clip(step(0.45, 0.85, hatch) * 0.75 + step(rad(40), rad(75), lat) * 0.35, 0, 1)) * pencil(d, 23)[..., None]
    guard = painted("headguard", leather)
    peak = lambda a, l: 0.33 * max(0.0, (l - rad(36)) / rad(54)) ** 1.7

    top, low = opening(rad(-2), rad(56), rad(31), 3.2)
    c.shell(top, lambda a: PI / 2, guard, 1.12, columns=96, rows=18, bulge=peak)
    c.shell(lambda a: rad(-30) if abs(a) > rad(56) else top(a) - rad(0.5), top, guard, 1.12, columns=96, rows=8)
    red, deep = material("glove_red", "D23A40"), material("guard_red", "A3222D")
    # Forehead pad, cheek pads and the chin strap.
    c.tube([c.surface(rad(a), rad(36) + rad(3) * math.cos(rad(a) * 1.6), 1.15) for a in range(-56, 57, 8)], 0.052, deep, sides=12, outline=0.011)
    p = c.surface(0, rad(38), 1.15) + direction(0, rad(30)) * 0.05
    c.box(p, (0.17, 0.03, 0.07), red, (rad(-30), 0, 0), outline=0.01, bevel=0.015)
    for s in (-1, 1):
        c.tube([c.surface(s * rad(a), rad(l), 1.13) for a, l in ((57, 30), (62, 12), (62, -6), (56, -20), (52, -29))], [0.05, 0.056, 0.066, 0.085, 0.06], deep, sides=12, outline=0.011, smooth=3)
    strap = [c.surface(rad(a), rad(-40) + rad(7) * (abs(a) / 180), 1.08) for a in range(-180, 180, 9)]
    for lift in (-0.03, 0.0, 0.03):
        c.tube([q + UP * lift for q in strap], 0.034, deep, closed=True, sides=9, outline=0.009 if lift else 0)

    for s, center in ((-1, Vector((-0.76, -0.15, 0.1))), (1, Vector((0.77, -0.15, 0.24)))):
        way = Vector((s * 0.72, -0.1, 0.55)).normalized()
        side = Vector((-s * way.z, 0, abs(way.x))).normalized()  # Towards the thumb.
        c.tube([center - way * 0.15, center - way * 0.06], [0.062, 0.068], deep, sides=16)
        c.tube([center - way * 0.155, center - way * 0.13], 0.07, material("glove_cuff", "F3E7D6"), sides=16, outline=0.009)
        c.tube([center - way * 0.08, center - way * 0.02, center + way * 0.08, center + way * 0.15, center + way * 0.175],
               [0.06, 0.11, 0.128, 0.09, 0.0], red, sides=18, smooth=4)
        t = center + side * 0.085 + Vector((0, -0.045, 0))
        c.tube([t - way * 0.05, t + way * 0.02 + side * 0.015, t + way * 0.095, t + way * 0.13], [0.03, 0.052, 0.045, 0.0], red, sides=12, smooth=3)
        q = center + Vector((0, -0.127, 0)) + way * 0.05
        c.tube([q - side * 0.055 + Vector((0, 0.012, 0)), q, q + side * 0.03 + Vector((0, 0.003, 0))], 0.007, INK, sides=5, outline=0)
        p, _ = c.on_body(s * 0.46, -0.02 + 0.08 * (s > 0))
        c.tube([p, center - way * 0.14], 0.019, INK, outline=0)
    c.limbs(arms=False)
    return c


def ninja():
    c = Character("ninja", (0.5, 0.46, 0.49), seed=21, lumps=0.03)
    c.body(painted("skin_ninja", skin("E8C07C", "B27C3C", seed=21)))
    c.eye(-0.23, 0.095, 0.17, 0.175, (-0.25, 0.0), 0.64)
    c.eye(0.26, 0.125, 0.155, 0.155, (0.1, 0.1), 0.62)
    mouth(c, -0.03, -0.025)
    # Two wraps of black cloth, wound in bands, leave a strip of skin for the eyes.
    d, az, lat = sphere_grid()
    cloth = mix(rgb("1B191B"), rgb("3D3940"), noise(np.stack([az * 0.9, lat * 6 + az * 0.5, lat * 0], -1), (5, 7, 1), 4)) * pencil(d, 31)[..., None]
    fold = np.abs(((lat + 0.12 * np.sin(az + 0.6)) / rad(15)) % 1 - 0.5)
    cloth = mix(cloth, rgb("0C0B0C"), step(0.46, 0.49, fold) * 0.9)
    cloth = mix(cloth, rgb("5A5560"), step(0.05, 0.02, np.abs(fold - 0.38)) * 0.45 * noise(d, (18, 18, 18), 6))
    wrap, plain = painted("ninja_cloth", cloth), material("cloth_black", "2A272B")
    winding = lambda a, l: 0.012 * math.sin((l + 0.12 * math.sin(a + 0.6)) / rad(15) * 2 * PI)
    brow = lambda a: rad(33) + rad(3) * math.sin(a * 2 + 0.5) - rad(9) * (1 - math.cos(a)) / 2
    mask = lambda a: rad(-9) + rad(2.5) * math.sin(a * 2 - 0.4) + rad(6) * (1 - math.cos(a)) / 2
    c.shell(brow, lambda a: PI / 2, wrap, 1.055, bulge=winding)
    c.shell(lambda a: -PI / 2, mask, wrap, 1.055, bulge=winding)
    for edge, shift in ((brow, 0.0), (mask, 0.0)):
        c.tube([c.surface(a, edge(a) + shift, 1.06) for a in (rad(i * 8) for i in range(45))], 0.026, plain, closed=True, sides=8, outline=0.009)
    # Knot at the viewer's lower left, with two torn tails.
    knot = c.surface(rad(-68), rad(-16), 1.09)
    c.ellipsoid(knot, (0.062, 0.055, 0.055), plain)
    for dx, dz, dy, w in ((-0.2, -0.3, -0.02, 0.075), (-0.08, -0.36, -0.1, 0.06)):
        c.tube([knot, knot + Vector((dx * 0.45, dy, dz * 0.25)), knot + Vector((dx * 0.75, dy, dz * 0.65)), knot + Vector((dx * 1.05, dy * 0.6, dz))],
               [0.025, w * 0.8, w, w * 0.75], plain, sides=6, smooth=3)
    # Sword on the back: wrapped grip at the shoulder, bronze guard, blade up and out as in the drawing.
    steel, edge, bronze = material("sword_steel", "A9ADB2"), material("sword_edge", "DDE1E3"), material("sword_bronze", "A8803F")
    low, way = Vector((0.27, 0.2, 0.3)), Vector((0.56, 0.0, 0.83)).normalized()
    side = Vector((way.z, 0, -way.x))
    at = lambda t, s=0.0, y=0.0: low + way * t + side * s + Vector((0, y, 0))
    c.tube([at(-0.12), at(0.22)], 0.042, material("grip_dark", "33291F"), sides=10)
    for i in range(6):
        t = -0.02 + i * 0.042
        c.tube([at(t, -0.044, -0.012), at(t + 0.02, 0, -0.046), at(t + 0.042, 0.044, -0.012)], 0.009, material("grip_cord", "CBB68A"), sides=5, outline=0)
    c.ellipsoid(at(0.235), (0.125, 0.085, 0.022), bronze, facing=way, segments=14)
    blade = [(0.25, -0.042), (0.25, 0.046), (0.52, 0.046), (0.7, 0.022), (0.8, -0.045), (0.52, -0.036)]
    flat = lambda pts, y, depth: [at(t, s, y - depth) for t, s in pts] + [at(t, s, y + depth) for t, s in pts]

    def slab(points, mat, y, depth, outline):
        n = len(points)
        faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]
        c._finish(c._mesh(flat(points, y, depth), faces, mat), mat, outline, smooth=False)
    slab(blade, steel, 0, 0.018, 0.012)
    slab([(0.27, 0.02), (0.27, 0.044), (0.52, 0.044), (0.69, 0.02), (0.78, -0.036), (0.66, 0.0), (0.5, 0.02)], edge, 0, 0.022, 0)

    # Throwing star in the hand: four forged points round a hole.
    p = Vector((-0.71, -0.2, 0.11))
    points = []
    for i in range(16):
        a = rad(22.5 * i + 12)
        r = (0.235, 0.105, 0.088, 0.105)[i % 4]
        points.append((math.cos(a) * r, math.sin(a) * r))
    c.plate(points, p, FRONT, material("star_steel", "85898E"), 0.02, 0.012)
    points = [(u * 0.62, v * 0.62) for u, v in points]
    c.plate(points, p, FRONT, "sword_steel", 0.027, 0)
    c.ellipsoid(p + Vector((0, -0.028, 0)), (0.036, 0.036, 0.008), INK, facing=FRONT, outline=0, segments=14)
    c.ring(p + Vector((0, -0.03, 0)), 0.045, 0.011, "sword_edge", FRONT, steps=16, sides=6)
    q, _ = c.on_body(-0.47, 0.05)
    c.tube([q, (-0.56, -0.13, 0.03), (-0.6, -0.19, 0.08)], 0.018, INK, outline=0)
    c.limbs(arm_sides=(1,), arm_z=0.1)
    return c


def flap(c, corners, mat, low=1.07, high=1.115, steps=5):
    """Triangle of cloth that lies on the body. Corners are azimuth and latitude in degrees."""
    rows = [[tuple(sum(w * q[k] for w, q in zip(((steps - i) / steps, (i - j) / steps, j / steps), corners)) for k in (0, 1)) for j in range(i + 1)] for i in range(steps + 1)]
    flat = [p for row in rows for p in row]
    at = lambda i, j: i * (i + 1) // 2 + j
    top = [(at(i, j), at(i + 1, j), at(i + 1, j + 1)) for i in range(steps) for j in range(i + 1)]
    top += [(at(i, j), at(i + 1, j + 1), at(i, j + 1)) for i in range(steps) for j in range(i)]
    rim = [at(i, 0) for i in range(steps)] + [at(steps, j) for j in range(steps)] + [at(i, i) for i in range(steps, 0, -1)]
    n = len(flat)
    verts = [c.surface(rad(a), rad(l), high) for a, l in flat] + [c.surface(rad(a), rad(l), low) for a, l in flat]
    faces = top + [tuple(q + n for q in reversed(f)) for f in top] + [(a, b, b + n, a + n) for a, b in zip(rim, rim[1:] + rim[:1])]
    return c._finish(c._mesh(verts, faces, mat), mat, 0.011, smooth=False)


def asci():
    c = Character("asci", (0.56, 0.47, 0.46), seed=22, lumps=0.03)
    c.body(painted("skin_chef", skin("EBC480", "B8823F", seed=22)))
    c.eye(-0.27, 0.1, 0.18, 0.185, (-0.4, -0.05), 0.6)
    c.eye(0.29, 0.13, 0.17, 0.17, (0.1, 0.0), 0.58)
    mouth(c, 0.0, -0.015)

    d, az, lat = sphere_grid()
    linen = mix(rgb("F9F6EF"), rgb("E9E4DA"), np.clip(noise(d, (4, 4, 3), 8) * 0.4 + step(-0.6, -1.0, d[..., 2]) * 0.4, 0, 1)) * (0.86 + 0.14 * pencil(d, 33))[..., None]
    save_texture("chef_linen", linen)
    # A little glow, so that white cloth stays white on the side the sun does not reach.
    coat, plain = material("chef_linen", texture="chef_linen", glow=0.5), material("linen", "F7F4EC", texture=None, glow=0.5)
    black = material("button_black", "26221F")

    def neck(a):  # Just under the mouth and the eyes, high on the shoulders and the back.
        a = abs((a + PI) % (2 * PI) - PI)
        return rad(-14) + rad(20) * float(step(rad(40), rad(74), np.array(a))) + rad(14) * float(step(rad(85), rad(140), np.array(a)))
    c.shell(lambda a: -PI / 2, neck, coat, 1.065, columns=96, rows=18)
    c.tube([c.surface(a, neck(a), 1.07) for a in (rad(i * 6) for i in range(60))], 0.02, plain, closed=True, sides=8, outline=0.009)

    # Double-breasted front: a flat panel with two rows of buttons between the lapels, and the pocket.
    def front(x, lat, lift):
        return c.surface(math.asin(x / (c.radii[0] * math.cos(rad(lat)))), rad(lat), lift)
    half, lats, columns = 0.165, range(-17, -72, -6), 6
    verts = [front(half * (2 * i / columns - 1), l, 1.092) for l in lats for i in range(columns + 1)]
    k = columns + 1
    faces = [(j * k + i, (j + 1) * k + i, (j + 1) * k + i + 1, j * k + i + 1) for j in range(len(lats) - 1) for i in range(columns)]
    c._finish(c._mesh(verts, faces, plain), plain, 0, smooth=True)
    for s in (-1, 1):
        c.tube([front(s * half, l, 1.088) for l in lats], 0.0095, INK, sides=5, outline=0, smooth=2)
        flap(c, [(s * a, l) for a, l in ((15, -15), (55, -3), (39, -37))], plain, low=1.075, high=1.12)
        for l in (-24, -34, -44, -54):
            p = front(s * 0.095, l, 1.1)
            c.ellipsoid(p, (0.027, 0.027, 0.015), black, facing=(p - front(s * 0.095, l, 0.9)).normalized(), outline=0.004, segments=12)
        c.tube([c.surface(rad(s * a), rad(l), 1.072) for a, l in ((70, 3), (63, -14), (62, -32), (70, -44))], 0.0075, INK, sides=5, outline=0, smooth=3)
    c.tube([c.surface(rad(a), rad(l), 1.075) for a, l in ((48, -39), (59, -35), (59, -48), (53, -53), (47, -51), (48, -39))], 0.0075, INK, sides=5, outline=0)
    c.tube([c.surface(rad(a), rad(l), 1.078) for a, l in ((47.5, -42), (59, -38))], 0.0065, INK, sides=5, outline=0)

    # The hat: black band, then a pleated crown that opens into a cloud.
    around, base = 72, 0.37
    levels = [(0.0, 0.225, 0.0), (0.12, 0.232, 0.3), (0.26, 0.262, 0.7), (0.37, 0.32, 1.0), (0.43, 0.375, 1.0), (0.485, 0.385, 1.0), (0.535, 0.345, 0.9), (0.555, 0.26, 0.7), (0.56, 0.14, 0.4), (0.555, 0.02, 0.0)]
    verts, faces = [], []
    for z, r, pleat in levels:
        for i in range(around):
            a = 2 * PI * i / around
            fold = abs(math.sin(a * 4.5 + 0.3)) ** 0.6
            k = r * (1 + pleat * 0.26 * (fold - 0.6))
            top = pleat * 0.06 * (fold - 0.5) * (z > 0.4)
            verts.append(Vector((math.cos(a) * k - 0.02 + z * 0.02, math.sin(a) * k * 0.95, base + z + top)))
    for j in range(len(levels) - 1):
        for i in range(around):
            k = (i + 1) % around
            faces.append((j * around + i, j * around + k, (j + 1) * around + k, (j + 1) * around + i))
    faces.append(tuple((len(levels) - 1) * around + i for i in range(around)))
    hat = c._mesh(verts, faces, plain)
    c._finish(hat, plain, OUTLINE)
    for i in range(9):  # Pen lines in the folds.
        a = (i * PI - 0.3) / 4.5
        n = Vector((math.cos(a), math.sin(a), 0))
        points = []
        for z in (0.13, 0.2, 0.28, 0.35):
            p, _ = hit(hat, n * 2 + Vector((-0.015, 0, base + z)), (-0.015, 0, base + z))
            points.append(p + n * 0.001)
        c.tube(points, [0.0045, 0.008, 0.007, 0.002], INK, sides=5, outline=0, smooth=2)
    c.tube([(-0.02, 0, z) for z in (base - 0.03, base - 0.02, base + 0.085, base + 0.095)], [0.23, 0.25, 0.25, 0.232], material("hat_band_black", "2C2828"), sides=36, outline=0.011)

    # Kitchen knife at the viewer's left, forged and riveted.
    steel, edge = material("knife_steel", "8E9296"), material("knife_edge", "D8DCDE")
    o, lean = Vector((-0.73, -0.2, 0.12)), rad(-24)
    c.plate([(-0.032, -0.21), (0.036, -0.21), (0.044, -0.16), (0.034, 0.02), (-0.034, 0.02)], o, FRONT, black, 0.03, 0.011, spin=lean)
    blade = [(0.036, 0.02), (0.05, 0.3), (0.03, 0.46), (-0.045, 0.36), (-0.115, 0.2), (-0.125, 0.06), (-0.036, 0.03)]
    c.plate(blade, o, FRONT, steel, 0.016, 0.012, spin=lean)
    c.plate([(0.03, 0.455), (-0.047, 0.355), (-0.117, 0.2), (-0.127, 0.065), (-0.09, 0.07), (-0.08, 0.2), (-0.02, 0.34)], o, FRONT, edge, 0.021, 0, spin=lean)
    turn = Matrix.Rotation(-lean, 4, "Y")
    c.box(o + turn @ Vector((0, 0, 0.022)), (0.1, 0.07, 0.03), steel, (0, -lean, 0), outline=0.009, bevel=0.008)
    for z in (-0.15, -0.05):
        c.ellipsoid(o + turn @ Vector((0.003, -0.032, z)), (0.012, 0.012, 0.006), edge, facing=FRONT, outline=0, segments=8)
    p, _ = c.on_body(-0.53, -0.05)
    c.tube([p, (-0.62, -0.16, -0.04), o + turn @ Vector((0, -0.02, -0.09))], 0.018, INK, outline=0)
    c.limbs(arm_sides=(1,), arm_z=0.06)
    return c


def vampir():
    c = Character("vampir", (0.5, 0.45, 0.48), ground=0.12, seed=23, lumps=0.03)
    c.body(painted("skin_vampire", skin("EBC98E", "A87336", seed=23)))
    c.eye(-0.25, 0.085, 0.18, 0.185, (-0.4, 0.0), 0.64)
    c.eye(0.25, 0.085, 0.18, 0.18, (-0.05, 0.0), 0.6)
    # Flat mouth, two small fangs.
    c.stroke([(-0.06, -0.018), (0.07, -0.018)], 0.012)
    for x in (-0.024, 0.034):
        p, n = c.on_body(x, -0.022)
        c.cone(p + n * 0.006, p + n * 0.014 + Vector((0, 0, -0.058)), 0.02, "eye_white", sides=8, outline=0.008)

    # Slick black hair with a widow's peak.
    d, az, lat = sphere_grid()
    comb = noise(np.stack([az * 0.9, lat * 0.12, lat * 0], -1), (34, 9, 1), 5)
    hair = mix(rgb("17151A"), rgb("47424F"), step(0.45, 0.9, comb) * 0.9) * pencil(d, 35)[..., None]
    line = [(0, 33), (7, 41), (18, 49), (32, 51), (46, 45), (60, 31), (72, 16), (84, 6), (110, 0), (180, -4)]

    def hairline(a):
        a = abs(math.degrees(a))
        for (a0, l0), (a1, l1) in zip(line, line[1:]):
            if a <= a1:
                return rad(l0 + (l1 - l0) * (a - a0) / (a1 - a0))
        return rad(line[-1][1])
    c.shell(hairline, lambda a: PI / 2, painted("vampire_hair", hair), 1.06, columns=120, rows=12, thickness=0.05)

    # Cape: a black shell with a red lining, high collar in points, hem on the ground.
    black, red = material("cape_black", "242126"), material("cape_red", "B3202B")
    profile = [(0.37, 1.42), (0.25, 1.28), (0.13, 1.15), (0.03, 1.105), (-0.1, 1.12), (-0.25, 1.17), (-0.4, 1.23), (-0.565, 1.3)]
    columns, rows = 84, len(profile)

    def cape(u, j, grow):  # u runs from the viewer's left edge round the back to the right edge.
        z, k = profile[j]
        a = PI + u * (PI - rad((76, 70, 63, 56, 49, 45, 43, 42)[j]))
        k += grow + 0.055 * math.cos(u * 7 * PI) * max(0, (j - 2) / 5)  # Folds, deeper towards the hem.
        if j < 3:
            z += (0.15, 0.06, 0.0)[j] * abs(u) ** 7
        if j == rows - 1:
            z += 0.07 * abs(math.sin(u * 3.5 * PI)) ** 0.7  # Bat-wing hem.
        return Vector((c.radii[0] * k * math.sin(a), -c.radii[1] * k * math.cos(a), z))

    def sheet(grow):
        return [cape(i / columns * 2 - 1, j, grow) for j in range(rows) for i in range(columns + 1)]
    n = columns + 1
    grid = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(rows - 1) for i in range(columns)]
    m = n * rows
    outer, inner = sheet(0.025), sheet(-0.025)
    rim = [i for i in range(n)] + [j * n + columns for j in range(1, rows)] + [(rows - 1) * n + i for i in range(columns - 1, -1, -1)] + [j * n for j in range(rows - 2, 0, -1)]
    solid = grid + [tuple(q + m for q in reversed(f)) for f in grid] + [(a, b, b + m, a + m) for a, b in zip(rim, rim[1:] + rim[:1])]
    c._finish(c._mesh(outer + inner, solid, black), black, OUTLINE)
    # The lining lies on the inside. Recalculated normals would be a coin toss for an open sheet.
    lining = c._mesh(sheet(-0.034), grid, red)
    if (lining.data.polygons[len(grid) // 2].normal @ lining.data.polygons[len(grid) // 2].center) > 0:
        lining.data.flip_normals()
    for loop in lining.data.loops:
        p = lining.data.vertices[loop.vertex_index].co
        lining.data.uv_layers.active.data[loop.index].uv = (math.atan2(p.x, -p.y), p.z * 1.6)
    c._add(lining, 0)
    c.tube([cape(i / columns * 2 - 1, rows - 1, 0) for i in range(columns + 1)], 0.02, red, sides=7, outline=0.008)

    # Red cord from the collar to the bow.
    ribbon = material("ribbon_red", "C42B33")
    for s in (-1, 1):
        c.tube([cape(s, 3, -0.02), c.surface(s * rad(58), rad(-4), 1.04), c.surface(s * rad(44), rad(-14), 1.03), c.surface(s * rad(24), rad(-20.5), 1.025), c.surface(s * rad(4), rad(-23.5), 1.03)],
               0.0135, ribbon, sides=7, outline=0.007, smooth=4)
        knot = c.surface(0, rad(-23.5), 1.05)
        c.tube([knot, knot + Vector((s * 0.06, -0.015, 0.042)), knot + Vector((s * 0.115, -0.005, 0.035)), knot + Vector((s * 0.105, -0.005, -0.025)), knot + Vector((s * 0.05, -0.01, -0.012)), knot],
               [0.012, 0.021, 0.025, 0.022, 0.018, 0.01], ribbon, sides=7, outline=0.008, smooth=3)
        c.tube([knot, knot + Vector((s * 0.035, -0.012, -0.055)), knot + Vector((s * 0.075, -0.005, -0.12))], [0.013, 0.021, 0.016], ribbon, sides=7, outline=0.008, smooth=2)
    c.ellipsoid(knot + Vector((0, -0.012, 0)), (0.034, 0.036, 0.028), ribbon, facing=FRONT, outline=0.008, segments=12)
    c.limbs(arm_z=0.1, arms=False)
    for s in (-1, 1):  # Fingertips over the edge of the cape.
        p = cape(s, 3, 0.03)
        c.tube([p, p + Vector((s * 0.06, -0.04, 0.05)), p + Vector((s * 0.09, -0.05, 0.11))], 0.016, INK, outline=0)
    return c


def frankenstein():
    c = Character("frankenstein", (0.51, 0.45, 0.49), seed=24, lumps=0.03)

    def boxy(az, lat, scale=1.0):  # Heavier shoulders and a flat crown.
        d = direction(az, lat)
        rx, ry, rz = c.radii
        n = 2.75
        r = (abs(d.x / rx) ** n + abs(d.y / ry) ** n + abs(d.z / rz) ** n) ** (-1 / n)
        r *= 1 + c.lumps * (float(noise(np.array(d)[None], (1.6, 1.6, 1.6), c.seed)[0]) - 0.5) * 2
        return d * r * scale
    c.surface = boxy

    d, az, lat = sphere_grid()
    moss = np.clip(noise(d, (3, 3, 3), 5) * 0.7 + step(0.2, -1, d[..., 2]) * 0.45, 0, 1)
    color = mix(rgb("9DB45E"), rgb("5E7838"), moss) * pencil(d, 36)[..., None]
    rng = random.Random(24)
    for i in range(24):
        color = spot(color, d, rng.uniform(-PI, PI), rng.uniform(-1.0, 0.9), rng.uniform(0.014, 0.032), rgb("3F5526"), 1.8, 0.75, seed=i)
    c.body(painted("skin_monster", color))
    c.eye(-0.255, 0.08, 0.175, 0.18, (-0.35, 0.0), 0.62)
    c.eye(0.28, 0.13, 0.16, 0.165, (0.0, 0.05), 0.6)
    mouth(c, -0.01, -0.045, 0.02)
    for x, z in ((-0.255, -0.125), (0.28, -0.06)):  # Tired creases under the eyes.
        c.stroke([(x - 0.08, z + 0.006), (x - 0.01, z - 0.008), (x + 0.07, z + 0.004)], 0.0055)

    # Seam round the whole head, with crossed stitches.
    thread = material("thread_black", "1C1A18")
    seam = lambda a: rad(37) - rad(5) * math.cos(a) + rad(1.5) * math.sin(a * 5)
    c.tube([c.surface(a, seam(a), 1.008) for a in (rad(i * 5) for i in range(72))], 0.009, thread, closed=True, sides=6, outline=0)
    for i in range(26):
        a = 2 * PI * (i + 0.5) / 26
        for s in (-1, 1):
            k = rad(4.2) / math.cos(seam(a))
            c.tube([c.surface(a - s * k * 0.6, seam(a) - rad(4), 1.012), c.surface(a, seam(a), 1.03), c.surface(a + s * k * 0.6, seam(a) + rad(4), 1.012)], 0.0085, thread, sides=5, outline=0)
    # Scar on the cheek.
    c.stroke([(-0.33, -0.17), (-0.315, -0.23), (-0.275, -0.32)], 0.0095, thread)
    for x, z in ((-0.33, -0.185), (-0.317, -0.23), (-0.297, -0.27), (-0.28, -0.31)):
        c.stroke([(x - 0.045, z - 0.004), (x + 0.045, z + 0.018)], 0.0075, thread)

    # Flat mop of black hair, with a fringe that runs down in uneven strands.
    hair = [material("monster_hair", "1F1C1E"), material("monster_hair_light", "38333A")]
    edge = lambda a: rad(53) + rad(3) * math.sin(a * 9) + rad(2) * math.sin(a * 4 + 1)
    c.shell(edge, lambda a: PI / 2, hair[0], 1.07, columns=96, rows=8, thickness=0.05)
    rng = random.Random(7)
    for i in range(38):
        a = 2 * PI * i / 38 + rng.uniform(-0.05, 0.05)
        long = 1.0 if i % 5 == 2 else rng.uniform(0.25, 0.6)
        top, stop = edge(a) + rad(9), edge(a) - rad(3 + 9 * long)
        path = [c.surface(a + rng.uniform(-0.03, 0.03) * t, top + (stop - top) * t, 1.085 - 0.03 * t) for t in (0, 0.4, 0.75, 1)]
        c.tube(path, [0.036, 0.04, 0.026, 0.006], hair[i % 2], sides=7, outline=0.008, smooth=2)
    for i in range(60):  # Rough top.
        r, a = 0.33 * math.sqrt((i + 0.5) / 60), i * 2.39996
        p = Vector((math.cos(a) * r * 1.1, math.sin(a) * r, 0.0))
        p.z = c.surface(math.atan2(p.x, -p.y), PI / 2 - math.atan2(p.length, 0.5), 1.05).z
        way = Vector((math.cos(a) * 0.9 + rng.uniform(-0.5, 0.5), math.sin(a) * 0.9 + rng.uniform(-0.5, 0.5), 0.55)).normalized()
        c.cone(p, p + way * rng.uniform(0.07, 0.12), 0.027, hair[i % 2], sides=5, outline=0.006)

    # Iron bolts through the head.
    iron, dark = material("bolt_iron", "8B8E90"), material("bolt_dark", "55585B")
    for s, z in ((-1, 0.2), (1, 0.24)):
        p = Vector((s * 0.485, -0.03, z))
        x = Vector((s, -0.12, 0.1)).normalized()
        c.tube([p - x * 0.05, p + x * 0.13], 0.038, dark, sides=10, outline=0.01)
        for t in (0.04, 0.07):
            c.ring(p + x * t, 0.038, 0.007, iron, x, steps=12, sides=5)
        c.tube([p + x * 0.105, p + x * 0.115, p + x * 0.165, p + x * 0.175], [0.066, 0.076, 0.076, 0.062], iron, sides=6, outline=0.012)
        c.tube([p - x * 0.01, p + x * 0.018], 0.066, iron, sides=6, outline=0.01)
    c.limbs(arm_z=0.02)
    return c


def kurt_adam():
    c = Character("kurt_adam", (0.5, 0.46, 0.47), ground=0.14, seed=25, lumps=0.02)
    rx, ry, rz = c.radii
    d, az, lat = sphere_grid()
    eyes = ((-0.245, 0.075), (0.25, 0.085))

    def pale(x, z):
        """Below 0 inside the light face: round both eyes up to the brows, a dark V between them, down over the belly."""
        rings = np.minimum(*[np.hypot(x - ex, z - ez) - 0.232 for ex, ez in eyes])
        belly = (np.hypot(x / 0.35, (z + 0.13) / 0.27) - 1) * 0.27
        v = 0.105 + np.abs(x) * 1.15 - z      # above 0 below the V
        return np.maximum(np.minimum(rings, belly), np.where(np.abs(x) < 0.2, -v, -1))
    x, z = d[..., 0] * rx, d[..., 2] * rz
    ragged = (noise(d, (15, 15, 15), 3) - 0.5) * 0.05
    patch = step(0.015, -0.015, pale(x, z) + ragged) * (d[..., 1] < 0)
    fur = mix(rgb("8A4F2A"), rgb("5C3018"), np.clip(noise(d, (4, 4, 4), 2) * 0.6 + noise(d, (40, 40, 7), 4) * 0.5, 0, 1))
    light = mix(rgb("F3D29A"), rgb("CF9A5C"), np.clip(step(-0.2, -0.45, z) * 0.5 + noise(d, (40, 40, 7), 6) * 0.3, 0, 1))
    c.body(painted("skin_wolf", mix(fur, light, patch) * pencil(d, 37)[..., None]))
    c.eye(-0.245, 0.075, 0.18, 0.185, (-0.4, -0.05), 0.62)
    c.eye(0.25, 0.085, 0.175, 0.18, (0.0, 0.0), 0.6)

    # Nose and a small frown.
    p, n = c.on_body(0.0, 0.035)
    c.tube([p + n * 0.02 + Vector((-0.036, 0, 0.018)), p + n * 0.034 + Vector((0, 0, 0.022)), p + n * 0.02 + Vector((0.036, 0, 0.018))], [0.022, 0.03, 0.022], INK, sides=10, outline=0, smooth=3)
    c.tube([p + n * 0.034 + Vector((0, 0, 0.015)), p + n * 0.018 + Vector((0, 0, -0.03))], [0.032, 0.006], INK, sides=10, outline=0)
    c.ellipsoid(p + n * 0.062 + Vector((-0.014, 0, 0.032)), (0.011, 0.007, 0.005), "eye_white", facing=n, outline=0, segments=8)
    c.stroke([(-0.035, -0.075), (-0.012, -0.055), (0.012, -0.055), (0.035, -0.075)], 0.0085)

    coat = [material("fur_brown", "8E5029"), material("fur_dark", "633418"), material("fur_red", "A5632F")]
    rng = random.Random(11)

    def tuft(p, way, length, width, mat, outline=0.0055):
        bend = Vector((0, 0, -0.16 * length))
        c.tube([p - way * 0.03, p + way * length * 0.38 - bend * 0.35, p + way * length * 0.75 - bend * 0.1, p + way * length + bend * 0.5], [width * 0.85, width, width * 0.5, 0], mat, sides=5, outline=outline)

    def grow(q, way, length, width, mat):
        """A tuft that hangs neither over an eye nor over the feet: shorter where it would, or none."""
        for size in (1, 0.75, 0.5, 0.35):
            points = [q + way * length * size * t for t in (0.2, 0.5, 0.8, 1.0)]
            over_eye = any(p.y < 0 and min(math.hypot(p.x - ex, p.z - ez) for ex, ez in eyes) < 0.205 for p in points)
            if not over_eye and points[-1].z - 0.08 * length * size > -rz - 0.045:
                return tuft(q, way, length * size, width * (0.4 + 0.6 * size), mat)
    total = 430
    for i in range(total):  # From the feet upwards, so that upper rows cover the roots of the lower ones.
        h = -0.97 + 1.96 * (i + 0.5) / total
        a = i * 2.39996
        r = math.sqrt(max(0, 1 - h * h))
        n = Vector((r * math.sin(a), -r * math.cos(a), h))
        az_, lat_ = math.atan2(n.x, -n.y), math.asin(h)
        q = c.surface(az_, lat_)
        if q.y < -0.05 and float(pale(q.x, q.z)) < 0.012:
            continue
        down = (n.cross(UP).cross(n)).normalized() * -1 if abs(h) < 0.97 else Vector((0, -1, 0))
        out = 0.75 + 0.5 * max(0, h)
        way = (n * out + down * (0.75 - 0.45 * max(0, h)) + Vector([rng.uniform(-0.3, 0.3) for _ in range(3)])).normalized()
        if q.y < -0.25:  # Flatter in front, so that the coat does not poke into the camera.
            way = (way + down * 0.35 - Vector((0, way.y * 0.5, 0))).normalized()
        if q.y < -0.1 and q.z > 0.12:  # The mane is swept up and back from the brows.
            way = (Vector((q.x * 1.6, 0.35, 0.9)) + n * 0.35 + Vector([rng.uniform(-0.2, 0.2) for _ in range(3)])).normalized()
        big = rng.uniform(0.75, 1.2) * (1.15 if abs(n.x) > 0.6 else 1)
        if q.y < -0.25 and q.z > 0.2:
            big *= 0.7
        grow(q, way, 0.215 * big, 0.043 * big, coat[(i * 7 + i // 5) % 3])
    for k, (bx, bz, wx) in enumerate(((0, 0.15, 0), (-0.035, 0.19, 0.2), (0.035, 0.19, -0.2), (0, 0.225, 0), (-0.075, 0.245, 0.35), (0.075, 0.245, -0.35), (0, 0.28, 0))):  # The V.
        q, n = c.on_body(bx, bz)
        grow(q + n * 0.008, (Vector((wx, 0, -1)) + n * 0.2).normalized(), 0.1, 0.03, coat[k % 3])
    for s in (-1, 1):  # Brows along the upper edge of the eyes, and cheeks along the belly.
        for k, a in enumerate(range(28, 176, 21)):
            ex, ez = eyes[s > 0]
            way = Vector((s * -math.cos(rad(a)), 0, math.sin(rad(a))))
            q, n = c.on_body(ex + way.x * 0.24, ez + way.z * 0.24)
            grow(q + n * 0.006, (way + n * 0.25).normalized(), 0.13, 0.034, coat[(k + (s > 0)) % 3])
        for bz, bx in ((-0.12, 0.415), (-0.19, 0.375), (-0.26, 0.325), (-0.33, 0.25), (-0.385, 0.15)):
            q, n = c.on_body(s * bx, bz)
            grow(q + n * 0.01, (Vector((s * 0.05, 0, -0.75)) + n * 0.35).normalized(), 0.15, 0.04, coat[int(bz * -100) % 3])
    tan = material("fur_tan", "C08A4C")
    for x, z in ((-0.12, -0.2), (0.03, -0.17), (0.15, -0.21), (-0.05, -0.27), (0.09, -0.29), (-0.17, -0.31), (0.19, -0.33), (-0.03, -0.37)):  # Strokes on the belly.
        c.stroke([(x, z), (x + 0.012, z - 0.035), (x + 0.004, z - 0.065)], 0.006, tan, lift=0.002)

    inner = material("ear_pink", "C98A62")
    for s in (-1, 1):
        base, tip = Vector((s * 0.29, -0.03, 0.38)), Vector((s * 0.42, -0.06, 0.77))
        c.tube([base, base.lerp(tip, 0.45) + Vector((s * 0.02, 0, 0)), tip], [0.135, 0.095, 0], coat[0], sides=8, smooth=3)
        way = (tip - base).normalized()
        mid = base.lerp(tip, 0.42) + Vector((0, -0.075, 0))
        c.tube([mid - way * 0.12, mid - way * 0.01 + Vector((s * 0.008, -0.012, 0)), mid + way * 0.15 + Vector((0, 0.05, 0))], [0.055, 0.05, 0], inner, sides=7, outline=0.006, smooth=2)
        for k in range(5):
            q = base + Vector((s * (k - 2) * 0.05, -0.05, 0.0))
            tuft(q, Vector((s * (k - 2) * 0.18, -0.25, 1)).normalized(), 0.15, 0.045, coat[k % 3])
    c.limbs(arm_z=0.06, feet=True)
    for s in (-1, 1):  # Claws on the end of the arms.
        q = c.body_tree.find_nearest(Vector((s, 0, 0.06)))[0] + Vector((s * 0.15, -0.03, 0.12))
        for k in (-1, 0, 1):
            c.tube([q, q + Vector((s * 0.03 + k * 0.025, -0.01, 0.05))], [0.011, 0.003], INK, sides=5, outline=0)
    return c


ALL = [patates_joe, buyucu, cyborg, fritoz, dinozor, keskin_nisanci, alev_topu, sevimli, zombi, canli_kalkan,
       sovalye, canli_bomba, palyaco, magara_adami, korsan,
       viking, kovboy, ciftci, boksor,
       ninja, asci, vampir, frankenstein, kurt_adam]


# ---------------------------------------------------------------- export and preview

def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def preview(path, columns=5, rows=5, turn=0.0, tilt=0.12, size=(1600, 1600)):
    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else engines[0]
    scene.view_settings.view_transform = "Standard"
    if not scene.world:
        scene.world = bpy.data.worlds.new("World")
        scene.world.use_nodes = True
        scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.86, 0.8, 0.68, 1)
        scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.75
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy = 2.2
        sun.rotation_euler = (rad(40), rad(-20), 0)
        scene.collection.objects.link(sun)
        camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
        scene.collection.objects.link(camera)
        scene.camera = camera
        camera.data.type = "ORTHO"
    camera = scene.camera
    camera.data.ortho_scale = columns * 2.15
    center = Vector(((columns - 1) * 1.1, 0, -(rows - 1) * 0.98 + 0.6))
    camera.location = center + Vector((0, -20 * math.cos(tilt), 20 * math.sin(tilt)))
    camera.rotation_euler = (PI / 2 - tilt, 0, 0)
    for obj in scene.objects:
        if obj.type == "MESH":
            obj.rotation_euler.z = turn
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    setup(os.path.join(out, "Textures"))
    for i, build in enumerate(ALL):
        if wanted and build.__name__ not in wanted:
            continue
        obj = build().finish()
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
        obj.location = (i % 5 * 2.2, 0, -(i // 5) * 1.96)
        print("BUILT", obj.name, "tris", sum(len(p.vertices) - 2 for p in obj.data.polygons), "size", [round(v, 2) for v in obj.dimensions])
    write_materials(os.path.join(out, "materials.json"))
    place = os.environ.get("POTATO_PREVIEW", HERE)
    preview(os.path.join(place, "preview.png"))
    preview(os.path.join(place, "preview_back.png"), turn=PI, tilt=0.75)
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH":
            obj.rotation_euler.z = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(place, "patatesler.blend"))


main()
