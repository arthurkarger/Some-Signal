"""Round-trip the shipping FBX files and inspect UV2 transport without Unity or an active GPU."""

import bpy, sys, json
from pathlib import Path
from mathutils import Vector
from math import radians, tan

tools = Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
from bake import make, palette, art, models, lighting, render

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.use_denoising = False
sc.cycles.samples = 12
sc.cycles.max_bounces = 0
sc.view_settings.view_transform = "AgX"
sc.view_settings.exposure = 0.26
spec = json.loads((art / "Interior.json").read_text())
for f in models.glob("*.fbx"):
    bpy.ops.import_scene.fbx(filepath=str(f), use_image_search=False)
assert len(sc.objects) == len(spec["meshes"])
for p in spec["meshes"]:
    o = sc.objects[p["name"]]
    me = o.data
    assert len(me.polygons) == p["triangles"]
    assert len(me.uv_layers) == 2 and me.uv_layers[1].name == "Lightmap"
    assert all(-0.0001 <= c <= 1.0001 for l in me.uv_layers[1].data for c in l.uv)
    assert all(poly.area > 0 for poly in me.polygons), o.name
    world = [o.matrix_world @ Vector(c) for c in o.bound_box]
    center = sum(world, Vector()) / 8
    assert (Vector((center.x, center.z, center.y)) - Vector(p["center"])).length < 0.001, o.name
    me.calc_tangents(uvmap="Surface")
    me.uv_layers.active_index = 0
    me.uv_layers[0].active_render = True
    me.materials.clear()
print(
    "Round-trip verified:",
    len(sc.objects),
    "pieces",
    sum(len(o.data.polygons) for o in sc.objects),
    "triangles",
)
if "--preview" not in sys.argv:
    sys.exit(0)
# Decode all six irradiance bases in scene-linear space. This Blender
# inspection omits the player camera response and approximates specular IBL.
import numpy as np


def map_data(name):
    image = bpy.data.images.load(str(lighting / (name + ".png")))
    image.colorspace_settings.name = "Non-Color"
    image.alpha_mode = "CHANNEL_PACKED"
    buf = np.empty(image.size[0] * image.size[1] * 4, np.float32)
    image.pixels.foreach_get(buf)
    out = buf.reshape(image.size[1], image.size[0], 4)
    bpy.data.images.remove(image)
    return out


sources = json.loads((lighting / "Irradiance.json").read_text())["sources"]
rgb = np.array([[s["color"][k] for k in "xyz"] for s in sources], dtype=np.float32)
field = map_data("Transport")
extra = map_data("Secondary")
gi = map_data("Combined")[:, :, :3]
for start in range(0, 4096, 128):
    portion = field[start : start + 128]
    rows = slice(start // 2, start // 2 + 64)
    sky = (np.exp2(extra[rows, :, :2] * 10) - 1) @ rgb[4:] / 32 + 2 * gi[rows] ** 2
    lit = (np.exp2(portion * 10) - 1) @ rgb[:4] / 32 + sky.repeat(2, axis=0).repeat(2, axis=1)
    portion[:, :, :3] = np.sqrt(lit / 4)
    portion[:, :, 3] = 1
tex = bpy.data.images.new("Preview irradiance", width=4096, height=4096, alpha=False, float_buffer=True)
tex.colorspace_settings.name = "Non-Color"
tex.pixels.foreach_set(field.ravel())
del field, extra, gi
shared = {}


def panorama(name, k):
    rough = palette[k][3]
    width = 32 if rough > 0.8 else 128 if rough > 0.48 else 256
    label = name + str(width)
    if label not in bpy.data.images:
        image = bpy.data.images.load(str(lighting / (name + ".exr")), check_existing=False)
        image.name = label
        image.scale(width, width // 2)
    return bpy.data.images[label]


for k, (_, _, metal, rough, norm, em) in palette.items():
    mat = make(k)
    shared[k] = mat
    nodes = mat.node_tree.nodes
    link = mat.node_tree.links.new
    p = nodes["Principled BSDF"]
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Lightmap"
    light = nodes.new("ShaderNodeTexImage")
    light.image = tex
    link(uv.outputs[0], light.inputs[0])

    def mul(a, b):
        m = nodes.new("ShaderNodeMixRGB")
        m.blend_type = "MULTIPLY"
        m.inputs[0].default_value = 1
        link(a, m.inputs[1])
        link(b, m.inputs[2])
        return m.outputs[0]

    lm = mul(light.outputs[0], light.outputs[0])
    c = nodes.new("ShaderNodeVectorMath")
    c.operation = "MULTIPLY_ADD"
    link(lm, c.inputs[0])
    c.inputs[1].default_value = (4 * (1 - metal),) * 3
    c.inputs[2].default_value = (em, em, em)
    albedo = p.inputs["Base Color"].links[0].from_socket
    emission = nodes.new("ShaderNodeEmission")
    link(mul(albedo, c.outputs[0]), emission.inputs[0])
    geo = nodes.new("ShaderNodeNewGeometry")
    refl = nodes.new("ShaderNodeVectorMath")
    refl.operation = "REFLECT"
    negate = nodes.new("ShaderNodeVectorMath")
    negate.operation = "SCALE"
    negate.inputs[3].default_value = -1
    link(geo.outputs["Incoming"], negate.inputs[0])
    link(negate.outputs[0], refl.inputs[0])
    link(p.inputs["Normal"].links[0].from_socket if norm else geo.outputs["Normal"], refl.inputs[1])
    env = nodes.new("ShaderNodeTexEnvironment")
    env.image = panorama("Entry", k)
    link(refl.outputs[0], env.inputs[0])
    specular = nodes.new("ShaderNodeEmission")
    link(env.outputs[0], specular.inputs[0])
    specular.inputs[1].default_value = 0.04 / (1 + 3 * rough * rough) + metal * 0.14
    comb = nodes.new("ShaderNodeAddShader")
    link(emission.outputs[0], comb.inputs[0])
    link(specular.outputs[0], comb.inputs[1])
    link(comb.outputs[0], nodes["Material Output"].inputs[0])
for o in sc.objects:
    o.data.materials.append(shared[o.name.split("_")[-1]])
bpy.ops.object.camera_add()
sc.camera = bpy.context.object
sc.camera.data.lens = 17.5
for i, (name, origin, target) in enumerate(
    [
        ("Entry", (0, 1, 1.64), (0, 6, 1.64)),
        ("Console", (0.26, 5.44, 1.43), (-0.94, 6, 1.24)),
        ("Gallery", (-0.26, 8.4, 1.64), (5.48, 8.35, 1.43)),
        ("Door", (-0.51, 4.21, 1.48), (0.96, 4.7, 1.19)),
    ]
):
    if i >= 1:
        for k, mat in shared.items():
            env = next(n for n in mat.node_tree.nodes if n.type == "TEX_ENVIRONMENT")
            env.image = panorama(["Entry", "Bend", "Gallery", "Entry"][i], k)
    sc.camera.data.lens = 36 * 9 / 16 / (2 * tan(radians(29.5))) if i == 0 else 17.5
    render(sc, name + ".png", origin, target, 1440, 810)
