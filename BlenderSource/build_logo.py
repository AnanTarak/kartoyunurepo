"""Draws the "MASHED!" logo: chiselled, cracked letters and an exclamation mark that hammers a potato flat.

Run:  Blender -b --factory-startup -P BlenderSource/build_logo.py     (or any Python with numpy)
Writes Assets/Art/UI/logo.png (transparent). The menu scene shows it as a sprite.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
from ink_kit import Canvas, blob, grow, mix, move, noise, pencil, ramp, rgb, save_png, sketch, smooth, stroke  # noqa: E402

OUT = os.environ.get("LOGO_OUT", os.path.join(HERE, "..", "Assets", "Art", "UI"))

INK = "1C0F16"
FACE = ((0.0, "E3261B"), (0.3, "F9551B"), (0.62, "FF9E1C"), (1.0, "FFE14A"))      # bottom to top
BLADE = ((0.0, "8FE8F0"), (1.0, "FFFFFF"))
DEPTH = np.array([0.055, -0.15])                                                      # the letters' thickness
SUN = np.array([-0.5, 0.86])

# Rings in letter units: 1.5 high, foot at 0. The first ring is the outline, a second one a hole.
LETTERS = {
    "M": [[(0.00, 0.00), (0.02, 0.90), (0.14, 0.97), (0.17, 1.13), (0.34, 1.17), (0.42, 1.44), (0.64, 1.00), (0.91, 1.53), (1.25, 1.42), (1.27, 0.03), (0.91, -0.05), (0.91, 0.76), (0.72, 0.38), (0.56, 0.40), (0.36, 0.80), (0.35, 0.03)]],
    "A": [[(0.00, 0.00), (0.31, 1.50), (0.82, 1.44), (1.15, -0.03), (0.78, 0.00), (0.72, 0.30), (0.42, 0.30), (0.36, -0.03)], [(0.47, 0.60), (0.67, 0.58), (0.575, 1.12)]],
    "S": [[(0.00, 0.33), (0.05, -0.02), (0.82, -0.05), (1.00, 0.16), (0.97, 0.78), (0.82, 0.93), (0.37, 0.95), (0.37, 1.15), (0.95, 1.12), (0.91, 1.52), (0.18, 1.48), (0.02, 1.30), (0.04, 0.74), (0.19, 0.60), (0.63, 0.59), (0.63, 0.33)]],
    "H": [[(0.00, -0.02), (0.03, 1.50), (0.38, 1.45), (0.38, 0.95), (0.71, 0.97), (0.70, 1.53), (1.06, 1.45), (1.07, 0.02), (0.71, -0.04), (0.71, 0.59), (0.37, 0.57), (0.36, 0.03)]],
    "E": [[(0.00, 0.03), (0.02, 1.45), (0.92, 1.54), (0.87, 1.15), (0.38, 1.12), (0.38, 0.95), (0.78, 0.97), (0.74, 0.59), (0.37, 0.58), (0.37, 0.36), (0.92, 0.39), (0.96, -0.05)]],
    "D": [[(0.00, -0.03), (0.02, 1.50), (0.67, 1.52), (1.07, 1.11), (1.08, 0.40), (0.69, -0.03)], [(0.37, 0.36), (0.37, 1.13), (0.55, 1.14), (0.71, 0.97), (0.72, 0.52), (0.56, 0.36)]],
    "!": [[(-0.06, 1.62), (0.27, 1.76), (0.66, 1.66), (0.47, 0.60), (0.31, 0.52), (0.13, 0.62)]],
    # The corner that broke off.
    "M corner": [[(0.02, 0.90), (0.03, 1.42), (0.37, 1.56), (0.42, 1.44), (0.34, 1.17), (0.17, 1.13), (0.14, 0.97)]],
}
# Splits in the same units, from the letter's edge inwards.
CRACKS = {
    "M": [[(1.29, 0.98), (1.14, 0.90), (1.17, 0.76), (1.01, 0.68), (1.02, 0.56)]],
    "A": [[(0.13, 0.72), (0.27, 0.70), (0.29, 0.54), (0.42, 0.50)], [(1.02, 0.46), (0.93, 0.40), (0.95, 0.24)]],
    "S": [[(0.56, 1.53), (0.50, 1.38), (0.60, 1.30), (0.55, 1.18)], [(1.01, 0.50), (0.88, 0.46), (0.86, 0.32), (0.74, 0.28)]],
    "H": [[(1.09, 1.10), (0.93, 1.03), (0.95, 0.88), (0.80, 0.80), (0.74, 0.68)]],
    "E": [[(0.98, 0.18), (0.80, 0.24), (0.74, 0.11), (0.58, 0.17), (0.50, 0.08)], [(-0.02, 1.00), (0.12, 0.94), (0.16, 1.06), (0.27, 0.99)]],
    "D": [[(0.94, 1.30), (0.84, 1.20), (0.89, 1.08), (0.74, 1.00)], [(-0.02, 0.44), (0.12, 0.52), (0.18, 0.40), (0.29, 0.46)], [(1.10, 0.62), (0.96, 0.66), (0.92, 0.52), (0.80, 0.54)]],
    "!": [[(0.60, 1.28), (0.44, 1.22), (0.45, 1.06), (0.32, 0.98)]],
}
# Letter, x, y, turn, size. The blow on the right lifts and tilts what stands next to it.
WORD = [("M", 0.00, 0.06, 0.075, 1.10), ("A", 1.40, 0.00, -0.035, 1.02), ("S", 2.62, 0.10, 0.05, 1.00), ("H", 3.74, 0.00, -0.045, 1.06),
        ("E", 4.96, 0.10, 0.05, 1.02), ("D", 6.02, 0.02, -0.075, 1.12), ("!", 7.50, 0.13, -0.17, 1.06),
        ("M corner", -0.035, 0.115, 0.115, 1.10)]
# Splinters in the air: x, y, size, turn.
CHIPS = [(-0.24, 1.72, 0.06, 0.4), (0.06, 2.12, 0.10, 1.0), (0.52, 2.00, 0.055, 1.9), (2.36, 1.80, 0.06, 0.7), (4.86, 1.86, 0.08, 1.2),
         (7.24, 1.96, 0.10, 0.9), (7.52, 1.52, 0.06, 2.4), (8.92, 1.10, 0.115, 2.0), (8.76, 1.62, 0.07, 0.6), (9.03, 0.62, 0.06, 1.2), (6.92, -0.42, 0.07, 0.3)]


def sweep(shape, by):
    """Everything a shape covers while it moves along a vector, as separate polygons."""
    parts = [shape, move(shape, *by)]
    for ring in shape:
        p = np.asarray(ring, float)
        for a, b in zip(p, np.roll(p, -1, 0)):
            parts.append([np.array([a, b, b + by, a + by])])
    return parts


def fill_all(canvas, shapes, color):
    for s in shapes:
        canvas.fill(s, color)


def facets(canvas, shape, plain, foot, bevel=0.085):
    """A chiselled face: a flat middle in the plain colours and an edge that catches the light or not."""
    rings, normals = [], []
    for i, ring in enumerate(shape):
        points, source = sketch(ring, seed=len(ring) * 7 + i)
        p = np.asarray(ring, float)
        edge = np.roll(p, -1, 0) - p
        n = np.stack([edge[:, 1], -edge[:, 0]], -1) / np.linalg.norm(edge, axis=1)[:, None]
        turned = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]) > 0
        rings.append(points)
        normals.append((n if turned == (i == 0) else -n)[source])
    where, x, y = canvas.window(rings)
    inside = canvas.inside(rings, x, y)
    distance, nearest = canvas.edges(rings, x, y)
    light = (np.concatenate(normals) @ SUN)[nearest]
    grain = pencil(x, y)
    height = (y - foot) / 1.62
    face = ramp(height + (grain - 0.5) * 0.10, *plain)
    face *= (0.95 + 0.1 * grain)[..., None]
    lit = mix(face, rgb("FFFBE0"), np.clip(light, 0, 1) * 0.78)
    lit = mix(lit, face * rgb("A32E3E"), np.clip(-light + 0.15, 0, 1) * (0.75 + 0.35 * grain))
    rim = smooth(bevel + 0.006, bevel - 0.006, distance + (noise(x * 9, y * 9) - 0.5) * 0.012)
    color = mix(face, lit, rim)
    # A thin pen line where the bevel meets the face.
    line = np.exp(-((distance - bevel) / 0.007) ** 2) * (0.25 + 0.5 * noise(x * 5, y * 5, 3))
    canvas.paint(where, inside, mix(color, rgb("7A1420"), line * 0.75).astype(np.float32))


def crack(canvas, points, width, seed=0):
    """A split that is widest at the edge of the letter. The first point lies on that edge."""
    rng = np.random.default_rng(seed)
    p = np.asarray(points, float)
    w = np.linspace(width, 0.004, len(p)) * rng.uniform(0.8, 1.25, len(p))
    canvas.fill(move(stroke(p, w * 0.9), 0.014, -0.018), "FFE9A0")
    canvas.fill(stroke(p, w), INK)


def chip(canvas, x, y, size, turn, seed, color="FFC93C", edge=0.045):
    """A splinter of a letter, or a potato crisp."""
    rng = np.random.default_rng(seed)
    n = int(rng.integers(3, 6))
    t = np.sort(rng.uniform(0, 1, n) * 0.7 + np.arange(n)) * 2 * np.pi / n
    shape = move([np.stack([np.cos(t) * size, np.sin(t) * size * rng.uniform(0.5, 0.75)], -1)], x, y, turn)
    fill_all(canvas, sweep(grow(shape, edge), (0.02, -0.05)), INK)
    canvas.fill(move(shape, 0.012, -0.03), "9C1B22")
    where, gx, gy = canvas.window(shape)
    canvas.paint(where, canvas.inside(shape, gx, gy), mix(np.broadcast_to(rgb(color), gx.shape + (3,)), rgb("FFF6C8"), smooth(y - size * 0.4, y + size * 0.6, gy)).astype(np.float32))


def potato(canvas, x, y):
    """Under the exclamation mark, squeezed flat, and not amused."""
    body = blob(0.60, 0.34, rough=0.035, seed=5)
    body = [r * np.where((r[:, 1:2] > 0.1), (1, 0.80), (1, 1)) for r in body]
    body = move(body, x, y)
    for side in (-1, 1):  # Arms in the air.
        canvas.fill(stroke([(x + side * 0.52, y + 0.02), (x + side * 0.66, y + 0.09), (x + side * 0.72, y + 0.24)], [0.05, 0.05, 0.035]), INK)
    fill_all(canvas, sweep(grow(body, 0.062), (0.03, -0.07)), INK)
    canvas.fill(move(body, 0.02, -0.05), "7A3E16")
    where, gx, gy = canvas.window(body)
    shade = ramp((gy - y) / 0.6 + 0.5 + (pencil(gx, gy, 0.5) - 0.5) * 0.5, (0.0, "B06A26"), (0.45, "DDA04A"), (1.0, "F6CF80"))
    canvas.paint(where, canvas.inside(body, gx, gy), shade)
    for ex, ey, look, r in ((-0.27, 0.10, (-0.035, -0.03), 0.205), (0.27, 0.13, (0.05, 0.035), 0.225)):
        eye = blob(r, r * 0.98, rough=0.02, seed=int(r * 1000), x=x + ex, y=y + ey)
        canvas.fill(grow(eye, 0.034), INK)
        canvas.fill(eye, "FFFFFF")
        canvas.fill(blob(r * 0.52, r * 0.55, rough=0.05, seed=3, x=x + ex + look[0], y=y + ey + look[1]), INK)
        canvas.fill(blob(r * 0.13, r * 0.13, x=x + ex + look[0] - r * 0.16, y=y + ey + look[1] + r * 0.2), "FFFFFF")
    canvas.fill(stroke([(x - 0.07, y - 0.17), (x - 0.02, y - 0.13), (x + 0.03, y - 0.18), (x + 0.08, y - 0.14)], [0.03, 0.04, 0.04, 0.03]), INK)


def star(x, y, rx, ry, points, seed):
    """Comic-book burst with uneven spikes."""
    rng = np.random.default_rng(seed)
    t = (np.arange(points * 2) + rng.uniform(-0.22, 0.22, points * 2)) * np.pi / points
    r = np.where(np.arange(points * 2) % 2 == 0, rng.uniform(0.86, 1.12, points * 2), rng.uniform(0.74, 0.82, points * 2))
    return [np.stack([x + np.cos(t) * rx * r, y + np.sin(t) * ry * r], -1)]


def close_gaps(canvas, radius):
    """Fills slits between the letters, which would only flicker in the background's colour."""
    r = int(radius * canvas.scale)

    def widest(mask):
        for axis in (0, 1):
            total = np.cumsum(np.pad(mask.astype(np.int32), [(r + 1, r) if k == axis else (0, 0) for k in (0, 1)]), axis)
            n = mask.shape[axis]
            mask = np.take(total, np.arange(n) + 2 * r + 1, axis) - np.take(total, np.arange(n), axis) > 0
        return mask
    solid = canvas.alpha > 0.5
    closed = ~widest(~widest(solid)) | solid
    canvas.paint((slice(None), slice(None)), closed & ~solid, INK)


def main():
    canvas = Canvas(1880, 648, 192, (-0.54, -1.02))
    placed = [(char, y, move(LETTERS[char], x, y, turn, size)) for char, x, y, turn, size in WORD]
    cracks = [[move([line], x, y, turn, size)[0] for line in CRACKS.get(char, ())] for char, x, y, turn, size in WORD]
    spot = (7.92, 0.10)  # Where the blow lands.

    burst = star(*spot, 1.04, 0.74, 13, seed=6)
    fill_all(canvas, sweep(grow(burst, 0.075), (0.04, -0.09)), INK)
    for _, _, shape in placed:
        fill_all(canvas, sweep(grow(shape, 0.115), DEPTH * 1.35 + (0.03, -0.03)), INK)
    close_gaps(canvas, 0.07)
    where, x, y = canvas.window(burst)
    canvas.paint(where, canvas.inside(burst, x, y), ramp(np.hypot((x - spot[0]) / 1.04, (y - spot[1]) / 0.74) + (pencil(x, y, 0.3) - 0.5) * 0.15, (0.6, "FFFDE6"), (1.05, "FFCB2E")))

    for i, (x, y, size, turn) in enumerate(CHIPS):
        chip(canvas, x, y, size, turn, seed=i)
    for (char, foot, shape), lines in zip(placed, cracks):
        blade = char == "!"
        fill_all(canvas, sweep(grow(shape, 0.05), DEPTH), INK)
        fill_all(canvas, sweep(shape, DEPTH), "12707F" if blade else "8E1226")
        fill_all(canvas, sweep(grow(shape, 0.012), DEPTH * 0.12), INK)
        facets(canvas, shape, BLADE if blade else FACE, foot)
        for i, line in enumerate(lines):
            crack(canvas, line, 0.085, seed=i)

    potato(canvas, *spot)
    save_png(os.path.join(OUT, "logo.png"), canvas.image())


if __name__ == "__main__":
    main()
