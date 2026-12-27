"""Builds the valley behind the main menu: meadow with a stream, hills, mountains, evening sky, ruined watchtower, elven
arch, bridge, a hill with a round door and the two stone kings at the river.

Run:  Blender -b --factory-startup -P BlenderSource/build_valley.py
Writes Assets/Art/Valley (FBX, textures, materials.json), valley.blend and preview_valley.png.

Unity import: scale 1, no rig, materials remapped by name. The menu "Mashed! > 10. Vadi Sahnesini Bağla" does it.
Axes as in build_world.py: X/Y here is X/Z in the scene, everything is placed at the origin with a 180 degree turn around
Y. The menu camera stands at (0, -13) and looks along +Y. Its left 40 percent belong to the buttons, so that side stays calm.
There is no fog in the scene (Unity Toon Shader turns into its colour): the haze is painted into the colours.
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
from build_world import PI, V, common_materials, export, field, pixels, prop, rad, raw, render, rock, wood_texture  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Valley")
CAMERA = V((0, -13, 3.6))
SUN = V((0.80, -0.42, 0.44)).normalized()       # towards the sun. Must match the light in MenuSceneBuilder.
NEAR = (-28.0, 32.0, -14.0, 30.0)               # x0, x1, y0, y1 of the finely modelled ground
FAR = (-120.0, 120.0, -14.0, 96.0)
HAZE, HAZE_HIGH = "E8C99A", "B9C6CC"
WATER = -0.62
TOWER, HILL = (1.4, 13.5), (15.5, 38.0)         # hill with the round door
TREES = []                                      # filled by plant()


# ---------------------------------------------------------------- the lie of the land, for numbers and for arrays

def fbm(x, y, scale, octaves=4, seed=0):
    out, weight, total = 0, 1.0, 0.0
    for i in range(octaves):
        out = out + weight * field(x, y, scale * 2 ** i, scale * 2 ** i, seed + i * 7)
        total += weight
        weight *= 0.5
    return out / total


def stream_x(y):
    """Middle of the stream: from the lower left up to the gap between the mountains."""
    y = np.asarray(y, float)
    return -8.6 + 2.6 * np.sin(y * 0.13 + 0.4) + 0.0021 * np.clip(y + 5, 0, None) ** 2 * 0.95


def stream_width(y):
    return 1.5 + 0.018 * np.clip(np.asarray(y, float), 0, None)


def ground(x, y):
    x, y = np.asarray(x, float), np.asarray(y, float)
    h = (fbm(x, y, 0.09, 3, 1) - 0.5) * 1.5 + (fbm(x, y, 0.45, 2, 5) - 0.5) * 0.16
    # Valley sides, wider towards the back.
    middle, half = 3.0 + y * 0.10, 17 + 0.16 * np.clip(y, 0, None)
    side = np.clip((np.abs(x - middle) - half) / 26, 0, 1.6)
    h = h + side ** 1.5 * (7.5 + 7 * fbm(x, y, 0.035, 3, 9))
    # The battlefield is worn flat.
    h = h * (1 - 0.88 * step(13.5, 6.5, np.hypot((x - 5.5) * 0.92, y - 7)))
    # Hill with the round door, and the knoll the tower stands on.
    h = h + 5.2 * np.exp(-(((x - HILL[0]) / 8.0) ** 2 + ((y - HILL[1] - 3) / 7.0) ** 2) ** 1.4)
    h = h + 0.7 * np.exp(-((x - TOWER[0]) ** 2 + (y - TOWER[1]) ** 2) / 11)
    # Bed of the stream.
    away = np.abs(x - stream_x(y)) / stream_width(y)
    return h * step(1.0, 3.2, away) - 1.15 * step(1.55, 0.55, away) + 0.05 * step(3.2, 1.0, away)


def height(x, y):
    return float(ground(np.array([float(x)]), np.array([float(y)]))[0])


def at(x, y, lift=0.0):
    return V((x, y, height(x, y) + lift))


def in_view(x, y, margin=0.08):
    """Horizontal position on a 21:9 screen, for leaving out what nobody sees."""
    d = y - CAMERA.y
    return d > 5 and abs(x) < d * (0.86 + margin) + 2


def paths(x, y):
    """Distance to the trodden paths: along the battlefield, to the bridge and to the round door."""
    a = np.abs(y - 6.0 - 1.1 * np.sin(x * 0.32) - 0.025 * (x - 5) ** 2)
    b = np.abs(x - (4.6 + (y - 6) * 0.355 + 1.4 * np.sin(y * 0.21))) + step(7, 5, y) * 9 + step(35.5, 36.5, y) * 9
    return np.minimum(a + step(14, 19, np.abs(x - 3)) * 9, b)


# ---------------------------------------------------------------- textures

def hazed(color, distance, start=26.0, full=150.0, most=0.86):
    t = np.clip((distance - start) / (full - start), 0, 1) ** 0.75 * most
    return mix(color, mix(rgb(HAZE), rgb(HAZE_HIGH), np.full(np.shape(t), 0.35)), t)


def paint(name, w, h, colors):
    """Saves colors(x, y) as a texture. Worked out in strips, which keeps the arrays small."""
    x, y = pixels(w, h)
    strips = [colors(x[i:i + 64], y[i:i + 64]).astype(np.float32) for i in range(0, h, 64)]
    save_texture(name, np.concatenate(strips))


def ground_colors(x, y, box, near):
    wx, wy = box[0] + x * (box[1] - box[0]), box[2] + y * (box[3] - box[2])
    patches = fbm(wx, wy, 0.22, 3, 5)
    color = mix(rgb("52802F"), rgb("93B44A"), step(0.3, 0.7, patches))
    color = mix(color, rgb("C2B457"), step(0.55, 0.8, fbm(wx, wy, 0.11, 3, 21)) * 0.55)      # dry, sunlit grass
    if near:
        strokes = field(wx + wy * 0.35, wy, 15, 3.2, 7)
        color = color * (0.86 + 0.28 * strokes)[..., None]
    else:  # Meadows, hedges and tilled strips on the slopes.
        plots = np.floor(wx / 13 + 0.6 * fbm(wx, wy, 0.05, 2, 3)) * 3 + np.floor(wy / 11 + 0.8 * fbm(wx, wy, 0.04, 2, 4)) * 5
        tint = _hash_plot(plots)
        color = mix(color, rgb("B9AC55"), step(0.62, 0.7, tint) * 0.6)
        color = mix(color, rgb("3F6B2C"), step(0.3, 0.22, tint) * 0.6)
        color = mix(color, rgb("2F5526"), step(0.58, 0.72, fbm(wx, wy, 0.16, 4, 31)) * 0.75)
    edge = (fbm(wx, wy, 1.3, 2, 10) - 0.5) * 0.9
    dirt = mix(rgb("93703F"), rgb("BE9860"), field(wx, wy, 2.4, 3, 8)) * (0.9 + 0.2 * field(wx, wy, 13, 13, 9))[..., None]
    path = paths(wx, wy) + edge
    color = mix(color, dirt, step(0.75, 0.45, path) * step(60, 45, wy))
    bank = np.abs(wx - stream_x(wy)) / stream_width(wy)
    color = mix(color, mix(rgb("8C7B52"), rgb("B4A274"), field(wx, wy, 5, 5, 12)), step(1.42, 1.15, bank + edge * 0.18))
    return hazed(color, np.hypot(wx, wy - CAMERA.y))


def _hash_plot(n):
    return np.modf(np.abs(np.sin(n * 12.9898) * 43758.5453))[0]


SKY = dict(az=rad(80), low=rad(-6), high=rad(62), radius=420.0)


def sky_colors(x, y):
    az, el = (x * 2 - 1) * SKY["az"], SKY["low"] + y * (SKY["high"] - SKY["low"])
    t = np.clip(el / rad(60), 0, 1)
    color = mix(rgb("FBD79B"), rgb("F3C79A"), step(0.0, 0.10, t))
    color = mix(color, rgb("C9C9B8"), step(0.08, 0.26, t))
    color = mix(color, rgb("7FB0C4"), step(0.22, 0.52, t))
    color = mix(color, rgb("4E86AD"), step(0.5, 1.0, t))
    # Glow around the evening sun, behind the mountains on the right.
    sun_az, sun_el = rad(33), rad(7)
    near = np.hypot((az - sun_az) * np.cos(el), (el - sun_el) * 1.5)
    color = mix(color, rgb("FFE3A0"), np.exp(-(near / 0.42) ** 2) * 0.8)
    color = mix(color, rgb("FFF6D8"), np.exp(-(near / 0.10) ** 2) * 0.9)
    # Clouds on a flat ceiling, so that they grow thinner towards the horizon.
    d = 1 / np.maximum(np.sin(np.maximum(el, 0.02)) + 0.10, 0.05)
    cx, cy = np.sin(az) * np.cos(el) * d, np.cos(az) * np.cos(el) * d

    def cover(ox, oy):
        warp = fbm(cx + ox, cy + oy, 1.1, 2, 60) - 0.5
        return fbm(cx + ox + warp * 0.5, (cy + oy) * 1.5 + warp * 0.4, 1.35, 5, 50)
    c = cover(0, 0)
    toward = cover(0.10 * math.sin(sun_az), 0.05)
    body = step(0.53, 0.60, c) * step(0.02, 0.09, el)
    light = np.clip(0.55 + (c - toward) * 9, 0, 1)
    light = np.round(light * 3) / 3 * 0.6 + light * 0.4       # a few flat tones, like pencil layers
    cloud = mix(rgb("C79A9A"), rgb("FFF0D2"), light)
    cloud = mix(cloud, rgb("FFDCA6"), np.exp(-(near / 0.6) ** 2) * 0.6)
    color = mix(color, cloud, body * (0.92 - 0.3 * step(0.25, 0.05, el)))
    return color * (0.985 + 0.03 * field(x + y * 0.4, y, 90, 26, 3))[..., None]


# Mountain ranges, near to far: distance, depth, height, colour of rock and forest, haze, snow line (share of the height).
RANGES = [
    dict(r=104, depth=26, h=15, scale=5.0, seed=3, rock="5E7A45", dark="37553A", haze=0.42, snow=9.0, gap=0.16),
    dict(r=142, depth=34, h=27, scale=4.2, seed=14, rock="8C8168", dark="4F6358", haze=0.50, snow=0.80, gap=0.12),
    dict(r=196, depth=52, h=56, scale=3.6, seed=25, rock="93888A", dark="66748A", haze=0.58, snow=0.42, gap=0.05),
]
RANGE_AZ = rad(70)


def range_shape(k, u, v):
    """Position of a range's surface. u runs along it, v from its foot to behind its crest, both 0..1."""
    m = RANGES[k]
    az = (u * 2 - 1) * RANGE_AZ
    r = m["r"] + v * m["depth"]
    gap = 1 - 0.75 * np.exp(-((az - rad(4)) / m["gap"]) ** 2)       # the river leaves through it
    along, across = az * m["scale"], v * 1.6
    ridges = 0.0
    weight, total = 1.0, 0.0
    for i in range(5):
        n = 1 - np.abs(field(along, across, 2.0 ** i, 1.35 * 2.0 ** i, m["seed"] + i * 5) * 2 - 1)
        ridges = ridges + n ** 1.6 * weight
        total += weight
        weight *= 0.48
    ridges = ridges / total
    rise = np.sin(np.clip(v, 0, 1) ** 0.8 * PI * 0.62) / math.sin(PI * 0.62) * np.clip(v * 6, 0, 1)
    peaks = 0.45 + 1.0 * step(0.15, 0.85, field(along, 0 * along, 1.5, 1, m["seed"] + 90))
    z = m["h"] * gap * rise * peaks * (0.30 + 1.05 * ridges) - 3 * (1 - np.clip(v * 8, 0, 1))
    return np.sin(az) * r, np.cos(az) * r + CAMERA.y, z


def ranges_texture():
    """One picture for all ranges, one band each, with light, snow and haze painted in."""
    w, h = 2048, 384
    bands = []
    for k, m in enumerate(RANGES):
        u, v = pixels(w, h)
        x, y, z = range_shape(k, u, v)
        p = np.stack([x, y, z], -1)
        du, dv = np.gradient(p, axis=1), np.gradient(p, axis=0)
        n = np.cross(du, dv)
        n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
        lit = np.clip(n @ np.array(SUN) * 1.15 + 0.18, 0, 1)
        lit = 0.55 * lit + 0.45 * step(0.35, 0.45, lit)
        part = z / m["h"]
        rough = fbm(u * 60, v * 9, 1.0, 3, 40 + k)
        color = mix(rgb(m["dark"]), rgb(m["rock"]), step(0.35, 0.65, rough * 0.6 + part * 0.7))
        color = mix(color, rgb("F4F1EC"), step(m["snow"], m["snow"] + 0.10, part + (rough - 0.5) * 0.35 + (n[..., 2] - 0.6) * 0.25))
        color = mix(color * np.array([0.60, 0.66, 0.84]), color * np.array([1.12, 0.98, 0.78]), lit)
        fade = np.clip(m["haze"] + 0.42 * step(0.45, 0.0, part), 0, 0.93)
        color = mix(color, mix(rgb("F0CC9C"), rgb("B7C2CE"), step(0.05, 0.7, part)), fade)
        bands.append(color * (0.97 + 0.06 * field(u * 40 + v * 6, v, 9, 40, 5))[..., None])
    save_texture("ranges", np.concatenate(bands, 0))


# ---------------------------------------------------------------- ground, water, sky

def grid_mesh(name, box, cell, mat, keep=lambda x, y: True, drop=0.0):
    c = prop(name)
    nx, ny = round((box[1] - box[0]) / cell), round((box[3] - box[2]) / cell)
    xs, ys = np.linspace(box[0], box[1], nx + 1), np.linspace(box[2], box[3], ny + 1)
    gx, gy = np.meshgrid(xs, ys)
    gz = ground(gx, gy) - drop
    verts = [V(p) for p in zip(gx.ravel(), gy.ravel(), gz.ravel())]
    faces = []
    for j in range(ny):
        for i in range(nx):
            if keep((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2):
                a = j * (nx + 1) + i
                faces.append((a, a + 1, a + nx + 2, a + nx + 1))
    used = sorted({i for f in faces for i in f})
    index = {old: new for new, old in enumerate(used)}
    raw(c, [verts[i] for i in used], [tuple(index[i] for i in f) for f in faces], mat,
        lambda p: ((p.x - box[0]) / (box[1] - box[0]), (p.y - box[2]) / (box[3] - box[2])), smooth=True)
    return c


def valley_ground():
    return grid_mesh("valley_ground", NEAR, 0.5, "valley_near", in_view)


def valley_far():
    x0, x1, y0, y1 = NEAR
    inside = lambda x, y: x0 + 1.5 < x < x1 - 1.5 and y < y1 - 1.5
    return grid_mesh("valley_far", FAR, 2.0, "valley_far", lambda x, y: in_view(x, y, 0.15) and not inside(x, y), drop=0.05)


def valley_water():
    """Ribbon in the bed of the stream. U across, V along it in metres / 4: the shader lets it flow towards the camera."""
    c = prop("valley_water")
    ys = np.linspace(-14, 96, 111)
    verts, uvs = [], {}
    for y in ys:
        for s in (-1, 1):
            p = V((float(stream_x(y)) + s * 1.5 * float(stream_width(y)), float(y), WATER))
            uvs[tuple(round(q, 3) for q in p)] = ((s + 1) / 2, y / 4)
            verts.append(p)
    faces = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(ys) - 1)]
    raw(c, verts, faces, "valley_water", lambda p: uvs[tuple(round(q, 3) for q in p)], smooth=True)
    return c


def valley_sky():
    c = prop("valley_sky")
    columns, rows = 40, 20
    verts, faces, uvs = [], [], []
    for j in range(rows + 1):
        for i in range(columns + 1):
            az, el = (i / columns * 2 - 1) * SKY["az"], SKY["low"] + j / rows * (SKY["high"] - SKY["low"])
            verts.append(V((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el))) * SKY["radius"] + CAMERA)
    for j in range(rows):
        for i in range(columns):
            a = j * (columns + 1) + i
            faces.append((a, a + columns + 1, a + columns + 2, a + 1))
            uvs.append([(i / columns, j / rows), (i / columns, (j + 1) / rows), ((i + 1) / columns, (j + 1) / rows), ((i + 1) / columns, j / rows)])
    c._add(face_camera(c._mesh(verts, faces, "sky", uvs)), 0)
    columns, rows = 150, 14
    for k in range(len(RANGES)):
        u, v = np.meshgrid(np.linspace(0, 1, columns + 1), np.linspace(0, 1, rows + 1))
        x, y, z = range_shape(k, u, v)
        verts = [V(p) for p in zip(x.ravel(), y.ravel(), z.ravel())]
        faces, uvs = [], []
        for j in range(rows):
            for i in range(columns):
                a = j * (columns + 1) + i
                faces.append((a, a + 1, a + columns + 2, a + columns + 1))
                uvs.append([((i + s) / columns, (k + 0.01 + 0.98 * (j + t) / rows) / len(RANGES)) for s, t in ((0, 0), (1, 0), (1, 1), (0, 1))])
        c._add(face_camera(c._mesh(verts, faces, "ranges", uvs)), 0)
    return c


def face_camera(obj):
    """Flips an open sheet so that its front looks at the camera."""
    seen = sum(1 if p.normal.dot(CAMERA - p.center) > 0 else -1 for p in obj.data.polygons)
    if seen < 0:
        obj.data.flip_normals()
    return obj


# ---------------------------------------------------------------- plants

def blob(c, center, size, mat, rng, detail=2, outline=0.03):
    """Lumpy cushion of leaves."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=detail, radius=1)
    obj = bpy.context.object
    off = V((rng.random() * 9, rng.random() * 9, rng.random() * 9))
    co = np.array([v.co for v in obj.data.vertices])
    lumps = noise(co + np.array(off), (1.9, 1.9, 1.9), 3)
    obj.data.vertices.foreach_set("co", (co * (0.78 + 0.46 * lumps)[:, None]).ravel())
    obj.data.transform(Matrix.Translation(center) @ Matrix.Rotation(rng.uniform(0, 6), 4, "Z") @ Matrix.Diagonal((*size, 1)))
    return c._finish(obj, mat, outline, smooth=False)


def oak(c, x, y, size, rng, leaves, detail=2, outline=0.03, lean=0.0):
    """Broad old tree with a crooked trunk, a few boughs and cushions of leaves."""
    base = at(x, y, -0.15)
    crown = base + V((lean, 0, 2.6 * size))
    c.tube([base, base + V((lean * 0.2 - 0.12 * size, 0, 0.9 * size)), crown], [0.42 * size, 0.27 * size, 0.2 * size], "bark", sides=8, outline=outline, wobble=0.08, smooth=2)
    for k in range(4):
        a = k * 1.57 + rng.uniform(-0.4, 0.4)
        d = V((math.cos(a), math.sin(a), 0))
        c.tube([base, base + d * 0.55 * size + V((0, 0, -0.02))], [0.24 * size, 0.05 * size], "bark", sides=6, outline=outline * 0.7)
        c.tube([crown - UP * 0.7 * size, crown + d * 0.8 * size + UP * 0.35 * size], [0.13 * size, 0.07 * size], "bark", sides=6, outline=outline * 0.6)
    cushions = [(0, 0, 1.25, 1.35)] + [(math.cos(a) * 1.15, math.sin(a) * 1.0, 0.55 + 0.25 * (i % 2), 1.0) for i, a in enumerate(np.arange(6) * 1.047 + 0.3)]
    for i, (dx, dy, dz, r) in enumerate(cushions):
        r *= size * rng.uniform(0.9, 1.12)
        blob(c, crown + V((dx * size, dy * size, dz * size)), (r * 1.08, r, r * 0.78), leaves[i % len(leaves)], rng, detail, outline)


def poplar(c, x, y, size, rng, mat):
    base = at(x, y, -0.2)
    c.tube([base, base + UP * 0.8 * size], 0.12 * size, "bark", sides=5, outline=0)
    c.tube([base + UP * h * size for h in (0.5, 1.1, 2.2, 3.4, 4.6)], [0.1 * size, 0.55 * size, 0.66 * size, 0.42 * size, 0.0], mat, sides=7, outline=0, wobble=0.14)


def valley_trees():
    c, rng = prop("valley_trees"), random.Random(31)
    green, gold = ["leaf_green", "leaf_green", "leaf_lime"], ["leaf_gold", "leaf_amber", "leaf_gold"]
    # Frame on the right, a calm group on the left behind the buttons, a few round the meadow.
    for x, y, size, leaves, lean in ((15.4, 6.5, 2.15, gold, -1.1), (-17.5, 13.0, 1.7, green, 0.5), (-21.5, 20.5, 1.9, green, 0.2), (-14.5, 25.0, 1.5, gold, 0.0),
                                     (22.0, 20.0, 1.9, green, -0.4), (9.4, 27.5, 1.35, green, 0.2), (-3.4, 27.0, 1.25, gold, -0.2)):
        oak(c, x, y, size, rng, leaves, 2, 0.035, lean)
    for x, y, s in ((13.2, 2.4, 0.8), (17.2, 11.5, 1.0), (-12.8, 9.0, 0.75), (-15.6, 4.2, 0.9), (4.4, 21.5, 0.8), (-5.0, 19.8, 0.7), (13.8, 18.6, 0.9), (-3.0, 11.6, 0.55)):
        p = at(x, y)
        for k in range(3):  # Bushes.
            a = k * 2.2 + x
            blob(c, p + V((math.cos(a) * 0.5 * s, math.sin(a) * 0.4 * s, 0.35 * s)), (0.75 * s, 0.65 * s, 0.6 * s), rng.choice(["leaf_green", "leaf_lime"]), rng, 1, 0.022)
    return c


def valley_woods():
    """Woods on the slopes. Far away: no ink lines, few faces, colours already in the haze."""
    c, rng = prop("valley_woods"), random.Random(33)
    placed = 0
    while placed < 150:
        y = rng.uniform(31, 94)
        x = rng.uniform(-1, 1) * (y + 13) * 0.95
        if not in_view(x, y) or abs(x - float(stream_x(y))) < 5 or math.hypot(x - HILL[0], y - HILL[1]) < 10:
            continue
        if float(fbm(np.array([x]), np.array([y]), 0.05, 2, 71)[0]) < 0.44 + 0.1 * (abs(x - y * 0.1) < 9):
            continue
        tone = "mid" if y < 52 else "far"
        size = rng.uniform(1.0, 1.6)
        if rng.random() < 0.3:
            poplar(c, x, y, size * 1.25, rng, "wood_dark_" + tone)
        else:
            p = at(x, y)
            c.tube([p - UP * 0.2, p + UP * 1.2 * size], 0.2 * size, "bark", sides=5, outline=0)
            mat = rng.choice(["wood_green_", "wood_green_", "wood_dark_", "wood_gold_"]) + tone
            blob(c, p + UP * 2.0 * size, (1.5 * size, 1.4 * size, 1.25 * size), mat, rng, 1, 0)
            blob(c, p + V((rng.uniform(-0.9, 0.9), -0.3, 1.5)) * size, (0.95 * size, 0.9 * size, 0.8 * size), mat, rng, 1, 0)
        placed += 1
    return c


def grassy(x, y):
    """How well grass grows here, 0..1."""
    x, y = np.array([float(x)]), np.array([float(y)])
    bare = float(step(0.95, 0.45, paths(x, y))[0])
    wet = float(step(1.75, 1.35, np.abs(x - stream_x(y)) / stream_width(y))[0])
    return (1 - bare) * (1 - wet)


def valley_grass():
    """Blades like the arena's: vertex colour R = height along the blade, G = phase of the tuft, B = brightness."""
    rng = random.Random(21)
    verts, faces, colors = [], [], []
    tufts = 0
    while tufts < 5600:
        d = 5.6 + 32.6 * rng.random() ** 1.5
        x, y = rng.uniform(-0.92, 0.92) * d, CAMERA.y + d
        if y > 26 or not NEAR[0] < x < NEAR[1] or rng.random() > grassy(x, y):
            continue
        spot_ = at(x, y, -0.02)
        phase, far = rng.random(), min(1.0, (d - 7) / 28)
        lush = 1.35 if float(fbm(np.array([x]), np.array([y]), 0.3, 2, 91)[0]) > 0.55 else 1.0
        if math.hypot((x - 4.8) * 0.9, y - 6) < 7.6:
            lush *= 0.62        # The fighters' feet stay visible.
        for _ in range(rng.randint(4, 7)):
            base = spot_ + V((rng.gauss(0, 0.13), rng.gauss(0, 0.1), 0))
            h = rng.uniform(0.26, 0.52) * lush * (1 + 0.25 * far)
            w = rng.uniform(0.026, 0.042) * (1 + 1.5 * far)
            a = rng.uniform(0, 2 * PI)
            side = V((math.cos(a), math.sin(a) * 0.35, 0)) * w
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
        tufts += 1
    mesh = bpy.data.meshes.new("valley_grass")
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    layer = mesh.color_attributes.new("Sway", "BYTE_COLOR", "POINT")
    layer.data.foreach_set("color", np.array(colors, np.float32).ravel())
    mesh.materials.append(bpy.data.materials[material("valley_grass", "8FAE3E", texture=None)])
    obj = bpy.data.objects.new("valley_grass", mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def flower(c, p, h, petal, heart, size=1.0):
    top = p + UP * h
    c.tube([p, top], 0.011, "leaf", sides=3, outline=0)
    for q in range(5):
        a = 2 * PI * q / 5 + p.x
        d, s = V((math.cos(a), math.sin(a), 0)), V((-math.sin(a), math.cos(a), 0))
        k = 0.075 * size
        c._finish(c._mesh([top, top + d * k * 0.7 + s * k * 0.45 + UP * 0.015, top + d * k * 1.25, top + d * k * 0.7 - s * k * 0.45 + UP * 0.015, top - UP * 0.02], [(0, 1, 2, 3), (4, 3, 2, 1)], petal), petal, 0, smooth=False)
    c.ellipsoid(top + UP * 0.015, (0.026 * size, 0.026 * size, 0.02 * size), heart, outline=0, segments=6)


def valley_flowers():
    c, rng = prop("valley_flowers"), random.Random(41)
    kinds = [("petal_white", "gold"), ("petal_yellow", "soil"), ("petal_blue", "petal_yellow"), ("petal_pink", "gold")]
    for _ in range(46):  # In drifts, not one by one.
        d = 7.5 + 17 * rng.random() ** 1.3
        x, y = rng.uniform(-0.85, 0.85) * d, CAMERA.y + d
        kind = rng.choice(kinds)
        for _ in range(rng.randint(3, 7)):
            fx, fy = x + rng.gauss(0, 0.55), y + rng.gauss(0, 0.5)
            if grassy(fx, fy) > 0.8:
                flower(c, at(fx, fy, -0.02), rng.uniform(0.3, 0.52), *kind, size=rng.uniform(1.0, 1.5))
    return c


# ---------------------------------------------------------------- what people and elves left behind

def valley_ruins():
    c, rng = prop("valley_ruins"), random.Random(51)
    stones = ["stone", "stone_light", "stone_dark", "stone"]
    # Broken watchtower: a vantage point for the sniper. Its floor is at TOWER_FLOOR above the knoll.
    tx, ty = TOWER
    foot = height(tx, ty) - 0.35
    r, rows = 1.75, 9
    for row in range(rows):
        z, count = foot + 0.21 + row * 0.42, 13
        for i in range(count):
            a = 2 * PI * (i + 0.5 * (row % 2)) / count
            back = math.sin(a) > 0.1
            if row >= rows - 2 and (math.sin(a) < 0.35 or (row == rows - 1 and i % 3 == 0)):     # Open towards the battle.
                continue
            if row >= rows - 1 and not back:
                continue
            k = r * (1.10 - 0.022 * row)
            c.box((tx + math.cos(a) * k, ty + math.sin(a) * k, z), (0.5, 2 * PI * k / count * 0.95, 0.405), rng.choice(stones),
                  rotation=(rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), a + rng.uniform(-0.04, 0.04)), outline=0.016, bevel=0.05)
    floor = foot + (rows - 2) * 0.42
    c.tube([(tx, ty, foot), (tx, ty, floor - 0.03), (tx, ty, floor)], [1.55, 1.5, 1.45], "stone_dark", sides=18, outline=0)
    for a, z in ((rad(-62), 1.9), (rad(-118), 1.2)):    # Arrow slits.
        d = V((math.cos(a), math.sin(a), 0))
        c.box(V((tx, ty, foot + z)) + d * 2.13, (0.09, 0.17, 0.72), "window_dark", rotation=(0, 0, a), outline=0.012)
    for i in range(9):  # Fallen stones and moss at the foot.
        a = rng.uniform(-PI, 0.4)
        x, y = tx + math.cos(a) * rng.uniform(2.3, 3.4), ty + math.sin(a) * rng.uniform(2.2, 3.2)
        s = rng.uniform(0.2, 0.42)
        rock(c, at(x, y, s * 0.3), (s, s * 0.9, s * 0.7), rng.choice(stones), rng, moss=i % 2 == 0)
    for a, z, s in ((rad(-100), 3.0, 0.5), (rad(-35), 2.4, 0.42), (rad(200), 2.9, 0.45), (rad(-75), 0.5, 0.6)):
        d = V((math.cos(a), math.sin(a), 0))
        c.ellipsoid(V((tx, ty, foot + z)) + d * 2.0, (s, s * 0.7, s * 0.42), "moss", outline=0.014, segments=10)
    for a0 in (rad(-140), rad(-48)):  # Ivy.
        for i in range(16):
            a = a0 + 0.22 * math.sin(i * 1.1)
            d = V((math.cos(a), math.sin(a), 0))
            c.ellipsoid(V((tx, ty, foot + 0.3 + i * 0.19)) + d * (2.17 - i * 0.012), (0.17, 0.17, 0.05), "leaf" if i % 3 else "leaf_light", facing=d, outline=0.009, segments=7)

    # Elven arch: two slender pillars, a pointed arch with a star, half of it overgrown.
    ax, ay, w, h = 7.9, 17.0, 1.9, 3.3     # a gate on the way to the round door
    base = min(height(ax - w, ay), height(ax + w, ay)) - 0.15
    turn = Matrix.Translation((ax, ay, base)) @ Matrix.Rotation(rad(-14), 4, "Z")
    spot_ = lambda x, y, z: turn @ V((x, y, z))
    for s in (-1, 1):
        c.box(spot_(s * w, 0, 0.18), (0.95, 0.85, 0.42), "marble_dark", rotation=(0, 0, rad(-14)), outline=0.018, bevel=0.06)
        c.tube([spot_(s * w, 0, z) for z in (0.36, 0.46, 0.55, h - 0.25, h - 0.12, h)], [0.36, 0.36, 0.23, 0.2, 0.32, 0.34], "marble", sides=10, outline=0.018)
        for k in range(7):
            z = 0.7 + k * 0.36
            c.ring(spot_(s * w, 0, z), 0.225, 0.02, "marble_dark", facing=UP, steps=10, sides=4)
        inner, outer = [], []
        for i in range(9):  # Pointed: each half is part of a circle round the other foot.
            a = rad(60) * i / 8
            inner.append((s * (w - (1 - math.cos(a)) * 2 * w), h + math.sin(a) * 2 * w * 0.9))
        path = [spot_(x, 0, z) for x, z in inner]
        c.tube(path, [0.27 - 0.008 * i for i in range(9)], "marble", sides=8, outline=0.018)
        c.tube([p + (turn.to_3x3() @ V((0, -0.22, 0.1))) for p in path], 0.05, "marble_dark", sides=5, outline=0.01)
    top = spot_(0, -0.02, h + math.sin(rad(60)) * 2 * w * 0.9)
    c.plate(star(8, 0.42, 0.17), top + V((0, -0.3, 0.02)), V((0.24, -0.97, 0)), "star_silver", thickness=0.05, outline=0.016)
    for i in range(20):
        a = rad(60) * rng.random()
        s = rng.choice([1, 1, -1])
        p = spot_(s * (w - (1 - math.cos(a)) * 2 * w), rng.uniform(-0.2, 0.2), h + math.sin(a) * 2 * w * 0.9 + 0.24)
        c.ellipsoid(p, (rng.uniform(0.18, 0.36), 0.24, 0.16), rng.choice(["moss", "leaf", "leaf_light"]), outline=0.012, segments=8)
    for s, z0 in ((1, 0.3), (-1, 0.3)):
        for i in range(12):
            a = i * 1.1 + s
            c.ellipsoid(spot_(s * w + 0.27 * math.cos(a), 0.27 * math.sin(a), z0 + i * (0.24 if s > 0 else 0.1)), (0.16, 0.12, 0.12), rng.choice(["leaf", "moss"]), outline=0.01, segments=7)

    # Boulder for the wizard, some rocks in the grass and along the stream.
    for x, y, s, flat in ((-0.6, 8.6, 1.5, 0.52), (0.8, 9.3, 0.8, 0.5), (-1.9, 8.0, 0.7, 0.55), (12.4, 5.6, 1.0, 0.6), (11.4, 13.6, 1.2, 0.6), (-10.5, 3.0, 0.8, 0.6), (-4.6, 1.2, 0.7, 0.6),
                          (3.0, -1.6, 0.5, 0.6), (9.6, -0.6, 0.6, 0.6), (-6.2, 6.4, 0.55, 0.6), (-11.4, 7.7, 0.6, 0.6), (-5.4, 11.2, 0.6, 0.6)):
        rock(c, at(x, y, s * flat * 0.35), (s, s * 0.85, s * flat), rng.choice(["stone", "stone_light"]), rng, moss=x not in (-0.6,))
    # Splintered shields, spears and arrows of earlier battles.
    for x, y, tilt, turn_ in ((3.6, 1.2, 0.5, 0.3), (5.2, 9.8, -0.4, 1.0), (9.2, 3.6, 0.35, -0.5), (6.6, 12.6, -0.3, 0.4), (-2.0, 4.4, 0.25, 0.2)):
        p = at(x, y, -0.1)
        way = V((math.sin(tilt) * math.cos(turn_), math.sin(tilt) * math.sin(turn_), math.cos(tilt)))
        c.tube([p, p + way * 1.1], 0.02, "bark", sides=6, outline=0.009)
        for s in (-1, 1):
            c.plate([(0, 0), (0.09, 0.05), (0.09, 0.3), (0, 0.24)] if s > 0 else [(0, 0.24), (-0.09, 0.3), (-0.09, 0.05), (0, 0)], p + way * 0.8, FRONT, "banner_red", thickness=0.006, outline=0.006, spin=-math.sin(tilt) * math.cos(turn_))
    return c


def valley_bridge():
    """Small stone bridge over the stream, and the hill with the round door."""
    c, rng = prop("valley_bridge"), random.Random(61)
    y = 21.0
    x = float(stream_x(y))
    n, half = 13, 3.4
    level = max(height(x - half, y), height(x + half, y))
    curve = lambda t: level + 0.12 + 0.95 * (1 - t * t)
    for i in range(n):
        t = (i + 0.5) / n * 2 - 1
        for s in (-1, 1):
            c.box((x + t * half, y + s * 1.05, curve(t) + 0.28), (half * 2 / n * 0.96, 0.3, 0.42), rng.choice(["stone", "stone_light"]), rotation=(0, math.atan(1.9 * t / half) , 0), outline=0.02, bevel=0.05)
        c.box((x + t * half, y, curve(t)), (half * 2 / n * 1.02, 2.2, 0.26), "stone_dark", rotation=(0, math.atan(1.9 * t / half), 0), outline=0.014)
    for i in range(15):  # Arch stones on the camera's side.
        a = PI * (i + 0.5) / 15
        c.box((x + math.cos(a) * 1.75, y - 1.12, level - 0.65 + math.sin(a) * 1.3), (0.38, 0.34, 0.36), rng.choice(["stone", "stone_light", "stone_dark"]), rotation=(0, -a, 0), outline=0.016, bevel=0.04)
    for s in (-1, 1):
        for i in range(3):
            c.box((x + s * (2.5 + i * 0.1), y - 1.02, level - 0.75 + i * 0.42), (1.3 - i * 0.3, 0.32, 0.4), rng.choice(["stone", "stone_dark"]), outline=0.016, bevel=0.05)

    hx, hy = HILL
    dy = hy - 4.2
    p = at(hx, dy)
    face = p + V((0, 0, 1.55))
    for r, depth, mat in ((1.95, 0.55, "stone_light"), (1.62, 0.62, "door_green")):
        c.tube([face + V((0, 0.8, 0)), face - V((0, depth, 0))], r, mat, sides=24, outline=0.03)
    for k in (-0.8, 0, 0.8):
        c.box(face + V((k, -0.64, 0)), (0.05, 0.05, 2 * math.sqrt(1.62 ** 2 - k * k) - 0.2), "window_dark", outline=0)
    c.ellipsoid(face + V((0, -0.7, 0)), (0.16, 0.12, 0.16), "gold", outline=0.015, segments=10)
    for s in (-1, 1):
        q = at(hx + s * 4.0, dy + 0.9) + UP * 1.5
        c.tube([q + V((0, 0.8, 0)), q - V((0, 0.35, 0))], 0.82, "stone_light", sides=18, outline=0.025)
        c.tube([q, q - V((0, 0.4, 0))], 0.62, "window_warm", sides=18, outline=0)
        c.box(q - V((0, 0.42, 0)), (1.24, 0.06, 0.08), "bark", outline=0)
        c.box(q - V((0, 0.42, 0)), (0.08, 0.06, 1.24), "bark", outline=0)
    chimney = at(hx + 2.6, hy + 2.4)
    c.box(chimney + UP * 0.6, (0.8, 0.8, 1.9), "stone", outline=0.025, bevel=0.06)
    c.box(chimney + UP * 1.62, (1.0, 1.0, 0.25), "stone_dark", outline=0.02, bevel=0.04)
    for i in range(12):  # Garden fence.
        fx = hx - 6.2 + i * 1.12
        if abs(fx - hx) < 1.2:
            continue
        q = at(fx, dy - 3.6 + 0.35 * math.sin(i))
        c.box(q + UP * 0.38, (0.13, 0.12, 1.0), "bark_light", outline=0.014)
    for a, b in ((-6.2, -1.4), (1.4, 6.1)):
        for lift in (0.35, 0.65):
            steps = 6
            c.tube([at(hx + a + (b - a) * k / steps, dy - 3.6, lift) for k in range(steps + 1)], 0.05, "bark_light", sides=5, outline=0.012)
    return c


def stone_king(c, x, y, size, side):
    """A potato king of old, hewn from the rock, one hand raised against whoever comes up the river."""
    b = V((x, y, height(x, y) - 1.0))
    s = size
    pale, dark = "king_light", "king_dark"
    for i, (w, h) in enumerate(((3.4, 1.6), (2.9, 1.0), (2.4, 0.7))):
        z = sum((1.6, 1.0, 0.7)[:i])
        c.box(b + V((0, 0, z + h / 2)) * s, (w * s, w * 0.9 * s, h * s), dark if i % 2 else pale, outline=0, bevel=0.12 * s)
    body = b + V((0, 0, 3.3 + 1.75)) * s
    c.tube([b + V((0, 0.1, 3.2)) * s, b + V((0, 0.1, 4.0)) * s, b + V((0, 0, 5.0)) * s], [1.75 * s, 1.55 * s, 1.35 * s], dark, sides=12, outline=0)     # robe
    c.ellipsoid(body, (1.42 * s, 1.25 * s, 1.5 * s), pale, outline=0, segments=16)
    for k in (-1, 1):
        c.ellipsoid(body + V((k * 0.55, -1.05, 0.35)) * s, (0.4 * s, 0.22 * s, 0.42 * s), dark, outline=0, segments=12)
        c.ellipsoid(body + V((k * 0.55, -1.2, 0.33)) * s, (0.2 * s, 0.12 * s, 0.22 * s), pale, outline=0, segments=8)
    c.tube([body + V((0, -1.05, -0.25)) * s, body + V((0, -1.2, -1.0)) * s, body + V((0, -0.95, -2.0)) * s], [0.75 * s, 0.6 * s, 0.05 * s], pale, sides=8, outline=0)      # beard
    crown = body + V((0, 0, 1.1)) * s
    c.tube([crown, crown + UP * 0.5 * s], [1.05 * s, 1.15 * s], dark, sides=14, outline=0)
    for k in range(7):
        a = 2 * PI * k / 7 - PI / 2
        q = crown + V((math.cos(a) * 1.08, math.sin(a) * 1.0, 0.45)) * s
        c.tube([q, q + UP * 0.7 * s], [0.26 * s, 0.0], pale, sides=5, outline=0)
    # The raised arm on the river's side, the other one rests on a sword.
    shoulder = body + V((side * 1.2, -0.3, 0.2)) * s
    hand = shoulder + V((side * 0.75, -1.1, 1.5)) * s
    c.tube([shoulder, shoulder.lerp(hand, 0.5) + V((side * 0.35, 0, -0.1)) * s, hand], [0.42 * s, 0.36 * s, 0.3 * s], pale, sides=8, outline=0, smooth=2)
    c.box(hand + V((0, -0.05, 0.45)) * s, (0.62 * s, 0.24 * s, 0.85 * s), pale, outline=0, bevel=0.08 * s)
    grip = body + V((-side * 0.9, -1.55, -0.3)) * s
    c.tube([body + V((-side * 1.25, -0.3, 0.0)) * s, grip], [0.4 * s, 0.32 * s], pale, sides=8, outline=0)
    c.box(grip + V((0, 0, -1.75)) * s, (0.32 * s, 0.14 * s, 3.2 * s), dark, outline=0)
    c.box(grip + V((0, 0, 0.0)) * s, (1.1 * s, 0.2 * s, 0.2 * s), dark, outline=0)


def valley_kings():
    c = prop("valley_kings")
    y = 78.0
    x = float(stream_x(y))
    for side in (-1, 1):
        stone_king(c, x + side * 9.5, y, 1.75, -side)
    return c


def paint_all():
    paint("valley_near", 2048, 1536, lambda x, y: ground_colors(x, y, NEAR, True))
    paint("valley_far", 2048, 1024, lambda x, y: ground_colors(x, y, FAR, False))
    paint("sky", 2048, 1024, sky_colors)
    ranges_texture()


def materials_for_valley():
    common_materials()
    material("valley_near", texture="valley_near")
    material("valley_far", texture="valley_far")
    material("valley_water", "4F8E9C", texture=None)
    material("sky", texture="sky", unlit=True)
    material("ranges", texture="ranges", unlit=True)
    material("bark", "6A4A34")
    material("bark_light", "9A7650")
    material("leaf_green", "5F8F38")
    material("leaf_lime", "8DB146")
    material("leaf_gold", "DDA63A")
    material("leaf_amber", "C77F30")
    for tone, t in (("mid", 0.40), ("far", 0.68)):
        for name, color in (("green", "64873F"), ("dark", "3F6237"), ("gold", "C79A3E")):
            hue = rgb(color) * (1 - t) + rgb("D9C49E") * t
            material(f"wood_{name}_{tone}", "%02X%02X%02X" % tuple(int(q * 255) for q in hue))
    material("king_light", "DDD5C6")
    material("king_dark", "B4AFA8")
    material("marble", "DDD8C6")
    material("marble_dark", "B3AE9E")
    material("star_silver", "E9EEF2")
    material("window_dark", "2E2A28", texture=None)
    material("window_warm", "FFC45A", texture=None, glow=1.4)
    material("door_green", "3F7A3C", texture="wood")
    material("banner_red", "B23A2E")
    material("petal_white", "FFF8EA")
    material("petal_yellow", "F6CB45")
    material("petal_pink", "EE8FA6")
    material("petal_blue", "7C9FE0")


ALL = [valley_ground, valley_far, valley_water, valley_sky, valley_trees, valley_woods, valley_grass, valley_flowers, valley_ruins, valley_bridge, valley_kings]
SOFT = {"valley_near", "valley_far", "king_light", "king_dark"}     # soft light instead of the board's toon bands


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    setup(os.path.join(out, "Textures"))
    wood_texture()
    paint_all()
    materials_for_valley()
    total = 0
    for build in ALL:
        if wanted and build.__name__ not in wanted:
            continue
        obj = build()
        obj = obj.finish() if isinstance(obj, Character) else obj
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        total += tris
        print("BUILT", obj.name, "tris", tris, "materials", len(obj.data.materials))
    print("BUILT total", total)
    for name in SOFT | {n for n in kit.materials if n.startswith("wood_") and n.endswith(("_mid", "_far"))}:
        kit.materials[name]["lit"] = True
    write_materials(os.path.join(out, "materials.json"))
    place = os.environ.get("POTATO_PREVIEW", HERE)
    render(os.path.join(place, "preview_valley.png"), tuple(CAMERA), (0, 0, 2.7), lens=27.8)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(place, "valley.blend"))


if __name__ == "__main__":
    main()
