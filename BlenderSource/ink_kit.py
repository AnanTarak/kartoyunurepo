"""Flat hand-inked drawings for the UI: polygons with sharp mitres, chiselled facets, pencil strokes, PNG export.

Needs only numpy, so the scripts using it run in Blender as well as in a plain Python with numpy.
Coordinates have y up. A shape is a list of closed rings; a second ring inside the first is a hole.
"""
import struct
import zlib

import numpy as np


def rgb(hex_color):
    return np.array([int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def ramp(t, *stops):
    """Colour for every value of t. Stops are (position, hex)."""
    t = np.clip(t, stops[0][0], stops[-1][0])
    at = [s[0] for s in stops]
    colors = np.stack([rgb(s[1]) for s in stops])
    return np.stack([np.interp(t, at, colors[:, i]) for i in range(3)], -1).astype(np.float32)


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- noise

def noise(x, y, seed=0):
    """Smooth value noise in 0..1."""
    x, y = x + seed * 17.3, y + seed * 9.1
    ix, iy = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)

    def corner(cx, cy):
        n = (cx * 374761393 + cy * 668265263) & 0xFFFFFFFF
        n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0
    low = corner(ix, iy) * (1 - fx) + corner(ix + 1, iy) * fx
    high = corner(ix, iy + 1) * (1 - fx) + corner(ix + 1, iy + 1) * fx
    return (low * (1 - fy) + high * fy).astype(np.float32)


def pencil(x, y, angle=0.9, seed=0):
    """Strokes of a coloured pencil in 0..1, long along the angle."""
    c, s = np.cos(angle), np.sin(angle)
    along, across = x * c + y * s, -x * s + y * c
    return noise(along * 3.2, across * 46, seed) * 0.6 + noise(along * 6, across * 90, seed + 1) * 0.4


# ---------------------------------------------------------------- shapes

def area(ring):
    x, y = np.asarray(ring, float).T
    return 0.5 * np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y)


def move(shape, x=0.0, y=0.0, turn=0.0, scale=1.0, about=(0, 0)):
    """Scales and turns (radians) about a point, then moves."""
    c, s = np.cos(turn), np.sin(turn)
    m = np.array([[c, -s], [s, c]]) * scale
    return [(np.asarray(r, float) - about) @ m.T + about + (x, y) for r in shape]


def grow(shape, width, limit=2.4):
    """Moves every edge outwards and keeps the corners sharp. The first ring grows, holes shrink."""
    out = []
    for i, ring in enumerate(shape):
        p = np.asarray(ring, float)
        if (area(p) > 0) != (i == 0):
            p = p[::-1]
        edge = np.roll(p, -1, 0) - p
        normal = np.stack([edge[:, 1], -edge[:, 0]], -1) / np.linalg.norm(edge, axis=1)[:, None]
        before = np.roll(normal, 1, 0)
        corner = before + normal
        length = np.sum(corner * normal, 1)
        corner = corner / np.maximum(length, 1e-6)[:, None]
        reach = np.linalg.norm(corner, axis=1)
        corner *= (np.minimum(reach, limit) / np.maximum(reach, 1e-6))[:, None]
        moved = p + corner * width
        if i == 0 or area(moved) * area(p) > 0:  # A hole that is grown shut is gone.
            out.append(moved)
    return out


def sketch(ring, amount=0.006, step=0.16, seed=0):
    """Edges as a hand draws them: split into short pieces that wander a little. Returns points and source edges."""
    rng = np.random.default_rng(seed)
    p = np.asarray(ring, float)
    points, source = [], []
    for i in range(len(p)):
        a, b = p[i], p[(i + 1) % len(p)]
        n = max(1, int(np.linalg.norm(b - a) / step))
        for k in range(n):
            jitter = rng.normal(0, amount, 2) if k else 0
            points.append(a + (b - a) * k / n + jitter)
            source.append(i)
    return np.array(points), np.array(source)


def blob(rx, ry, sides=40, rough=0.0, seed=0, x=0.0, y=0.0):
    rng = np.random.default_rng(seed)
    t = np.arange(sides) * 2 * np.pi / sides
    wave = 1 + sum(rng.uniform(-rough, rough) * np.sin(k * t + rng.uniform(0, 6.3)) for k in (2, 3, 4, 5))
    return [np.stack([x + np.cos(t) * rx * wave, y + np.sin(t) * ry * wave], -1)]


def stroke(points, widths):
    """A pen line that changes its width. Widths belong to the points."""
    p, w = np.asarray(points, float), np.asarray(widths, float)
    d = np.gradient(p, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], -1) / np.maximum(np.linalg.norm(d, axis=1), 1e-6)[:, None]
    return [np.concatenate([p + n * w[:, None] / 2, (p - n * w[:, None] / 2)[::-1]])]


# ---------------------------------------------------------------- canvas

class Canvas:
    """Transparent drawing surface. Everything is drawn larger and averaged down at the end."""

    def __init__(self, width, height, unit, origin, oversample=3):
        """unit: pixels per drawing unit. origin: drawing coordinates of the lower left corner."""
        self.size, self.over = (width, height), oversample
        self.scale, self.origin = unit * oversample, np.asarray(origin, float)
        shape = (height * oversample, width * oversample)
        self.color = np.zeros(shape + (3,), np.float32)
        self.alpha = np.zeros(shape, np.float32)

    def window(self, shape, margin=0.0):
        """Slice and coordinates of the pixels around a shape."""
        p = np.concatenate([np.asarray(r) for r in shape])
        low = np.floor((p.min(0) - margin - self.origin) * self.scale).astype(int)
        high = np.ceil((p.max(0) + margin - self.origin) * self.scale).astype(int) + 1
        h, w = self.alpha.shape
        x0, x1 = np.clip((low[0], high[0]), 0, w)
        y0, y1 = np.clip((low[1], high[1]), 0, h)
        x = (np.arange(x0, x1) + 0.5) / self.scale + self.origin[0]
        y = (np.arange(y0, y1) + 0.5) / self.scale + self.origin[1]
        return (slice(y0, y1), slice(x0, x1)), *np.meshgrid(x.astype(np.float32), y.astype(np.float32))

    @staticmethod
    def inside(shape, x, y):
        """Even-odd rule."""
        result = np.zeros(x.shape, bool)
        for ring in shape:
            p = np.asarray(ring, float)
            for a, b in zip(p, np.roll(p, -1, 0)):
                if a[1] == b[1]:
                    continue
                crosses = (a[1] > y) != (b[1] > y)
                result ^= crosses & (x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0])
        return result

    @staticmethod
    def edges(shape, x, y):
        """Distance to the outline, and the number of the nearest edge counted through all rings. Where an inner corner
        is nearest, its two edges share the points along the corner's bisector."""
        best, chosen = np.full(x.shape, 1e9, np.float32), np.full(x.shape, 1e9, np.float32)
        nearest = np.zeros(x.shape, np.int32)
        index = 0
        for ring in shape:
            p = np.asarray(ring, float)
            for a, b in zip(p, np.roll(p, -1, 0)):
                d = b - a
                t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / max(d @ d, 1e-12), 0, 1)
                q = (x - a[0] - t * d[0]) ** 2 + (y - a[1] - t * d[1]) ** 2
                off_line = ((x - a[0]) * d[1] - (y - a[1]) * d[0]) ** 2 / max(d @ d, 1e-12)
                best = np.minimum(best, q)
                score = q - off_line * 1e-3
                closer = score < chosen
                chosen[closer], nearest[closer] = score[closer], index
                index += 1
        return np.sqrt(best), nearest

    def paint(self, where, mask, color):
        """Color: hex, one colour, or one colour per pixel."""
        if isinstance(color, str):
            color = rgb(color)
        m = np.asarray(mask, np.float32)
        a = self.alpha[where]
        out = m + a * (1 - m)
        k = np.divide(m, out, out=np.zeros_like(m), where=out > 0)[..., None]
        self.color[where] = self.color[where] * (1 - k) + color * k
        self.alpha[where] = out

    def fill(self, shape, color, alpha=1.0):
        where, x, y = self.window(shape)
        self.paint(where, self.inside(shape, x, y) * np.float32(alpha), color)

    def erase(self, shape):
        where, x, y = self.window(shape)
        self.alpha[where] *= ~self.inside(shape, x, y)

    def image(self):
        """RGBA, top row first. Straight alpha, with the edge colour bled outwards."""
        w, h = self.size
        n = self.over
        a = self.alpha.reshape(h, n, w, n)
        weight = a[..., None]
        color = (self.color.reshape(h, n, w, n, 3) * weight).sum((1, 3)) / np.maximum(weight.sum((1, 3)), 1e-6)
        alpha = a.mean((1, 3))
        empty = alpha <= 0
        if empty.any() and not empty.all():
            for _ in range(8):  # Mipmaps mix neighbours: keep black out of the transparent part.
                known = (~empty).astype(np.float32)
                near = sum(np.roll(known, s, k) for s in (1, -1) for k in (0, 1))
                total = sum(np.roll(color * known[..., None], s, k) for s in (1, -1) for k in (0, 1))
                fresh = empty & (near > 0)
                color[fresh] = total[fresh] / near[fresh][:, None]
                empty &= ~fresh
            color[empty] = color[~empty].mean(0)
        return (np.concatenate([color, alpha[..., None]], -1)[::-1].clip(0, 1) * 255 + 0.5).astype(np.uint8)


def save_png(path, pixels):
    h, w, _ = pixels.shape
    rows = np.concatenate([np.zeros((h, 1), np.uint8), pixels.reshape(h, -1)], 1).tobytes()

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))
