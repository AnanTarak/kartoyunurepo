"""Paints the night over the arena (sky, hills, moon, mist) and the light of big entrances (shaft, ground ring, glint).

Run:  python3 BlenderSource/build_night.py     (any Python with numpy, or Blender -b --factory-startup -P)
Writes night_sky, night_hills, moon, mist, shaft, ground_ring and glint.png to Assets/Art/Battle/Night.

Sky and hills are wrapped once around the dome, u = 0.5 straight ahead of the camera, v = 0 on the ground and 1 above. They
are two pictures because the moon rises between them.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
from ink_kit import mix, noise, ramp, rgb, save_png, smooth  # noqa: E402

OUT = os.environ.get("NIGHT_OUT", os.path.join(HERE, "..", "Assets", "Art", "Battle", "Night"))


def grid(w, h):
    u, v = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    return u.astype(np.float32), v.astype(np.float32)


def around(u, v, count, rows, seed):
    """Noise that closes after one turn."""
    u = u % 1
    a, b = noise(u * count, v * rows, seed), noise((u - 1) * count, v * rows, seed)
    k = smooth(0.8, 1, u)
    return a * (1 - k) + b * k


def write(name, color, alpha):
    pixels = np.concatenate([color, alpha[..., None]], -1)[::-1]
    save_png(os.path.join(OUT, name + ".png"), (pixels.clip(0, 1) * 255 + 0.5).astype(np.uint8))


def stars(color, u, v, rng, count, low, size, tint):
    """Small crosses of light, as if flicked from a brush."""
    h, w = u.shape
    for _ in range(count):
        cx, cy = rng.random() * w, (low + (1 - low) * rng.random() ** 0.8) * h
        r = size * rng.uniform(0.5, 1.4) ** 2
        n = int(r * 5) + 2
        x0, y0 = int(cx) - n, int(cy) - n
        if x0 < 0 or y0 < 0 or x0 + 2 * n >= w or y0 + 2 * n >= h:
            continue
        dy, dx = np.mgrid[0:2 * n, 0:2 * n].astype(np.float32)
        dx, dy = np.abs(dx + x0 - cx) / r, np.abs(dy + y0 - cy) / r
        light = np.clip(1.25 - np.hypot(dx, dy), 0, 1) + np.clip(1 - (dx * 0.28 + dy * 3), 0, 1) * 0.8 + np.clip(1 - (dy * 0.28 + dx * 3), 0, 1) * 0.8
        light = np.clip(light, 0, 1) * rng.uniform(0.35, 1)
        part = color[y0:y0 + 2 * n, x0:x0 + 2 * n]
        part[:] = mix(part, rgb(tint), light)


def sky():
    w, h = 2048, 768
    u, v = grid(w, h)
    rng = np.random.default_rng(5)
    drift = around(u, v, 9, 3.5, 2)
    color = ramp(v + (drift - 0.5) * 0.16, (0.0, "4B6BA6"), (0.18, "31508C"), (0.42, "1B2F63"), (0.75, "101A3F"), (1, "090E28"))
    # Strokes of a broad brush along the horizon.
    strokes = around(u, v + 0.05 * np.sin(u * 2 * np.pi * 3), 30, 60, 8)
    color = color * (0.88 + 0.24 * strokes)[..., None]
    stars(color, u, v, rng, 420, 0.24, 1.3, "DCE8FF")
    stars(color, u, v, rng, 46, 0.34, 2.6, "FFF6D8")
    # Torn bands of cloud, bright on their upper edge.
    for level, thick, seed, tone in ((0.60, 0.075, 11, "3A5490"), (0.44, 0.06, 13, "48659F"), (0.31, 0.05, 17, "5C7BB4")):
        shape = around(u, v * 0.0 + level, 13, 1, seed) * 0.7 + around(u, v * 0.0 + level, 31, 1, seed + 1) * 0.3
        body = shape - 0.52 - np.abs(v - level - 0.03 * np.sin(u * 2 * np.pi * 4 + seed)) / thick * 0.35 + (around(u, v, 44, 26, seed + 2) - 0.5) * 0.16
        cover = smooth(0.0, 0.05, body)
        lit = smooth(0.12, 0.0, body) * smooth(level - 0.012, level + 0.012, v)
        color = mix(color, rgb(tone) * (0.85 + 0.3 * strokes)[..., None], cover * 0.72)
        color = mix(color, rgb("B9CDF2"), cover * lit * 0.55)
    write("night_sky", color, np.ones_like(u))

    # Three rows of hills with firs, the nearest one black.
    color, alpha = np.broadcast_to(rgb("263E70"), color.shape).copy(), np.zeros_like(u)
    for base, height, trees, seed, tone in ((0.165, 0.085, 74, 21, "263E70"), (0.115, 0.08, 64, 25, "17284F"), (0.055, 0.07, 44, 29, "0B1430")):
        hill = base + height * (around(u, u * 0, 7, 1, seed) * 0.7 + around(u, u * 0, 17, 1, seed + 1) * 0.3)
        top = hill
        for k in range(3):  # Firs of three sizes, each a stack of branches.
            x = u * trees * (1 + 0.37 * k) + 0.31 * k
            number = np.floor(x)
            lot = noise(number * 1.37 % 97, number * 0 + 0.5, seed + 5 + k)
            tall = height * (0.42 + 0.85 * lot) * (lot > 0.36)
            side = np.abs(x - number - 0.5 - (lot - 0.5) * 0.2) * 2
            up = np.clip((v - hill + 0.012) / np.maximum(tall, 1e-4), 0, 1)
            branch = (1 - up) * 0.8 * (0.72 + 0.28 * (up * 5 % 1 < 0.5)) * (1 - 0.35 * (up * 5 % 1))
            top = np.where((side < branch) & (tall > 0) & (up < 1), np.maximum(top, v + 1), top)
        cover = (v < top).astype(np.float32)
        color = mix(color, rgb(tone) * (0.9 + 0.2 * strokes)[..., None], cover)
        color = mix(color, rgb("7D9BD0"), cover * smooth(base + height * 0.7, base - 0.06, v) * 0.35)  # Mist in the valleys.
        alpha = np.maximum(alpha, cover)
    write("night_hills", color, alpha)


def crater(color, dx, dy, size):
    """A shallow bowl, lit from the upper left."""
    c = np.hypot(dx, dy) / size
    color = mix(color, rgb("93A3C9"), smooth(1.0, 0.75, c) * 0.5)
    rim = smooth(0.3, 0.05, np.abs(c - 1))
    color = mix(color, rgb("FFFFFF"), rim * smooth(-0.1, 0.8, (dx - dy) / size) * 0.55)
    return mix(color, rgb("6B7CA6"), rim * smooth(-0.1, 0.8, (dy - dx) / size) * 0.6)


def moon():
    """Full moon with seas and craters, and a halo of pencil strokes around it. The disc takes the middle half."""
    n = 768
    u, v = grid(n, n)
    x, y = (u - 0.5) * 4, (v - 0.5) * 4            # The disc has radius 1.
    r, a = np.hypot(x, y), np.arctan2(y, x)
    seas = noise(x * 1.9 + 3.3, y * 1.9 + 1.2, 4) * 0.55 + noise(x * 4.2, y * 4.2, 5) * 0.3 + noise(x * 11, y * 11, 6) * 0.15
    color = mix(rgb("FFFBE9"), rgb("B3C0DC"), smooth(0.49, 0.56, seas) * 0.8)
    color = mix(color, rgb("8FA0C6"), smooth(0.60, 0.66, seas) * 0.55)
    rng = np.random.default_rng(12)
    craters = []
    while len(craters) < 17:
        t, d, s = rng.random() * 2 * np.pi, math.sqrt(rng.random()) * 0.88, 0.03 + 0.1 * rng.random() ** 2.2
        cx, cy = math.cos(t) * d, math.sin(t) * d
        if all(math.hypot(cx - a, cy - b) > s + c + 0.05 for a, b, c in craters):
            craters.append((cx, cy, s))
            color = crater(color, x - cx, y - cy, s)
    hatch = noise((x + y) * 34, (x - y) * 3.2, 9)
    color = color * (0.93 + 0.12 * hatch)[..., None]
    color = mix(color, rgb("7E90BC"), smooth(0.72, 1.0, r) * smooth(-0.3, 0.9, (y * 0.8 - x * 0.5) * -1) * 0.55)
    disc = smooth(1.0, 0.985, r)
    # The halo: a soft glow, then strokes of different length.
    turn = (a / (2 * np.pi) + 0.5) * 90
    stroke = np.floor(turn)
    length = noise(stroke * 1.9, stroke * 0 + 0.5, 15)
    rays = smooth(0.5, 0.2, np.abs(turn - stroke - 0.5)) * smooth(1.18 + 0.6 * length, 1.1, r) * smooth(1.05, 1.1, r)
    glow = np.clip((2 - r) / 1.0, 0, 1) ** 2.2
    alpha = np.maximum(disc, np.maximum(glow * 0.72, rays * 0.42 * glow ** 0.5))
    color = mix(np.broadcast_to(rgb("A9C3FF"), color.shape), color, disc)
    color = mix(color, rgb("E6EFFF"), rays * (1 - disc) * 0.6)
    write("moon", color, alpha)


def mist():
    """Tiling clouds: red is a coarse layer, green a fine one, blue strokes. The shader lets them drift past each other."""
    n = 256
    u, v = grid(n, n)

    def tile(count, seed):
        k, m = smooth(0.7, 1, u), smooth(0.7, 1, v)
        a = noise(u * count, v * count, seed) * (1 - k) + noise((u - 1) * count, v * count, seed) * k
        b = noise(u * count, (v - 1) * count, seed) * (1 - k) + noise((u - 1) * count, (v - 1) * count, seed) * k
        return a * (1 - m) + b * m
    coarse = tile(4, 3) * 0.6 + tile(9, 4) * 0.4
    fine = tile(12, 5) * 0.6 + tile(26, 6) * 0.4
    write("mist", np.stack([coarse, fine, tile(40, 7)], -1), np.ones_like(u))


def shaft():
    """Light that falls from above: streaks, wider below, gone at both ends."""
    u, v = grid(256, 512)
    half = 0.2 + 0.24 * (1 - v)
    x = (u - 0.5) / half
    streaks = 0.55 + 0.6 * noise(x * 5 + 7, v * 0.6, 3) + 0.35 * (noise(x * 15 + 9, v * 0.8, 4) - 0.5)
    light = np.clip(1 - np.abs(x), 0, 1) ** 0.75 * streaks * smooth(0, 0.06, v) * smooth(1, 0.72, v)
    write("shaft", np.ones(u.shape + (3,)), light.clip(0, 1))


def ground_ring():
    """Two rings with leaves between them, scratched into the ground around the feet of an upgraded unit."""
    u, v = grid(512, 512)
    x, y = u * 2 - 1, v * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x)
    wobble = 0.012 * (noise(np.cos(a) * 4 + 9, np.sin(a) * 4 + 9, 2) - 0.5)
    lines = smooth(0.016, 0.008, np.abs(r - 0.90 + wobble)) + smooth(0.011, 0.005, np.abs(r - 0.66 + wobble)) * 0.8
    turn = (a / (2 * np.pi) + 0.5) * 12
    along, across = (turn % 1 - 0.5) * 2, (r - 0.78) / 0.085 - 0.35 * np.sin((turn % 1 - 0.5) * 3)
    body = np.abs(across) - 0.62 * np.sqrt(np.clip(1 - along ** 2, 0, 1)) * (1 - 0.45 * along)
    leaf = smooth(0.0, -0.12, body) * (0.55 + 0.45 * smooth(0.04, 0.1, np.abs(across)))
    glow = np.clip(1 - np.abs(r - 0.78) / 0.22, 0, 1) ** 2 * 0.28
    write("ground_ring", np.ones(u.shape + (3,)), np.maximum(np.maximum(lines, leaf * 0.85), glow).clip(0, 1))


def glint():
    """The flash in an eye."""
    u, v = grid(256, 256)
    x, y = np.abs(u * 2 - 1), np.abs(v * 2 - 1)
    r = np.hypot(x, y)
    light = np.clip(1 - r / 0.3, 0, 1) ** 1.2 * 1.6 + np.clip(1 - x - y * 22, 0, 1) + np.clip(0.62 - y - x * 24, 0, 1) + np.clip(1 - r, 0, 1) ** 3 * 0.4
    write("glint", np.ones(u.shape + (3,)), light.clip(0, 1))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    sky()
    moon()
    mist()
    shaft()
    ground_ring()
    glint()
    print("Night written to", os.path.normpath(OUT))
