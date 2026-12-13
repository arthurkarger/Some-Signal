"""Encode incident light's first directional moment and close visibility on UV2.

Diffuse energy is supplied separately by Cycles. In deep indirect light the
moment tends towards zero, leaving the measured diffuse transport unchanged.
"""

import bpy, sys, math
from pathlib import Path
from mathutils import Vector, geometry
from mathutils.bvhtree import BVHTree
import numpy as np

tools = Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
import bake


def generate(sc, size=1024):
    sources = []
    world, chart, normals = [], [], []
    for obj in sc.objects:
        if obj.type == "LIGHT":
            lamp = obj.data
            power = lamp.energy * (lamp.color.r + 2 * lamp.color.g + lamp.color.b) / 4
            # Sample the actual emitter extent. A single ray through a narrow
            # supporting rib would erase the highlight on an entire ceiling patch.
            window = lamp.type == "AREA"
            for i in range(8):
                angle = 2.39996323 * i
                if window:
                    r = 0.45 * math.sqrt((i + 0.5) / 8)
                    offset = Vector((lamp.size * r * math.cos(angle), 0, lamp.size_y * r * math.sin(angle)))
                else:
                    z = (i + 0.5) / 4 - 1
                    r = math.sqrt(1 - z * z)
                    offset = Vector((r * math.cos(angle), r * math.sin(angle), z)) * (
                        0.85 * lamp.shadow_soft_size
                    )
                sources.append((obj.location + offset, power / 8, window))
        if obj.type != "MESH" or obj.name.endswith(("_Opal", "_Silk")):
            continue
        mesh = obj.data
        uv = mesh.uv_layers["Lightmap"].data
        for face in mesh.polygons:
            normals.append(face.normal.copy())
            chart.extend(uv[k].uv.to_3d() for k in face.loop_indices)
            world.extend(obj.matrix_world @ mesh.vertices[j].co for j in face.vertices)
    indices = [(i, i + 1, i + 2) for i in range(0, len(world), 3)]
    atlas = BVHTree.FromPolygons(chart, indices, all_triangles=True)
    scene = BVHTree.FromPolygons(world, indices, all_triangles=True)
    values = np.zeros((size, size, 4), np.float32)
    down = Vector((0, 0, -1))
    up = -down
    # Fixed cosine-weighted spirals make the contact term stable across frames.
    rays = []
    for i in range(16):
        a = 2.39996323 * i
        s = (i + 0.5) / 16
        rays.append(Vector((math.sqrt(s) * math.cos(a), math.sqrt(s) * math.sin(a), math.sqrt(1 - s))))
    for y in range(size):
        if y % 128 == 0:
            print("Direction row", y, flush=True)
        for x in range(size):
            uv, _, face, _ = atlas.ray_cast(Vector(((x + 0.5) / size, (y + 0.5) / size, 0.5)), down, 1)
            if uv is None:
                continue
            start = 3 * face
            n = normals[face]
            origin = (
                geometry.barycentric_transform(uv, *chart[start : start + 3], *world[start : start + 3])
                + n * 0.0015
            )
            moment, total = Vector(), 1.8
            for location, intensity, window in sources:
                direction = location - origin
                dist = direction.length
                direction.normalize()
                incidence = n.dot(direction)
                if incidence <= 0 or (window and direction.y <= 0):
                    continue
                if scene.ray_cast(origin, direction, max(0.0001, dist - 0.003))[0] is not None:
                    continue
                w = intensity * incidence / (0.035 + dist * dist)
                if window:
                    w *= direction.y
                moment += direction * w
                total += w
            moment /= total
            rot = up.rotation_difference(n)
            visibility = 1.0
            for ray in rays:
                hit = scene.ray_cast(origin, rot @ ray, 0.155)[3]
                if hit is not None:
                    visibility -= (1 - hit / 0.155) ** 2 / len(rays)
            values[y, x] = (
                0.5 + 0.5 * moment.x,
                0.5 + 0.5 * moment.z,
                0.5 + 0.5 * moment.y,
                max(0.01, visibility),
            )
    # No color from a blank UV gutter should leak into neighbouring charts.
    valid = values[:, :, 3] > 0
    print("Directional coverage", valid.mean(), "visibility", values[:, :, 3][valid].mean(), flush=True)
    assert valid.mean() > 0.36 and np.isfinite(values).all()
    for _ in range(4):
        count = np.zeros_like(valid, dtype=np.float32)
        combined = np.zeros_like(values)
        for step, axis in [(-1, 0), (1, 0), (-1, 1), (1, 1)]:
            shifted = np.roll(values, step, axis)
            if axis == 0:
                shifted[0 if step == 1 else -1, :] = 0
            else:
                shifted[:, 0 if step == 1 else -1] = 0
            combined += shifted
            count += shifted[:, :, 3] > 0
        add = ~valid & (count > 0)
        values[add] = combined[add] / count[add, None]
        valid |= add
    values[~valid] = (0.5, 0.5, 0.5, 1)
    img = bpy.data.images.new("Direction", width=size, height=size, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(values.ravel())
    img.file_format = "PNG"
    img.filepath_raw = str(bake.lighting / "Direction.png")
    img.save()


if __name__ == "__main__":
    generate(bake.setup())
