"""Build the posed reflection and a separate, fully skinned glTF from one source."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import bpy as b, bmesh
from mathutils import Vector, Matrix, Quaternion
from math import radians, pi, sin, cos
from anatomy import *

b.ops.wm.read_factory_settings(use_empty=True)
scene = b.context.scene
rng = np.random.default_rng(471)


def material(name, rough=0.54, metal=0, base=None):
    mat = b.data.materials.new(name)
    mat.use_nodes = True
    t = mat.node_tree
    p = t.nodes.get("Principled BSDF")

    def link(node, out, target, key):
        t.links.new(node.outputs[out], target.inputs[key])

    def texture(file, data=False):
        tex = t.nodes.new("ShaderNodeTexImage")
        tex.image = b.data.images.load(str(file))
        if data:
            tex.image.colorspace_settings.name = "Non-Color"
        return tex

    p.inputs["Roughness"].default_value = rough
    p.inputs["Metallic"].default_value = metal
    if base:
        p.inputs["Base Color"].default_value = (*base, 1)
        return mat
    img = texture(OUT / (name + "_Base.jpg" if name != "Groom" else "Groom.png"))
    link(img, "Color", p, "Base Color")
    if name == "Groom":
        link(img, "Alpha", p, "Alpha")
        mat.blend_method = "CLIP"
        mat.alpha_threshold = 0.34
        mat.use_backface_culling = False
    if name in ["Canvas", "Skin"]:
        n = t.nodes.new("ShaderNodeNormalMap")
        link(texture(D / (name + "_N.png"), True), "Color", n, "Color")
        link(n, "Normal", p, "Normal")
        sep = t.nodes.new("ShaderNodeSeparateColor")
        link(texture(D / (name + "_ORM.png"), True), "Color", sep, "Color")
        link(sep, "Green", p, "Roughness")
        link(sep, "Blue", p, "Metallic")
    if name == "Skin":
        p.inputs["Subsurface Weight"].default_value = 0.063
        p.inputs["Subsurface Scale"].default_value = 0.0025
    return mat


skinMat = material("Skin")
canvas = material("Canvas")
groom = material("Groom", 0.695)
eye = material("Eye", 0.205)
boot = material("Boot", 0.51)
brass = material("Brass", 0.39, 0.78, (0.285, 0.159, 0.064))
welt = material("Binding", 0.76, 0, (0.030, 0.023, 0.016))


def mesh(name, verts, tex, faces, mat, level=0):
    ids = sorted(set(i for f in faces for i, j in f))
    lookup = {p: i for i, p in enumerate(ids)}
    data = b.data.meshes.new(name)
    data.from_pydata(
        [verts[i] for i in ids], [], [[lookup[i] for i, j in f] for f in faces]
    )
    data.update()
    layer = data.uv_layers.new(name="UV")
    layer.data.foreach_set(
        "uv", np.array([tex[j] for f in faces for _, j in f], dtype="f").flatten()
    )
    o = b.data.objects.new(name, data)
    scene.collection.objects.link(o)
    data.materials.append(mat)
    for p in data.polygons:
        p.use_smooth = True
    if level:
        b.context.view_layer.objects.active = o
        mod = o.modifiers.new("Subdivision", "SUBSURF")
        mod.levels = level
        mod.uv_smooth = "PRESERVE_BOUNDARIES"
        b.ops.object.modifier_apply(modifier=mod.name)
    return o


def ease(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(q):
    return q / np.linalg.norm(q)


def align(a, b):
    return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())


def palm(x, y):
    x = unit(x)
    z = unit(np.cross(x, y))
    return np.array([x, np.cross(z, x), z]).T


# Lower the upper arm and pronate each wrist without scaling the phalanges.
A, B, C, F = [joint("l-" + s) for s in ("shoulder", "elbow", "hand", "finger-3-4")]
P = align(B - A, (0.078, 0.031, -0.241))
E = A + P @ (B - A)
Q = align(C - B, (0.031, -0.097, -0.24))
W = E + Q @ (C - B)
R = (
    palm(np.array([-0.018, -0.045, -0.19]), np.array([0.019, 0.098, -0.014]))
    @ palm(F - C, joint("l-finger-5-1") - joint("l-finger-2-1")).T
)


def relax(a):
    a = a.copy()
    s = np.where(a[:, 0] < 0, -1.0, 1.0)
    a[:, 0] *= s
    x, y, z = a.T

    def blend(first, second, w):
        return first + (second - first) * w[:, None]

    bend = (a - B) @ unit(C - A)
    wrist = (a - C) @ unit(F - B)
    p = blend((a - A) @ P.T + A, (a - B) @ Q.T + E, ease(bend, -0.074, 0.076))
    p = blend(p, (a - C) @ R.T + W, ease(wrist, -0.046, 0.043))
    p = blend(
        a,
        p,
        ease(x, 0.15, 0.269) * np.maximum(ease(z, 0.973, 1.123), ease(x, 0.27, 0.39)),
    )
    p[:, 0] -= 0.048 * ease(z, 1.015, 0.064)
    p[:, 0] *= s
    p[:, 2] += 0.015
    return p


def profile(a):
    # A slightly deviated bridge and an asymmetrical, tense brow.
    a = a.copy()
    x, y, z = a.T
    nose = np.exp(-(((z - 1.627) / 0.031) ** 2) - (x / 0.012) ** 2) * ease(
        y, -0.125, -0.151
    )
    a[:, 0] += 0.0019 * nose
    a[:, 2] += (
        (0.0008 * np.sign(x) - 0.0029 * np.exp(-(((abs(x) - 0.017) / 0.021) ** 2)))
        * np.exp(-(((z - 1.677) / 0.011) ** 2))
        * ease(y, -0.095, -0.127)
    )
    return a


pos, st, f = skin()
head = [q for q in f if abs(v[q[0][0], 0]) < 0.3]
hands = [q for q in f if abs(v[q[0][0], 0]) >= 0.3]
face = mesh("Face", relax(profile(v)), st, head, skinMat, 1)
mesh("Hands", relax(v), st, hands, skinMat)
a, t, f = fit("eyes/high-poly")
mesh(
    "Eye",
    relax(a),
    t,
    [q for q in f if t[q[0][1], 1] > 0.123 or t[q[0][1], 0] < 0.878],
    eye,
    1,
)
a, t, f = fit("eyebrows/eyebrow009")
a[:, 1] -= 0.0007
a[:, 2] += 0.002
mesh("Brows", relax(profile(a)), t * 0.25, f, groom)
a, t, f = fit("hair/short01")
k = ease(a[:, 2], 1.658, 1.773)
a[:, 2] += 0.003 * k + 0.003 * k * np.sin(a[:, 0] * 113 + a[:, 1] * 35)
a[:, 0] += k * 0.005
a[:, 1] -= k * 0.003
mesh("Hair", relax(a), t * 0.75 + [0, 0.25], f, groom, 1)
a, t, f = fit("clothes/male_casualsuit05")
x, y, z = a.T
# Compress the padding around the abdomen. Crumple the elbows and the knees.
arm = ease(abs(x), 0.21, 0.33)
a[:, 1] += (
    (0.0045 * np.sin(x * 34 + z * 55) + 0.003 * np.sin(z * 97 - y * 18))
    * (1 - arm)
    * ease(z, 1.52, 1.36)
)
a[:, 1] *= 1 - 0.081 * ease(z, 0.91, 1.18) * (1 - arm)
a[:, 1] += 0.008 * np.sin(z * 119 + x * 33) * np.exp(-(((z - 0.52) / 0.121) ** 2))
a[:, 0] += 0.006 * np.sin(z * 124 + y * 47) * np.exp(-(((abs(x) - 0.363) / 0.10) ** 2))
coat = mesh("Coat", relax(a), t, f, canvas, 1)
a, t, f = fit("clothes/shoes03")
mesh("Boots", relax(a), t, f, boot)
b.context.view_layer.update()
print("Wrist", W, "Elbow", E)
from details import locks, hardware, lashes

lashes(mesh, groom, face)
locks(mesh, groom, rng)
hardware(mesh, coat, brass, welt)
from studio import studio

if "--" in sys.argv:
    mode = sys.argv[sys.argv.index("--") + 1]
    if mode == "export":
        from publish import export

        export(scene, relax)
    else:
        studio(scene, D, mode, int(sys.argv[-1]))
