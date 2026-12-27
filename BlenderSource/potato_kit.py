"""Building blocks for the Patates Joe models: hand-drawn look, simple shapes, export.

Axes: characters face -Y, Z is up, and +X is the viewer's right when looking at the face, so
positions can be read straight off the drawing. The body centre is the origin while building.
"""
import json
import math
import os
import random

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

FRONT = Vector((0, -1, 0))
UP = Vector((0, 0, 1))
INK = "ink"
OUTLINE = 0.013

materials = {}      # name -> settings shared with Unity through materials.json
_texture_dir = None


# ---------------------------------------------------------------- noise and textures

def _hash(ix, iy, iz):
    n = (ix * 374761393 + iy * 668265263 + iz * 2147483647) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0


def noise(p, scale=(1, 1, 1), seed=0):
    """Smooth value noise in 0..1. p is an (..., 3) array."""
    q = p * np.asarray(scale, float) + seed * 17.31
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * _hash(i[..., 0] + dx, i[..., 1] + dy, i[..., 2] + dz)
    return out


def sphere_grid(width=1024, height=512):
    """Direction, azimuth (0 = front, + = viewer's right) and latitude of every texel."""
    az = ((np.arange(width) + 0.5) / width - 0.5) * 2 * np.pi
    lat = ((np.arange(height) + 0.5) / height - 0.5) * np.pi
    az, lat = np.meshgrid(az, lat)
    d = np.stack([np.sin(az) * np.cos(lat), -np.cos(az) * np.cos(lat), np.sin(lat)], -1)
    return d, az, lat


def rgb(hex_color):
    return np.array([int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def mix(a, b, t):
    return a * (1 - t[..., None]) + b * t[..., None]


def step(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def pencil(d, seed=0):
    """Coloured-pencil strokes, around 1."""
    lean = np.stack([d[..., 0] + d[..., 2] * 0.5, d[..., 1], d[..., 2] - d[..., 0] * 0.5], -1)
    strokes = noise(lean, (70, 70, 9), seed) * 0.6 + noise(lean, (130, 130, 16), seed + 1) * 0.4
    return 0.88 + 0.24 * strokes


def skin(light="E3C07F", dark="A8743A", seed=0, speckles=26):
    """Potato skin: pale top, browner towards the bottom, with eyes and dimples."""
    d, az, lat = sphere_grid()
    shade = step(0.25, -1.0, d[..., 2]) * 0.75 + noise(d, (3, 3, 3), seed) * 0.35
    shade = np.clip(shade * (0.7 + 0.6 * noise(d, (60, 60, 10), seed + 3)), 0, 1)
    color = mix(rgb(light), rgb(dark), shade) * pencil(d, seed)[..., None]
    rng = random.Random(seed + 5)
    for _ in range(speckles):
        a, l = rng.uniform(-math.pi, math.pi), rng.uniform(-1.1, 1.2)
        color = spot(color, d, a, l, rng.uniform(0.018, 0.04), rgb("6E4A22"), squash=2.2, strength=0.75)
    return color


def direction(az, lat):
    return Vector((math.sin(az) * math.cos(lat), -math.cos(az) * math.cos(lat), math.sin(lat)))


def spot(color, d, az, lat, radius, tint, squash=1.0, strength=1.0, wobble=0.0, seed=0):
    c = direction(az, lat)
    side = Vector((math.cos(az), math.sin(az), 0))
    up = c.cross(side) * -1
    x = d @ np.array(side)
    y = d @ np.array(up) * squash
    front = d @ np.array(c) > 0
    r = np.sqrt(x * x + y * y)
    if wobble:
        r = r * (1 + wobble * (noise(d, (14, 14, 14), seed) - 0.5) * 2)
    return mix(color, tint, step(radius * 1.15, radius * 0.85, r) * front * strength)


def save_texture(name, color):
    """Rows run bottom to top, like Blender image pixels."""
    h, w = color.shape[:2]
    image = bpy.data.images.new(name, w, h)
    pixels = np.ones((h, w, 4), np.float32)
    pixels[..., :3] = np.clip(color, 0, 1)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = os.path.join(_texture_dir, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def setup(texture_dir):
    global _texture_dir
    _texture_dir = texture_dir
    os.makedirs(texture_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials.clear()
    # Tiling pencil strokes for all plain-coloured parts.
    n = 256
    y, x = np.mgrid[0:n, 0:n]
    rng = np.random.default_rng(3)
    field = np.fft.fft2(rng.random((n, n)))
    fx, fy = np.meshgrid(np.fft.fftfreq(n), np.fft.fftfreq(n))
    along, across = fx * 0.8 + fy * 0.6, fy * 0.8 - fx * 0.6
    strokes = np.real(np.fft.ifft2(field * np.exp(-(along * 60) ** 2 - (across * 9) ** 2)))
    strokes = (strokes - strokes.mean()) / strokes.std()
    save_texture("pencil", np.repeat(np.clip(0.88 + strokes * 0.075, 0, 1)[..., None], 3, -1))
    material(INK, "17120F", texture=None, unlit=True)


def material(name, color="FFFFFF", texture="pencil", unlit=False, glow=0.0, alpha=1.0):
    """Registers a material once and returns its name. alpha below 1 makes it glass."""
    if name in materials:
        return name
    materials[name] = dict(color=[float(c) for c in rgb(color)], texture=texture or "", unlit=unlit, glow=glow)
    if alpha < 1:
        materials[name]["alpha"] = alpha
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = True
    m.use_backface_culling_shadow = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    linear = [((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in rgb(color)] + [1]
    if unlit:
        shader = nodes.new("ShaderNodeEmission")
        shader.inputs["Color"].default_value = linear
        if texture:  # A painted backdrop: the picture alone.
            image = nodes.new("ShaderNodeTexImage")
            image.image = bpy.data.images[texture]
            links.new(image.outputs[0], shader.inputs["Color"])
        links.new(shader.outputs[0], out.inputs[0])
        return name
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    shader.inputs["Roughness"].default_value = 0.9
    links.new(shader.outputs[0], out.inputs[0])
    if texture:
        image = nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images[texture]
        tint = nodes.new("ShaderNodeVectorMath")
        tint.operation = "MULTIPLY"
        tint.inputs[1].default_value = linear[:3]
        links.new(image.outputs[0], tint.inputs[0])
        color_out = tint.outputs[0]
        links.new(color_out, shader.inputs["Base Color"])
    else:
        shader.inputs["Base Color"].default_value = linear
    if glow:
        if texture:
            links.new(color_out, shader.inputs["Emission Color"])
        else:
            shader.inputs["Emission Color"].default_value = linear
        shader.inputs["Emission Strength"].default_value = glow
    shader.inputs["Alpha"].default_value = alpha
    return name


def painted(name, color, glow=0.0):
    """Material whose texture is wrapped around the body (see sphere_grid)."""
    save_texture(name, color)
    return material(name, texture=name, glow=glow)


# ---------------------------------------------------------------- character

class Character:
    """Collects mesh parts, then joins them into one object standing on the ground."""

    def __init__(self, name, radii=(0.5, 0.46, 0.47), ground=0.13, shape=None, lumps=0.05, seed=1):
        self.name, self.radii, self.ground, self.shape = name, radii, ground, shape
        self.lumps, self.seed = lumps, seed
        self.parts = []
        self.body_tree = None

    # ---- body and shells that follow it

    def surface(self, az, lat, scale=1.0):
        d = direction(az, lat)
        rx, ry, rz = self.radii
        r = 1 / math.sqrt((d.x / rx) ** 2 + (d.y / ry) ** 2 + (d.z / rz) ** 2)
        if self.lumps:
            r *= 1 + self.lumps * (float(noise(np.array(d)[None] * 1.0, (1.6, 1.6, 1.6), self.seed)[0]) - 0.5) * 2
        p = d * r * scale
        if self.shape:
            k = self.shape(p.z / rz)
            p.x *= k
            p.y *= k
        return p

    def body(self, mat, columns=56, rows=30):
        obj = self.shell(lambda a: -math.pi / 2, lambda a: math.pi / 2, mat, 1, columns, rows, thickness=0)
        self.body_tree = _tree(obj)
        return obj

    def shell(self, low, high, mat, scale=1.05, columns=72, rows=14, thickness=0.03, outline=OUTLINE, bulge=None):
        """Part of the body surface between two latitude curves, e.g. a hat, hood or skirt."""
        verts, faces, uvs = [], [], []
        for j in range(rows + 1):
            for i in range(columns):
                az = (i / columns - 0.5) * 2 * math.pi
                lat = low(az) + (high(az) - low(az)) * j / rows
                s = scale + (bulge(az, lat) if bulge else 0)
                verts.append(self.surface(az, lat, s))
        for j in range(rows):
            for i in range(columns):
                k = (i + 1) % columns
                faces.append((j * columns + i, j * columns + k, (j + 1) * columns + k, (j + 1) * columns + i))
                corner = []
                for ii, jj in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    az = (ii / columns - 0.5) * 2 * math.pi
                    a = ((ii % columns) / columns - 0.5) * 2 * math.pi
                    lat = low(a) + (high(a) - low(a)) * jj / rows
                    corner.append((az / (2 * math.pi) + 0.5, lat / math.pi + 0.5))
                uvs.append(corner)
        obj = self._mesh(verts, faces, mat, uvs, merge=True)
        if thickness:
            solid = obj.modifiers.new("solid", "SOLIDIFY")
            solid.thickness, solid.offset = thickness, -1
            _apply(obj)
        return self._add(obj, outline)

    # ---- placing things on the drawing

    def on_body(self, x, z, back=False):
        """Point and normal where the drawing's (x, z) lands on the body."""
        sign = 1 if back else -1
        hit, normal, _, _ = self.body_tree.ray_cast(Vector((x, 3 * sign, z)), Vector((0, -sign, 0)))
        if hit is None:  # Outside the silhouette: take the closest point.
            hit, normal, _, _ = self.body_tree.find_nearest(Vector((x, 0, z)))
        return hit, normal

    def stroke(self, points, radius=0.009, mat=INK, lift=0.004, back=False):
        """Pen line drawn on the body."""
        path = []
        for (x0, z0), (x1, z1) in zip(points, points[1:]):
            n = max(2, int(math.dist((x0, z0), (x1, z1)) / 0.03))
            for i in range(n):
                p, normal = self.on_body(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n, back)
                path.append(p + normal * lift)
        p, normal = self.on_body(*points[-1], back)
        path.append(p + normal * lift)
        return self.tube(path, radius, mat, sides=6, outline=0)

    def eye(self, x, z, w, h, look=(0, 0), pupil=0.58, white="eye_white", iris=INK, shine=True):
        """White dome with a black pupil. look moves the pupil, -1..1 of the free space."""
        material("eye_white", "FFFDF6", texture=None)
        p, normal = self.on_body(x, z)
        facing = (normal * 0.55 + FRONT * 0.45).normalized()
        self.ellipsoid(p, (w, h, 0.075), white, facing=facing, outline=0.012, segments=24)
        right = facing.cross(UP).normalized() * -1
        if right.x < 0:
            right = -right
        up = right.cross(facing)
        if up.z < 0:
            up = -up
        pw, ph = w * pupil, h * pupil
        ox, oz = look[0] * (w - pw) * 0.85, look[1] * (h - ph) * 0.85
        # Follow the dome so the pupil never sinks in.
        depth = 0.075 * math.sqrt(max(0.05, 1 - (ox / w) ** 2 - (oz / h) ** 2))
        q = p + right * ox + up * oz + facing * (depth - 0.012)
        self.ellipsoid(q, (pw, ph, 0.03), iris, facing=facing, outline=0, segments=20)
        if shine:
            self.ellipsoid(q + right * pw * 0.25 + up * ph * 0.35 + facing * 0.024, (pw * 0.24, ph * 0.24, 0.012),
                           white, facing=facing, outline=0, segments=10)
        return p, facing

    def limbs(self, arms=True, legs=True, feet=False, arm_z=0.02, leg_x=0.17, arm_sides=(-1, 1)):
        """Little pen-stroke arms and legs."""
        if arms:
            for s in arm_sides:
                p, n = self.body_tree.find_nearest(Vector((s, 0, arm_z)))[:2]
                self.tube([p - n * 0.02, p + Vector((s * 0.1, -0.02, 0.05)), p + Vector((s * 0.15, -0.03, 0.12))], 0.017, INK, outline=0)
        if legs:
            for s in (-1, 1):
                top = Vector((s * leg_x, 0, -self.radii[2] * 0.85))
                floor = Vector((s * (leg_x + 0.035), -0.01, -self.radii[2] - self.ground + 0.015))
                points = [top, floor]
                if feet:
                    points.append(floor + Vector((s * 0.03, -0.09, 0)))
                self.tube(points, 0.02, INK, outline=0)

    # ---- plain shapes

    def ellipsoid(self, center, radii, mat, facing=None, outline=OUTLINE, segments=16, spin=0):
        """With facing, the third radius points along it and the second stays upright."""
        bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=max(6, segments // 2))
        obj = bpy.context.object
        basis = Matrix.Identity(4)
        if facing is not None:
            z = Vector(facing).normalized()
            x = (UP.cross(z) if abs(z.z) < 0.98 else Vector((1, 0, 0))).normalized()
            y = z.cross(x)
            basis = Matrix((x, y, z)).transposed().to_4x4()
        obj.data.transform(Matrix.Translation(center) @ basis @ Matrix.Rotation(spin, 4, "Z") @ Matrix.Diagonal((*radii, 1)))
        return self._finish(obj, mat, outline)

    def box(self, center, size, mat, rotation=(0, 0, 0), outline=OUTLINE, bevel=0.0):
        bpy.ops.mesh.primitive_cube_add(size=1)
        obj = bpy.context.object
        obj.data.transform(Matrix.Diagonal((*size, 1)))
        if bevel:
            modifier = obj.modifiers.new("bevel", "BEVEL")
            modifier.width, modifier.segments = bevel, 2
            _apply(obj)
        turn = Matrix.Rotation(rotation[2], 4, "Z") @ Matrix.Rotation(rotation[1], 4, "Y") @ Matrix.Rotation(rotation[0], 4, "X")
        obj.data.transform(Matrix.Translation(center) @ turn)
        return self._finish(obj, mat, outline, smooth=False)

    def tube(self, points, radius, mat, sides=10, outline=OUTLINE, closed=False, wobble=0.0, smooth=0):
        """Round tube along a path. radius is one number or one per point; zero makes a tip.
        smooth adds that many curve steps between points."""
        points = [Vector(p) for p in points]
        radii = radius if isinstance(radius, (list, tuple)) else [radius] * len(points)
        if smooth:
            points, radii = _curve(points, radii, smooth)
        rng = random.Random(len(points) * 7 + self.seed)
        verts, faces = [], []
        normal = None
        for i, p in enumerate(points):
            before = points[i - 1] if i or closed else p
            after = points[(i + 1) % len(points)] if i < len(points) - 1 or closed else p
            t = (after - before).normalized()
            if normal is None:
                normal = t.orthogonal().normalized()
            normal = (normal - t * normal.dot(t)).normalized()
            side = t.cross(normal)
            for k in range(sides):
                a = 2 * math.pi * k / sides
                r = max(radii[i], 0.0008) * (1 + rng.uniform(-wobble, wobble))
                verts.append(p + (normal * math.cos(a) + side * math.sin(a)) * r)
        rings = len(points)
        for i in range(rings if closed else rings - 1):
            j = (i + 1) % rings
            for k in range(sides):
                m = (k + 1) % sides
                faces.append((i * sides + k, i * sides + m, j * sides + m, j * sides + k))
        if not closed:
            faces.append(tuple(reversed(range(sides))))
            faces.append(tuple(range((rings - 1) * sides, rings * sides)))
        return self._finish(self._mesh(verts, faces, mat), mat, outline)

    def cone(self, base, tip, radius, mat, sides=10, outline=OUTLINE):
        return self.tube([base, tip], [radius, 0], mat, sides, outline)

    def ring(self, center, radius, thickness, mat, facing=FRONT, squash=1.0, outline=0, steps=24, sides=8):
        z = Vector(facing).normalized()
        x = (UP.cross(z) if abs(z.z) < 0.98 else Vector((1, 0, 0))).normalized()
        y = z.cross(x)
        path = [Vector(center) + x * math.cos(a) * radius + y * math.sin(a) * radius * squash
                for a in (2 * math.pi * i / steps for i in range(steps))]
        return self.tube(path, thickness, mat, sides, outline, closed=True)

    def plate(self, outline_points, center, facing, mat, thickness=0.02, outline=0.008, spin=0.0):
        """Flat cut-out shape (star, moon, patch) lying on a surface."""
        z = Vector(facing).normalized()
        x = (UP.cross(z) if abs(z.z) < 0.98 else Vector((1, 0, 0))).normalized()
        y = z.cross(x)
        c, s = math.cos(spin), math.sin(spin)
        flat = [Vector(center) + x * (u * c - v * s) + y * (u * s + v * c) for u, v in outline_points]
        n = len(flat)
        verts = [p + z * thickness for p in flat] + [p - z * thickness for p in flat]
        faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
        faces += [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]
        return self._finish(self._mesh(verts, faces, mat), mat, outline, smooth=False)

    # ---- plumbing

    def _mesh(self, verts, faces, mat, uvs=None, merge=False):
        mesh = bpy.data.meshes.new("part")
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        layer = mesh.uv_layers.new(name="UVMap")
        if uvs:
            for poly, corner in zip(mesh.polygons, uvs):
                for loop, uv in zip(poly.loop_indices, corner):
                    layer.data[loop].uv = uv
        obj = bpy.data.objects.new("part", mesh)
        bpy.context.collection.objects.link(obj)
        if merge:
            import bmesh
            bm = bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
            bm.to_mesh(mesh)
            bm.free()
        mesh.materials.append(bpy.data.materials[mat])
        mesh.shade_smooth()
        return obj

    def _finish(self, obj, mat, outline, smooth=True):
        import bmesh
        mesh = obj.data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.clear()
        mesh.materials.append(bpy.data.materials[mat])
        # Box mapping, so pencil strokes keep one size on every part.
        layer = mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
        layer.name = "UVMap"
        for poly in mesh.polygons:
            axis = max(range(3), key=lambda i: abs(poly.normal[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][axis]
            for loop in poly.loop_indices:
                co = mesh.vertices[mesh.loops[loop].vertex_index].co
                layer.data[loop].uv = (co[a] * 1.6, co[b] * 1.6)
        if smooth:
            mesh.shade_smooth()
        else:
            mesh.shade_flat()
        return self._add(obj, outline)

    def _add(self, obj, outline):
        self.parts.append(obj)
        if outline:
            self.parts.append(_hull(obj, outline))
        return obj

    def finish(self):
        """Joins the parts; the feet end up on Z = 0."""
        bpy.ops.object.select_all(action="DESELECT")
        for part in self.parts:
            part.select_set(True)
        bpy.context.view_layer.objects.active = self.parts[0]
        bpy.ops.object.join()
        obj = bpy.context.object
        obj.name = obj.data.name = self.name
        obj.data.transform(Matrix.Translation((0, 0, self.radii[2] + self.ground)))
        return obj


def _curve(points, radii, steps):
    """Catmull-Rom curve through the points; radii follow along."""
    rows = [(*p, r) for p, r in zip(points, radii)]
    rows = [rows[0]] + rows + [rows[-1]]
    out = []
    for a, b, c, d in zip(rows, rows[1:], rows[2:], rows[3:]):
        for i in range(steps):
            t = i / steps
            out.append([0.5 * (2 * q + (r - p) * t + (2 * p - 5 * q + 4 * r - s) * t * t + (3 * q - p - 3 * r + s) * t ** 3)
                        for p, q, r, s in zip(a, b, c, d)])
    out.append(rows[-1])
    return [Vector(o[:3]) for o in out], [max(0, o[3]) for o in out]


def _apply(obj):
    bpy.context.view_layer.objects.active = obj
    for modifier in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=modifier.name)


def _hull(obj, thickness):
    """Ink outline: a slightly larger inside-out copy, visible only around the silhouette."""
    import bmesh
    hull = obj.copy()
    hull.data = obj.data.copy()
    bpy.context.collection.objects.link(hull)
    bm = bmesh.new()
    bm.from_mesh(hull.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    moves = [(v, v.normal * thickness * min(1.6, v.calc_shell_factor())) for v in bm.verts]
    for v, offset in moves:
        v.co += offset
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(hull.data)
    bm.free()
    hull.data.materials.clear()
    hull.data.materials.append(bpy.data.materials[INK])
    return hull


def _tree(obj):
    mesh = obj.data
    return BVHTree.FromPolygons([v.co.copy() for v in mesh.vertices], [tuple(p.vertices) for p in mesh.polygons])


def hit(obj, origin, toward):
    """Point and normal where a ray from origin towards a point meets one part."""
    origin, toward = Vector(origin), Vector(toward)
    p, n, _, _ = _tree(obj).ray_cast(origin, (toward - origin).normalized())
    return p, n


def star(points, outer, inner):
    return [((outer if i % 2 == 0 else inner) * math.sin(math.pi * i / points),
             (outer if i % 2 == 0 else inner) * math.cos(math.pi * i / points)) for i in range(points * 2)]


def write_materials(path):
    with open(path, "w") as f:
        json.dump({"materials": [dict(name=k, **v) for k, v in materials.items()]}, f, indent=1)
