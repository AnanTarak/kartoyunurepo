"""Draws the frame language of dialogue, slots, hub and sandbox: chiselled gold on ink, like the logo.

Run:  Blender -b --factory-startup -P BlenderSource/build_frames.py     (or any Python with numpy)
Writes Assets/Art/UI/Zelda/*.png. Everything is twice its size on screen. Corner sizes are in Editor/ZeldaUi.cs.

A side of a nine-sliced picture is stretched, so nothing may change along it: pencil strokes and ornaments stay in the corners.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
from ink_kit import Canvas, grow, mix, noise, pencil, ramp, rgb, save_png, smooth  # noqa: E402

OUT = os.environ.get("FRAMES_OUT", os.path.join(HERE, "..", "Assets", "Art", "UI", "Zelda"))
INK, NIGHT = "1C0F16", "20121A"
# From the side the light falls on to the one it never reaches.
GOLD = ((0.0, "7C2412"), (0.35, "C4541A"), (0.6, "FF9A2B"), (0.82, "FFD35C"), (1.0, "FFF0B8"))
RUBY = ((0.0, "5A0F1C"), (0.4, "A5161F"), (0.7, "E3432B"), (1.0, "FFB08A"))
LIGHT = np.array([-0.45, 0.89])


def mirrored(ring, width, height):
    """The same drawing in all four corners, from the one in the lower left."""
    p = np.asarray(ring, float)
    return [p, p * (-1, 1) + (width, 0), p * (1, -1) + (0, height), p * (-1, -1) + (width, height)]


def around(corner, width, height):
    """Closed outline from the points of the lower left corner, listed from its left side to its lower side."""
    p = np.asarray(corner, float)
    right, top, both = p[::-1] * (-1, 1) + (width, 0), p[::-1] * (1, -1) + (0, height), p * (-1, -1) + (width, height)
    return np.concatenate([p, right, both, top])


def quiet(x, y, width, height, corner):
    """1 in the corners, 0 along the sides that are stretched."""
    near_x = 1 - smooth(corner * 0.6, corner * 0.95, np.minimum(x, width - x))
    near_y = 1 - smooth(corner * 0.6, corner * 0.95, np.minimum(y, height - y))
    return near_x * near_y


def chisel(c, shape, stops, calm=None, flat=None):
    """Facets: every pixel takes the light of the edge next to it. flat: hex of the middle, as (width of the facet, hex)."""
    where, x, y = c.window(shape)
    distance, nearest = c.edges(shape, x, y)
    light = []
    for ring_index, ring in enumerate(shape):
        p = np.asarray(ring, float)
        d = np.roll(p, -1, 0) - p
        n = np.stack([d[:, 1], -d[:, 0]], -1) / np.maximum(np.linalg.norm(d, axis=1), 1e-6)[:, None]
        turn = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
        n *= (1 if turn > 0 else -1) * (1 if ring_index == 0 else -1)
        light += list(0.5 + 0.5 * n @ LIGHT)
    strokes = (pencil(x / 90, y / 90) - 0.5) * 0.34
    if calm is not None:
        strokes = strokes * calm(x, y)
    color = ramp(np.array(light, np.float32)[nearest] + strokes, *stops)
    if flat is not None:
        color = np.where((distance > flat[0])[..., None], ramp(0.62 + strokes, *stops) if flat[1] is None else rgb(flat[1]), color)
    c.paint(where, c.inside(shape, x, y), color)


def diamond(x, y, rx, ry=None):
    ry = ry or rx
    return [np.array([(x - rx, y), (x, y - ry), (x + rx, y), (x, y + ry)], float)]


def stone(c, x, y, rx, ry=None, stops=RUBY, ink=6, rim=5):
    """Cut stone in a gold setting."""
    shape = diamond(x, y, rx, ry)
    c.fill(grow(shape, ink), INK)
    chisel(c, shape, GOLD)
    inner = grow(shape, -rim)
    c.fill(grow(inner, 1.5), INK)
    chisel(c, inner, stops)
    chisel(c, grow(inner, -min(rx, ry or rx) * 0.3), stops[1:])
    c.fill(diamond(x - rx * 0.16, y + (ry or rx) * 0.24, rx * 0.10, (ry or rx) * 0.12), "FFF6DC")


def leaf(start, end, belly, lean=0.35):
    """Blade of a sprout: pointed at both ends, thickest near its foot."""
    a, b = np.asarray(start, float), np.asarray(end, float)
    d = b - a
    n = np.array([-d[1], d[0]]) / np.linalg.norm(d)
    return np.array([a, a + d * lean - n * abs(belly) * 0.15, b, a + d * lean + n * belly])


def body(c, outline, width, height, corner, low, high):
    """Dark inside, lighter where the light comes from. Along each side it stays the same."""
    where, x, y = c.window([outline])
    distance, _ = c.edges([outline], x, y)
    tone = smooth(0, corner * 0.6, distance)
    c.paint(where, c.inside([outline], x, y), mix(rgb(low), rgb(high), tone))


def frame(size=384, corner=152):
    """Large window. The band steps back at each corner to make room for a stone and two leaves."""
    c = Canvas(size, size, 1, (0, 0), oversample=4)
    calm = lambda x, y: quiet(x, y, size, size, corner)  # noqa: E731
    m = 14  # Room for the ink and the stones.
    step = [(m, 96), (m, 74), (m + 14, 60), (m + 14, 44), (44, m + 14), (60, m + 14), (74, m), (96, m)]
    outer = around(step, size, size)
    c.fill(grow([outer], 9), INK)
    body(c, outer, size, size, corner, INK, NIGHT)
    band = 15
    ring = [outer, grow([outer], -band)[0]]
    chisel(c, ring, GOLD, calm)
    # A groove in the middle of the band makes it two rails.
    groove = [grow([outer], -band * 0.52)[0], grow([outer], -band * 0.72)[0]]
    where, x, y = c.window(groove)
    c.paint(where, c.inside(groove, x, y) * np.float32(0.8), "5A1C12")
    # Thin line further in, with a step around the leaves.
    t = 36
    inner = around([(t, 150), (t, 112), (t + 20, 92), (t + 20, 78), (78, t + 20), (92, t + 20), (112, t), (150, t)], size, size)
    line = [inner, grow([inner], -4)[0]]
    where, x, y = c.window(line)
    c.paint(where, c.inside(line, x, y), ramp(0.5 + 0.3 * (y / size - 0.5) * calm(x, y), (0.0, "8A3416"), (0.5, "C4541A"), (1.0, "FFB347")))
    for k, sign in enumerate(((1, 1), (-1, 1), (1, -1), (-1, -1))):
        def put(ring):
            return [mirrored(ring, size, size)[k]]
        leaves = [leaf((40, 46), (24, 132), 17), leaf((46, 40), (132, 24), -17), leaf((48, 48), (88, 88), 12, 0.42), leaf((48, 48), (88, 88), -12, 0.42)]
        for blade in leaves:
            c.fill(grow(put(blade), 5), INK)
        for blade in leaves:
            chisel(c, put(blade), GOLD)
        x, y = 42 if sign[0] > 0 else size - 42, 42 if sign[1] > 0 else size - 42
        stone(c, x, y, 27)
    return c


def slip(size=192, corner=64):
    """Slim frame for low windows: the same band without leaves."""
    c = Canvas(size, size, 1, (0, 0), oversample=4)
    calm = lambda x, y: quiet(x, y, size, size, corner)  # noqa: E731
    m = 10
    outer = around([(m, 48), (m, 38), (m + 10, 28), (28, m + 10), (38, m), (48, m)], size, size)
    c.fill(grow([outer], 7), INK)
    body(c, outer, size, size, corner, INK, NIGHT)
    chisel(c, [outer, grow([outer], -9)[0]], GOLD, calm)
    inner = grow([outer], -17)[0]
    line = [inner, grow([inner], -3)[0]]
    where, x, y = c.window(line)
    c.paint(where, c.inside(line, x, y), "A5421A")
    for px in (24, size - 24):
        for py in (24, size - 24):
            stone(c, px, py, 13, ink=5, rim=4)
    return c


def banner(width=256, height=128, corner=46):
    """Name plate. One notch at each corner, dark red cloth. The stones at its ends are pictures of their own."""
    c = Canvas(width, height, 1, (0, 0), oversample=4)
    calm = lambda x, y: quiet(x, y, width, height, corner)  # noqa: E731
    m = 10
    outer = around([(m, 44), (m, m + 18), (m + 18, m + 18), (m + 18, m), (44, m)], width, height)
    c.fill(grow([outer], 7), INK)
    chisel(c, [outer], GOLD, calm)
    cloth = grow([outer], -9)
    c.fill(grow(cloth, 1.5), INK)
    where, x, y = c.window(cloth)
    distance, _ = c.edges(cloth, x, y)
    c.paint(where, c.inside(cloth, x, y), mix(rgb("3A0F18"), rgb("5E1B22"), smooth(0, 9, distance)))
    line = [grow(cloth, -5)[0], grow(cloth, -7.5)[0]]
    where, x, y = c.window(line)
    c.paint(where, c.inside(line, x, y), "A5421A")
    return c


def gem(size=96):
    """Stone for the ends of a banner and the foot of a large window."""
    c = Canvas(size, size, 1, (-size / 2, -size / 2), oversample=6)
    stone(c, 0, 0, 34, 40, ink=6, rim=7)
    return c


def crest(width=256, height=96):
    """Foot of a large window: a stone between two pairs of leaves."""
    c = Canvas(width, height, 1, (-width / 2, -height / 2), oversample=4)
    blades = []
    for s in (-1, 1):
        blades += [leaf((s * 20, 0), (s * 116, 0), s * 15, 0.3), leaf((s * 20, 0), (s * 116, 0), s * -15, 0.3),
                   leaf((s * 14, 8), (s * 66, 34), s * 13, 0.45), leaf((s * 14, -8), (s * 66, -34), s * -13, 0.45)]
    for blade in blades:
        c.fill(grow([blade], 5), INK)
    for blade in blades:
        chisel(c, [blade], GOLD)
    stone(c, 0, 0, 28, 34, ink=6, rim=6)
    return c


def key(size=128, corner=50):
    """Key cap: parchment face on a gold base that stands out below."""
    c = Canvas(size, size, 1, (0, 0), oversample=5)
    calm = lambda x, y: quiet(x, y, size, size, corner)  # noqa: E731
    m, cut = 10, 20
    base = around([(m, m + cut), (m + cut, m)], size, size)
    c.fill(grow([base], 7), INK)
    chisel(c, [base], GOLD, calm)
    lift = 14
    face = around([(m + 8, m + cut + 4), (m + cut + 4, m + 8)], size, size)
    face[:, 1] = np.where(face[:, 1] < size / 2, face[:, 1] + lift, face[:, 1])
    c.fill(grow([face], 3), INK)
    chisel(c, [face], ((0.0, "C98B4A"), (0.5, "EBC78C"), (1.0, "FFFBEA")), calm)
    top = grow([face], -7)
    where, x, y = c.window(top)
    c.paint(where, c.inside(top, x, y), ramp(0.6 + (pencil(x / 90, y / 90) - 0.5) * 0.5 * calm(x, y), (0.0, "EBCF9C"), (1.0, "FFF3D6")))
    return c


def strip(width=160, height=96):
    """Dark ground behind the caption of a key prompt."""
    c = Canvas(width, height, 1, (0, 0), oversample=4)
    m = 6
    outer = around([(m, m + 22), (m + 22, m)], width, height)
    c.fill(grow([outer], 4), INK)
    c.fill([outer], "C4541A")
    c.fill(grow([outer], -4), NIGHT)
    return c


def glow(size=256):
    """Warm light in the upper half of a window. White, coloured by the UI."""
    x, y = np.meshgrid((np.arange(size) + 0.5) / size * 2 - 1, 1 - (np.arange(size) + 0.5) / size * 2)
    r = np.sqrt((x * 0.95) ** 2 + ((y - 0.25) * 0.85) ** 2)
    edge = smooth(0, 0.22, 1 - np.abs(x)) * smooth(0, 0.22, 1 - np.abs(y))
    alpha = (1 - smooth(0.0, 1.15, r)) * edge
    grain = np.random.default_rng(3).uniform(-0.5, 0.5, alpha.shape)  # Hides the steps of 8 bits.
    pixels = np.full((size, size, 4), 255, np.uint8)
    pixels[..., 3] = np.clip(alpha * 255 + grain * (alpha > 0.01), 0, 255)
    return pixels


def grain(size=256):
    """Pencil strokes that repeat without a seam. White, coloured by the UI."""
    x, y = np.meshgrid(np.arange(size) / size, np.arange(size) / size)
    total = np.zeros((size, size))
    rng = np.random.default_rng(5)
    for _ in range(90):  # Whole waves in both directions, long along one diagonal.
        k = rng.integers(8, 60)
        lean = rng.integers(-3, 4)
        total += np.sin(2 * math.pi * (k * x + (k + lean) * y) + rng.uniform(0, 6.3)) * rng.uniform(0.3, 1)
    total = (total - total.min()) / (total.max() - total.min())
    pixels = np.full((size, size, 4), 255, np.uint8)
    pixels[..., 3] = np.clip(smooth(0.45, 0.95, total) * 255, 0, 255)
    return pixels


def main():
    os.makedirs(OUT, exist_ok=True)
    for draw in (frame, slip, banner, gem, crest, key, strip, glow, grain):
        picture = draw()
        save_png(os.path.join(OUT, draw.__name__ + ".png"), picture if isinstance(picture, np.ndarray) else picture.image())


if __name__ == "__main__":
    main()
