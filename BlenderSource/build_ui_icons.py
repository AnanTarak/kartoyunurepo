"""Draws the UI's small parts: synergy and status icons (white, coloured by the UI) and the cut button and panel shapes.

Run:  Blender -b --factory-startup -P BlenderSource/build_ui_icons.py     (or any Python with numpy)
Writes Assets/Art/UI/Synergy/{group}.png, Assets/Art/UI/Status/*.png, Assets/Art/UI/plate.png and button.png.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
from ink_kit import Canvas, blob, grow, move, save_png, stroke  # noqa: E402

OUT = os.environ.get("ICONS_OUT", os.path.join(HERE, "..", "Assets", "Art", "UI"))
WHITE = "FFFFFF"
GAP = 0.075  # Empty line between two parts of a drawing.


def mirrored(half):
    """Closes a right half, listed from top to bottom, with its mirror image."""
    return [np.array(half + [(-x, y) for x, y in reversed(half) if x > 0], float)]


def box(x0, y0, x1, y1):
    return [np.array([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], float)]


def line(points, width):
    return stroke(points, [width] * len(points))


def star(points, outer, inner, x=0.0, y=0.0, turn=math.pi / 2):
    t = turn + np.arange(points * 2) * math.pi / points
    r = np.where(np.arange(points * 2) % 2 == 0, outer, inner)
    return [np.stack([x + np.cos(t) * r, y + np.sin(t) * r], -1)]


def over(c, shape):
    """Draws a part in front of the others, with a gap around it."""
    c.erase(grow(shape, GAP))
    c.fill(shape, WHITE)


SHIELD = [(0, 1.0), (0.42, 0.80), (0.86, 0.74), (0.82, 0.05), (0.60, -0.45), (0, -1.0)]


# ---------------------------------------------------------------- synergy groups

def yaratiklar(c):
    """Bat."""
    c.fill(mirrored([(0, 0.30), (0.10, 0.30), (0.20, 0.62), (0.27, 0.22), (0.42, 0.26), (0.62, 0.66), (1.03, 0.36), (1.02, -0.20), (0.88, -0.50), (0.76, -0.14),
                     (0.56, -0.46), (0.42, -0.14), (0.22, -0.38), (0, -0.72)]), WHITE)
    for s in (-1, 1):
        c.erase([np.array([(s * 0.05, 0.10), (s * 0.18, 0.17), (s * 0.15, 0.03)])])


def mutfak(c):
    """Fork and knife."""
    fork = [np.array([(-0.11, -1.0), (0.11, -1.0), (0.09, 0.05), (0.30, 0.25), (0.30, 1.0), (0.17, 1.0), (0.15, 0.42), (0.07, 0.42), (0.06, 1.0), (-0.06, 1.0),
                      (-0.07, 0.42), (-0.15, 0.42), (-0.17, 1.0), (-0.30, 1.0), (-0.30, 0.25), (-0.09, 0.05)])]
    knife = [np.array([(-0.13, -1.0), (0.12, -1.0), (0.12, -0.12), (0.36, -0.02), (0.34, 0.52), (0.10, 1.0), (-0.13, 1.03)])]
    c.fill(move(fork, -0.44, 0, 0.12), WHITE)
    c.fill(move(knife, 0.40, 0, -0.12), WHITE)


def yakin_dovus(c):
    """Fist from the front."""
    c.fill([np.array([(-0.84, 0.10), (0.84, 0.10), (0.88, -0.28), (0.60, -0.92), (-0.52, -0.92), (-0.86, -0.42)])], WHITE)
    for i in range(4):
        x = -0.86 + i * 0.435
        top = (0.72, 0.86, 0.84, 0.70)[i]
        over(c, [np.array([(x, 0.02), (x + 0.36, 0.02), (x + 0.36, top - 0.10), (x + 0.28, top), (x + 0.08, top), (x, top - 0.10)])])
    over(c, [np.array([(-0.95, 0.02), (-0.80, 0.12), (0.18, 0.06), (0.30, -0.10), (0.24, -0.30), (0.02, -0.36), (-0.62, -0.32), (-0.92, -0.42)])])


def futuristik(c):
    """Planet with a ring."""
    c.fill(blob(0.60, 0.60), WHITE)
    tilt = 0.42
    outer, inner = move(blob(1.06, 0.34), turn=tilt), move(blob(0.80, 0.17), turn=tilt)
    front = [np.array([(-2, 0.0), (2, 0.0), (2, -2), (-2, -2)])]
    where, x, y = c.window(move(blob(1.2, 1.2)))
    ring = c.inside(outer, x, y) & ~c.inside(inner, x, y)
    near = c.inside(move(front, turn=tilt), x, y)
    planet = c.inside(blob(0.60 + GAP, 0.60 + GAP), x, y)
    halo = c.inside(grow(outer, GAP), x, y) & ~c.inside(grow([inner[0]], -GAP), x, y) & near
    c.alpha[where] *= ~halo
    c.paint(where, ring & (near | ~planet), WHITE)


def nisancilar(c):
    """Crosshair."""
    c.fill([blob(0.74, 0.74)[0], blob(0.53, 0.53)[0]], WHITE)
    for k in range(4):
        tick = move([np.array([(-0.10, 1.05), (0.10, 1.05), (0.10, 0.36), (0, 0.26), (-0.10, 0.36)])], turn=k * math.pi / 2)
        over(c, tick)
    c.fill(move(box(-0.10, -0.10, 0.10, 0.10), turn=math.pi / 4), WHITE)


def eski_cag(c):
    """Stone axe."""
    def placed(shape):
        return move(shape, -0.14, -0.10, -0.62)
    c.fill(placed([np.array([(-0.11, -1.05), (0.12, -1.05), (0.10, 1.22), (-0.09, 1.20)])]), WHITE)
    over(c, placed([np.array([(-0.40, 0.46), (-0.36, 0.86), (0.24, 0.92), (0.62, 1.16), (0.90, 1.12), (1.00, 0.62), (0.88, 0.10), (0.62, 0.02), (0.26, 0.38)])]))
    for x in (-0.12, 0.14):
        c.erase(placed(line([(x - 0.05, 0.36), (x + 0.03, 0.96)], 0.07)))


def buyulu(c):
    """Star wand with sparks."""
    c.fill(line([(-0.92, -0.92), (0.10, 0.10)], 0.21), WHITE)
    over(c, star(5, 0.66, 0.30, 0.30, 0.30, 0.95))
    for x, y, r in ((-0.52, 0.56, 0.30), (0.66, -0.58, 0.26), (-0.18, 0.92, 0.15)):
        c.fill(star(4, r, r * 0.28, x, y), WHITE)


def ekstrem_ikili(c):
    """Bomb in front of a shield."""
    shield = mirrored(SHIELD)
    c.fill(move(shield, -0.14, 0.02), WHITE)
    bomb = blob(0.50, 0.50, x=0.34, y=-0.38)
    neck = move(box(-0.14, 0.40, 0.14, 0.64), 0.34, -0.38, -0.5)
    fuse = line([(0.62, 0.12), (0.72, 0.32), (0.90, 0.36)], 0.10)
    for part in (bomb, neck, fuse):
        c.erase(grow(part, GAP * 1.3))
    for part in (bomb, neck, fuse, star(6, 0.20, 0.08, 0.92, 0.44)):
        c.fill(part, WHITE)
    c.erase(blob(0.10, 0.14, x=0.16, y=-0.24))


# ---------------------------------------------------------------- status

def shield(c):
    """Left half full, right half in shade, like on the card."""
    whole = mirrored(SHIELD)
    c.fill(whole, WHITE)
    inner = grow(whole, -0.17)
    where, x, y = c.window(whole)
    c.alpha[where] *= 1 - 0.55 * (c.inside(inner, x, y) & (x > 0))


def poison(c):
    """Skull."""
    c.fill(mirrored([(0, 0.98), (0.44, 0.92), (0.80, 0.62), (0.92, 0.18), (0.80, -0.26), (0.50, -0.42), (0.48, -0.92), (0, -0.96)]), WHITE)
    for s in (-1, 1):
        c.erase(blob(0.235, 0.25, x=s * 0.40, y=0.10))
        c.erase(line([(s * 0.17, -0.58), (s * 0.17, -1.1)], 0.10))
    c.erase([np.array([(0, -0.10), (0.13, -0.36), (-0.13, -0.36)])])


def burn(c):
    """Flame."""
    c.fill([np.array([(-0.06, 1.04), (0.30, 0.62), (0.34, 0.30), (0.52, 0.52), (0.74, 0.06), (0.70, -0.44), (0.40, -0.88), (0, -1.0), (-0.42, -0.86), (-0.72, -0.42),
                      (-0.70, 0.08), (-0.44, 0.44), (-0.34, 0.10), (-0.10, 0.48)])], WHITE)
    c.erase([np.array([(0.02, 0.10), (0.30, -0.30), (0.26, -0.62), (0, -0.78), (-0.28, -0.62), (-0.30, -0.28), (-0.12, -0.34)])])


# ---------------------------------------------------------------- nine-sliced shapes

def cut_shape(size):
    """Square with uneven cut corners and two nicks, all within the outer third, which is never stretched."""
    s = size
    return [np.array([(0, 17), (0, 38), (3, 41), (0, 45), (0, s - 30), (30, s), (s - 44, s), (s - 40, s - 4), (s - 35, s), (s - 18, s), (s, s - 18), (s, 30), (s - 30, 0), (17, 0)], float)]


def plate(c, size):
    c.fill(cut_shape(size), WHITE)


def button(c, size):
    """The same shape as a chunky key: bright upper edge, dark lower lip. The UI's colour multiplies it."""
    shape = cut_shape(size)
    where, x, y = c.window(shape)
    inside = c.inside(shape, x, y)
    distance, _ = c.edges(shape, x, y)
    tone = np.full(x.shape, 0.90, np.float32)
    tone[y < 16 + np.maximum(0, x - (size - 30))] = 0.68
    lit = (distance < 6) & (y > size - 46)
    tone[lit] = 1.0
    c.paint(where, inside, np.repeat(tone[..., None], 3, -1))


def main():
    for folder, icons in (("Synergy", (yaratiklar, mutfak, yakin_dovus, futuristik, nisancilar, eski_cag, buyulu, ekstrem_ikili)), ("Status", (shield, poison, burn))):
        os.makedirs(os.path.join(OUT, folder), exist_ok=True)
        for draw in icons:
            canvas = Canvas(128, 128, 58, (-128 / 116, -128 / 116), oversample=6)
            draw(canvas)
            save_png(os.path.join(OUT, folder, draw.__name__ + ".png"), canvas.image())
    for draw in (plate, button):
        size = 144
        canvas = Canvas(size + 4, size + 4, 1, (-2, -2), oversample=5)
        draw(canvas, size)
        save_png(os.path.join(OUT, draw.__name__ + ".png"), canvas.image())


if __name__ == "__main__":
    main()
