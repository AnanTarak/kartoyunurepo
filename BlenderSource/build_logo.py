"""Draws the "Mashed!" logo with Blender's built-in font: fat, tilted potato letters with an ink edge on a smear of mash.

Run:  Blender -b --factory-startup -P BlenderSource/build_logo.py
Writes Assets/Art/UI/logo.png (transparent). The menu scene shows it as a sprite.
"""
import math
import os
import random

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get("LOGO_OUT", os.path.join(HERE, "..", "Assets", "Art", "UI"))


def flat(name, hex_color):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nodes = m.node_tree.nodes
    nodes.clear()
    emission, out = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeOutputMaterial")
    srgb = [int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    emission.inputs["Color"].default_value = [((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in srgb] + [1]
    m.node_tree.links.new(emission.outputs[0], out.inputs[0])
    return m


def letter(char, x, y, turn, size, offset, mat, depth):
    curve = bpy.data.curves.new(char, "FONT")
    curve.body, curve.size, curve.offset = char, size, offset
    curve.align_x, curve.align_y = "CENTER", "BOTTOM_BASELINE"
    curve.resolution_u = 12
    curve.materials.append(mat)
    obj = bpy.data.objects.new(char, curve)
    obj.location, obj.rotation_euler = (x, y, depth), (0, 0, turn)
    bpy.context.collection.objects.link(obj)


def disc(x, y, rx, ry, mat, depth):
    n = 40
    mesh = bpy.data.meshes.new("disc")
    mesh.from_pydata([(x + math.cos(2 * math.pi * i / n) * rx, y + math.sin(2 * math.pi * i / n) * ry, depth) for i in range(n)], [], [list(range(n))])
    mesh.materials.append(mat)
    bpy.context.collection.objects.link(bpy.data.objects.new("disc", mesh))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ink, side, face, light = flat("ink", "24160F"), flat("side", "A8642A"), flat("face", "FFD98A"), flat("light", "FFF1C9")
    red, dark_red = flat("red", "E2452F"), flat("dark_red", "8E1F17")
    mash, mash_edge = flat("mash", "F4E3B0"), flat("mash_edge", "D9B66C")
    # The smear of mash: lumps, an ink edge behind all of them, a darker rim below.
    rng = random.Random(4)
    lumps = [(-3.2 + i * 0.8 + rng.uniform(-0.1, 0.1), 0.45 + rng.uniform(-0.22, 0.22), rng.uniform(0.75, 1.0), rng.uniform(0.62, 0.85)) for i in range(9)]
    lumps += [(-4.05, 0.05, 0.3, 0.24), (4.2, 0.95, 0.27, 0.23), (4.45, 0.3, 0.14, 0.13), (-4.3, 0.75, 0.13, 0.12)]
    for x, y, rx, ry in lumps:
        disc(x, y, rx + 0.09, ry + 0.09, ink, 0)
        disc(x, y - 0.05, rx, ry, mash_edge, 0.1)
        disc(x, y + 0.05, rx * 0.94, ry * 0.9, mash, 0.2)
    x = -2.95
    for i, (char, width) in enumerate((("M", 1.12), ("a", 0.82), ("s", 0.76), ("h", 0.84), ("e", 0.84), ("d", 0.88), ("!", 0.52))):
        turn = (0.09, -0.06, 0.07, -0.05, 0.05, -0.07, -0.16)[i]
        y = (0.0, 0.06, -0.04, 0.05, -0.02, 0.05, 0.02)[i]
        size = 1.75 if i in (0, 6) else 1.6
        cx = x + width / 2
        main_, below = (red, dark_red) if char == "!" else (face, side)
        fat = 0.045 if char == "a" else 0.07  # The foot of the a folds over itself when it gets any fatter.
        letter(char, cx, y, turn, size, fat + 0.08, ink, 1)
        letter(char, cx, y - 0.09, turn, size, fat + 0.08, ink, 1)
        letter(char, cx, y - 0.075, turn, size, fat, below, 2)
        letter(char, cx, y, turn, size, fat, main_, 3)
        letter(char, cx - 0.015, y + 0.03, turn, size, 0.012, light if char != "!" else flat("shine", "FF8A6A"), 4)
        x += width + 0.05

    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else engines[0]
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 9.4
    camera.location = (0, 0.55, 20)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.resolution_x, scene.render.resolution_y = 1410, 480
    scene.render.image_settings.color_mode = "RGBA"
    os.makedirs(OUT, exist_ok=True)
    scene.render.filepath = os.path.join(OUT, "logo.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
