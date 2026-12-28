"""Draws the card frames of upgraded units: wood with bronze (1), steel with ribbons (2), gold with potato leaves (3).

Run:  python3 BlenderSource/build_card_frames.py     (any Python with numpy, or Blender -b --factory-startup -P)
Writes Assets/Art/Battle/Frames/frame_1..3.png, gem.png and moon.png (the sign of the full moon).

One unit is one unit of Card.prefab: the card is 150 x 210 around the origin, the picture 200 x 264. A frame grows
outwards; inwards it takes INNER units, and only its corners take more, where the card has neither text nor picture.
Every part is a carved relief: a height field, lit from the upper left in flat tones, with ink and pencil on top.
The gem has a picture of its own, in grey, so that the game can give it the colour of the rarity.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
from ink_kit import Canvas, noise, pencil, ramp, rgb, save_png, smooth  # noqa: E402

OUT = os.environ.get("FRAMES_OUT", os.path.join(HERE, "..", "Assets", "Art", "Battle", "Frames"))
CARD = (75.0, 105.0)
INNER = 3.0
SIZE, PIXELS, OVER = (200, 264), 3, 2
INK = "1A110D"
LIGHT = np.array([-0.45, 0.62, 0.64])

BRONZE = ((0, "4A2413"), (0.35, "8C4A22"), (0.62, "C9803C"), (0.85, "F0BE72"), (1, "FFE9B8"))
WOOD = ((0, "2E170C"), (0.35, "5E3319"), (0.65, "8A5428"), (1, "B98146"))
STEEL = ((0, "2B3440"), (0.35, "5C6C7E"), (0.62, "9DAFC0"), (0.85, "DCE7EF"), (1, "FFFFFF"))
SILVER = ((0, "3B4350"), (0.3, "7E8C9B"), (0.6, "C6D2DB"), (0.85, "F3F8FA"), (1, "FFFFFF"))
GOLD = ((0, "5A2C07"), (0.3, "A65F10"), (0.58, "E2A125"), (0.82, "FFDA62"), (1, "FFF8CC"))
CLOTH = ((0, "3F0B12"), (0.35, "7C1720"), (0.7, "B32C2A"), (1, "DE5A45"))
LEAF = ((0, "16360F"), (0.35, "2F6B1E"), (0.7, "62A52E"), (1, "C2E36A"))


class Relief:
    """The picture in progress, and shapes as signed distances: below zero is inside."""

    def __init__(self, size=SIZE, pixels=PIXELS, over=OVER):
        self.size, self.over = (size[0] * pixels, size[1] * pixels), over
        k = pixels * over
        x = (np.arange(size[0] * k) + 0.5) / k - size[0] / 2
        y = (np.arange(size[1] * k) + 0.5) / k - size[1] / 2
        self.x, self.y = np.meshgrid(x.astype(np.float32), y.astype(np.float32))
        self.step = 1 / k
        self.color = np.zeros(self.x.shape + (3,), np.float32)
        self.alpha = np.zeros(self.x.shape, np.float32)

    def at(self, cx, cy, reach, reach_y=None):
        """The same picture, but only the pixels around a point: a small part need not be worked out everywhere."""
        reach_y = reach if reach_y is None else reach_y
        h, w = self.x.shape
        x0, x1 = np.clip(np.searchsorted(self.x[0], (cx - reach, cx + reach)), 0, w)
        y0, y1 = np.clip(np.searchsorted(self.y[:, 0], (cy - reach_y, cy + reach_y)), 0, h)
        view = Relief.__new__(Relief)
        view.size, view.over, view.step = self.size, self.over, self.step
        view.x, view.y, view.color, view.alpha = (a[y0:y1, x0:x1] for a in (self.x, self.y, self.color, self.alpha))
        return view

    def part(self, shape, height, colors, ink=0.7, tone=0.0, hatch=0.16, seed=0, contrast=1.0):
        """Paints one carved part over what is there, with an ink line around it that lies half outside."""
        dy, dx = np.gradient(height, self.step)
        n = np.stack([-dx, -dy, np.full_like(dx, 1.0)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        light = (n @ LIGHT - LIGHT[2]) * 0.75 * contrast + 0.52 + tone
        light += (pencil(self.x / 60, self.y / 60, 0.9, seed) - 0.5) * hatch
        # Flat tones with a soft step between them, like the rest of the game.
        flat = np.floor(light * 5) / 5 + 0.2 * smooth(0.35, 0.65, light * 5 % 1)
        self._cover(smooth(ink * 0.5 + self.step, ink * 0.5 - self.step, shape), rgb(INK))
        self._cover(smooth(-ink * 0.5 + self.step, -ink * 0.5 - self.step, shape), ramp(flat, *colors))

    def line(self, shape, alpha=1.0, color=INK, soft=0.15):
        """Only where something is already painted."""
        self._cover(smooth(soft, -soft, shape) * alpha * self.alpha, rgb(color))

    def shadow(self, shape, reach=2.2, alpha=0.45, x=0.9, y=-1.3):
        """What a raised part throws on the parts below it. Never leaves the frame."""
        k = 1 / self.step
        down, right = int(-y * k), int(x * k)
        moved = np.pad(shape, ((0, down), (right, 0)), mode="edge")[down:, :-right]
        self._cover(smooth(reach, -0.5, moved) * alpha * self.alpha, rgb("1C0D08"))

    def _cover(self, mask, color):
        out = mask + self.alpha * (1 - mask)
        k = np.divide(mask, out, out=np.zeros_like(mask), where=out > 0)[..., None]
        self.color[:] = self.color * (1 - k) + color * k
        self.alpha[:] = out

    def cut(self, shape):
        self.alpha *= smooth(-self.step, self.step, shape)

    def save(self, name):
        canvas = Canvas(*self.size, 1, (0, 0), self.over)
        canvas.color, canvas.alpha = self.color.astype(np.float32), self.alpha.astype(np.float32)
        save_png(os.path.join(OUT, name + ".png"), canvas.image())


# ---------------------------------------------------------------- shapes

def box(x, y, w, h, r=0.0):
    dx, dy = np.abs(x) - w + r, np.abs(y) - h + r
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - r


def disc(x, y, cx, cy, r):
    return np.hypot(x - cx, y - cy) - r


def polygon(x, y, ring):
    ring = np.asarray(ring, float)
    distance, _ = Canvas.edges([ring], x, y)
    return np.where(Canvas.inside([ring], x, y), -distance, distance)


def turned(x, y, cx, cy, angle):
    """Coordinates of a part that stands at (cx, cy) and points along the angle: along it and across it."""
    c, s = math.cos(angle), math.sin(angle)
    return (x - cx) * c + (y - cy) * s, -(x - cx) * s + (y - cy) * c


def path(x, y, points, widths):
    """Distance to a line of changing width."""
    best = np.full(x.shape, 1e9, np.float32)
    p, w = np.asarray(points, float), np.asarray(widths, float)
    for a, b, wa, wb in zip(p, p[1:], w, w[1:]):
        d = b - a
        t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / max(d @ d, 1e-9), 0, 1)
        best = np.minimum(best, np.hypot(x - a[0] - t * d[0], y - a[1] - t * d[1]) - (wa + (wb - wa) * t) / 2)
    return best


def dome(shape, rise, reach):
    """Rises from the outline and is flat after the given distance."""
    t = np.clip(-shape / reach, 0, 1)
    return rise * np.sqrt(1 - (1 - t) ** 2)


def leaf(u, v, length, width):
    """Potato leaf along u: round at the stalk, pointed at the end."""
    t = np.clip(u / length, 0, 1)
    half = width * 0.5 * np.clip(np.sin(np.pi * t ** 0.72), 0, 1) ** 0.9 * (1 - 0.18 * t)
    return np.where((u < 0) | (u > length), np.hypot(np.minimum(np.abs(u), np.abs(u - length)), v), np.abs(v) - half)


def leaf_height(u, v, length, width, shape):
    """Two halves that rise from the middle rib, with veins."""
    veins = 0.12 * np.sin((u - np.abs(v) * 0.9) * 2 * np.pi / (length * 0.21))
    return dome(shape, width * 0.2, width * 0.3) + np.abs(v) * 0.35 + veins * smooth(0, width * 0.12, np.abs(v))


def corners():
    return [(sx, sy) for sx in (-1, 1) for sy in (-1, 1)]


# ---------------------------------------------------------------- frames

def wood_and_bronze():
    r = Relief()
    x, y = r.x, r.y
    edge = box(x, y, *CARD, 5)
    wobble = (noise(x * 0.09, y * 0.09, 4) - 0.5) * 1.1
    rail = np.abs(edge - 1.7 - wobble * 0.5) - 4.7
    upright = np.abs(x) - CARD[0] > np.abs(y) - CARD[1]
    along, across = np.where(upright, y, x), np.where(upright, x, y)
    grain = noise(along * 0.045, across * 0.95, 7) * 0.7 + noise(along * 0.12, across * 2.4, 9) * 0.3
    # Notches cut across the wood, in pairs.
    cut = np.abs((along + 6.5) % 13 - 6.5)
    notch = smooth(0.95, 0.2, np.abs(cut - 1.5)) * smooth(-0.8, -2.2, rail)
    r.part(rail, dome(rail, 2.6, 3.2) + grain * 1.0 - notch * 1.3, WOOD, tone=-0.02, contrast=1.1)
    r.line(np.abs(cut - 1.5) - 0.28 + 9 * (rail > -1.6), 0.8)

    whole = r
    for sx, sy in corners():
        r = whole.at(sx * CARD[0], sy * CARD[1], 30)
        x, y = r.x, r.y
        u, v = CARD[0] - x * sx, CARD[1] - y * sy        # From the corner inwards.
        near = np.minimum(u, v)
        far = np.maximum(u, v)
        arm = np.maximum(np.abs(near + 2.4) - 5.2, far - 21 + 0.75 * np.abs(near + 2.4))
        knee = np.maximum(np.maximum(u, v) - 9.5, (u + v) - 12.5)
        plate = np.maximum(np.minimum(arm, knee), np.maximum(-u, -v) - 7.6)
        plate = np.maximum(plate, -(u + v) - 11.5)
        r.shadow(plate)
        r.part(plate, dome(plate, 1.5, 1.6) + (noise(x * 0.35, y * 0.35, 2) - 0.5) * 0.9, BRONZE, seed=3)
        groove = np.abs(plate + 2.0) - 0.28
        r.line(groove, 0.55, "4A2413")
        for cu, cv, size in ((-1.6, -1.6, 2.5), (13.5, -1.9, 1.55), (-1.9, 13.5, 1.55)):
            rivet = disc(u, v, cu, cv, size)
            r.part(rivet, dome(rivet, size * 0.9, size), BRONZE, 0.55, tone=0.1, hatch=0.05)

    # One boss in the middle below: first upgrade.
    r = whole.at(0, -107, 24, 12)
    plate = polygon(r.x, r.y, [(-16, -106.8), (-9.5, -102.2), (9.5, -102.2), (16, -106.8), (9.5, -112.2), (-9.5, -112.2)])
    r.shadow(plate)
    r.part(plate, dome(plate, 1.5, 1.5), BRONZE, seed=5)
    boss(r, 0, -107.2, 4.0, BRONZE)
    r = whole.at(0, 107, 18, 12)
    top = polygon(r.x, r.y, [(-10, 106.6), (-5, 102.4), (5, 102.4), (10, 106.6), (0, 113.2)])
    r.shadow(top)
    r.part(top, dome(top, 1.6, 1.8), BRONZE, seed=6)
    boss(r, 0, 107.0, 2.3, BRONZE)
    opening(whole, edge)
    whole.save("frame_1")


def boss(r, cx, cy, size, colors):
    r = r.at(cx, cy, size + 2)
    knob = disc(r.x, r.y, cx, cy, size)
    r.part(knob, dome(knob, size, size), colors, 0.6, tone=0.12, hatch=0.04)


def ribbon(r, points, widths, seed=0, folds=0.0):
    r = r.at(*np.mean(points, 0), 34, 18)
    band = path(r.x, r.y, points, widths)
    r.shadow(band, alpha=0.35)
    wave = np.sin((r.x * 0.8 + r.y * 0.5) * 0.9 + seed) * folds
    r.part(band, dome(band, 0.9, 1.4) + wave, CLOTH, 0.65, seed=seed, hatch=0.2)
    r.line(np.abs(band + 1.3) - 0.2, 0.7, "F0A46A")


def gem_seat(r, cx, cy, size, colors, inside=0.62):
    """A setting with a hole for the gem below, claws around it and glass on top."""
    r = r.at(cx, cy, size + 5)
    seat = gem_shape(r.x, r.y, cx, cy, size)
    r.shadow(seat)
    r.part(seat, dome(seat, 1.8, size * 0.2), colors, 0.7, tone=0.06, hatch=0.08)
    hole = gem_shape(r.x, r.y, cx, cy, size * inside)
    r.part(np.maximum(hole - 0.5, -hole - 0.3), hole * 0, ((0, INK), (1, INK)), 0.2)
    r.cut(hole)
    shine = np.maximum(hole + size * 0.1, polygon(r.x - cx, r.y - cy, [(-size * 0.55, size * 0.05), (-size * 0.2, size * 0.7), (size * 0.12, size * 0.7), (-size * 0.3, -size * 0.12)]))
    r._cover(smooth(0.2, -0.2, shine) * 0.8, rgb("FFFFFF"))
    for angle in (45, 135, 225, 315):
        a = math.radians(angle)
        claw = disc(r.x, r.y, cx + math.cos(a) * size * 0.72, cy + math.sin(a) * size * 0.72, size * 0.15)
        r.part(claw, dome(claw, size * 0.14, size * 0.14), colors, 0.45, tone=0.15, hatch=0.03)


def gem_shape(x, y, cx, cy, size):
    """Octagon: a cut stone."""
    x, y = np.abs(x - cx), np.abs(y - cy)
    return np.maximum(np.maximum(x, y), (x + y) * 0.7071 * 1.04) - size * 0.94


def steel_and_ribbons():
    r = Relief()
    x, y = r.x, r.y
    edge = box(x, y, *CARD, 4)
    # Ribbon ends hang out behind the steel.
    for s in (-1, 1):
        ribbon(r, [(s * 8, -108), (s * 20, -110.5), (s * 30, -114.5), (s * 37, -113)], [9, 9, 8.5, 8.5], 2 + s, 0.25)
        end = r.at(s * 42, -113, 12)
        notch = polygon(end.x * s, end.y, [(41.8, -119), (36.4, -113.2), (42.8, -108.4), (50, -114)])
        end.cut(notch)

    rail = np.abs(edge - 2.4) - 5.4
    middle = edge - 2.4
    profile = dome(rail, 2.2, 1.7) - 1.5 * smooth(1.9, 1.1, np.abs(middle)) + 0.2 * (noise(x * 0.5, y * 0.5, 3) - 0.5)
    r.part(rail, profile, STEEL, contrast=1.15, seed=1)
    # Engraving in the groove.
    upright = np.abs(x) - CARD[0] > np.abs(y) - CARD[1]
    along = np.where(upright, y, x)
    r.line(np.maximum(np.abs(np.abs((along + 4.5) % 9 - 4.5) + np.abs(middle) - 1.5) - 0.24, np.abs(middle) - 1.25), 0.65, "1F2833")
    for ridge in (-1.6, 1.6):
        r.line(np.abs(middle - ridge) - 0.17, 0.5, "1F2833")

    whole = r
    for sx, sy in corners():
        r = whole.at(sx * CARD[0], sy * CARD[1], 36)
        u, v = CARD[0] - r.x * sx, CARD[1] - r.y * sy
        # An arrowhead on the corner, with a blade along each side.
        for a, b in ((u, v), (v, u)):
            blade = polygon(a, b, [(-2, -5.6), (16, -6.6), (30, -2.4), (16, 1.8), (6, 2.6)])
            r.shadow(blade)
            r.part(blade, dome(blade, 2.4, 4.2), SILVER, seed=4, contrast=1.1)
        head = polygon(u, v, [(-9.2, -9.2), (3.5, -8.6), (8.8, 1.2), (6.2, 6.2), (1.2, 8.8), (-8.6, 3.5)])
        r.shadow(head)
        r.part(head, dome(head, 3.4, 6), SILVER, seed=7, contrast=1.05)
        r.line(np.abs(head + 1.9) - 0.22, 0.5, "3B4350")
        boss(r, sx * (CARD[0] + 1.4), sy * (CARD[1] + 1.4), 2.7, BRONZE)

    # Cloth wound around both sides.
    for s in (-1, 1):
        for k, cy in enumerate((9, 0, -9)):
            r = whole.at(s * 78, cy, 12)
            wrap = polygon(r.x * s, r.y - cy, [(70.6, -4.2), (84.2, -0.6), (84.2, 5.2), (70.6, 1.4)])
            r.shadow(wrap, alpha=0.3)
            r.part(wrap, dome(wrap, 1.2, 1.6), CLOTH, 0.6, seed=k)
            r.line(np.abs(wrap + 1.1) - 0.18, 0.6, "F0A46A")

    r = whole
    for s in (-1, 1):
        ribbon(r, [(s * 3, -107), (s * 12, -106.2), (s * 21, -108.2)], [8.6, 8.4, 7.6], 5 + s, 0.25)
    r = whole.at(0, 108, 27, 13)
    top = polygon(r.x, r.y, [(-22, 106.4), (-9, 102.2), (9, 102.2), (22, 106.4), (9, 110.6), (0, 117), (-9, 110.6)])
    r.shadow(top)
    r.part(top, dome(top, 2.6, 4), SILVER, seed=8, contrast=1.1)
    r.line(np.abs(top + 1.7) - 0.2, 0.5, "3B4350")
    # Two studs: second upgrade.
    for s in (-1, 1):
        boss(r, s * 4.2, 107.2, 2.2, BRONZE)
    r = whole
    gem_seat(r, 0, -108, 8.4, SILVER)
    opening(r, edge)
    r.save("frame_2")


def gold_and_leaves():
    r = whole = Relief()
    x, y = r.x, r.y
    edge = box(x, y, *CARD, 4)

    def sprig(cx, cy, angle, length, width, colors=GOLD, seed=0, tone=0.0):
        r = whole.at(cx, cy, length + 3)
        u, v = turned(r.x, r.y, cx, cy, angle)
        shape = leaf(u, v, length, width)
        r.shadow(shape, alpha=0.35)
        r.part(shape, leaf_height(u, v, length, width, shape), colors, 0.65, seed=seed, tone=tone, hatch=0.1)
        r.line(np.maximum(np.abs(v) - 0.24, np.maximum(-u + length * 0.08, u - length * 0.86)), 0.75, colors[0][1])

    # Leaves that look out from behind the rails.
    for s in (-1, 1):
        for cy, up in ((38, 1), (38, -1), (-38, 1), (-38, -1)):
            sprig(s * 78.5, cy, math.pi / 2 * up - s * up * 0.33, 15, 6.4, seed=2)
    rail = np.abs(edge - 2.6) - 5.7
    middle = edge - 2.6
    upright = np.abs(x) - CARD[0] > np.abs(y) - CARD[1]
    along = np.where(upright, y, x)
    rope = np.sin((along + middle * 1.5) * 2 * np.pi / 4.6)
    band = smooth(2.0, 1.5, np.abs(middle + 0.2))
    profile = dome(rail, 2.4, 1.8) * (1 - band * 0.35) + band * (0.55 * rope + 1.1 * np.sqrt(np.clip(1 - (middle / 2) ** 2, 0, 1)))
    r.part(rail, profile, GOLD, contrast=1.05, seed=1, hatch=0.1)
    for ridge in (-2.2, 1.9):
        r.line(np.abs(middle - ridge) - 0.2, 0.75, "5A2C07")

    for sx, sy in corners():
        cx, cy = sx * (CARD[0] + 1.6), sy * (CARD[1] + 1.6)
        inward_x, inward_y = (math.pi if sx > 0 else 0), (-math.pi / 2 if sy > 0 else math.pi / 2)
        for base, turn in ((inward_x, -sx * sy), (inward_y, sx * sy)):
            sprig(cx, cy, base + turn * 0.10, 31, 8.6, seed=3)
            sprig(cx, cy, base - turn * 0.24, 22, 7.6, seed=4, tone=0.05)
        out = math.atan2(sy, sx)
        sprig(cx - sx * 4, cy - sy * 4, out + math.pi, 11.5, 8.5, seed=5)
        # A curl, like the end of a violin's neck.
        r = whole.at(cx, cy, 11)
        t = np.linspace(0, 1, 26)
        angle, radius = out + math.pi * 0.75 * sx * sy + t * 2.6 * math.pi * sx * sy, 6.4 * (1 - t * 0.82)
        curl = path(r.x, r.y, np.stack([cx + np.cos(angle) * radius, cy + np.sin(angle) * radius], -1), 4.4 - 2.2 * t)
        plate = disc(r.x, r.y, cx, cy, 7.6)
        r.shadow(plate)
        r.part(plate, dome(plate, 1.4, 2) - 1.2, GOLD, seed=6, tone=-0.22)
        r.part(curl, dome(curl, 1.7, 1.7), GOLD, 0.6, seed=7, tone=0.08, hatch=0.06)

    # A small green stone and two leaves half way up each side.
    for s in (-1, 1):
        for up in (1, -1):
            sprig(s * 78, up * 3, math.pi / 2 * up, 15, 7, seed=8, tone=0.05)
        r = whole.at(s * 78, 0, 10)
        stone = np.abs(r.x - s * 78) * 1.15 + np.abs(r.y) * 0.8 - 5.6
        r.part(stone, dome(stone, 1.6, 1.4), GOLD, 0.65, tone=0.1)
        inner = stone + 2.2
        r.part(inner, dome(inner, 2, 2.4), LEAF, 0.5, tone=0.1, hatch=0.04)

    # The crown: potato leaves on a band with three studs, third upgrade.
    for cx, angle, length, width in ((14, 28, 15, 8), (7, 58, 17, 9.5)):
        for s in (-1, 1):
            sprig(s * cx, 106.5, math.radians(90 - s * (90 - angle)), length, width, LEAF, seed=cx, tone=0.02)
    sprig(0, 107, math.pi / 2, 19, 11, LEAF, seed=9, tone=0.08)
    r = whole.at(0, 107, 30, 9)
    crown = polygon(r.x, r.y, [(-25, 104.4), (-13, 101.9), (13, 101.9), (25, 104.4), (18.5, 110.6), (9.5, 109.4), (0, 111.6), (-9.5, 109.4), (-18.5, 110.6)])
    r.shadow(crown)
    r.part(crown, dome(crown, 2.2, 2.4), GOLD, seed=10, contrast=1.05)
    r.line(np.abs(crown + 1.5) - 0.2, 0.6, "5A2C07")
    for cx, size in ((0, 2.7), (-10.5, 2.1), (10.5, 2.1)):
        boss(r, cx, 106.3, size, SILVER)

    for s in (-1, 1):
        for angle, length in ((0.02, 27), (0.34, 19), (-0.3, 18)):
            sprig(s * 5, -107.6, (0 if s > 0 else math.pi) - s * angle, length, 8, seed=11, tone=0.04)
    gem_seat(whole, 0, -109.2, 10, GOLD, 0.66)
    opening(whole, edge)
    whole.save("frame_3")


def opening(r, edge):
    """Nothing but the corners may reach further in than INNER, and they not far: the card has to stay readable."""
    corner = np.hypot(CARD[0] - np.abs(r.x), CARD[1] - np.abs(r.y)) - 14
    stone = np.maximum(np.abs(r.x) - 13, r.y + 98.5)
    hole = np.maximum(edge + INNER + 0.6, np.maximum(-corner, -stone))
    r.cut(hole)
    r.line(np.abs(hole) - 0.4)


def gem():
    """Grey, in the shape of the setting: the game multiplies it with the colour of the rarity."""
    r = Relief((24, 24), 4, 3)
    x, y = r.x, r.y
    stone = gem_shape(x, y, 0, 0, 11)
    table = gem_shape(x, y, 0, 0, 5.8)
    angle = np.round(np.arctan2(y, x) / (np.pi / 4)) * np.pi / 4
    light = 0.62 + 0.3 * np.cos(angle - 2.2) * (table > 0) + 0.16 * (table <= 0) * (1 + 0.5 * np.sign(y - x))
    light = np.where(np.abs(table) < 0.35, 0.98, light)
    r._cover(smooth(0.1, -0.1, stone), np.repeat(light[..., None], 3, -1).clip(0, 1))
    r.save("gem")


def moon():
    """The sign of the full moon in the screen UI."""
    r = Relief((32, 32), 4, 3)
    x, y = r.x, r.y
    face = disc(x, y, 0, 0, 14)
    pale = ((0, "5C6C9A"), (0.35, "A9BBDD"), (0.6, "DCE6F5"), (1, "FFFFFF"))
    bumps = sum(dome(disc(x, y, cx, cy, s), -s * 0.3, s * 0.5) for cx, cy, s in ((-5, 4, 4.2), (4.5, 6.5, 2.4), (5, -4, 3.6), (-3.5, -6.5, 2.2), (0.5, 0.5, 1.4)))
    r.part(face, dome(face, 4, 9) + bumps, pale, 1.3, tone=0.08, hatch=0.12)
    r.save("moon")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    wood_and_bronze()
    steel_and_ribbons()
    gold_and_leaves()
    gem()
    moon()
    print("Frames written to", os.path.normpath(OUT))
