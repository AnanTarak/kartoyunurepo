"""Builds the campaign map: one long diorama from a potato field at a tavern through a forest, over a river gorge, through a
valley and up into dark heights that end in fog.

Run:  Blender -b --factory-startup -P BlenderSource/build_campaign.py
Writes Assets/Art/Campaign (FBX, textures, materials.json, layout.json) and preview_campaign.png.

Unity: scale 1, scenery is placed with a 180 degree turn around Y like the world and the valley. "CampaignArt.Connect" does it.
Axes: X/Y here is X/Z in the scene, the way leads along +Y. Stop i stands near (7 sin 0.9 i, 6 + 9 i); layout.json carries the
exact places of stops and way to Unity. The map ends at x = +-13 with a wall of earth: around it is a tavern table.
Everything but the ground is coloured per vertex: rgb is the square root of the paint, alpha 1 minus the crevice.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import potato_kit as kit  # noqa: E402
from ink_kit import mix, noise, pencil, rgb, smooth  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Art", "Campaign")
HALF, FRONT, BACK = 13.0, -4.0, 200.0           # the map's edge
TABLE = -1.3                                    # its walls go down to the table (-1.2)
PARTS, PART = 5, (BACK - FRONT) / 5             # stretches along the way, so that culling works
SUN = np.array([0.5, 0.42, 0.76])               # towards the light, for painted shadows: right, behind, above
PI = math.pi
FOREST, GORGE, VALLEY, HEIGHTS = range(4)


def fbm(x, y, scale, octaves=4, seed=0):
    out, weight, total = 0, 1.0, 0.0
    for i in range(octaves):
        out = out + noise(x * scale, y * scale, seed + i * 7) * weight
        total += weight
        weight, scale = weight * 0.5, scale * 2.03
    return out / total


def lerp(a, b, t):
    return a + (b - a) * t


# ---------------------------------------------------------------- way, water and height

STOPS = np.array([(7 * math.sin(i * 0.9), 6 + 9 * i) for i in range(20)])
# River through the gorge: in from the left, under the stone bridge, around stop 8 and 9, under the rope bridge and out again.
RIVER = np.array([(-16, 60.0), (-8.5, 62), (-2.65, 64.5), (3.2, 65.4), (8.6, 68.2), (10.9, 73.5), (9.9, 79), (6.2, 82.5), (1.2, 82.6), (-3.6, 80.4), (-8.6, 82.6), (-16, 86)])
# Brook in the valley, under a few planks.
BROOK = np.array([(16, 116.5), (9.5, 119.6), (3.5, 124.2), (-2.6, 127.4), (-8, 130.6), (-16, 132)])
BRIDGES = {6: "stone", 8: "rope", 13: "plank"}  # way i leads from stop i to stop i + 1


def curve(points, steps):
    """Catmull-Rom through the points."""
    p = np.concatenate([[2 * points[0] - points[1]], points, [2 * points[-1] - points[-2]]])
    t = np.linspace(0, 1, steps, endpoint=False)[:, None]
    out = [0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
           for a, b, c, d in zip(p, p[1:], p[2:], p[3:])]
    return np.concatenate(out + [points[-1:]])


def even(points, step):
    """The same line in equal steps."""
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))])
    s = np.linspace(0, d[-1], max(2, int(round(d[-1] / step)) + 1))
    return np.stack([np.interp(s, d, points[:, k]) for k in range(points.shape[1])], -1)


def ways():
    line, out = curve(STOPS, 40), []
    for i in range(19):
        p = line[i * 40:i * 40 + 41].copy()
        if i in BRIDGES:
            p = lerp(p, STOPS[i] + (STOPS[i + 1] - STOPS[i]) * np.linspace(0, 1, 41)[:, None], 0.85)
        else:
            t = np.linspace(0, 1, 41)
            side = STOPS[i + 1] - STOPS[i]
            side = np.array([-side[1], side[0]]) / np.linalg.norm(side)
            p += side * (np.sin(t * 2 * PI) * np.sin(t * PI) * 0.75 * (1 if i % 2 else -1))[:, None]
        out.append(even(p, 0.12))
    return out


WAYS = ways()
WAY = np.concatenate(WAYS)
RIVER_LINE, BROOK_LINE = even(curve(RIVER, 24), 0.25), even(curve(BROOK, 24), 0.25)


def near(x, y, line):
    """Distance to a line and its place on it (index), for arrays of any shape."""
    x, y = np.asarray(x, np.float32), np.asarray(y, np.float32)
    best, where = np.full(x.shape, 1e9, np.float32), np.zeros(x.shape, np.int32)
    a = np.asarray(line, np.float32)
    low, high = y.min() - 9, y.max() + 9
    for k in np.nonzero((a[:, 1] > low) & (a[:, 1] < high))[0]:
        d = (x - a[k, 0]) ** 2 + (y - a[k, 1]) ** 2
        closer = d < best
        best = np.where(closer, d, best)
        where = np.where(closer, k, where)
    return np.sqrt(best), where


LEVEL = np.array([(-6, 0.1), (8, 0.15), (24, 0.6), (42, 1.2), (54, 2.3), (60, 2.75), (92, 2.75), (100, 2.1), (112, 1.2), (128, 0.95),
                  (142, 1.35), (150, 2.3), (159, 3.5), (168, 4.6), (178, 5.4), (200, 6.2)])


def level(y):
    return np.interp(y, *np.stack([np.linspace(-6, 200, 412), np.convolve(np.pad(np.interp(np.linspace(-6, 200, 412), *LEVEL.T), 5, "edge"), np.ones(11) / 11, "valid")]))


def height(x, y):
    """Ground without bridges and plates."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    way, _ = near(x, y, WAY)
    free = smooth(1.2, 4.0, way)
    rough = (fbm(x, y, 0.16, 3, 3) - 0.5) * 1.6 + (fbm(x, y, 0.55, 3, 5) - 0.5) * 0.35
    calm = smooth(100, 108, y) * (1 - smooth(142, 152, y))
    z = level(y) + rough * free * lerp(1, 0.55, calm) + (fbm(x, y, 0.9, 2, 9) - 0.5) * 0.1
    # The sides rise a little, and the heights fall away in steps.
    z = z + smooth(8, 13, np.abs(x)) * free * lerp(0.75, 0.25, calm)
    z = z + smooth(148, 158, y) * free * (np.round(rough * 2.2) / 2.2 - rough) * 0.8
    river, _ = near(x, y, RIVER_LINE)
    bank = river + (fbm(x, y, 0.7, 3, 21) - 0.5) * 0.9
    cut = smooth(3.0, 1.35, bank)
    ledge = smooth(3.6, 2.9, bank) * 0.45
    z = lerp(z - ledge * smooth(0.8, 1.8, way), -0.95, cut)
    brook, _ = near(x, y, BROOK_LINE)
    z = lerp(z, level(y) - 0.75, smooth(1.75, 0.7, brook + (fbm(x, y, 0.8, 2, 23) - 0.5) * 0.4))
    return z


RIVER_LEVEL = -0.45


def brook_level(y):
    return level(y) - 0.42


def slope(x, y, e=0.12):
    return np.hypot(height(x + e, y) - height(x - e, y), height(x, y + e) - height(x, y - e)) / (2 * e)


# ---------------------------------------------------------------- meshes from numbers

class Bag:
    """Everything of one stretch of the map, by material. Vertices are shared where a surface is round."""

    def __init__(self):
        self.rows = {}

    def add(self, mat, verts, faces, paint, normals=None, uv=None):
        self.rows.setdefault(mat, []).append((verts, faces, paint, normals, uv))


BAGS = [Bag() for _ in range(PARTS)]
SHADOWS = []        # x, y, rx, ry, strength: painted into the ground
SOLID = []          # x, y, r: taken places


def bag_at(y):
    return BAGS[int(np.clip((y - FRONT) / PART, 0, PARTS - 1))]


def linear(hex_color):
    c = rgb(hex_color)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def soft_normals(verts, faces):
    """Weighted by area: wide faces stay flat, small ones between them become a round edge."""
    n = np.zeros_like(verts)
    for f in faces:
        p = verts[list(f)]
        c = np.zeros(3)
        for k in range(1, len(p) - 1):
            c += np.cross(p[k] - p[0], p[k + 1] - p[0])
        for k in f:
            n[k] += c
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-9)[:, None]


class Prop:
    """One thing made of parts, built around the origin and then set down in the map."""

    def __init__(self, seed=0):
        self.parts, self.rng = [], random.Random(seed)

    def add(self, mat, verts, faces, color, ink=0.0, crevice=None, jitter=0.05, shade=0.0, normals=None):
        """color: hex, or linear rgb per vertex. shade darkens towards the bottom of the part."""
        v = np.asarray(verts, float)
        c = np.tile(linear(color), (len(v), 1)) if isinstance(color, str) else np.asarray(color, float).copy()
        if jitter:
            c *= 1 + (fbm(v[:, 0] * 1.0 + v[:, 2] * 0.7, v[:, 1] + v[:, 2] * 0.5, 2.2, 2, 31)[:, None] - 0.5) * jitter * 6
        if shade:
            low, high = v[:, 2].min(), v[:, 2].max()
            c *= lerp(1 - shade, 1, smooth(0, 0.7, (v[:, 2] - low) / max(high - low, 1e-6)))[:, None]
        a = np.ones(len(v)) if crevice is None else 1 - np.asarray(crevice)
        n = soft_normals(v, faces) if normals is None else normals
        self.parts.append([mat, v, faces, np.concatenate([c, a[:, None]], 1), n])
        if ink:
            self.parts.append(["ink", v + n * ink, [tuple(reversed(f)) for f in faces], np.ones((len(v), 4)), -n])
        return v

    # ---- shapes

    def box(self, center, size, color, mat="paint", turn=(0, 0, 0), bevel=0.05, ink=0.03, **more):
        s, b = np.array(size) / 2, min(bevel, min(size) * 0.45)
        verts, index = [], {}
        for axis in range(3):
            for sx in (-1, 1):
                for sy in (-1, 1):
                    for sz in (-1, 1):
                        p = np.array([sx, sy, sz]) * (s - b)
                        p[axis] = [sx, sy, sz][axis] * s[axis]
                        index[axis, sx, sy, sz] = len(verts)
                        verts.append(p)
        faces = []
        for axis in range(3):
            u, w = [(1, 2), (2, 0), (0, 1)][axis]
            for d in (-1, 1):
                ring = []
                for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    q = [0, 0, 0]
                    q[axis], q[u], q[w] = d, a, c
                    ring.append(index[(axis, *q)])
                faces.append(tuple(ring if d > 0 else ring[::-1]))
            for a in (-1, 1):
                for c in (-1, 1):  # Edge between the faces u and w.
                    def at(which, d):
                        q = [0, 0, 0]
                        q[axis], q[u], q[w] = d, a, c
                        return index[(which, *q)]
                    ring = (at(u, -1), at(u, 1), at(w, 1), at(w, -1))
                    faces.append(ring if a * c < 0 else ring[::-1])
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    ring = tuple(index[k, sx, sy, sz] for k in range(3))
                    faces.append(ring if sx * sy * sz > 0 else ring[::-1])
        m = Matrix.Rotation(turn[2], 3, "Z") @ Matrix.Rotation(turn[1], 3, "Y") @ Matrix.Rotation(turn[0], 3, "X")
        v = np.array(verts) @ np.array(m).T + np.array(center)
        return self.add(mat, v, faces, color, ink, **more)

    def tube(self, points, radii, color, mat="paint", sides=8, ink=0.0, caps=True, **more):
        p = np.asarray(points, float)
        r = np.broadcast_to(np.asarray(radii, float), (len(p),))
        t = np.gradient(p, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1), 1e-9)[:, None]
        n = np.cross(t[0], [0.3, 0.9, 0.2] if abs(t[0][2]) > 0.8 else [0, 0, 1])
        verts, faces = [], []
        for i in range(len(p)):
            n = n - t[i] * (n @ t[i])
            n /= np.linalg.norm(n)
            side = np.cross(t[i], n)
            for k in range(sides):
                a = 2 * PI * k / sides
                verts.append(p[i] + (n * math.cos(a) + side * math.sin(a)) * max(r[i], 0.002))
        for i in range(len(p) - 1):
            for k in range(sides):
                m = (k + 1) % sides
                faces.append((i * sides + k, i * sides + m, (i + 1) * sides + m, (i + 1) * sides + k))
        if caps:  # Own vertices: a hard edge.
            for i, turn in ((0, -1), (len(p) - 1, 1)):
                if r[i] > 0.02:
                    k0 = len(verts)
                    verts += [verts[i * sides + k] for k in range(sides)]
                    ring = tuple(range(k0, k0 + sides))
                    faces.append(ring if turn > 0 else ring[::-1])
        return self.add(mat, np.array(verts), faces, color, ink, **more)

    def lathe(self, profile, color, mat="paint", sides=16, center=(0, 0, 0), ink=0.0, wobble=0.0, color_of=None, **more):
        """profile: (radius, height) from the bottom up."""
        verts, faces = [], []
        rows = len(profile)
        for j, (r, z) in enumerate(profile):
            for k in range(sides):
                a = 2 * PI * k / sides
                w = 1 + wobble * math.sin(a * 3 + j * 1.3 + self.rng.random() * 0.4) + wobble * 0.6 * math.sin(a * 5 + j)
                verts.append((center[0] + math.cos(a) * r * w, center[1] + math.sin(a) * r * w, center[2] + z))
        for j in range(rows - 1):
            for k in range(sides):
                m = (k + 1) % sides
                faces.append((j * sides + k, j * sides + m, (j + 1) * sides + m, (j + 1) * sides + k))
        faces.append(tuple(range((rows - 1) * sides, rows * sides)))
        c = color if color_of is None else np.concatenate([np.tile(color_of(j / (rows - 1)), (sides, 1)) for j in range(rows)])
        return self.add(mat, np.array(verts), faces, c, ink, **more)

    def blob(self, center, radii, color, mat="paint", detail=2, lumps=0.0, clumps=0, seed=0, ink=0.0, top=None, flat=None, **more):
        """Round shape. lumps: soft dents. clumps: leafy domes, light on top and dark between. top: colour of the upper side."""
        d, faces = SPHERES[detail]
        rng = np.random.default_rng(seed)
        r = np.ones(len(d))
        crevice = np.zeros(len(d))
        if lumps:
            r += (fbm(d[:, 0] * 1.4 + d[:, 2] + seed, d[:, 1] * 1.4 - d[:, 2] * 0.7 + seed * 1.7, 1.0, 2) - 0.5) * lumps * 2
        if clumps:
            k = np.arange(clumps) + 0.5
            polar, turn = np.arccos(1 - 2 * k / clumps), PI * (1 + 5 ** 0.5) * k
            seeds = np.stack([np.cos(turn) * np.sin(polar), np.sin(turn) * np.sin(polar), np.cos(polar)], -1) + rng.normal(0, 0.13, (clumps, 3))
            seeds /= np.linalg.norm(seeds, axis=1)[:, None]
            angle = np.arccos(np.clip(d @ seeds.T, -1, 1))
            size = 2.0 / math.sqrt(clumps) * 1.05
            dome = np.sqrt(np.clip(1 - (angle.min(1) / size) ** 2, 0, 1))
            r += (dome - 0.55) * 0.24 + rng.normal(0, 0.07, clumps)[angle.argmin(1)]
            crevice = smooth(0.62, 0.15, dome)
        v = d * r[:, None] * np.array(radii)
        if flat is not None:
            v[:, 2] = np.maximum(v[:, 2], flat)
        c = color
        if top is not None:
            up = smooth(-0.55, 0.95, d[:, 2] * 0.75 + d @ SUN * 0.4)
            c = linear(color) * (1 - up[:, None]) + linear(top) * up[:, None]
            if clumps:
                c = c * (1 + 0.34 * (dome[:, None] - 0.6)) * (1 + rng.normal(0, 0.07, clumps)[angle.argmin(1)])[:, None]
        return self.add(mat, v + np.array(center), faces, c, ink, crevice=crevice, **more)

    def sheet(self, outline, z, color, mat="paint", thick=0.06, ink=0.0, **more):
        """Flat plate from a closed outline (x, y)."""
        n = len(outline)
        top = [(x, y, z) for x, y in outline]
        low = [(x, y, z - thick) for x, y in outline]
        v = top + top + low
        f = [tuple(range(n))] + [(2 * n + i, 2 * n + (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        return self.add(mat, np.array(v), f, color, ink, **more)

    # ---- into the map

    def place(self, x, y, z=None, turn=0.0, scale=1.0, shadow=0.0, reach=1.0, tilt=0.0):
        """shadow: radius of the painted shadow on the ground."""
        z = float(height(x, y)) if z is None else z
        m = np.array(Matrix.Rotation(turn, 3, "Z") @ Matrix.Rotation(tilt, 3, "X"))
        for mat, v, f, c, n in self.parts:
            bag_at(y).add(mat, v @ m.T * scale + (x, y, z), f, c, n @ m.T)
        if shadow:
            SHADOWS.append((x, y, shadow * scale, shadow * scale, 0.55, reach))
        return self


def sphere(detail):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=detail, radius=1)
    obj = bpy.context.object
    v = np.array([tuple(p.co) for p in obj.data.vertices])
    f = [tuple(p.vertices) for p in obj.data.polygons]
    bpy.data.objects.remove(obj)
    return v / np.linalg.norm(v, axis=1)[:, None], f


SPHERES = {}


# ---------------------------------------------------------------- things that grow and lie around

LEAVES = {
    "green": ("2F5A2C", "8FBF45"), "lime": ("4C7A2A", "BFD455"), "teal": ("1F5147", "5FA873"), "gold": ("9A5A1E", "F0BE4A"),
    "rose": ("8C3F55", "F0A0A6"), "olive": ("56622A", "B3B056"), "dark": ("262A38", "565E6E"), "plum": ("33263F", "77598A")
}


def round_tree(seed, leaf, h=2.9):
    p = Prop(seed)
    r = p.rng
    lean = r.uniform(-0.18, 0.18)
    p.tube([(0, 0, -0.2), (0.02, 0, 0.16), (lean * 0.4, 0.03, h * 0.3), (lean, 0, h * 0.55)], [0.42, 0.24, 0.17, 0.13], "6E4A30", "wood", 9, ink=0.035, shade=0.3)
    for a in (0.6, 2.6, 4.4):
        p.tube([(0, 0, 0.12), (math.cos(a) * 0.36, math.sin(a) * 0.36, -0.08)], [0.13, 0.05], "5E3F2A", "wood", 6)
    low, top = LEAVES[leaf]
    p.blob((lean, 0, h * 0.72), (h * 0.36, h * 0.35, h * 0.3), low, "leaf", 2, clumps=17, seed=seed, ink=0.045, top=top)
    for k in range(2):
        a = seed * 1.7 + k * 2.7
        s = h * r.uniform(0.2, 0.25)
        p.blob((lean + math.cos(a) * h * 0.27, math.sin(a) * h * 0.2 - 0.05, h * r.uniform(0.52, 0.66)), (s, s, s * 0.82), low, "leaf", 2, clumps=10, seed=seed + k + 5, ink=0.045, top=top)
    return p


def pine(seed, leaf="teal", h=3.4):
    p = Prop(seed)
    low, top = (linear(c) for c in LEAVES[leaf])
    p.tube([(0, 0, -0.2), (0, 0, h * 0.3)], [0.2, 0.13], "5A3E2C", "wood", 7, ink=0.03)
    tiers, sides = 4, 14
    for j in range(tiers):
        t = j / tiers
        z, r, rise = h * (0.17 + t * 0.62), h * 0.27 * (1 - t * 0.72), h * 0.36 * (1 - t * 0.3)
        verts, color = [], []
        turn = p.rng.random() * 6
        for i in range(sides):
            a = 2 * PI * i / sides + turn
            out = r * (1.08 if i % 2 else 0.84) * p.rng.uniform(0.93, 1.07)
            verts.append((math.cos(a) * out, math.sin(a) * out, z - (0.1 if i % 2 else 0) * r))
            color.append(low * 1.1 + top * 0.55 * (i % 2))
        for ring, up in ((0.6, 0.34), (0.26, 0.7)):
            for i in range(sides):
                a = 2 * PI * i / sides + turn
                verts.append((math.cos(a) * r * ring, math.sin(a) * r * ring, z + rise * up))
                color.append(low * (0.75 if ring > 0.5 else 0.5) + top * (0.25 if ring > 0.5 else 0.1))
        verts += [(0, 0, z + rise), (0, 0, z + rise * 0.2)]
        color += [low * 0.6 + top * 0.1, low * 0.3]
        f = [(k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i) for k in range(2) for i in range(sides)]
        f += [(2 * sides + i, 2 * sides + (i + 1) % sides, 3 * sides) for i in range(sides)] + [((i + 1) % sides, i, 3 * sides + 1) for i in range(sides)]
        p.add("leaf", np.array(verts), f, np.array(color), ink=0.035)
    return p


def dead_tree(seed, h=2.8):
    p = Prop(seed)
    r = p.rng

    def grow(start, way, size, length, depth):
        points = [np.array(start)]
        for _ in range(4):
            way = way + np.array([r.uniform(-0.3, 0.3), r.uniform(-0.25, 0.25), r.uniform(-0.02, 0.22)])
            way /= np.linalg.norm(way)
            points.append(points[-1] + way * length / 4)
        p.tube(points, np.linspace(size, size * 0.35, 5), "4A3F48", "wood", 6 if depth else 8, ink=0.026, jitter=0.08)
        if depth < 2:
            for k in range(3 if depth == 0 else 2):
                a = r.uniform(0, 2 * PI)
                grow(points[2 + k % 3], np.array([math.cos(a), math.sin(a) * 0.7, 0.55]), size * 0.5, length * 0.55, depth + 1)
    grow((0, 0, -0.2), np.array([0.1, 0, 1.0]), 0.24, h * 0.72, 0)
    return p


def bush(seed, leaf, s=0.55):
    low, top = LEAVES[leaf]
    p = Prop(seed)
    p.blob((0, 0, s * 0.45), (s, s * 0.92, s * 0.75), low, "leaf", 2, clumps=12, seed=seed, ink=0.035, top=top)
    if seed % 2:
        p.blob((s * 0.85, -0.1, s * 0.3), (s * 0.6, s * 0.6, s * 0.5), low, "leaf", 1, lumps=0.2, seed=seed + 1, ink=0.03, top=top)
    return p


ROCKS = {"grey": ("6F6A64", "A9A598"), "warm": ("7A6A58", "BBA88A"), "moss": ("6A675E", "8FA24E"), "dark": ("3C3947", "6E687C")}


def rock(seed, kind, s=0.5, tall=0.75):
    p = Prop(seed)
    low, top = ROCKS[kind]
    p.blob((0, 0, s * tall * 0.42), (s, s * p.rng.uniform(0.75, 1), s * tall), low, "stone", 2 if s > 0.53 else 1, lumps=0.5, seed=seed, ink=0.03, top=top)
    return p


def mushroom(seed, s=1.0, cap="C8412F", spots=True):
    p = Prop(seed)
    p.lathe([(0.17, -0.1), (0.13, 0.12), (0.1, 0.42), (0.13, 0.62)], "F1E6CC", sides=10, ink=0.025, shade=0.25)
    p.lathe([(0.13, 0.56), (0.46, 0.5), (0.5, 0.56), (0.44, 0.72), (0.3, 0.87), (0.12, 0.95)], cap, sides=16, ink=0.03, color_of=lambda t: linear(cap) * (0.45 if t < 0.15 else 0.8 + 0.35 * t))
    if spots:
        for k in range(6 if s > 0.8 else 4):
            a, lat = k * 2.4 + seed, 0.35 + 0.33 * (k % 3)
            d = np.array([math.cos(a) * math.cos(lat), math.sin(a) * math.cos(lat), math.sin(lat)])
            p.blob(d * (0.47, 0.47, 0.42) + (0, 0, 0.55), (0.075, 0.075, 0.05), "FBF3E0", detail=1)
    for part in p.parts:
        part[1] *= s
    return p


def flower(seed, color):
    p = Prop(seed)
    n = 10
    ring = [(math.cos(2 * PI * i / n) * (0.13 if i % 2 else 0.07), math.sin(2 * PI * i / n) * (0.13 if i % 2 else 0.07)) for i in range(n)]
    p.add("paint", np.array([(x, y, 0.3) for x, y in ring]), [tuple(range(n))], color)
    p.add("paint", np.array([(math.cos(a) * 0.045, math.sin(a) * 0.045, 0.315) for a in (0, 1.57, 3.14, 4.71)]), [(0, 1, 2, 3)], "F2C23E" if color != "F6CB45" else "7A4A22")
    p.tube([(0, 0, 0), (0, 0, 0.3)], 0.015, "5E8A35", sides=3, caps=False)
    return p


def lantern(seed, side=1):
    p = Prop(seed)
    p.tube([(0, 0, -0.2), (0.03, 0, 0.9), (0.0, 0, 1.75)], [0.09, 0.07, 0.06], "4B3A33", "wood", 7, ink=0.028)
    p.tube([(0, 0, 1.62), (side * 0.3, 0, 1.78), (side * 0.52, 0, 1.68)], 0.04, "4B3A33", "wood", 6, ink=0.022)
    x = side * 0.52
    p.tube([(x, 0, 1.68), (x, 0, 1.5)], 0.015, "2B2830", sides=4)
    p.lathe([(0.02, 0.22), (0.15, 0.12), (0.17, 0.08)][::-1], "34313C", center=(x, 0, 1.32), sides=8, ink=0.02)
    p.box((x, 0, 1.27), (0.19, 0.19, 0.24), "FFFFFF", "glow", bevel=0.03, ink=0)
    p.box((x, 0, 1.12), (0.25, 0.25, 0.06), "34313C", bevel=0.02, ink=0.018)
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((x + sx * 0.1, sy * 0.1, 1.27), (0.03, 0.03, 0.26), "34313C", bevel=0.005, ink=0)
    return p


def menhir(seed, h=1.7, runes=True):
    p = Prop(seed)
    r = p.rng
    w = h * r.uniform(0.2, 0.26)
    profile = [(w * 1.05, -0.3), (w * 1.0, h * 0.2), (w * 0.88, h * 0.6), (w * 0.66, h * 0.9), (w * 0.3, h)]
    p.lathe(profile, "5A5568", "stone", sides=9, wobble=0.09, ink=0.035, shade=0.35, color_of=lambda t: linear("5A5568") * (1 - t) + linear("8E88A0") * t)
    for part in p.parts:
        part[1][:, 1] *= 0.62
    if runes:
        for k in range(3):
            z = h * (0.32 + k * 0.17)
            p.box((r.uniform(-0.03, 0.03), -w * 0.6 - 0.02, z), (0.05, 0.06, 0.17), "FFFFFF", "glow_cool", turn=(0.1, r.choice((-0.6, 0, 0.6)), 0), bevel=0.01, ink=0)
            p.box((0.05, -w * 0.6 - 0.02, z + 0.04), (0.12, 0.06, 0.04), "FFFFFF", "glow_cool", turn=(0.1, r.choice((-0.5, 0.5)), 0), bevel=0.01, ink=0)
    return p


def crystal(seed, s=0.6):
    p = Prop(seed)
    for k in range(4):
        a = k * 1.7 + seed
        h = s * p.rng.uniform(0.7, 1.4) * (1.3 if k == 0 else 0.8)
        d = np.array([math.cos(a) * 0.28 * (k > 0), math.sin(a) * 0.22 * (k > 0), 1.0])
        b = np.array([math.cos(a) * 0.14 * (k > 0), math.sin(a) * 0.12 * (k > 0), -0.1])
        p.tube([b, b + d * h * 0.75, b + d * h], [0.12 * s * 1.6, 0.15 * s * 1.6, 0.01], "FFFFFF", "glow_cool", 6, ink=0.02, caps=False)
    return p


def fence(length, seed=0):
    p = Prop(seed)
    n = max(2, int(length / 0.62) + 1)
    for i in range(n):
        x = -length / 2 + i * length / (n - 1)
        p.box((x, 0, 0.24), (0.11, 0.1, 0.74), "8A6444", "wood", turn=(0, p.rng.uniform(-0.1, 0.1), 0), bevel=0.03, ink=0.022)
    for z in (0.2, 0.44):
        p.box((0, -0.05, z), (length + 0.2, 0.06, 0.1), "A37B53", "wood", turn=(0, p.rng.uniform(-0.02, 0.02), 0), bevel=0.02, ink=0.02)
    return p


def barrel(seed=0):
    p = Prop(seed)
    p.lathe([(0.2, 0), (0.26, 0.15), (0.28, 0.3), (0.26, 0.45), (0.2, 0.6)], "8E5D37", "wood", sides=12, ink=0.025)
    for z in (0.14, 0.46):
        p.lathe([(0.27, z - 0.03), (0.285, z), (0.27, z + 0.03)], "4A484E", sides=12)
    return p


def sprout_row(seed):
    """A potato plant on its hill."""
    p = Prop(seed)
    p.blob((0, 0, 0.0), (0.3, 0.34, 0.16), "5C3B24", detail=1, lumps=0.3, seed=seed)
    for k in range(6):
        a = k * 1.05 + seed
        d = np.array([math.cos(a), math.sin(a)])
        s = p.rng.uniform(0.2, 0.3)
        w = np.array([-d[1], d[0]]) * s * 0.42
        v = [(0, 0, 0.12), (*(d * s * 0.6 + w), 0.3), (*(d * s * 1.15), 0.24), (*(d * s * 0.6 - w), 0.3)]
        c = np.array([linear("3F6B2C"), linear("7FAE3F"), linear("A9CB55"), linear("7FAE3F")])
        p.add("leaf", np.array(v + v), [(0, 1, 2, 3), (7, 6, 5, 4)], np.concatenate([c, c * 0.6]))
    return p


def potato(seed, s=0.2, color="C99A5B"):
    p = Prop(seed)
    p.blob((0, 0, s * 0.7), (s * 1.25, s, s * 0.85), "9A6B38", detail=2, lumps=0.25, seed=seed, ink=0.02, top=color)
    return p


# ---------------------------------------------------------------- landmarks

def eyes(p, y, z, r, spread, white="FFFDF6", black="17120F", look=(0.15, -0.1), up=0.1):
    """The two big round eyes of every potato in this game, looking towards -Y."""
    for s, k in ((-1, 1.0), (1, 1.12)):
        p.blob((s * spread, y, z + (0.05 * r if s > 0 else 0)), (r * k, r * 0.45, r * k), white, detail=2, ink=r * 0.09, jitter=0)
        p.blob((s * spread + look[0] * r, y - r * 0.36, z + look[1] * r), (r * 0.56 * k, r * 0.18, r * 0.58 * k), black, detail=2, jitter=0)


def gable(p, w, d, z, h, color, mat="wood", over=0.25, sag=0.12, thick=0.14):
    """Heavy roof with a sagging ridge along X."""
    n, m = 7, 5
    for side in (-1, 1):
        verts, faces, color_rows = [], [], []
        for low in (0, 1):
            for j in range(m + 1):
                t = j / m
                for i in range(n + 1):
                    u = i / n * 2 - 1
                    x = u * (w / 2 + over)
                    y = side * (1 - t) * (d / 2 + over)
                    zz = z + h * (t ** 0.86) - over * h / d * 2 * (1 - t) * 0.6 - sag * (1 - u * u) * t - low * thick
                    verts.append((x, y, zz + (0.02 if (i + j) % 2 else 0)))
                    color_rows.append(linear(color) * (0.78 + 0.3 * t + 0.12 * ((i * 7 + j * 3) % 3 - 1)))
        k = (n + 1) * (m + 1)
        for j in range(m):
            for i in range(n):
                q = (j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i)
                faces += [q if side < 0 else q[::-1], tuple(a + k for a in (q[::-1] if side < 0 else q))]
        rim = [i for i in range(n + 1)] + [j * (n + 1) + n for j in range(1, m + 1)] + [m * (n + 1) + i for i in range(n - 1, -1, -1)] + [j * (n + 1) for j in range(m - 1, 0, -1)]
        for a, b in zip(rim, rim[1:] + rim[:1]):
            q = (b, a, a + k, b + k)
            faces.append(q if side < 0 else q[::-1])
        p.add(mat, np.array(verts), faces, np.array(color_rows), ink=0.035)
    p.tube([(-w / 2 - over - 0.04, 0, z + h + 0.02), (0, 0, z + h - sag + 0.03), (w / 2 + over + 0.04, 0, z + h + 0.02)], 0.09, color, mat, 7, ink=0.03)


def window(p, center, size=0.34, facing=-1):
    x, y, z = center
    p.box((x, y, z), (size, 0.06, size), "FFFFFF", "glow", bevel=0.02, ink=0)
    for d in (-1, 1):
        p.box((x + d * size * 0.56, y - 0.02, z), (0.07, 0.12, size * 1.3), "5A3B27", "wood", bevel=0.015, ink=0.015)
        p.box((x, y - 0.02, z + d * size * 0.56), (size * 1.3, 0.12, 0.07), "5A3B27", "wood", bevel=0.015, ink=0.015)
    p.box((x, y - 0.035, z), (0.035, 0.07, size), "5A3B27", "wood", bevel=0.005, ink=0)
    p.box((x, y - 0.035, z), (size, 0.07, 0.035), "5A3B27", "wood", bevel=0.005, ink=0)


def tavern():
    p = Prop(3)
    p.box((0, 0, 0.28), (3.0, 2.2, 0.75), "8D877B", "stone", bevel=0.08, ink=0.035, shade=0.3)
    p.box((0, 0, 1.15), (2.8, 2.0, 1.1), "E9D6AC", bevel=0.05, ink=0.03, shade=0.2)
    for x in (-1.4, -0.5, 0.5, 1.4):
        p.box((x, -1.0, 1.15), (0.13, 0.1, 1.15), "6B452C", "wood", bevel=0.02, ink=0.018)
    p.box((0, -1.02, 1.66), (2.95, 0.12, 0.14), "6B452C", "wood", bevel=0.02, ink=0.018)
    p.box((0, -1.02, 0.66), (2.95, 0.14, 0.12), "6B452C", "wood", bevel=0.02, ink=0.018)
    for s in (-1, 1):  # Gable ends under the roof.
        p.add("paint", np.array([(s * 1.38, -1.0, 1.68), (s * 1.38, 1.0, 1.68), (s * 1.38, 0, 2.72)]), [(0, 1, 2) if s > 0 else (2, 1, 0)], "E9D6AC")
    gable(p, 2.8, 2.0, 1.68, 1.15, "B5562F", sag=0.16, over=0.32)
    door = [(math.cos(a) * 0.36, 0.72 + math.sin(a) * 0.36) for a in np.linspace(0, PI, 9)] + [(-0.36, 0.0), (0.36, 0.0)]
    v = np.array([(x, -1.13, z + 0.05) for x, z in door] + [(x * 1.2, -1.09, z * 1.1 + 0.02) for x, z in door])
    p.add("wood", v[:11], [tuple(range(11))[::-1]], "7E3F2B")
    p.add("wood", v[11:], [tuple(range(11))[::-1]], "4B3020")
    p.blob((0.22, -1.16, 0.55), (0.04, 0.04, 0.04), "E3B33F", detail=1)
    for x in (-0.95, 0.95):
        window(p, (x, -1.04, 1.12))
    p.box((0.85, 0.35, 2.75), (0.42, 0.42, 1.0), "8D877B", "stone", bevel=0.05, ink=0.03, shade=0.2)
    p.box((0.85, 0.35, 3.28), (0.54, 0.54, 0.14), "77726A", "stone", bevel=0.03, ink=0.025)
    # Sign: a mug on a board.
    p.box((1.75, -1.15, 1.85), (0.8, 0.07, 0.07), "5A3B27", "wood", bevel=0.01, ink=0.018)
    p.box((1.85, -1.15, 1.45), (0.56, 0.07, 0.56), "C79A5A", "wood", bevel=0.03, ink=0.022)
    p.box((1.82, -1.2, 1.43), (0.24, 0.05, 0.28), "8E5D37", bevel=0.02, ink=0.014)
    p.blob((1.82, -1.2, 1.6), (0.15, 0.05, 0.07), "FFF8E8", detail=1, ink=0.012)
    p.box((0, -1.35, 0.03), (1.0, 0.5, 0.12), "9B978C", "stone", bevel=0.04, ink=0.022)
    return p


def scarecrow():
    p = Prop(5)
    p.box((0, 0, 0.6), (0.1, 0.1, 1.5), "7A5638", "wood", bevel=0.02, ink=0.02)
    p.box((0, 0, 0.92), (1.25, 0.08, 0.08), "7A5638", "wood", turn=(0, 0.06, 0), bevel=0.02, ink=0.02)
    p.lathe([(0.34, 0.5), (0.3, 0.75), (0.16, 1.05)], "9C3B33", sides=12, ink=0.022, wobble=0.05)
    p.blob((0, 0, 1.36), (0.33, 0.29, 0.31), "A8743A", detail=2, lumps=0.1, ink=0.024, top="E3C07F")
    eyes(p, -0.24, 1.42, 0.1, 0.13)
    p.lathe([(0.52, 1.56), (0.5, 1.6), (0.26, 1.63), (0.2, 1.86), (0.08, 1.98)], "D9B65C", sides=14, ink=0.022, wobble=0.05)
    for s in (-1, 1):
        for k in range(4):
            p.tube([(s * 0.6, 0, 0.92 + s * -0.036), (s * 0.8, (k - 1.5) * 0.07, 0.9 + (k % 2) * 0.09)], [0.025, 0.012], "E0C06A", sides=4)
    return p


def windmill():
    p = Prop(9)
    p.lathe([(1.35, -0.3), (1.28, 0.35), (1.18, 0.75)], "8D877B", "stone", sides=16, ink=0.035, shade=0.25)
    p.lathe([(1.12, 0.7), (0.98, 1.8), (0.86, 2.9), (0.84, 3.05)], "EFDDB4", sides=16, ink=0.035, shade=0.12)
    p.lathe([(1.36, 0.78), (1.38, 0.9), (1.05, 0.92)], "8A6444", "wood", sides=16, ink=0.025)
    p.lathe([(1.1, 2.98), (1.06, 3.1), (0.8, 3.55), (0.42, 3.98), (0.06, 4.2)], "8C3E33", "wood", sides=16, ink=0.035, color_of=lambda t: linear("B5562F") * (0.6 + 0.5 * t))
    p.box((0, -1.2, 0.5), (0.62, 0.2, 1.05), "6B3A28", "wood", bevel=0.04, ink=0.025)
    window(p, (0.0, -1.02, 1.62), 0.3)
    window(p, (0.0, -0.93, 2.42), 0.22)
    # Sails, turned towards the way and leaning back so that they read from above.
    hub = np.array([0, -1.18, 3.2])
    p.tube([(0, -0.6, 3.2), tuple(hub)], [0.13, 0.13], "5A3B27", "wood", 8, ink=0.025)
    p.blob(tuple(hub), (0.19, 0.13, 0.19), "5A3B27", "wood", detail=2, ink=0.02)
    lean = 0.28
    for k in range(4):
        a = k * PI / 2 + 0.42
        m = np.array(Matrix.Rotation(lean, 3, "X") @ Matrix.Rotation(a, 3, "Y"))
        q = Prop(k)
        q.box((0, 0, 1.12), (0.09, 0.08, 2.1), "6B4A30", "wood", bevel=0.02, ink=0.022)
        q.box((0.33, 0.0, 1.28), (0.52, 0.03, 1.55), "F3E7CB" if k % 2 else "E4CFA2", bevel=0.012, ink=0.02)
        for j in range(5):
            q.box((0.3, -0.03, 0.56 + j * 0.36), (0.6, 0.035, 0.05), "6B4A30", "wood", bevel=0.01, ink=0)
        q.box((0.6, -0.03, 1.28), (0.05, 0.04, 1.6), "6B4A30", "wood", bevel=0.01, ink=0)
        for mat, v, f, c, n in q.parts:
            p.parts.append([mat, v @ m.T + hub, f, c, n @ m.T])
    return p


def statue():
    """An old king of the potatoes, grown over with moss."""
    p = Prop(14)
    p.lathe([(1.75, -0.4), (1.72, 0.25), (1.6, 0.36)], "807B70", "stone", sides=8, ink=0.04, shade=0.3)
    p.lathe([(1.4, 0.34), (1.36, 0.8), (1.25, 0.9)], "948E81", "stone", sides=8, ink=0.035)
    p.blob((0, 0, 2.3), (1.3, 1.16, 1.42), "7E796F", "stone", detail=3, lumps=0.12, seed=4, ink=0.045, top="A8AD7C")
    for s, k in ((-1, 1.0), (1, 1.12)):  # Carved eyes: rings and hollows.
        p.tube([(s * 0.5 + math.cos(a) * 0.36 * k, -1.02 + 0.1 * abs(math.cos(a)), 2.62 + math.sin(a) * 0.36 * k) for a in np.linspace(0, 2 * PI, 19)], 0.06, "B8B2A2", "stone", 6, ink=0.02, caps=False)
        p.blob((s * 0.5, -0.99, 2.62), (0.33 * k, 0.12, 0.33 * k), "C9C3B2", "stone", detail=2)
        p.blob((s * 0.5 + 0.05, -1.09, 2.56), (0.17, 0.06, 0.18), "3A3733", "stone", detail=2)
    p.tube([(-0.2, -1.13, 1.98), (0.02, -1.17, 1.93), (0.24, -1.13, 2.0)], 0.04, "3A3733", "stone", 5)
    # Crown with points.
    n = 10
    ring = []
    for j, (r, z) in enumerate(((0.86, 3.28), (0.95, 3.55), (1.02, 3.62))):
        for i in range(n * 2):
            a = PI * i / n
            lift = (0.42 if i % 2 == 0 else 0.0) if j == 2 else 0
            ring.append((math.cos(a) * r, math.sin(a) * r * 0.92, z + lift))
    m = n * 2
    f = [(j * m + i, j * m + (i + 1) % m, (j + 1) * m + (i + 1) % m, (j + 1) * m + i) for j in range(2) for i in range(m)]
    p.add("stone", np.array(ring), f, "C2A95E", ink=0.035)
    p.add("stone", np.array(ring) * (0.93, 0.93, 1), [q[::-1] for q in f], "8A7640")
    # A fork as tall as he is.
    p.tube([(1.62, -0.55, 0.4), (1.6, -0.6, 3.5)], 0.09, "8A8478", "stone", 8, ink=0.03)
    p.box((1.6, -0.6, 3.5), (0.78, 0.13, 0.13), "8A8478", "stone", bevel=0.03, ink=0.03)
    for x in (-0.33, 0, 0.33):
        p.tube([(1.6 + x, -0.6, 3.5), (1.6 + x, -0.6, 4.05), (1.6 + x, -0.6, 4.25)], [0.065, 0.06, 0.01], "8A8478", "stone", 7, ink=0.026)
    p.tube([(1.12, -0.45, 1.9), (1.4, -0.72, 1.95), (1.62, -0.68, 2.1)], [0.15, 0.13, 0.15], "7E796F", "stone", 8, ink=0.03)
    p.tube([(-1.1, -0.4, 1.95), (-1.42, -0.62, 1.7), (-1.2, -0.95, 1.55)], [0.15, 0.13, 0.13], "7E796F", "stone", 8, ink=0.03)
    for x, y, z, s in ((-0.5, -0.2, 3.62, 0.3), (0.95, -0.5, 1.0, 0.34), (-1.2, 0.0, 0.92, 0.4), (0.3, -1.25, 0.9, 0.28)):
        p.blob((x, y, z), (s, s * 0.9, s * 0.36), "5F7F34", "leaf", detail=1, lumps=0.2, top="A9C255", ink=0.02)
    return p


def column(seed, h, broken=True):
    p = Prop(seed)
    p.box((0, 0, 0.08), (0.85, 0.85, 0.36), "A29B8B", "stone", bevel=0.05, ink=0.028)
    profile = [(0.33, 0.25), (0.3, 0.35), (0.28, h * 0.6), (0.27, h)]
    p.lathe(profile, "BDB5A2", "stone", sides=12, ink=0.028, wobble=0.03 if broken else 0, shade=0.25)
    if broken:
        p.blob((0.03, 0, h), (0.27, 0.27, 0.12), "A9A08D", "stone", detail=1, lumps=0.6, seed=seed)
    else:
        p.box((0, 0, h + 0.08), (0.8, 0.8, 0.24), "A29B8B", "stone", bevel=0.05, ink=0.028)
    return p


def arch(w=1.3, h=1.7, seed=0, dark=False):
    """Free-standing arch of single stones, spanning X."""
    p = Prop(seed)
    tones = ("5E596C", "6E687C", "4F4A5C") if dark else ("A9A08D", "BDB5A2", "938B7B")
    for s in (-1, 1):
        for j in range(4):
            p.box((s * w + p.rng.uniform(-0.03, 0.03), 0, h * (j + 0.5) / 4 - 0.05), (0.52, 0.56, h / 4 * 0.98), tones[j % 3], "stone", turn=(0, 0, p.rng.uniform(-0.06, 0.06)), bevel=0.06, ink=0.03)
    n = 9
    for k in range(n):
        a = PI * (k + 0.5) / n
        p.box((math.cos(a) * w, 0, h + math.sin(a) * w), (0.5, 0.52, PI * w / n * 1.02), tones[k % 3], "stone", turn=(0, -a, 0), bevel=0.06, ink=0.03)
    return p


def brick_wall(length, h, seed):
    p = Prop(seed)
    z, j = 0.0, 0
    while z < h:
        x = -length / 2 + (0.25 if j % 2 else 0)
        while x < length / 2:
            w = p.rng.uniform(0.42, 0.62)
            if z < h * (0.55 + 0.45 * math.sin((x / length + 0.5) * 2.6 + seed)):
                p.box((x + w / 2, p.rng.uniform(-0.03, 0.03), z + 0.14), (w - 0.02, 0.42, 0.28), p.rng.choice(("A9A08D", "BDB5A2", "938B7B")), "stone", bevel=0.045, ink=0.025)
            x += w
        z, j = z + 0.28, j + 1
    return p


def plate(seed, biome):
    """The round place a marker stands on. Its top is 0.12 above the origin."""
    p = Prop(seed)
    stone, inner, seam = [("A8A08E", "C4BBA5", "6E7F45"), ("B0A084", "CDBB97", "7C6A4C"), ("BDB296", "DACDAA", "8C9A50"), ("6D677C", "8B849C", "3B3748")][biome]
    p.lathe([(1.42, -0.3), (1.42, 0.0), (1.36, 0.05)], seam, "stone", sides=26, ink=0.03, wobble=0.012)
    n = 11
    for k in range(n):
        a0, a1 = 2 * PI * (k + 0.05) / n, 2 * PI * (k + 0.95) / n
        r0, r1 = 0.86, 1.32 + p.rng.uniform(-0.03, 0.05)
        ring = [(math.cos(a) * r1, math.sin(a) * r1) for a in np.linspace(a0, a1, 4)] + [(math.cos(a) * r0, math.sin(a) * r0) for a in np.linspace(a1, a0, 4)]
        p.sheet(ring, 0.1 + p.rng.uniform(-0.012, 0.012), linear(stone)[None].repeat(24, 0) * p.rng.uniform(0.82, 1.16), "stone", 0.12, ink=0.016)
    p.sheet([(math.cos(a) * 0.8, math.sin(a) * 0.8) for a in np.linspace(0, 2 * PI, 22, endpoint=False)], 0.12, inner, "stone", 0.14, ink=0.018)
    return p


# ---------------------------------------------------------------- bridges

class Bridge:
    """Follows its stretch of the way in a straight line. top(point) is the height one walks on."""

    def __init__(self, way, line):
        line_way = WAYS[way]
        where = near(line_way[:, 0], line_way[:, 1], line)[0].argmin()
        self.middle = line_way[where]
        d = line_way[min(where + 12, len(line_way) - 1)] - line_way[where - 12]
        self.along = d / np.linalg.norm(d)
        self.side = np.array([-self.along[1], self.along[0]])
        # It rests where the bank is level again, on both sides, but never on a plate.
        reach = []
        for sign, stop in ((-1, STOPS[way]), (1, STOPS[way + 1])):
            limit = float((stop - self.middle) @ self.along) * sign - 1.75
            steps = np.arange(1.2, limit, 0.1)
            level_there = float(height(*stop)) - 0.2
            reach.append(next((a for a in steps if float(height(*(self.middle + self.along * a * sign))) > level_there), limit))
        self.middle = self.middle + self.along * (reach[1] - reach[0]) / 2
        self.half = half = sum(reach) / 2
        self.ends = [max(float(height(*(self.middle + self.along * half * s))), float(height(*stop)) - 0.12) for s, stop in ((-1, STOPS[way]), (1, STOPS[way + 1]))]
        self.rise = 0.0

    def z(self, s):
        """s: -1..1 along the bridge."""
        t = (np.clip(s, -1, 1) + 1) / 2
        return lerp(self.ends[0], self.ends[1], t) + self.rise * 4 * t * (1 - t) + 0.07

    def at(self, s, side=0.0, up=0.0):
        p = self.middle + self.along * self.half * s + self.side * side
        return np.array([p[0], p[1], self.z(s) + up])

    @property
    def turn(self):
        return math.atan2(self.along[1], self.along[0])

    def covers(self, x, y):
        d = np.array([x, y]) - self.middle
        s = d @ self.along / self.half
        return s if abs(s) <= 1.12 and abs(d @ self.side) < 1.2 else None

    def pitch(self, s):
        e = 0.05
        return math.atan2(self.z(s + e) - self.z(s - e), 2 * e * self.half)

    def beam(self, p, s, side, up, size, color, mat, **more):
        p.box(tuple(self.at(s, side, up)), size, color, mat, turn=(0, -self.pitch(s), self.turn), **more)


def stone_bridge(b):
    b.rise = 0.5
    p = Prop(21)
    n, wide = 26, 0.92
    s = np.linspace(-1.12, 1.12, n)
    foot = -1.1
    under = np.array([max(foot, b.z(0) - 0.55 - 2.9 * (abs(v) / 0.62) ** 2.6 * 1.0) if abs(v) < 0.8 else foot for v in s])
    for side in (-1, 1):
        verts, color = [], []
        for v, u in zip(s, under):
            top, q = b.at(v, side * wide, -0.02), b.at(v, side * wide)
            verts += [top, (q[0], q[1], lerp(u, top[2], 0.5)), (q[0], q[1], u)]
            color += [linear("A79C88"), linear("938977"), linear("6E675C")]
        f = []
        for i in range(n - 1):
            for k in (0, 1):
                q = (i * 3 + k, i * 3 + k + 1, i * 3 + k + 4, i * 3 + k + 3)
                f.append(q if side < 0 else q[::-1])
        p.add("stone", np.array(verts), f, np.array(color), jitter=0.09)
    verts = []
    for v, u in zip(s, under):
        for side in (-1, 1):
            q = b.at(v, side * wide)
            verts.append((q[0], q[1], u))
    p.add("stone", np.array(verts), [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)], "4E4A46")
    # Paving, parapets and the ring of wedge stones.
    k = 17
    for i in range(k):
        v = (i + 0.5) / k * 2.2 - 1.1
        b.beam(p, v, 0, -0.12, (b.half * 2.2 / k * 1.1, 1.75, 0.12), "7A6E5C", "stone", bevel=0, ink=0)
        for side in (-1, 1):
            tone = p.rng.choice(("D2C4A3", "C4B594", "BBAA88"))
            b.beam(p, v, side * 0.41 + p.rng.uniform(-0.02, 0.02), -0.06, (b.half * 2.2 / k * 0.95, 0.8, 0.14), tone, "stone", bevel=0.03, ink=0.012)
    for i in range(14):
        v = (i + 0.5) / 14 * 2.2 - 1.1
        for side in (-1, 1):
            b.beam(p, v, side * (wide + 0.06), 0.2, (b.half * 2.2 / 14 * 0.97, 0.3, 0.46), p.rng.choice(("9E9686", "B0A794", "8C8475")), "stone", bevel=0.06, ink=0.026)
    for v in (-1.12, 1.12):
        for side in (-1, 1):
            b.beam(p, v, side * (wide + 0.08), 0.3, (0.5, 0.5, 0.9), "A79C88", "stone", bevel=0.07, ink=0.03)
            q = b.at(v, side * (wide + 0.08), 0.9)
            p.blob(tuple(q), (0.2, 0.2, 0.2), "BDB5A2", "stone", detail=2, ink=0.024)
    return p


def rope_bridge(b):
    b.rise = -0.34
    p = Prop(22)
    n = 23
    for i in range(n):
        v = (i + 0.5) / n * 2.04 - 1.02
        b.beam(p, v, p.rng.uniform(-0.03, 0.03), -0.05, (b.half * 2 / n * 0.86, 1.25 + p.rng.uniform(-0.08, 0.08), 0.09), p.rng.choice(("A87C50", "966B42", "B98D5E")), "wood", bevel=0.02, ink=0.016)
    for side in (-1, 1):
        for v in (-1.05, 1.05):
            q = b.at(v, side * 0.75)
            p.tube([(q[0], q[1], q[2] - 0.5), (q[0], q[1], q[2] + 1.05)], [0.13, 0.1], "7A5638", "wood", 8, ink=0.028)
            p.tube([(q[0], q[1], q[2] + 0.66), (q[0], q[1], q[2] + 0.8)], 0.14, "D8C08C", sides=8, ink=0.014)
        line = [b.at(v, side * 0.75, 0.74 - 0.18 * (1 - v * v)) for v in np.linspace(-1.05, 1.05, 15)]
        p.tube(line, 0.035, "D8C08C", sides=5, ink=0.012)
        p.tube([b.at(v, side * 0.66, -0.06) for v in np.linspace(-1.05, 1.05, 11)], 0.035, "B99F6C", sides=5)
        for v in np.linspace(-0.85, 0.85, 9):
            p.tube([b.at(v, side * 0.75, 0.74 - 0.18 * (1 - v * v)), b.at(v, side * 0.66, -0.05)], 0.018, "D8C08C", sides=4)
    return p


def plank_bridge(b):
    b.rise = 0.2
    p = Prop(23)
    n = 11
    for side in (-1, 1):
        p.tube([b.at(v, side * 0.5, -0.17) for v in np.linspace(-1.1, 1.1, 7)], 0.1, "6B4A30", "wood", 7, ink=0.02)
        for v in (-0.98, 0.98):
            q = b.at(v, side * 0.78)
            p.tube([(q[0], q[1], q[2] - 0.6), (q[0], q[1], q[2] + 0.45)], 0.09, "7A5638", "wood", 7, ink=0.024)
    for i in range(n):
        v = (i + 0.5) / n * 2.1 - 1.05
        b.beam(p, v, p.rng.uniform(-0.04, 0.04), -0.05, (b.half * 2.1 / n * 0.92, 1.35 + p.rng.uniform(-0.1, 0.1), 0.11), p.rng.choice(("B08A5C", "9C7448", "C39B6A")), "wood", bevel=0.025, ink=0.018)
    return p


# ---------------------------------------------------------------- setting everything down

FIELD, WHEAT = (4.4, 12.2, -3.2, 5.6), (6.4, 12.3, 98.2, 104.8)     # x0, x1, y0, y1
WARM = []           # x, y, radius: light of lamps on the ground


def biome(y):
    return FOREST if y < 56 else GORGE if y < 98 else VALLEY if y < 148 else HEIGHTS


def inside(area, x, y, margin=0.0):
    return area[0] - margin < x < area[1] + margin and area[2] - margin < y < area[3] + margin


def hides_way(x, y, r, h):
    """Seen from above and in front, a thing of this height covers the ground behind it."""
    d = WAY - (x, y)
    return bool(np.any((np.abs(d[:, 0]) < r + 0.75) & (d[:, 1] > -r - 0.7) & (d[:, 1] < h * 0.78 + 0.7)))


def free(x, y, r, h=0.0, water=True):
    if abs(x) > HALF - 0.35 or y < FRONT + 0.4 or y > 186:
        return False
    if near(x, y, WAY)[0] < r + 0.85 or np.min(np.hypot(*(STOPS - (x, y)).T)) < r + 1.75 or hides_way(x, y, r, h):
        return False
    if water and (near(x, y, RIVER_LINE)[0] < 2.9 + r * 0.6 or near(x, y, BROOK_LINE)[0] < 1.6 + r * 0.5):
        return False
    if inside(FIELD, x, y, r * 0.7) or inside(WHEAT, x, y, r * 0.7):
        return False
    return all(math.hypot(x - a, y - b) > r + c for a, b, c in SOLID)


def take(prop, x, y, r, **more):
    SOLID.append((x, y, r))
    return prop.place(x, y, shadow=more.pop("shadow", r * 1.25), **more)


def scatter(count, low, high, r, h, make, rng, gap=1.0, side=0.0, tries=60, **more):
    """make(k) -> Prop. side pulls things to the edges."""
    done = 0
    for _ in range(count * tries):
        if done == count:
            break
        x = rng.uniform(-HALF, HALF)
        if side and rng.random() < side * (1 - abs(x) / HALF):
            continue
        y, s = rng.uniform(low, high), rng.uniform(0.82, 1.18)
        if not free(x, y, r * s * gap, h * s):
            continue
        take(make(done), x, y, r * s, turn=rng.uniform(-0.5, 0.5) if h > 1.5 else rng.uniform(0, 6.3), scale=s, **more)
        done += 1
    return done


def dress():
    rng = random.Random(77)
    # Plates first: everything keeps away from them.
    for i, (x, y) in enumerate(STOPS):
        plate(40 + i, biome(y)).place(x, y, turn=rng.uniform(0, 6))
        SHADOWS.append((x, y, 1.75, 1.75, 0.5, 0.2))

    # ---- start: tavern, potato field
    take(tavern(), -6.9, 6.4, 2.0, turn=0.24, shadow=2.3)
    WARM.append((-6.6, 4.4, 2.2))
    for x, y in ((-4.7, 5.0), (-9.2, 4.6), (-8.75, 4.25)):
        take(barrel(), x, y, 0.32)
    x0, x1, y0, y1 = FIELD
    k = 0
    for i in range(7):
        x = x0 + 0.65 + i * (x1 - x0 - 1.0) / 6.4
        for j in range(8):
            y = y0 + 0.6 + j * (y1 - y0 - 0.6) / 8
            if math.hypot(x - 8.4, y - 2.4) < 0.9 or free_way(x, y) < 1.4:
                continue
            k += 1
            sprout_row(k).place(x + rng.uniform(-0.06, 0.06), y, shadow=0.3, scale=rng.uniform(0.85, 1.2))
            if k % 6 == 0:
                potato(k, 0.17).place(x + 0.32, y - 0.3, turn=k)
    scarecrow().place(8.4, 2.4, shadow=0.7, turn=-0.15)
    fence(7.0, 1).place(8.3, y1 + 0.35, shadow=0)
    fence(3.2, 2).place(3.95, 0.4, turn=PI / 2 + 0.06)
    for k, (x, y) in enumerate(((-3.0, 1.2), (-2.4, 0.7), (-2.75, 0.35), (-2.6, 0.85))):
        potato(k + 3, 0.24).place(x, y, z=float(height(x, y)) + (0.24 if k == 3 else 0), turn=k * 1.3, shadow=0.3)
    fence(4.0, 3).place(-9.2, 0.4, turn=-0.1)
    signpost().place(-2.2, 8.3, shadow=0.35)
    SOLID.append((-2.2, 8.3, 0.5))

    # ---- forest
    for x, y, s, cap in ((9.6, 20.2, 1.7, "C8412F"), (10.9, 18.9, 1.2, "C8412F"), (-1.6, 27.6, 1.5, "7C5BA6"), (-3.0, 26.4, 1.05, "7C5BA6"), (-10.2, 37.2, 1.9, "E08A3A"), (-11.6, 35.8, 1.2, "E08A3A"),
                         (5.2, 43.8, 1.55, "C8412F"), (6.6, 42.9, 1.0, "C8412F")):
        if free(x, y, 0.45 * s, 0.95 * s):
            take(mushroom(int(x * 7 + y), s, cap), x, y, 0.5 * s)
    tones = ["green", "green", "lime", "olive", "green", "gold", "teal", "rose"]
    scatter(38, 7, 55, 1.0, 2.9, lambda k: round_tree(100 + k, tones[k % 8], 2.9), rng, gap=0.95, side=0.55)
    scatter(46, 9, 57, 0.8, 3.4, lambda k: pine(200 + k, "teal" if k % 3 else "green"), rng, gap=0.9, side=0.75)
    scatter(34, -2, 57, 0.55, 0.7, lambda k: bush(300 + k, tones[k % 7]), rng, side=0.2)
    scatter(26, -2, 58, 0.4, 0.5, lambda k: rock(340 + k, "moss" if k % 2 else "grey", 0.42), rng)
    scatter(26, 8, 57, 0.28, 0.5, lambda k: mushroom(380 + k, 0.55, ("C8412F", "E08A3A", "7C5BA6", "F0C25A")[k % 4]), rng, gap=0.6)
    scatter(5, 14, 54, 0.5, 0.5, lambda k: stump(400 + k), rng)

    # ---- gorge
    for i, build in BRIDGES.items():
        build_bridge(i, build)
    scatter(26, 57, 98, 0.8, 3.2, lambda k: pine(420 + k, ("teal", "olive", "green")[k % 3], 3.2), rng, gap=0.85, side=0.7)
    scatter(9, 57, 99, 0.95, 2.7, lambda k: round_tree(460 + k, ("gold", "lime", "rose")[k % 3], 2.7), rng, side=0.6)
    scatter(30, 57, 100, 0.55, 0.6, lambda k: rock(480 + k, "warm" if k % 3 else "moss", 0.6), rng)
    scatter(16, 57, 100, 0.5, 0.6, lambda k: bush(520 + k, ("olive", "lime", "gold")[k % 3], 0.5), rng)
    k = 0
    for s in range(0, len(RIVER_LINE), 5):  # Boulders at the rim and in the water.
        x, y = RIVER_LINE[s]
        for side in (-1, 1):
            d = rng.uniform(1.3, 3.1)
            t = RIVER_LINE[min(s + 1, len(RIVER_LINE) - 1)] - RIVER_LINE[max(s - 1, 0)]
            t = np.array([-t[1], t[0]]) / max(np.linalg.norm(t), 1e-6)
            px, py = np.array([x, y]) + t * side * d
            if abs(px) < HALF - 0.3 and near(px, py, WAY)[0] > 1.7:
                k += 1
                size = rng.uniform(0.28, 0.72) * (0.6 if d < 1.7 else 1)
                rock(560 + k, "warm" if d > 1.8 else "grey", size, rng.uniform(0.7, 1.2)).place(px, py, shadow=size, turn=k)

    # ---- valley
    take(windmill(), 9.3, 109.2, 1.7, turn=-0.3, shadow=2.0)
    x0, x1, y0, y1 = WHEAT
    for i in range(11):
        for j in range(12):
            wheat(i * 13 + j).place(x0 + 0.25 + i * (x1 - x0 - 0.4) / 10 + rng.uniform(-0.1, 0.1), y0 + 0.3 + j * (y1 - y0 - 0.5) / 11, turn=rng.uniform(0, 6))
    fence(5.8, 8).place((x0 + x1) / 2, y0 - 0.25)
    for x, y in ((5.2, 107.3), (6.6, 107.0), (11.4, 113.3)):
        take(hay(int(x * 3)), x, y, 0.6)
    take(arch(1.25, 1.6, 31), 2.2, 113.6, 1.7, turn=0.5, shadow=1.3)
    for k, (x, y, h, broken) in enumerate(((4.7, 112.3, 2.1, False), (6.2, 114.2, 1.1, True), (3.9, 116.4, 1.7, True), (0.4, 116.2, 0.8, True), (5.4, 117.0, 2.3, False))):
        take(column(50 + k, h, broken), x, y, 0.6)
    take(brick_wall(2.6, 1.3, 2), 1.9, 117.9, 1.2, turn=-0.2)
    lying = column(61, 1.7)
    lying.place(7.6, 116.3, z=float(height(7.6, 116.3)) + 0.3, turn=0.5, tilt=PI / 2, shadow=0.7)
    take(statue(), -6.6, 138.6, 2.0, turn=0.22, shadow=2.3)
    for k, (x, y) in enumerate(((-9.6, 137.0), (-9.4, 140.6), (-3.6, 138.0))):
        take(column(70 + k, 1.0 + 0.5 * k), x, y, 0.55)
    scatter(20, 99, 147, 1.0, 2.8, lambda k: round_tree(600 + k, ("lime", "gold", "green", "rose", "lime")[k % 5], 2.8), rng, side=0.75)
    scatter(16, 99, 148, 0.5, 3.0, lambda k: cypress(640 + k), rng, gap=1.0, side=0.6)
    scatter(22, 99, 148, 0.5, 0.6, lambda k: bush(660 + k, ("lime", "rose", "olive", "gold")[k % 4], 0.45), rng)
    scatter(20, 99, 148, 0.4, 0.4, lambda k: rock(690 + k, "warm" if k % 2 else "moss", 0.4), rng)
    for k in range(5):
        a = 8.6 + k * 0.5
        sheep(k).place(-10.4 + 1.5 * math.cos(a * 2.6), 108.5 + 1.8 * math.sin(a * 1.9), turn=a, shadow=0.35)
    fence(4.2, 9).place(-10.4, 105.4, turn=0.05)

    # ---- heights
    for i in range(15, 19):  # A lantern at the way every few steps, on alternating sides.
        way = WAYS[i]
        for k, t in enumerate((0.3, 0.68)):
            n = int(len(way) * t)
            d = way[n + 1] - way[n - 1]
            side = 1 if (i + k) % 2 else -1
            x, y = way[n] + np.array([-d[1], d[0]]) / np.linalg.norm(d) * side * 1.05
            lantern(720 + i * 2 + k, side=1 if way[n][0] > x else -1).place(x, y, shadow=0.3)
            SOLID.append((x, y, 0.35))
            WARM.append((x + (0.5 if way[n][0] > x else -0.5), y - 0.1, 1.7))
    for k in range(7):  # Ring of old stones.
        a = 2 * PI * k / 7 + 0.3
        x, y = -5.6 + 2.5 * math.cos(a), 160.6 + 1.9 * math.sin(a)
        if free(x, y, 0.4, 1.2):
            take(menhir(740 + k, 1.55 + 0.5 * (k % 3 == 0)), x, y, 0.5, turn=rng.uniform(-0.3, 0.3))
    scatter(13, 151, 183, 0.5, 1.7, lambda k: menhir(760 + k, 1.5 + 0.12 * (k % 5), k % 3 == 0), rng, side=0.3)
    scatter(17, 149, 184, 0.7, 2.7, lambda k: dead_tree(800 + k), rng, gap=0.8, side=0.5)
    scatter(17, 148, 184, 0.75, 3.2, lambda k: pine(830 + k, "dark" if k % 2 else "plum", 3.2), rng, gap=0.9, side=0.8)
    scatter(40, 148, 185, 0.5, 0.7, lambda k: rock(860 + k, "dark", 0.52, 0.95), rng)
    for x, y in ((8.8, 155.8), (-9.2, 166.3), (9.6, 171.4), (0.8, 176.8), (-11.2, 175.0)):
        if free(x, y, 0.5, 0.7):
            take(crystal(int(y), 0.75), x, y, 0.5)
            WARM.append((x, y - 0.2, -1.6))
    scatter(14, 150, 183, 0.3, 0.5, lambda k: mushroom(900 + k, 0.55, "6FD0C8", False), rng, gap=0.6)
    # The gate that leads on into the fog.
    gate = arch(1.75, 3.0, 77, dark=True)
    gate.place(-6.0, 183.2, turn=-0.12, shadow=1.8)
    for s in (-1, 1):
        lantern(950 + s, side=-s).place(-6.0 + s * 2.6, 181.9, shadow=0.3)
        WARM.append((-6.0 + s * 2.2, 181.6, 1.8))

    # ---- flowers
    for k in range(420):
        y = rng.uniform(-3, 147)
        x = rng.uniform(-HALF + 0.5, HALF - 0.5)
        if free(x, y, 0.05) and rng.random() < (1 if 98 < y else 0.45):
            c = ("FFF8EA", "F6CB45", "EE8FA6", "7FA6E0")[int(noise(np.float64(x * 0.3), np.float64(y * 0.3), 3) * 3.99)]
            for _ in range(3):
                q = flower(k, c)
                px, py = x + rng.uniform(-0.35, 0.35), y + rng.uniform(-0.35, 0.35)
                q.place(px, py, scale=rng.uniform(0.8, 1.25), turn=rng.uniform(0, 6))


def free_way(x, y):
    return float(min(near(x, y, WAY)[0], np.min(np.hypot(*(STOPS - (x, y)).T)) - 0.5))


def signpost():
    p = Prop(6)
    p.tube([(0, 0, -0.2), (0.02, 0, 1.25)], [0.09, 0.07], "7A5638", "wood", 7, ink=0.022)
    for z, s in ((0.98, 1), (0.66, -1)):
        shape = [(-0.42, -0.11), (0.36, -0.11), (0.52, 0.0), (0.36, 0.11), (-0.42, 0.11)]
        v = [(s * x + 0.05, -0.1, z + h) for x, h in shape] + [(s * x + 0.05, -0.04, z + h) for x, h in shape]
        f = [tuple(range(5)) if s > 0 else tuple(range(5))[::-1]] + [((i + 1) % 5, i, i + 5, (i + 1) % 5 + 5) if s > 0 else (i, (i + 1) % 5, (i + 1) % 5 + 5, i + 5) for i in range(5)]
        p.add("wood", np.array(v), f, "C79A5A", ink=0.022)
    return p


def stump(seed):
    p = Prop(seed)
    p.lathe([(0.5, -0.12), (0.34, 0.1), (0.3, 0.42)], "6E4A30", "wood", sides=11, ink=0.028, wobble=0.06, shade=0.3)
    p.lathe([(0.27, 0.42), (0.26, 0.45)], "D3A871", sides=11)
    p.lathe([(0.15, 0.45), (0.14, 0.46)], "A87C50", sides=11)
    return p


def wheat(seed):
    p = Prop(seed)
    verts, faces, color = [], [], []
    for k in range(7):
        a, r = k * 2.4 + seed, 0.05 + 0.04 * k
        x, y = math.cos(a) * r, math.sin(a) * r
        h, w = p.rng.uniform(0.5, 0.72), 0.055
        lean = p.rng.uniform(0.02, 0.14)
        i = len(verts)
        verts += [(x - w * 0.4, y, 0), (x + w * 0.4, y, 0), (x + w + lean * 0.6, y, h * 0.66), (x + lean, y - 0.02, h), (x - w + lean * 0.6, y, h * 0.66)]
        color += [linear("8A6A2A")] * 2 + [linear("DDAA3C")] * 1 + [linear("F6D670")] + [linear("DDAA3C")]
        faces += [(i, i + 1, i + 2, i + 3, i + 4)]
    v = np.array(verts)
    p.add("leaf", v, faces, np.array(color), normals=np.tile([0.0, -0.45, 0.9], (len(v), 1)))
    return p


def hay(seed):
    p = Prop(seed)
    p.lathe([(0.62, -0.05), (0.66, 0.3), (0.5, 0.72), (0.24, 1.02), (0.05, 1.12)], "D9AE4A", "leaf", sides=13, wobble=0.05, ink=0.032, color_of=lambda t: linear("A67A2C") * (1 - t) + linear("F0CE6C") * t)
    return p


def cypress(seed):
    p = Prop(seed)
    p.tube([(0, 0, -0.2), (0, 0, 0.4)], 0.1, "5A3E2C", "wood", 6)
    low, top = LEAVES["teal" if seed % 3 else "green"]
    p.blob((0, 0, 1.55), (0.42, 0.42, 1.45), low, "leaf", 2, clumps=15, seed=seed, ink=0.035, top=top)
    return p


def sheep(seed):
    p = Prop(seed)
    p.blob((0, 0, 0.32), (0.32, 0.23, 0.22), "CFC4AE", detail=2, clumps=11, seed=seed, ink=0.022, top="FFF9EA")
    p.blob((0.32, 0, 0.36), (0.12, 0.1, 0.12), "4A3F3C", detail=1, ink=0.016)
    for x in (-0.16, 0.16):
        for y in (-0.1, 0.1):
            p.tube([(x, y, 0.2), (x, y, -0.02)], 0.035, "4A3F3C", sides=5)
    return p


BUILT = {}


def build_bridge(way, kind):
    b = BUILT[way] = Bridge(way, BROOK_LINE if kind == "plank" else RIVER_LINE)
    prop = {"stone": stone_bridge, "rope": rope_bridge, "plank": plank_bridge}[kind](b)
    prop.place(0, 0, z=0)  # Built where it stands. The stretch it belongs to is found by its middle:
    rows = {k: v[-1 - sum(1 for q in prop.parts if q[0] == k) + 1:] for k, v in BAGS[0].rows.items() if any(q[0] == k for q in prop.parts)}
    for mat, parts in rows.items():
        del BAGS[0].rows[mat][-len(parts):]
        bag_at(b.middle[1]).rows.setdefault(mat, []).extend(parts)
    SOLID.append((*b.middle, b.half * 0.9))
    for s in np.linspace(-0.8, 0.8, 5):
        q = b.at(s)
        SHADOWS.append((q[0], q[1], 1.2, 1.2, 0.5, 1.6))


# ---------------------------------------------------------------- ground

def bilinear(field, h, w):
    """A coarse field on a finer grid."""
    H, W = field.shape
    y, x = np.clip((np.arange(h) + 0.5) * H / h - 0.5, 0, H - 1), np.clip((np.arange(w) + 0.5) * W / w - 0.5, 0, W - 1)
    j, i = np.minimum(y.astype(int), H - 2), np.minimum(x.astype(int), W - 2)
    v, u = (y - j)[:, None], (x - i)[None]
    a, b = field[j][:, i], field[j][:, i + 1]
    c, d = field[j + 1][:, i], field[j + 1][:, i + 1]
    return ((a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v).astype(np.float32)


def three(t, a, b, c):
    a, b, c = rgb(a), rgb(b), rgb(c)
    t = np.clip(t, 0, 1)[..., None]
    return np.where(t < 0.5, a + (b - a) * t * 2, b + (c - b) * (t * 2 - 1)).astype(np.float32)


def ground_texture(k, w=1024, h=2048):
    y0 = FRONT + k * PART
    gx, gy = np.meshgrid((np.arange(w // 4) + 0.5) / (w // 4) * 2 * HALF - HALF, (np.arange(h // 4) + 0.5) / (h // 4) * PART + y0)
    way, river, brook = (bilinear(near(gx, gy, line)[0], h, w) for line in (WAY, RIVER_LINE, BROOK_LINE))
    z = bilinear(height(gx, gy), h, w)
    steep = bilinear(slope(gx, gy), h, w)
    x, y = np.meshgrid(((np.arange(w) + 0.5) / w * 2 - 1) * HALF, (np.arange(h) + 0.5) / h * PART + y0)
    x, y = x.astype(np.float32), y.astype(np.float32)

    patches = fbm(x, y, 0.42, 3, 40)
    dabs = noise((x + 0.5 * y) * 6.5, (y - 0.4 * x) * 1.7, 41) * 0.6 + noise((x + 0.3 * y) * 13, y * 3.4, 42) * 0.4
    t = (patches - 0.5) * 1.5 + 0.5 + (dabs - 0.5) * 0.55
    border = y + (fbm(x, y, 0.2, 3, 43) - 0.5) * 9
    color = three(t, "3D6A2E", "6B9C3C", "A3BF4F")
    color = mix(color, three(t, "5B7B38", "93A54C", "C9BE6B"), smooth(51, 62, border))
    color = mix(color, three(t, "64973A", "9FC24B", "D9DA6A"), smooth(94, 101, border))
    color = mix(color, three(t, "35324A", "565269", "7E7A84"), smooth(143, 156, border))
    # Moss and ash in the dark.
    color = mix(color, three(t, "2F4A45", "4A6B5A", "6E8A66"), smooth(0.55, 0.68, fbm(x, y, 0.5, 3, 44)) * smooth(146, 154, border) * 0.7)
    # Specks of flowers in the meadows.
    speck = noise(x * 9, y * 9, 45) * smooth(0.5, 0.66, fbm(x, y, 0.33, 2, 46))
    color = mix(color, rgb("F7E38A"), smooth(0.66, 0.72, speck) * smooth(96, 102, border) * (1 - smooth(143, 148, border)) * 0.8)

    # Rock where it is steep, in layers.
    layers = 0.5 + 0.5 * np.sin(z * 9 + (fbm(x, y, 0.8, 3, 47) - 0.5) * 7)
    warm, dark = three(layers * 0.75 + dabs * 0.3, "6B5B4B", "A08C72", "CDB994"), three(layers * 0.75 + dabs * 0.3, "2E2B3C", "534E66", "7F7993")
    cliff = warm * (1 - smooth(143, 156, border))[..., None] + dark * smooth(143, 156, border)[..., None]
    color = mix(color, cliff, smooth(0.62, 1.05, steep + (dabs - 0.5) * 0.5))
    # Banks: sand above the water, dark stones below.
    for line, water, wide in ((river, RIVER_LEVEL, 3.2), (brook, brook_level(y), 2.0)):
        beside = smooth(wide, wide - 0.6, line)
        color = mix(color, three(dabs, "8F7A58", "BBA377", "DCC79A"), beside * smooth(water + 0.55, water + 0.15, z))
        color = mix(color, three(dabs, "2F4C4A", "46675E", "5F8272"), beside * smooth(water + 0.04, water - 0.12, z))

    # Fields: furrows of dark soil, and stubble.
    for area, turn, tones in ((FIELD, 0, ("4A2F1D", "6F4A2D", "8E6540")), (WHEAT, 1, ("9A7430", "C89B42", "E3BE62"))):
        ax0, ax1, ay0, ay1 = area
        wob = (fbm(x, y, 0.9, 2, 48) - 0.5) * 0.5
        mask = smooth(-0.1, 0.12, np.minimum(np.minimum(x - ax0, ax1 - x), np.minimum(y - ay0, ay1 - y)) + wob)
        across = x if not turn else y
        furrow = 0.5 + 0.5 * np.sin((across + wob * 0.2) * 2 * PI / 0.62)
        color = mix(color, three(furrow * 0.7 + dabs * 0.35, *tones), mask * smooth(1.25, 1.6, way))

    # The way: a light band with a dark brushed border, worn hollow in the middle.
    ragged = (fbm(x, y, 1.5, 3, 49) - 0.5) * 0.34
    at_stop = np.full_like(way, 1e9)
    for sx, sy in STOPS:
        at_stop = np.minimum(at_stop, np.hypot(x - sx, y - sy))
    edge = np.minimum(way - 0.66, at_stop - 1.95) + ragged
    trail = three(dabs * 0.8 + patches * 0.35, "B98F58", "DDB87C", "F2D9A2")
    trail = mix(trail, three(dabs * 0.8 + patches * 0.35, "BD9F72", "DAC298", "F0E0BC"), smooth(51, 62, border))
    trail = mix(trail, three(dabs * 0.8 + patches * 0.35, "C49A5C", "E8C687", "FBE6B2"), smooth(94, 101, border))
    trail = mix(trail, three(dabs * 0.8 + patches * 0.35, "857C97", "ABA2B8", "CFC8D4"), smooth(143, 156, border))
    pebble = noise(x * 5.2, y * 5.2, 50)
    trail = trail * (1 - 0.16 * smooth(0.72, 0.78, pebble) + 0.12 * smooth(0.8, 0.84, pebble))[..., None]
    trail = trail * lerp(0.86, 1.04, smooth(0.0, -0.4, edge))[..., None]
    color = color * (1 - 0.36 * smooth(0.42, 0.02, edge))[..., None]
    color = mix(color, trail, smooth(0.05, -0.05, edge))
    color = color * (1 - 0.35 * smooth(0.05, 0.0, np.abs(edge - 0.02)) * (dabs > 0.3))[..., None]

    # Painted shadows under everything that stands, and light under the lamps.
    shade = np.ones((h, w), np.float32)
    scale_x, scale_y = w / (2 * HALF), h / PART

    def window_of(cx, cy, r):
        i0, i1 = int((cx - r + HALF) * scale_x), int((cx + r + HALF) * scale_x) + 1
        j0, j1 = int((cy - r - y0) * scale_y), int((cy + r - y0) * scale_y) + 1
        return slice(max(0, j0), max(0, min(h, j1))), slice(max(0, i0), max(0, min(w, i1)))

    for sx, sy, rx, ry, strength, reach in SHADOWS:
        cx, cy = sx - SUN[0] * rx * 0.55 * reach, sy - SUN[1] * ry * 0.55 * reach
        s = window_of(cx, cy, max(rx, ry) * 1.6)
        if shade[s].size:
            r = np.hypot((x[s] - cx) / rx, (y[s] - cy) / ry) + (dabs[s] - 0.5) * 0.3
            shade[s] *= 1 - strength * smooth(1.35, 0.5, r)
    tint = np.stack([shade ** 1.15, shade ** 1.02, shade ** 0.82], -1)
    color = color * tint
    for sx, sy, r in WARM:
        s = window_of(sx, sy, abs(r) * 1.1)
        if color[s].size:
            glow = smooth(1, 0, np.hypot(x[s] - sx, y[s] - sy) / abs(r) + (dabs[s] - 0.5) * 0.25)[..., None]
            color[s] = color[s] + glow * (color[s] * 0.7 + 0.12) * (rgb("FFB650") if r > 0 else rgb("6FD8D0")) * 0.75
    color = color * (0.93 + 0.14 * dabs)[..., None]
    kit.save_texture(f"ground_{k + 1}", color)


def ground(k):
    y0 = FRONT + k * PART
    nx, ny = 66, 104
    xs, ys = np.linspace(-HALF, HALF, nx + 1), np.linspace(y0, y0 + PART, ny + 1)
    x, y = np.meshgrid(xs, ys)
    z = height(x, y)
    e = 0.15
    n = np.stack([height(x - e, y) - height(x + e, y), height(x, y - e) - height(x, y + e), np.full_like(x, 2 * e)], -1)
    n /= np.linalg.norm(n, axis=-1)[..., None]
    verts = np.stack([x, y, z], -1).reshape(-1, 3)
    i, j = np.meshgrid(np.arange(nx), np.arange(ny))
    a = (j * (nx + 1) + i).ravel()
    faces = list(zip(a, a + 1, a + nx + 2, a + nx + 1))
    uv = np.stack([(x + HALF) / (2 * HALF), (y - y0) / PART], -1).reshape(-1, 2)
    BAGS[k].add(f"ground_{k + 1}", verts, faces, np.ones((len(verts), 4)), n.reshape(-1, 3), uv)

    # The cut edge: turf, earth and stones down to the table.
    def wall(px, py, out, turn):
        px, py = np.asarray(px, float), np.asarray(py, float)
        top = height(px, py)
        along = px + py
        rows = [(0.0, 0.0, "6E8F3A"), (0.09, 0.05, "5B7D30"), (0.12, 0.2, "4B3524"), (0.05, 0.24, "6B4A2F"), (0.16, 0.5, "7D5939"), (0.12, 0.78, "6A5A4B"), (0.24, 1.0, "57493E")]
        v, c = [], []
        dark = smooth(146, 152, py)[:, None]
        for reach, t, tone in rows:
            zz = top - np.minimum(t * (top - TABLE), 0.05 if t == 0.05 else 9)
            if t in (0.2, 0.24):
                zz = top - np.minimum(t * (top - TABLE), 0.26) - 0.07 * noise(along * 2.3, along * 0 + 1, 5)
            push = reach * (0.55 + 0.9 * noise(along * 0.9, along * 0 + t * 9, 60)) + (0.16 * noise(along * 0.5, along * 0 + t * 5, 61) if t > 0.3 else 0)
            v.append(np.stack([px + out[0] * push, py + out[1] * push, zz], -1))
            base = linear(tone) * (1 - dark) + linear({"6E8F3A": "565269", "5B7D30": "4A6B5A"}.get(tone, "3A3548")) * dark
            wet = (top < 0.0)[:, None]  # Where the river leaves the map.
            c.append(base * (1 - wet) + linear("46675E") * wet)
        m = len(px)
        f = [(r * m + q, (r + 1) * m + q, (r + 1) * m + q + 1, r * m + q + 1) for r in range(len(rows) - 1) for q in range(m - 1)]
        v, c = np.concatenate(v), np.concatenate(c)
        p = Prop(k)
        p.add("stone", v, f if turn else [q[::-1] for q in f], c, jitter=0.12)
        BAGS[k].add("stone", *[p.parts[0][q] for q in (1, 2, 3, 4)])

    wall(np.full(ny + 1, HALF), ys, (1, 0), True)
    wall(np.full(ny + 1, -HALF), ys, (-1, 0), False)
    if k == 0:
        wall(xs, np.full(nx + 1, FRONT), (0, -1), True)
    rng = random.Random(k + 5)
    for _ in range(15):  # Stones that stick out of the earth.
        side = rng.choice((-1, 1))
        y = rng.uniform(y0, y0 + PART)
        top = float(height(side * HALF, y))
        if top < 0.4:
            continue
        s = rng.uniform(0.2, 0.42)
        rock(1000 + k * 50 + _, "dark" if y > 148 else "warm", s, 0.8).place(side * (HALF + 0.12), y, z=rng.uniform(TABLE + 0.1, top - 0.5), turn=rng.uniform(0, 6))


# ---------------------------------------------------------------- water, grass and fog

def ribbon(line, half, shore, z_of):
    """u: 0.5 in the middle, 0.23 and 0.77 at the shore, where the shader draws foam. v along the stream."""
    d = np.gradient(line, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], -1) / np.linalg.norm(d, axis=1)[:, None]
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    rows = []
    for a in np.linspace(-1, 1, 7):
        p = line + n * a * half
        rows.append(np.concatenate([p, z_of(p)[:, None], (0.5 + a * half / shore * 0.27)[None].repeat(len(line), 0)[:, None] if np.ndim(a) else np.full((len(line), 1), 0.5 + a * half / shore * 0.27), s[:, None] * 0.24], 1))
    g = np.stack(rows, 1)
    keep = np.abs(line[:, 0]) < HALF + 0.35
    g = g[keep]
    g[..., 0] = np.clip(g[..., 0], -HALF - 0.12, HALF + 0.12)
    # Over the edge of the map and down.
    first, last = g[0].copy(), g[-1].copy()
    for end, at in ((first, 0), (last, -1)):
        steps = []
        for drop, out in ((0.12, 0.16), (0.5, 0.26), (1.0, 0.3)):
            q = end.copy()
            q[:, 0] += np.sign(end[:, 0]) * out
            q[:, 2] = end[:, 2] * (1 - drop) + (TABLE + 0.05) * drop
            q[:, 4] += (drop * (end[:, 2] - TABLE) * 0.24 + 0.02) * (-1 if at == 0 else 1)
            steps.append(q)
        g = np.concatenate([np.stack(steps[::-1]), g]) if at == 0 else np.concatenate([g, np.stack(steps)])
    m = g.shape[1]
    f = [(i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j) for i in range(len(g) - 1) for j in range(m - 1)]
    v = g.reshape(-1, 5)
    p = v[list(f[len(f) // 2])][:, :3]
    if np.cross(p[1] - p[0], p[2] - p[0])[2] < 0:
        f = [q[::-1] for q in f]
    return v[:, :3], f, v[:, 3:]


def water():
    bag = Bag()
    for args in ((RIVER_LINE, 2.5, 1.72, lambda p: np.full(len(p), RIVER_LEVEL)), (BROOK_LINE, 1.35, 1.12, lambda p: brook_level(p[:, 1] * 0 + 125) + (125 - p[:, 1]) * 0.0 + smooth(-14, 14, p[:, 0]) * 0.06)):
        v, f, uv = ribbon(*args)
        bag.add("water", v, f, np.ones((len(v), 4)), soft_normals(v, f), uv)
    return bag


def grass(low, high, count, tall, seed):
    """Blades for the wind shader: red is the height along the blade, green a phase per tuft, blue the brightness."""
    rng = random.Random(seed)
    verts, faces, colors = [], [], []
    made = 0
    for _ in range(count * 12):
        if made == count:
            break
        x, y = rng.uniform(-HALF + 0.15, HALF - 0.15), rng.uniform(low, high)
        thick = float(fbm(np.float64(x), np.float64(y), 0.4, 2, 70))
        if rng.random() > (thick - 0.3) * 2.6 or free_way(x, y) < 1.15 or inside(FIELD, x, y, 0.1) or inside(WHEAT, x, y, 0.1):
            continue
        if near(x, y, RIVER_LINE)[0] < 3.1 or near(x, y, BROOK_LINE)[0] < 1.7 or any(math.hypot(x - a, y - b) < c * 0.75 for a, b, c in SOLID):
            continue
        made += 1
        phase, z = rng.random(), float(height(x, y))
        for _ in range(rng.randint(5, 7)):
            base = np.array([x + rng.gauss(0, 0.12), y + rng.gauss(0, 0.12), z - 0.03])
            h, w, a = tall * rng.uniform(0.65, 1.3), rng.uniform(0.035, 0.055), rng.uniform(0, PI)
            side = np.array([math.cos(a), math.sin(a) * 0.4, 0]) * w
            lean = np.array([rng.gauss(0, 0.35), rng.gauss(0, 0.35), 0]) * h
            light, i = rng.random(), len(verts)
            verts += [base - side, base + side, base + lean * 0.3 + (0, 0, h * 0.55) + side * 0.7, base + lean + (0, 0, h), base + lean * 0.3 + (0, 0, h * 0.55) - side * 0.7]
            colors += [(0, phase, light, 1), (0, phase, light, 1), (0.55, phase, light, 1), (1, phase, light, 1), (0.55, phase, light, 1)]
            faces.append((i, i + 1, i + 2, i + 3, i + 4))
    bag = Bag()
    v = np.array(verts)
    bag.add("grass", v, faces, np.array(colors), np.tile([0.0, 0, 1], (len(v), 1)))
    return bag


def fog():
    """Sheets that rise one behind the other, wider than the table, and lie down on it beside the map."""
    bag = Bag()
    xs = np.linspace(-48, 48, 81)
    sheets = 6
    for s in range(sheets):
        t = s / (sheets - 1)
        front = 181.2 + s * 1.5
        ys = front + np.array([0, 0.8, 1.8, 3.2, 5, 8, 13, 24])
        x, y = np.meshgrid(xs, ys)
        front_line = 1.6 * np.sin(x * 0.23 + s * 1.9) + 0.9 * np.sin(x * 0.57 + s * 2.7)
        y = y + front_line
        beside = smooth(13.5, 25, np.abs(x))
        base = lerp(level(np.minimum(y, 200)) + 0.25, TABLE + 0.2, beside)
        back = y - front - front_line
        z = base + (0.45 + s * 0.6) * smooth(0, 4, back) + 0.8 * smooth(0, 6, back) * (fbm(x, y, 0.22, 3, 80 + s) - 0.35) * 2
        solid = np.interp(back, [0, 0.8, 1.8, 3.2, 5, 8], [0, 0.12, 0.3, 0.52, 0.75, 1.0]) * lerp(0.75, 1, t)
        solid = np.where(back > 7, 1.0, solid)
        light = lerp(0.25, 0.85, t) + 0.25 * (fbm(x, y, 0.22, 3, 80 + s) - 0.5)
        n = len(xs)
        f = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(len(ys) - 1) for i in range(n - 1)]
        v = np.stack([x, y, z], -1).reshape(-1, 3)
        c = np.stack([solid, np.clip(light, 0, 1), np.full_like(x, s / sheets), np.ones_like(x)], -1).reshape(-1, 4)
        bag.add("fog", v, f, c, soft_normals(v, f))
    return bag


def cloud_texture(n=256):
    """Tiling noise with soft crests."""
    y, x = np.mgrid[0:n, 0:n] / n
    out, weight = 0, 1.0
    rng = np.random.default_rng(12)
    for cells in (4, 8, 16, 32):
        g = rng.random((cells, cells))
        px, py = x * cells, y * cells
        i, j = px.astype(int), py.astype(int)
        u, v = px - i, py - j
        u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
        i1, j1 = (i + 1) % cells, (j + 1) % cells
        layer = (g[j, i] * (1 - u) + g[j, i1] * u) * (1 - v) + (g[j1, i] * (1 - u) + g[j1, i1] * u) * v
        out = out + (1 - np.abs(layer * 2 - 1)) * weight
        weight *= 0.55
    out = (out - out.min()) / (out.max() - out.min())
    kit.save_texture("clouds", np.repeat(out[..., None], 3, -1))


# ---------------------------------------------------------------- into Blender and out again

def to_object(name, bag, raw_colors=False):
    verts, tris, paint, normals, uvs, index, names = [], [], [], [], [], [], list(bag.rows)
    base = 0
    for m, mat in enumerate(names):
        for v, f, c, n, uv in bag.rows[mat]:
            t = [(q[0], q[a], q[a + 1]) for q in f for a in range(1, len(q) - 1)]
            verts.append(v)
            tris.append(np.array(t, np.int64) + base)
            paint.append(c)
            normals.append(n)
            uvs.append(np.zeros((len(v), 2)) if uv is None else uv)
            index.append(np.full(len(t), m))
            base += len(v)
    verts, tris, paint, normals, uvs, index = (np.concatenate(a) for a in (verts, tris, paint, normals, uvs, index))
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(verts))
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    mesh.loops.add(tris.size)
    mesh.loops.foreach_set("vertex_index", tris.astype(np.int32).ravel())
    mesh.polygons.add(len(tris))
    mesh.polygons.foreach_set("loop_start", np.arange(len(tris), dtype=np.int32) * 3)
    mesh.polygons.foreach_set("material_index", index.astype(np.int32))
    for mat in names:
        mesh.materials.append(bpy.data.materials[mat])
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", uvs[tris.ravel()].astype(np.float32).ravel())
    color = np.clip(paint, 0, 1).astype(np.float32)
    if not raw_colors:
        color[:, :3] = np.sqrt(color[:, :3])
    mesh.color_attributes.new("Paint", "FLOAT_COLOR", "CORNER").data.foreach_set("color", color[tris.ravel()].ravel())
    mesh.update()
    mesh.shade_smooth()
    mesh.normals_split_custom_set_from_vertices(normals.astype(np.float32))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    print("BUILT", name, "tris", len(tris), "materials", names)
    return obj


def materials():
    kit.material("leaf", texture=None)
    kit.material("wood", texture=None)
    kit.material("stone", texture=None)
    kit.material("paint", texture=None)
    kit.material("glow", "FFC45A", texture=None, glow=2.2)
    kit.material("glow_cool", "7FE6DC", texture=None, glow=1.8)
    for name, color in (("water", "4E9AA0"), ("grass", "93B84A"), ("fog", "8E8CA6")):
        kit.material(name, color, texture=None)
    for name in ("leaf", "wood", "stone", "paint"):  # Vertex paint for the preview.
        m = bpy.data.materials[name]
        nodes, links = m.node_tree.nodes, m.node_tree.links
        paint, square = nodes.new("ShaderNodeVertexColor"), nodes.new("ShaderNodeVectorMath")
        paint.layer_name, square.operation = "Paint", "MULTIPLY"
        shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        for k in (0, 1):
            links.new(paint.outputs[0], square.inputs[k])
        links.new(square.outputs[0], shader.inputs["Base Color"])


def layout(scenery):
    """Exact places for Unity: x, height, z."""
    def on_top(x, y):
        """What one sees from above: the ground or a bridge."""
        guess = float(height(x, y))
        for b in BUILT.values():
            along = b.covers(x, y)
            guess = guess if along is None else max(guess, b.z(along))
        # A few rays, for there are gaps between planks and stones.
        around = ((0, 0), (0.1, 0), (-0.1, 0), (0, 0.1), (0, -0.1))
        hits = [o.ray_cast((x + a, y + b, guess + 1.0), (0, 0, -1)) for o in scenery for a, b in around]
        return max(at.z for hit, at, _, _ in hits if hit)
    stops = [[float(x), float(height(x, y)) + 0.12, float(y)] for x, y in STOPS]
    paths = []
    for i, way in enumerate(WAYS):
        length = np.linalg.norm(np.diff(way, axis=0), axis=1).sum()
        n = int(np.clip(round((length - 3.2) / 0.95) + 1, 8, 14))
        s = np.linspace(1.6, length - 1.6, n) / length * (len(way) - 1)
        paths.append([[float(np.interp(a, np.arange(len(way)), way[:, 0])), 0.0, float(np.interp(a, np.arange(len(way)), way[:, 1]))] for a in s])
        for p in paths[-1]:
            p[1] = on_top(p[0], p[2])
    return dict(stops=sum(stops, []), paths=[dict(points=sum(p, [])) for p in paths])


def render_preview(path):
    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else engines[0]
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.78, 0.9, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle = 3.0, 0.05
    sun.rotation_euler = Vector(SUN).to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    camera = scene.camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    camera.data.type, camera.data.ortho_scale, camera.data.clip_end = "ORTHO", 168, 500
    pitch = math.radians(52)
    middle = Vector((0, 97, 0))
    camera.location = middle + Vector((0, -math.cos(pitch), math.sin(pitch))) * 200
    camera.rotation_euler = (middle - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 320, 1600
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    out = os.environ.get("POTATO_OUT", OUT)
    os.makedirs(os.path.join(out, "Models"), exist_ok=True)
    kit.setup(os.path.join(out, "Textures"))
    os.remove(os.path.join(out, "Textures", "pencil.png"))
    for d in (1, 2, 3):
        SPHERES[d] = sphere(d)
    materials()
    dress()
    for k in range(PARTS):
        ground(k)
        ground_texture(k)
        kit.material(f"ground_{k + 1}", texture=f"ground_{k + 1}")
    cloud_texture()
    objects = [to_object(f"campaign_{k + 1}", BAGS[k]) for k in range(PARTS)]
    objects.append(to_object("campaign_water", water()))
    objects.append(to_object("campaign_grass_1", grass(-4, 56, 850, 0.3, 1), True))
    objects.append(to_object("campaign_grass_2", grass(56, 147, 950, 0.26, 2), True))
    objects.append(to_object("campaign_fog", fog(), True))
    from build_world import export
    for obj in objects:
        export(obj, os.path.join(out, "Models", obj.name + ".fbx"))
    kit.write_materials(os.path.join(out, "materials.json"))
    with open(os.path.join(out, "layout.json"), "w") as f:
        json.dump(layout(objects[:PARTS]), f)
    render_preview(os.path.join(os.environ.get("POTATO_PREVIEW", HERE), "preview_campaign.png"))


if __name__ == "__main__":
    main()
