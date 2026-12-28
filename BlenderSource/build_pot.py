"""Builds the clay pot that a potato hatches from: whole pot, its shards, crack stages, soil, sprout, crumbs, and the
stump it stands on.

Run:  Blender -b --factory-startup -P BlenderSource/build_pot.py
Writes Assets/Art/Pot (FBX, textures, materials.json), saksi.blend and preview_pot.png. Always run it whole.

Unity import: scale 1, no rig, materials remapped by name. The menu "Mashed! > 13. Saksı Sahnesini Bağla" does it.
Axes: as in build_world.py. The decorated side looks towards -Y here and gets a 180 degree turn around Y in the scene.
Pivots: pot and stump at the bottom centre; every shard, clod and chip in its own middle, so that it can spin; the
sprout where it leaves the soil.

pot.fbx     pot_body (whole, with ink line), pot_soil, pot_sprout, pot_runes (the letters alone, to make them shine),
            crack_1..3 (each a complete picture of its stage, show one at a time), shard_00.. (the same pot in pieces)
pot_bits.fbx   clod_0.., chip_0.., leaf_0..: what flies around
pot_heap.fbx   the soil that is left when the pot is gone
pot_stump.fbx  the stand, its top at STUMP_TOP
"""
import heapq
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from potato_kit import *  # noqa: E402,F403
import ink_kit  # noqa: E402
import potato_kit as kit  # noqa: E402
from build_pub import export_parts  # noqa: E402
from build_world import PI, V, candle, export, field, pixels, prop, rad, render, rock  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Pot")
COLUMNS = 48
STUMP_TOP = 0.8         # Must match PotArt.cs.

# Radius and height from the middle of the bottom, up the outside to the lip, then down the inside.
OUTSIDE = [(0, 0), (0.2, 0), (0.4, 0), (0.435, 0.035), (0.45, 0.09), (0.52, 0.19), (0.6, 0.32), (0.66, 0.45), (0.69, 0.56),
           (0.72, 0.58), (0.724, 0.61), (0.717, 0.64), (0.688, 0.655), (0.692, 0.72), (0.688, 0.8), (0.676, 0.865),
           (0.7, 0.88), (0.702, 0.91), (0.69, 0.94), (0.65, 0.955), (0.615, 1.03), (0.592, 1.1), (0.592, 1.13),
           (0.67, 1.145), (0.715, 1.175), (0.725, 1.25), (0.715, 1.325), (0.68, 1.365), (0.62, 1.372)]
INSIDE = [(0.58, 1.34), (0.56, 1.27), (0.525, 1.13), (0.55, 1.0), (0.6, 0.85), (0.61, 0.68), (0.59, 0.5), (0.53, 0.34),
          (0.43, 0.18), (0.36, 0.09), (0.18, 0.08), (0, 0.08)]
BAND = (0.655, 0.865)   # the letters are between these heights
LENGTH = np.concatenate([[0], np.cumsum([math.dist(a, b) for a, b in zip(OUTSIDE, OUTSIDE[1:])])])

# Letters of straight cuts, as one would carve them. Lines in a cell from (0, 0) to (1, 1).
RUNES = [
    [(0.3, 0, 0.3, 1), (0.3, 1, 0.8, 0.75), (0.3, 0.6, 0.8, 0.35)],
    [(0.5, 0, 0.5, 1), (0.1, 0.65, 0.5, 1), (0.9, 0.65, 0.5, 1)],
    [(0.2, 0, 0.2, 1), (0.8, 0, 0.8, 1), (0.2, 0.7, 0.8, 0.3)],
    [(0.3, 0, 0.3, 1), (0.3, 1, 0.8, 0.75), (0.8, 0.75, 0.3, 0.5), (0.3, 0.5, 0.8, 0)],
    [(0.5, 0, 0.5, 1), (0.15, 0.3, 0.85, 0.7)],
    [(0.15, 0, 0.85, 1), (0.15, 1, 0.85, 0)],
    [(0.35, 0, 0.35, 1), (0.35, 0.75, 0.8, 0.5), (0.8, 0.5, 0.35, 0.25)],
    [(0.2, 0, 0.5, 0.5), (0.5, 0.5, 0.2, 1), (0.8, 0, 0.5, 0.5), (0.5, 0.5, 0.8, 1)],
    [(0.5, 0, 0.5, 1), (0.15, 1, 0.5, 0.65), (0.85, 1, 0.5, 0.65), (0.15, 0, 0.5, 0.35), (0.85, 0, 0.5, 0.35)],
    [(0.2, 0, 0.2, 1), (0.2, 1, 0.8, 0.7), (0.8, 0.7, 0.8, 0)],
    [(0.5, 0, 0.5, 1), (0.5, 1, 0.9, 0.72), (0.5, 0.5, 0.1, 0.22)],
]
CELLS = 18


def wonky(p):
    """Thrown by hand: nothing about the pot is quite round."""
    k = 1 + 0.05 * (float(noise(np.array([[p.x * 1.6, p.y * 1.6, p.z * 1.3]]), (1, 1, 1), 21)[0]) - 0.5)
    return V((p.x * k + 0.014 * math.sin(p.z * 2.4), p.y * k, p.z + 0.012 * p.x * p.z))


# ---------------------------------------------------------------- textures

def rune_distance(u, z):
    """Distance to the nearest cut of the letters, in units on the pot's surface."""
    height, middle = 0.142, sum(BAND) / 2
    cell = np.floor(u * CELLS)
    x = (u * CELLS - cell - 0.5) * 2 * PI * 0.69 / CELLS + 0.045
    y = z - middle + height / 2
    best = np.full(u.shape, 9.0)
    for i in range(CELLS):
        here = cell == i
        if i % 6 == 2:  # A small lozenge between two words.
            for a, b, c, d in ((0, 0.045, 0.034, 0), (0.034, 0, 0, -0.045), (0, -0.045, -0.034, 0), (-0.034, 0, 0, 0.045)):
                best = np.where(here, np.minimum(best, _segment(x - 0.045, z - middle, a, b, c, d)), best)
            continue
        for a, b, c, d in RUNES[(i * 5) % len(RUNES)]:
            best = np.where(here, np.minimum(best, _segment(x, y, a * 0.09, b * height, c * 0.09, d * height)), best)
    return best


def _segment(x, y, ax, ay, bx, by):
    dx, dy = bx - ax, by - ay
    t = np.clip(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1)
    return np.hypot(x - ax - t * dx, y - ay - t * dy)


def clay_texture():
    """Outside of the pot. U runs around it with the front in the middle, V along the profile."""
    u, v = pixels(2048, 1024)
    z = np.interp(v * LENGTH[-1], LENGTH, [p[1] for p in OUTSIDE])
    around = np.stack([np.cos(u * 2 * PI), np.sin(u * 2 * PI), z * 2.2], -1)
    turning = noise(around, (0.6, 0.6, 26), 3)              # grooves of the potter's wheel
    patches = noise(around, (2.4, 2.4, 1.6), 4)
    strokes = noise(np.stack([around[..., 0] + z, around[..., 1] - z, around[..., 2]], -1), (46, 46, 7), 6)
    color = mix(rgb("CE7146"), rgb("B25631"), np.clip(patches * 1.3 - 0.15, 0, 1))
    color = mix(color, rgb("8E4127"), step(0.5, -0.1, z) * 0.75)
    color = mix(color, rgb("E59668"), step(0.62, 0.85, turning) * 0.45)
    color = color * (0.86 + 0.26 * strokes)[..., None]
    # Lime stains that run down from the rim.
    run = noise(np.stack([around[..., 0], around[..., 1], np.zeros_like(z)], -1), (5, 5, 1), 8)
    stain = step(0.62, 0.74, run) * step(0.62 + 0.4 * run, 1.15, z) * step(1.2, 1.12, z)
    color = mix(color, rgb("EBC9A4"), stain * 0.38)
    # The band: dark glaze between two rings, with pale letters cut through it.
    low, high = BAND
    band = step(low + 0.004, low + 0.012, z) * step(high - 0.004, high - 0.012, z) * step(LENGTH[8] / LENGTH[-1], LENGTH[9] / LENGTH[-1], v)
    glaze = mix(rgb("2F4B4A"), rgb("22383B"), patches) * (0.84 + 0.3 * strokes)[..., None]
    color = mix(color, glaze, band * (0.8 + 0.2 * step(0.12, 0.25, noise(around, (17, 17, 17), 9))))
    cut = rune_distance(u, z + 0.004 * (strokes - 0.5))
    color = mix(color, rgb("152324"), band * step(0.021, 0.016, cut))
    color = mix(color, rgb("F0D9A6") * (0.88 + 0.2 * strokes)[..., None], band * step(0.0125, 0.009, cut))
    # Ink where the rings and the rim begin: a drawn line, not a shadow.
    for at in (0.575, 0.657, 0.866, 0.952, 1.138):
        color = mix(color, rgb("4A2116"), step(0.008, 0.004, np.abs(z + 0.004 * (patches - 0.5) - at)) * 0.7)
    save_texture("pot_clay", color)

    # The letters alone, for the glow. A strip as high as the band.
    u, v = pixels(2048, 128)
    cut = rune_distance(u, low + v * (high - low))
    alpha = np.maximum(step(0.0135, 0.008, cut), 0.42 * np.clip(1 - cut / 0.034, 0, 1) ** 2)
    effect("fx_runes", alpha)


def effect(name, alpha, color=None):
    """White picture with an alpha channel, for particles and sprites."""
    picture = np.ones(alpha.shape + (4,))
    if color is not None:
        picture[..., :3] = color[..., None]
    picture[..., 3] = np.clip(alpha, 0, 1)
    ink_kit.save_png(os.path.join(kit._texture_dir, name + ".png"), (picture[::-1] * 255 + 0.5).astype(np.uint8))


def effect_textures():
    x, y = pixels(512, 512)
    x, y = x * 2 - 1, y * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x) / (2 * PI) + 0.5
    # Fan of rays, long and short, broad and narrow, with a pencil's grain.
    rng = random.Random(12)
    rays = np.zeros_like(r)
    count = 22
    for i in range(count):
        middle, width = (i + rng.uniform(-0.25, 0.25)) / count, rng.uniform(0.006, 0.0135)
        reach, strong = rng.uniform(0.66, 1), rng.uniform(0.55, 1)
        off = np.abs((a - middle + 0.5) % 1 - 0.5)
        rays = np.maximum(rays, step(1.15, 0.8, off / width) * np.clip(1 - r / reach, 0, 1) ** 0.8 * strong)
    grain = noise(np.stack([a * 150, r * 3, np.zeros_like(r)], -1), (1, 1, 1), 5)
    effect("fx_rays", rays * (0.7 + 0.45 * grain) * step(0.02, 0.2, r))
    # One ray that shoots out of a crack: its foot at the bottom of the picture.
    x, y = pixels(128, 512)
    x = x * 2 - 1
    half = 0.1 + 0.8 * y
    effect("fx_beam", step(1, 0.45, np.abs(x) / half) * (1 - y) ** 1.3 * step(0, 0.03, y))
    # Column of light with threads running up in it.
    x, y = pixels(256, 512)
    x = x * 2 - 1
    threads = noise(np.stack([x * 9, y * 0.7, np.zeros_like(x)], -1), (1, 1, 1), 7)
    effect("fx_column", np.exp(-(x / 0.42) ** 2) * step(1, 0.86, np.abs(x)) * (0.62 + 0.55 * threads) * step(0, 0.05, y) * (1 - y) ** 0.55)
    # Darker towards the corners.
    x, y = pixels(256, 256)
    effect("fx_vignette", step(0.35, 1.05, np.hypot(x * 2 - 1, y * 2 - 1)), np.zeros_like(x))
    # A chip of clay and a crumb, cut out like stickers.
    x, y = pixels(128, 128)
    x, y = x * 2 - 1, y * 2 - 1
    d = np.maximum.reduce([0.95 * x - 0.3 * y - 0.5, -0.75 * x - 0.66 * y - 0.42, 0.1 * x + y - 0.52, -0.9 * x + 0.5 * y - 0.62])
    effect("fx_chip", step(0.02, -0.02, d), np.where(d > -0.12, 0.62, 1.0))


def wood_textures():
    """Top of the stump with its rings, and bark to wrap around it."""
    x, y = pixels(1024, 1024)
    x, y = (x * 2 - 1) * 1.3, (y * 2 - 1) * 1.3
    r, a = np.hypot(x + 0.07, y - 0.04), np.arctan2(y, x)
    bend = 0.1 * field(x + 3, y + 3, 1.6, 1.6, 2) + 0.02 * np.sin(a * 5)
    ring = (r + bend) * 15
    line = np.abs(ring % 1 - 0.5) * 2
    tone = noise(np.stack([np.floor(ring), np.zeros_like(r), np.zeros_like(r)], -1), (0.83, 1, 1), 5)
    grain = field(x, y, 26, 26, 6)
    color = mix(rgb("D9AE78"), rgb("BB8650"), tone) * (0.9 + 0.2 * grain)[..., None]
    color = mix(color, rgb("8A5A33"), step(0.72, 0.95, line) * 0.65)
    color = mix(color, rgb("9B6B42"), step(0.7, 1.12, r) * 0.55)
    for angle, reach in ((0.6, 1.0), (2.5, 0.8), (3.9, 1.05), (5.3, 0.65)):  # Where the wood split while it dried.
        off = np.abs((a - angle - 0.12 * np.sin(r * 9) + PI) % (2 * PI) - PI) * r
        color = mix(color, rgb("4B2C18"), step(0.014 * reach, 0.006 * reach, off) * step(0.12, 0.3, r) * step(reach + 0.1, reach, r))
    save_texture("stump_top", color)

    u, v = pixels(1024, 256)
    ridge = noise(np.stack([np.cos(u * 2 * PI) * 9, np.sin(u * 2 * PI) * 9, v * 1.8], -1), (1, 1, 1), 3)
    fine = noise(np.stack([np.cos(u * 2 * PI) * 38, np.sin(u * 2 * PI) * 38, v * 3], -1), (1, 1, 1), 4)
    t = np.clip(ridge * 0.7 + fine * 0.45, 0, 1)
    color = mix(rgb("4A3222"), rgb("83603F"), step(0.3, 0.75, t))
    color = mix(color, rgb("2A1A11"), step(0.36, 0.26, t) * 0.8)
    color = mix(color, rgb("A07C56"), step(0.78, 0.9, t) * 0.6)
    save_texture("stump_bark", color)


# ---------------------------------------------------------------- the pot

def lathe_solid():
    """The pot as one closed skin, triangles only. Faces know their side: 0 outside, 1 inside."""
    rows = OUTSIDE + INSIDE
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rings = []
    for r, z in rows:
        if r == 0:
            rings.append([bm.verts.new(wonky(V((0, 0, z))))])
            continue
        rings.append([bm.verts.new(wonky(V((math.sin(a) * r, -math.cos(a) * r, z))))
                      for a in ((i / COLUMNS - 0.5) * 2 * PI for i in range(COLUMNS))])
    for j, (low, high) in enumerate(zip(rings, rings[1:])):
        outside = j < len(OUTSIDE) - 1
        for i in range(COLUMNS):
            k = (i + 1) % COLUMNS
            corners = [(low, i, j), (low, k, j), (high, k, j + 1), (high, i, j + 1)]
            if len(low) == 1:
                corners = [(low, 0, j), corners[2], corners[3]]
            elif len(high) == 1:
                corners = [corners[0], corners[1], (high, 0, j + 1)]
            face = bm.faces.new([ring[n] for ring, n, _ in corners])
            face.material_index = 0 if outside else 1
            face.smooth = True
            for loop, (ring, n, row) in zip(face.loops, corners):
                if outside:
                    at = i + 0.5 if len(ring) == 1 else i + 1 if n == k else i
                    loop[uv].uv = (at / COLUMNS, LENGTH[row] / LENGTH[-1])
                else:
                    loop[uv].uv = (loop.vert.co.x * 1.6, (loop.vert.co.y + loop.vert.co.z) * 1.6)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.normal_update()
    return bm


def warp(p, seed=31):
    """Bends space a little, so that a straight cut becomes a ragged one."""
    q = np.array([[p.x, p.y, p.z]])
    coarse = [float(noise(q, (3.1, 3.1, 3.1), seed + i)[0]) - 0.5 for i in range(3)]
    fine = [float(noise(q, (9, 9, 9), seed + 5 + i)[0]) - 0.5 for i in range(3)]
    return V(coarse) * 0.17 + V(fine) * 0.045


def unwarp(q):
    p = q.copy()
    for _ in range(25):
        p = q - warp(p)
    return p


def seeds():
    """One point per shard: rows from the foot to the rim, unevenly spread."""
    rng = random.Random(5)
    out = []
    for count, r, z, shift in ((3, 0.4, 0.14, 0.5), (4, 0.62, 0.48, 0.1), (4, 0.66, 0.84, 0.62), (5, 0.66, 1.24, 0.2)):
        for i in range(count):
            a = 2 * PI * (i + shift + rng.uniform(-0.24, 0.24)) / count
            out.append(V((math.sin(a) * r, -math.cos(a) * r, z + rng.uniform(-0.08, 0.08))))
    return out


def cut_shards(whole):
    """Voronoi cells of the seeds. The cuts are planes in warped space, and the same for both neighbours: no gaps."""
    points = seeds()
    bent = whole.copy()
    for v in bent.verts:
        v.co += warp(v.co)
    points = [p + warp(p) for p in points]
    shards = []
    for i, p in enumerate(points):
        bm = bent.copy()
        uv = bm.loops.layers.uv.active
        for j, q in enumerate(points):
            if i == j or not bm.verts:
                continue
            cut = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7,
                                         plane_co=(p + q) / 2, plane_no=q - p, clear_outer=True)
            edges = [e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge) and e.is_valid and e.is_boundary]
            if edges:
                normal = (q - p).normalized()
                for face in bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges, normal=normal)["geom"]:
                    if isinstance(face, bmesh.types.BMFace):
                        face.material_index, face.smooth = 2, False
                        if face.normal.dot(normal) < 0:
                            face.normal_flip()
        for v in bm.verts:
            v.co = unwarp(v.co)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
        for face in bm.faces:
            if face.material_index == 2:
                for loop in face.loops:
                    c = loop.vert.co
                    loop[uv].uv = ((c.x - c.y) * 1.6, c.z * 1.6 + math.atan2(c.x, c.y))
        # The two sides of a broken edge must not be shaded as one.
        for edge in bm.edges:
            edge.smooth = len({f.material_index for f in edge.link_faces}) == 1
        open_edges = sum(1 for e in bm.edges if not e.is_manifold)
        print("SHARD", i, "faces", len(bm.faces), "open", open_edges)
        shards.append(bm)
    return shards


CLAY = ("pot_clay", "pot_inside", "pot_break")


def to_object(bm, name, mats, line=0.0):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    for mat in mats:
        mesh.materials.append(bpy.data.materials[mat])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if not line:
        return obj
    hull = kit._hull(obj, line)
    return joined([obj, hull], name)


def joined(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    objects[0].name = objects[0].data.name = name
    return objects[0]


def centred(obj, pivot=None):
    """Moves the origin into the middle of the mesh without moving the mesh."""
    if pivot is None:
        co = np.array([v.co for v in obj.data.vertices])
        pivot = V((co.min(0) + co.max(0)) / 2)
    obj.data.transform(Matrix.Translation(-V(pivot)))
    obj.location = V(pivot)
    return obj


# ---------------------------------------------------------------- cracks

class Surface:
    """The outside of the whole pot, to lay things on."""

    def __init__(self, bm):
        faces = [f for f in bm.faces if f.material_index == 0]
        self.tree = BVHTree.FromPolygons([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in faces])

    def at(self, p, lift=0.0):
        q, normal, _, _ = self.tree.find_nearest(p)
        return q + normal * lift, normal


def borders(shards):
    """Points and lines where two shards meet on the outside of the pot."""
    points, index, lines = [], {}, set()

    def number(co):
        key = tuple(round(c * 700) for c in co)
        for near in ((key[0] + x, key[1] + y, key[2] + z) for x in (0, -1, 1) for y in (0, -1, 1) for z in (0, -1, 1)):
            if near in index and (points[index[near]] - co).length < 2e-3:
                return index[near]
        index[key] = len(points)
        points.append(co.copy())
        return index[key]
    for bm in shards:
        for edge in bm.edges:
            if {f.material_index for f in edge.link_faces} == {0, 2}:
                a, b = (number(v.co) for v in edge.verts)
                if a != b:
                    lines.add((min(a, b), max(a, b)))
    return points, sorted(lines)


def crack_stage(number, points, lines, surface, reach, width):
    """All cracks no further than reach from the place that is hit, broad there and thin at their ends."""
    rng = random.Random(8)
    near = {}
    for a, b in lines:
        length = (points[a] - points[b]).length
        near.setdefault(a, []).append((b, length))
        near.setdefault(b, []).append((a, length))
    target = V((0.1, -0.7, 0.86))
    start = min((i for i in near if len(near[i]) > 2), key=lambda i: (points[i] - target).length)
    far = {start: 0.0}
    queue = [(0.0, start)]
    while queue:
        d, i = heapq.heappop(queue)
        if d > far[i]:
            continue
        for j, length in near[i]:
            if d + length < far.get(j, 99):
                far[j] = d + length
                heapq.heappush(queue, (d + length, j))

    def breadth(d):
        return width * max(0.0, 1 - d / reach) ** 0.45

    strips = {"pot_crack": ([], []), "pot_crack_light": ([], [])}

    def strip(mat, a, b, wa, wb, lift, shift=0.0):
        verts, faces = strips[mat]
        (pa, na), (pb, nb) = surface.at(a, lift), surface.at(b, lift)
        along = (pb - pa).normalized()
        n = len(verts)
        for p, normal, w in ((pa, na, wa), (pb, nb, wb)):
            side = normal.cross(along).normalized()
            if shift and side.z > 0:
                side = -side
            verts.extend([p + side * (w * (0.5 + shift)), p - side * (w * (0.5 - shift))])
        quad = (n, n + 1, n + 3, n + 2)
        turned = (verts[n + 1] - verts[n]).cross(verts[n + 2] - verts[n]).dot(na) < 0
        faces.append(quad[::-1] if turned else quad)

    def dot(mat, p, w, lift):
        verts, faces = strips[mat]
        q, normal = surface.at(p, lift)
        x = normal.orthogonal().normalized()
        y = normal.cross(x)
        n = len(verts)
        verts.extend(q + (x * math.cos(k * PI / 3) + y * math.sin(k * PI / 3)) * w / 2 for k in range(6))
        faces.append(tuple(range(n, n + 6)))

    def line(a, b, wa, wb):
        strip("pot_crack_light", a, b, wa * 1.5 + 0.006, wb * 1.5 + 0.004, 0.0045, shift=0.24)
        strip("pot_crack", a, b, wa, wb, 0.0075)

    for a, b in lines:
        if a not in far or b not in far or min(far[a], far[b]) >= reach:
            continue
        if far[a] > far[b]:
            a, b = b, a
        end = points[b]
        if far[b] > reach:  # Stops on the way.
            end = points[a].lerp(end, (reach - far[a]) / (far[b] - far[a]))
        jag = rng.uniform(0.85, 1.2)
        line(points[a], end, breadth(far[a]) * jag, breadth(far[b]) * jag)
        dot("pot_crack", points[a], breadth(far[a]) * 0.98, 0.0075)
        # Hairlines that run off to the side and end nowhere.
        if rng.random() < 0.2 and breadth(far[a]) > width * 0.3:
            p, normal = surface.at(points[a])
            way = (points[b] - points[a]).normalized()
            way = (way * rng.uniform(0.2, 0.9) + normal.cross(way) * rng.choice((-1, 1))).normalized()
            w = breadth(far[a]) * 0.55
            steps = rng.choice((2, 3))
            for k in range(steps):
                q = p + way * rng.uniform(0.035, 0.06)
                line(p, q, w * (1 - k / steps), w * (1 - (k + 1) / steps))
                way = (way + normal.cross(way) * rng.uniform(-0.8, 0.8)).normalized()
                p = q
    objects = []
    for mat, (verts, faces) in strips.items():
        mesh = bpy.data.meshes.new(mat)
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        mesh.uv_layers.new(name="UVMap")
        mesh.materials.append(bpy.data.materials[mat])
        obj = bpy.data.objects.new(mat, mesh)
        bpy.context.collection.objects.link(obj)
        objects.append(obj)
    return joined(objects, f"crack_{number}")


def rune_strip(surface):
    """A sleeve just above the band."""
    rows = 5
    verts, faces, uvs = [], [], []
    for j in range(rows + 1):
        z = BAND[0] + (BAND[1] - BAND[0]) * j / rows
        for i in range(COLUMNS + 1):
            a = (i / COLUMNS - 0.5) * 2 * PI
            verts.append(surface.at(wonky(V((math.sin(a) * 0.695, -math.cos(a) * 0.695, z))), 0.006)[0])
    q = COLUMNS + 1
    for j in range(rows):
        for i in range(COLUMNS):
            faces.append((j * q + i, j * q + i + 1, (j + 1) * q + i + 1, (j + 1) * q + i))
            uvs.append([(x / COLUMNS, y / rows) for x, y in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))])
    c = prop("pot_runes")
    return joined([c._mesh(verts, faces, "pot_runes", uvs)], "pot_runes")


# ---------------------------------------------------------------- soil, sprout and crumbs

def blob(c, center, radii, mat, rng, outline=0.009, rough=0.35, detail=2):
    """An uneven lump."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=detail, radius=1)
    obj = bpy.context.object
    off = V((rng.random() * 9, rng.random() * 9, rng.random() * 9))
    for v in obj.data.vertices:
        v.co *= 1 + rough * 2 * (float(noise(np.array(v.co + off)[None], (1.5, 1.5, 1.5), 3)[0]) - 0.5)
    turn = Matrix.Rotation(rng.uniform(0, 2 * PI), 4, "Z")
    obj.data.transform(Matrix.Translation(center) @ turn @ Matrix.Diagonal((*radii, 1)))
    c._finish(obj, mat, outline)


def mound(name, radius, height, foot, seed, crumbs):
    """Loose earth with clods, pebbles and a few roots in it."""
    c, rng = prop(name), random.Random(seed)
    rows, columns = 9, 34
    verts = [V((0, 0, foot + height))]
    for j in range(1, rows + 1):
        t = j / rows
        for i in range(columns):
            a = 2 * PI * i / columns
            wave = float(noise(np.array([[math.cos(a) * 2, math.sin(a) * 2, t * 2]]), (1, 1, 1), seed)[0]) - 0.5
            r = radius * t * (1 + 0.22 * wave * t)
            z = foot + height * (math.cos(t * PI) * 0.5 + 0.5) ** 0.8 + (0.09 * height + 0.02) * wave * 2 * (1 - t ** 4)
            verts.append(V((math.cos(a) * r, math.sin(a) * r, max(foot, z) if j < rows else foot - 0.02)))
    faces = [(0, 1 + i, 1 + (i + 1) % columns) for i in range(columns)]
    for j in range(rows - 1):
        for i in range(columns):
            k = (i + 1) % columns
            faces.append((1 + j * columns + i, 1 + (j + 1) * columns + i, 1 + (j + 1) * columns + k, 1 + j * columns + k))
    c._finish(c._mesh(verts, faces, "soil"), "soil", 0)
    for i in range(crumbs):
        a, t = rng.uniform(0, 2 * PI), math.sqrt(rng.uniform(0.03, 0.92))
        s = rng.uniform(0.03, 0.075)
        z = foot + height * (math.cos(t * PI) * 0.5 + 0.5) ** 0.8
        blob(c, (math.cos(a) * radius * t, math.sin(a) * radius * t, z + s * 0.25), (s, s * 0.85, s * 0.7),
             rng.choice(["soil", "soil_dark", "soil_dark", "soil_light", "stone"]), rng, outline=0.006, detail=1)
    return c, rng


def leaf(c, base, toward, length, width, mat, fold=0.3, droop=0.35):
    """A leaf with a crease along its middle and a little weight."""
    base, toward = V(base), V(toward).normalized()
    side = toward.cross(UP).normalized()
    up = side.cross(toward)
    rows = 7
    top, bottom, middle = [], [], []
    for j in range(rows + 1):
        t = j / rows
        w = width * (math.sin(min(1, t * 1.12 + 0.02) * PI) ** 0.75) * (1 - 0.25 * t) if 0 < j < rows else 0.004
        p = base + toward * length * t + up * (length * (0.12 * math.sin(t * PI) - droop * t * t))
        middle.append(p + up * 0.012)
        for s in (-1, 0, 1):
            q = p + side * (s * w) + up * (abs(s) * w * fold)
            top.append(q + up * 0.007)
            bottom.append(q - up * 0.007)
    n = len(top)
    faces = []
    for j in range(rows):
        for s in range(2):
            a = j * 3 + s
            faces += [(a, a + 1, a + 4, a + 3), (n + a + 3, n + a + 4, n + a + 1, n + a)]
        for s, flip in ((0, False), (2, True)):
            a = j * 3 + s
            quad = (a, a + 3, n + a + 3, n + a)
            faces.append(quad[::-1] if flip else quad)
    faces += [(0, n, n + 1, 1), (1, n + 1, n + 2, 2)]
    a = rows * 3
    faces += [(a, a + 1, n + a + 1, n + a), (a + 1, a + 2, n + a + 2, n + a + 1)]
    c._finish(c._mesh(top + bottom, faces, mat), mat, 0.009)
    c.tube(middle[:-1], [0.007] * (rows - 2) + [0.004, 0.002], "leaf_dark", sides=5, outline=0)


def pot_sprout():
    """A young potato plant: bent stalk, five leaves and a bud."""
    c, base = prop("pot_sprout"), V((0, 0, 0))
    stalk = [base - UP * 0.06, base + V((0.02, 0, 0.12)), base + V((-0.025, -0.01, 0.27)), base + V((0.02, -0.02, 0.42))]
    c.tube(stalk, [0.034, 0.03, 0.024, 0.018], "leaf", sides=8, outline=0.009, smooth=4)
    for (x, y, z), way, length, width, mat, droop in (
            ((0.018, 0, 0.14), (1, -0.55, 0.25), 0.36, 0.105, "leaf", 0.45),
            ((-0.005, 0, 0.17), (-1, -0.45, 0.3), 0.38, 0.11, "leaf", 0.5),
            ((-0.02, 0, 0.28), (0.8, 0.5, 0.6), 0.3, 0.09, "leaf_light", 0.35),
            ((-0.01, -0.01, 0.31), (-0.8, 0.3, 0.7), 0.29, 0.085, "leaf_light", 0.35),
            ((0.02, -0.02, 0.4), (0.25, -0.8, 0.9), 0.26, 0.08, "leaf_light", 0.3)):
        leaf(c, (x, y, z), way, length, width, mat, droop=droop)
    c.ellipsoid((0.025, -0.015, 0.45), (0.04, 0.04, 0.05), "leaf_light", outline=0.008, segments=10)
    return c


def bits():
    """Everything that flies when the pot is hit. Each in its own middle."""
    out, rng = [], random.Random(17)
    for i, mat in enumerate(("soil", "soil_dark", "soil_light")):
        c = prop(f"clod_{i}")
        blob(c, (0, 0, 0), (0.1, 0.08, 0.07), mat, rng, outline=0.008, rough=0.5, detail=1)
        out.append(c)
    for i in range(3):
        c = prop(f"chip_{i}")
        ring = [(math.cos(a) * r, math.sin(a) * r) for a, r in ((k * 2 * PI / 5 + rng.uniform(-0.4, 0.4), rng.uniform(0.05, 0.11)) for k in range(5 - i % 2))]
        c.plate(ring, (0, 0, 0), UP, "pot_break", thickness=0.018, outline=0.007)
        c.plate(ring, (0, 0, 0.0185), UP, "pot_chip", thickness=0.002, outline=0)
        out.append(c)
    for i, mat in enumerate(("leaf", "leaf_light")):
        c = prop(f"leaf_{i}")
        leaf(c, (0, 0.11, 0), (0, -1, 0.1), 0.24, 0.07, mat)
        out.append(c)
    objects = []
    for c in out:
        obj = c.finish()
        objects.append(centred(obj))
        obj.location = (0, 0, 0)
    return objects


# ---------------------------------------------------------------- the stand

def pot_stump():
    """An old stump, its bark broken and mossy, with toadstools at the foot."""
    c, rng = prop("pot_stump"), random.Random(6)
    columns, top = 80, STUMP_TOP
    roots = [(0.35, 0.26), (1.5, 0.2), (2.55, 0.3), (3.7, 0.22), (4.75, 0.3), (5.6, 0.18)]

    def edge(a, z):
        t = 1 - z / top
        flare = sum(size * max(0, math.cos((a - at + PI) % (2 * PI) - PI)) ** 14 for at, size in roots)
        lump = float(noise(np.array([[math.cos(a) * 6, math.sin(a) * 6, z * 0.9]]), (1, 1, 1), 4)[0]) - 0.5
        slow = float(noise(np.array([[math.cos(a) * 1.4, math.sin(a) * 1.4, z * 0.5]]), (1, 1, 1), 9)[0]) - 0.5
        return 1.12 + 0.12 * slow + 0.11 * lump + t ** 2.2 * (0.1 + flare * 1.5)

    heights = [0, 0.05, 0.13, 0.24, 0.38, 0.54, 0.7, top + 0.012, top + 0.02]
    verts, faces, uvs = [], [], []
    for j, z in enumerate(heights):
        for i in range(columns):
            a = 2 * PI * i / columns
            r = edge(a, min(z, top)) * (0.955 if j == len(heights) - 1 else 1)
            chip = 0.02 * (float(noise(np.array([[math.cos(a) * 9, math.sin(a) * 9, 1.0]]), (1, 1, 1), 6)[0]) - 0.5) if z > top else 0
            verts.append(V((math.cos(a) * r, math.sin(a) * r, z + chip)))
    for j in range(len(heights) - 1):
        for i in range(columns):
            k = (i + 1) % columns
            faces.append((j * columns + i, j * columns + k, (j + 1) * columns + k, (j + 1) * columns + i))
            uvs.append([(x / columns, heights[y] / top * 0.95) for x, y in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))])
    c._add(c._mesh(verts, faces, "stump_bark", uvs), 0.015)
    # The cut lies a finger lower than the bark around it.
    flat = [V((0, 0, top))]
    for f in (0.35, 0.7, 0.975):
        flat += [V((math.cos(a) * edge(a, top) * f, math.sin(a) * edge(a, top) * f, top)) for a in (2 * PI * i / columns for i in range(columns))]
    faces = [(0, 1 + i, 1 + (i + 1) % columns) for i in range(columns)]
    faces += [(1 + j * columns + i, 1 + (j + 1) * columns + i, 1 + (j + 1) * columns + (i + 1) % columns, 1 + j * columns + (i + 1) % columns) for j in range(2) for i in range(columns)]
    c._add(c._mesh(flat, faces, "stump_top", [[(flat[i].x / 2.6 + 0.5, flat[i].y / 2.6 + 0.5) for i in f] for f in faces]), 0)
    # Moss on the shoulders and between the roots.
    for a, z, s in ((-1.1, top, 0.2), (-2.35, top, 0.26), (0.5, top, 0.17), (2.2, top, 0.3), (-0.8, 0.12, 0.2), (-1.9, 0.1, 0.23), (3.4, 0.12, 0.2)):
        for _ in range(4):
            b = a + rng.uniform(-0.16, 0.16)
            r = edge(b, min(z, top)) * (0.985 if z == top else 1.0)
            k = s * rng.uniform(0.45, 0.8)
            blob(c, (math.cos(b) * r, math.sin(b) * r, z - 0.01 + rng.uniform(-0.02, 0.015)), (k, k * 0.8, k * 0.32), rng.choice(["moss", "moss_dark"]), rng, outline=0.009, detail=2)
    # Toadstools, a few pebbles and loose earth.
    for a, r, s in ((-1.02, 1.42, 1.5), (-0.9, 1.56, 0.95), (-1.17, 1.58, 0.75), (-2.62, 1.5, 1.2), (-2.5, 1.64, 0.8)):
        x, y = math.cos(a) * r, math.sin(a) * r
        c.tube([(x, y, 0), (x + 0.01, y, 0.16 * s)], [0.055 * s, 0.038 * s], "cream", sides=9, outline=0.009)
        c.ellipsoid((x + 0.01, y, 0.175 * s), (0.125 * s, 0.125 * s, 0.085 * s), "toadstool", outline=0.011, segments=16)
        for q in range(5):
            b, d = q * 1.37, 0.045 + 0.035 * (q % 2)
            lift = 0.085 * math.sqrt(max(0, 1 - (d / 0.125) ** 2))
            c.ellipsoid((x + 0.01 + math.cos(b) * d * s, y + math.sin(b) * d * s, (0.175 + lift) * s), (0.02 * s, 0.02 * s, 0.01 * s), "cream", outline=0, segments=7)
    for a, r, s in ((-1.6, 1.62, 0.1), (-1.72, 1.78, 0.06), (0.1, 1.6, 0.11), (3.2, 1.7, 0.12), (-0.4, 1.62, 0.07)):
        rock(c, (math.cos(a) * r, math.sin(a) * r, s * 0.4), (s, s * 0.9, s * 0.65), rng.choice(["stone", "stone_dark"]), rng)
    return c


def pot_candles():
    """Two candles and a few coins of light for the edge of the picture. They stand on the table."""
    c = prop("pot_candles")
    candle(c, 0, 0, 1.5, 0.34)
    candle(c, 0.95, -0.55, 0.8, 0.29)
    return c


# ---------------------------------------------------------------- export and preview

def materials_for_pot():
    # The same colours as on the game table.
    for name, color in (("iron", "4B4C52"), ("wax", "F2E6C4"), ("cream", "F4EAD2"), ("stone", "9B978C"), ("stone_dark", "77736B"),
                        ("soil", "7B5231"), ("soil_dark", "573820"), ("moss", "7FA63F"), ("leaf", "5E9A35"), ("leaf_light", "95C24B")):
        material(name, color)
    material("flame_in", "FFD75A", texture=None, glow=1.6)
    material("flame_out", "FF8A2A", texture=None, glow=1.2)
    material("pot_clay", "FFFFFF", texture="pot_clay")
    material("pot_inside", "7A3B26")
    material("pot_break", "E2A27A")
    material("pot_chip", "C4693F")
    material("pot_crack", "1D0E0A", texture=None, unlit=True)
    material("pot_crack_light", "F0BC92", texture=None)
    material("pot_runes", "FFFFFF", texture=None, unlit=True, alpha=0.0)
    material("soil_light", "95683F")
    material("leaf_dark", "3C6A26")
    material("moss_dark", "5E8233")
    material("toadstool", "D2503C")
    material("stump_top", "FFFFFF", texture="stump_top")
    material("stump_bark", "FFFFFF", texture="stump_bark")


def build_pot():
    whole = lathe_solid()
    whole.verts.ensure_lookup_table()
    whole.verts.index_update()
    surface = Surface(whole)
    shards = cut_shards(whole)
    points, lines = borders(shards)
    parts = [to_object(whole, "pot_body", CLAY[:2], line=0.015)]
    soil, _ = mound("pot_soil", 0.56, 0.07, 1.22, 3, 26)
    parts.append(soil.finish())
    parts.append(centred(pot_sprout().finish(), (0, 0, 0)))
    parts[-1].location = (0, 0, 1.29)
    parts.append(rune_strip(surface))
    for number, (reach, width) in enumerate(((0.62, 0.029), (1.15, 0.038), (2.15, 0.05)), 1):
        parts.append(crack_stage(number, points, lines, surface, reach, width))
    whole.normal_update()
    for i, bm in enumerate(shards):
        parts.append(centred(shaded_like(to_object(bm, f"shard_{i:02d}", CLAY), whole, f"shard_{i:02d}")))
    return parts


def shaded_like(obj, whole, name):
    """Gives a shard the shading of the whole pot, so that nothing changes in the frame it breaks, and its ink line."""
    hull = kit._hull(obj, 0.012)
    tree = BVHTree.FromBMesh(whole)
    whole.faces.ensure_lookup_table()
    mesh = obj.data
    normals = [corner.vector.copy() for corner in mesh.corner_normals]
    for poly in mesh.polygons:
        if poly.material_index == 2:
            continue
        for loop in poly.loop_indices:
            p, _, index, _ = tree.find_nearest(mesh.vertices[mesh.loops[loop].vertex_index].co)
            a, b, c = whole.faces[index].verts
            weights = [max(0.0, w) for w in barycentric(p, a.co, b.co, c.co)]
            normals[loop] = (a.normal * weights[0] + b.normal * weights[1] + c.normal * weights[2]).normalized()
    mesh.normals_split_custom_set([tuple(n) for n in normals])
    return joined([obj, hull], name)


def barycentric(p, a, b, c):
    u, v, w = b - a, c - a, p - a
    uu, uv, vv, wu, wv = u.dot(u), u.dot(v), v.dot(v), w.dot(u), w.dot(v)
    d = max(uu * vv - uv * uv, 1e-14)
    s, t = (vv * wu - uv * wv) / d, (uu * wv - uv * wu) / d
    return 1 - s - t, s, t


def main():
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    setup(os.path.join(out, "Textures"))
    clay_texture()
    effect_textures()
    wood_textures()
    materials_for_pot()

    def triangles(objects):
        return sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons)

    pot = build_pot()
    export_parts(pot, os.path.join(out, "Models", "pot.fbx"))
    print("BUILT pot tris", triangles(pot), "parts", [o.name for o in pot])
    crumbs = bits()
    export_parts(crumbs, os.path.join(out, "Models", "pot_bits.fbx"))
    print("BUILT pot_bits tris", triangles(crumbs))
    single = {}
    heap, _ = mound("pot_heap", 0.86, 0.17, 0, 7, 46)
    for c in (heap, pot_stump(), pot_candles()):
        obj = c.finish()
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
        single[obj.name] = obj
        print("BUILT", obj.name, "tris", triangles([obj]), "size", [round(v, 2) for v in obj.dimensions])
    write_materials(os.path.join(out, "materials.json"))
    preview({o.name: o for o in pot + crumbs}, single, os.environ.get("POTATO_PREVIEW", HERE))


def preview(parts, single, place):
    """The whole pot on its stump, the three crack stages, the pot put together from its shards, and the same burst open."""
    rng = random.Random(1)
    for obj in list(parts.values()) + list(single.values()):
        obj.hide_render = True

    def put(obj, x, y, z, turn=0.0, spin=None):
        copy = obj.copy()
        copy.hide_render = False
        bpy.context.collection.objects.link(copy)
        at = spin.to_4x4() if spin else Matrix.Identity(4)
        copy.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Translation(obj.location) @ at
    shards = [o for n, o in parts.items() if n.startswith("shard_")]
    for i in range(6):
        x = (i - 2.5) * 3.1
        put(single["pot_stump"], x, 0, 0)
        if i == 5:
            put(single["pot_heap"], x, 0, STUMP_TOP)
            for obj in shards:
                away = V((obj.location.x, obj.location.y, 0)) * 0.75 + UP * (0.25 + obj.location.z * 0.25)
                put(obj, x + away.x, away.y, STUMP_TOP + away.z, spin=Matrix.Rotation(rng.uniform(0.3, 1), 3, V([rng.uniform(-1, 1) for _ in range(3)])))
            for k, obj in enumerate(o for n, o in parts.items() if n.startswith(("clod", "chip", "leaf"))):
                put(obj, x - 0.9 + k * 0.26, -1.2, STUMP_TOP + 1.9 + 0.2 * (k % 2))
            continue
        for name in ("pot_soil", "pot_sprout"):
            put(parts[name], x, 0, STUMP_TOP)
        for obj in shards if i == 4 else [parts["pot_body"]]:
            put(obj, x, 0, STUMP_TOP)
        if 0 < i < 4:
            put(parts[f"crack_{i}"], x, 0, STUMP_TOP)
    render(os.path.join(place, "preview_pot.png"), (0, -21, 5.6), (0, 0, 1.45), size=(1800, 420), lens=41)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(place, "saksi.blend"))


if __name__ == "__main__":
    main()
