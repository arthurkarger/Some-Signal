"""Trace low-frequency spherical probes from the final, textured light field.

Run after the lightmap pass. Coefficients are ordered as DC, x, y, z in Unity space.
The factor of two on the first band is the product of SH projection (3) and
Lambertian convolution (2/3). DC stores average radiance rather than flux.
"""

import json, math, sys
from pathlib import Path
import bpy
from mathutils import Vector, geometry
from mathutils.bvhtree import BVHTree
import numpy as np

tools = Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
from bake import art, palette, lighting, src

bpy.ops.wm.open_mainfile(filepath=str(tools / "Geometry.blend"))


def pixels(path, data=False):
    image = bpy.data.images.load(str(path), check_existing=True)
    if data:
        image.colorspace_settings.name = "Non-Color"
    else:
        image.scale(256, 256)
    w, h = image.size
    out = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(out)
    return out.reshape(h, w, 4)[:, :, :3]


def sample(tex, uv):
    h, w = tex.shape[:2]
    return tex[int((uv.y % 1) * h), int((uv.x % 1) * w)]


energy = pixels(lighting / "Transport.png", True)
tex = {a: pixels(src / (a + "_Base.jpg")) for a in {p[0] for p in palette.values()}}
faces = []
verts = []
channels = []
for obj in bpy.context.scene.objects:
    data = obj.data
    k = obj.name.split("_")[-1]
    name, tint, metal, rough, normal, emission = palette[k]
    tint = np.power((np.asarray(list(bytes.fromhex(tint))) / 255 + 0.055) / 1.055, 2.4)
    offset = len(verts)
    verts.extend(v.co.copy() for v in data.vertices)
    for f in data.polygons:
        faces.append(tuple(offset + i for i in f.vertices))
        uv = [[layer.data[i].uv.to_3d() for i in f.loop_indices] for layer in data.uv_layers]
        channels.append((uv, tex[name], tint, metal, emission))
tree = BVHTree.FromPolygons(verts, faces, all_triangles=True)


def trace(origin, d):
    pos, n, i, distance = tree.ray_cast(origin, d, 15)
    if pos is None:
        return np.zeros(3)
    uv, color, tint, metal, em = channels[i]
    tri = [verts[v] for v in faces[i]]
    u, v = (geometry.barycentric_transform(pos, *tri, *layer) for layer in uv)
    e = sample(energy, v)
    return np.minimum(1.5, sample(color, u) * tint * (4 * e * e * (1 - metal) + em))


points = []
for h in (0.4, 1.56, 2.1):
    for offset in (-0.36, 0.36):
        for i in range(11):
            points.append((offset, 0.48 + 0.81 * i, h))
        for i in range(7):
            points.append((1.21 + 0.8 * i, 8.36 + offset, h))
dirs = []
count = 768
for i in range(count):
    z = (i + 0.5) * 2 / count - 1
    r = math.sqrt(1 - z * z)
    a = i * math.pi * (3 - math.sqrt(5))
    dirs.append(Vector((r * math.cos(a), r * math.sin(a), z)))
basis = np.asarray([(1, 2 * d.x, 2 * d.z, 2 * d.y) for d in dirs])


def vector(v):
    return {k: round(float(f), 6) for k, f in zip("xyz", v)}


def probe(p):
    light = np.array([trace(Vector(p), d) for d in dirs])
    sh = basis.T @ light / count
    return dict(
        position=vector((p[0], p[2], p[1])),
        dc=vector(sh[0]),
        x=vector(sh[1]),
        y=vector(sh[2]),
        z=vector(sh[3]),
    )


result = [probe(p) for p in points]
(lighting / "Irradiance.json").write_text(json.dumps(dict(samples=result), indent=1))
print("Probes baked", len(result), result[42])
