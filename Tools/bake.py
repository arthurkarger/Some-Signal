"""Optional Blender scene authoring. relight.py bakes from the shipping FBX files."""

import bpy, json, hashlib, math, sys
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from math import pi, cos, sin

tools = Path(__file__).resolve().parent
art = tools.parent / "Assets/Art"
src = art / "Surfaces"
lighting = art / "Lighting"
models = art / "Models"
# Source, sRGB tint, metallic, roughness multiplier, normal strength, emission in linear units.
palette = {
    "Boards": ("Boards", "e1e7eb", 0, 0.89, 0.58, 0),
    "Trim": ("Lime", "e7e3d8", 0, 0.57, 0.31, 0),
    "Stucco": ("Lime", "f5eddc", 0, 0.82, 0.32, 0),
    "Lime": ("Lime", "ccd0c8", 0, 0.75, 0.26, 0),
    "Damask": ("Lime", "c1c9c3", 0, 0.68, 0.22, 0),
    "Walnut": ("Walnut", "efdec9", 0, 0.77, 0.47, 0),
    "Oak": ("Walnut", "a28f7e", 0, 0.8, 0.41, 0),
    "Ink": ("Patina", "2a2520", 0.18, 0.68, 0.2, 0),
    "Brass": ("Alloy", "ffd894", 0.91, 0.85, 0.54, 0),
    "Bronze": ("Alloy", "7e6856", 0.82, 1.12, 0.67, 0),
    "Emerald": ("Lime", "269269", 0.12, 0.23, 0.09, 0.64),
    "Silk": ("Lime", "fff2d1", 0, 0.47, 0.19, 5),
    "Flap": ("Lime", "d8c5a8", 0, 0.89, 0.21, 0),
    "Porcelain": ("Lime", "b2c2bf", 0, 0.25, 0.09, 0),
    "Jade": ("Patina", "537972", 0.1, 0.48, 0.13, 0),
    "Paper": ("Lime", "f7dfbb", 0, 0.93, 0.18, 0),
    "Leaf": ("Patina", "647345", 0, 1, 0.5, 0),
    "Opal": ("Lime", "fff6e1", 0, 0.38, 0.12, 5.5),
    "Prints": ("Prints", "dddddd", 0, 0.22, 0, 0),
    "Night": ("Prints", "8092ac", 0.17, 0.14, 0, 0.28),
    "Dial": ("Dial", "ffe9c0", 0.05, 0.38, 0, 0.22),
    "Clock": ("Clock", "fffaf0", 0, 0.34, 0, 0),
    "Linen": ("Linen", "e3d9c1", 0, 1.05, 0.36, 0),
    "Grille": ("Grille", "e1c393", 0.25, 0.88, 0.84, 0),
}


def grille():
    # High-poly woven speaker cloth: project crossing warp and weft onto one UV tile.
    verts, faces = [], []
    for axis in (0, 1):
        for j in range(-1, 10):
            for k in range(201):
                t = k / 20 - 1
                c = 0.175 * cos((t + j) * pi) * (-1 if axis else 1)
                i = len(verts)
                for l in range(24):
                    a = l * pi / 12
                    p = (t, j + 0.335 * cos(a), c + 0.17 * sin(a))
                    verts.append((p[1], p[0], p[2]) if axis else p)
                    if k:
                        q = (i + l - 24, i + l, i + (l + 1) % 24, i + (l + 1) % 24 - 24)
                        faces.append(q if axis else q[::-1])
    tree = BVHTree.FromPolygons(verts, faces)
    arr = np.empty((256, 256, 4), dtype=np.float32)
    for j in range(256):
        for i in range(256):
            hit, n, idx, d = tree.ray_cast(((i + 0.5) / 32, (j + 0.5) / 32, 2), (0, 0, -1))
            if hit is None:
                arr[j, i] = (0.5, 0.5, 0.22, 0.94)
            else:
                if n.z < 0:
                    n.negate()
                arr[j, i] = (0.5 + 0.5 * n.x, 0.5 + 0.5 * n.y, 0.65 + hit.z * 0.92, 0.73 + 0.12 * n.y)
    arr = np.tile(arr, (2, 8, 1))
    for suffix, data in [
        ("Surface.png", arr),
        (
            "Base.jpg",
            np.dstack(
                [
                    arr[:, :, 2] * 0.49,
                    arr[:, :, 2] * 0.422,
                    arr[:, :, 2] * 0.32,
                    np.ones_like(arr[:, :, 2]),
                ]
            ),
        ),
    ]:
        im = bpy.data.images.new(suffix, width=2048, height=512, alpha=True)
        im.colorspace_settings.name = "Non-Color" if suffix.endswith("png") else "sRGB"
        im.pixels.foreach_set(np.float32(data).ravel())
        im.filepath_raw = str(src / ("Grille_" + suffix))
        im.file_format = "PNG" if suffix.endswith("png") else "JPEG"
        im.save()


def make(name):
    base, tint, metal, rough, norm, em = palette[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    link = mat.node_tree.links.new
    p = nodes.get("Principled BSDF")
    rgb = tuple(((x / 255 + 0.055) / 1.055) ** 2.4 for x in bytes.fromhex(tint)) + (1,)
    tx = nodes.new("ShaderNodeTexImage")
    tx.image = bpy.data.images.load(str(src / (base + "_Base.jpg")), check_existing=True)
    mul = nodes.new("ShaderNodeMixRGB")
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1
    mul.inputs[2].default_value = rgb
    link(tx.outputs[0], mul.inputs[1])
    link(mul.outputs[0], p.inputs["Base Color"])
    p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if em:
        link(mul.outputs[0], p.inputs["Emission Color"])
        p.inputs["Emission Strength"].default_value = em
    if norm:
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(src / (base + "_Surface.png")), check_existing=True)
        tex.image.colorspace_settings.name = "Non-Color"
        tex.image.alpha_mode = "CHANNEL_PACKED"
        normal = nodes.new("ShaderNodeNormalMap")
        normal.inputs[0].default_value = norm
        link(tex.outputs[0], normal.inputs["Color"])
        link(normal.outputs[0], p.inputs["Normal"])
        mult = nodes.new("ShaderNodeMath")
        mult.operation = "MULTIPLY"
        mult.inputs[1].default_value = rough
        link(tex.outputs[1], mult.inputs[0])
        link(mult.outputs[0], p.inputs["Roughness"])
    return mat


def setup():
    bpy.ops.wm.open_mainfile(filepath=str(tools / "Geometry.blend"))
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.max_bounces = 7
    sc.cycles.diffuse_bounces = 5
    sc.cycles.use_denoising = False
    sc.cycles.samples = 8
    sc.world = bpy.data.worlds.new("Evening")
    sc.world.color = (0.004, 0.006, 0.01)
    mats = {k: make(k) for k in palette}
    for o in list(sc.objects):
        k = o.name.split("_")[-1]
        o.data.materials.append(mats[k])
        if k in ("Opal", "Silk"):
            o.visible_shadow = False
    # These preview lamps use the same luminous flux and chromatic adaptation
    # as the offline solver. Only FBX geometry is passed to the radiometry bake.
    from emitters import fixtures, color

    for name, flux, kelvin, position, radius, height in fixtures:
        window = name == "Night"
        bpy.ops.object.light_add(type="AREA" if window else "POINT", location=position)
        obj = bpy.context.object
        obj.name = name
        light = obj.data
        light.energy = flux / 40
        light.color = tuple(color(kelvin))
        if window:
            obj.rotation_euler = (-pi / 2, 0, 0)
            light.shape = "RECTANGLE"
            light.size = 2 * radius
            light.size_y = 2 * height
        else:
            light.shadow_soft_size = radius
    bpy.ops.object.camera_add()
    sc.camera = bpy.context.object
    sc.camera.data.lens = 18.8
    return sc


def render(sc, name, pos, target, w, h, probe=False):
    sc.camera.location = pos
    sc.camera.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x = w
    sc.render.resolution_y = h
    sc.render.resolution_percentage = 100
    sc.render.filepath = str((lighting if probe else tools) / name)
    sc.render.image_settings.file_format = "OPEN_EXR" if probe else "PNG"
    sc.render.image_settings.color_mode = "RGB"
    sc.render.image_settings.color_depth = "16" if probe else "8"
    bpy.ops.render.render(write_still=True)


def preview(sc):
    sc.view_settings.view_transform = "AgX"
    sc.camera.data.lens = 12.32
    render(sc, "Entry.png", (0, 1, 1.64), (0, 6, 1.64), 1080, 498)
    sc.camera.data.lens = 19
    render(sc, "Console.png", (0.41, 5.21, 1.52), (-0.92, 5.98, 1.24), 1152, 648)
    render(sc, "Gallery.png", (-0.26, 8.4, 1.64), (5.48, 8.35, 1.43), 1152, 648)


def export(sc):
    data = {"materials": [], "meshes": []}
    for k, (base, tint, metal, rough, norm, em) in palette.items():
        data["materials"].append(
            dict(name=k, baseMap=base, color=tint, metal=metal, rough=rough, strength=norm, emission=em)
        )
    objs = [o for o in sc.objects if o.type == "MESH"]
    for group in sorted({o.name.split("_")[0] for o in objs}):
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            if o.name.startswith(group + "_"):
                o.select_set(True)
                a, b = np.min(o.bound_box, axis=0), np.max(o.bound_box, axis=0)
                data["meshes"].append(
                    dict(
                        name=o.name,
                        center=((a + b) / 2)[[0, 2, 1]].tolist(),
                        size=(b - a)[[0, 2, 1]].tolist(),
                        triangles=len(o.data.polygons),
                    )
                )
        assert "FINISHED" in bpy.ops.export_scene.fbx(
            filepath=str(models / (group + ".fbx")),
            use_selection=True,
            object_types={"MESH"},
            apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",
            axis_up="Y",
            apply_unit_scale=True,
            bake_anim=False,
            use_mesh_modifiers=False,
            path_mode="STRIP",
        )
    (art / "Interior.json").write_text(json.dumps(data, indent=2))
    bpy.ops.object.select_all(action="DESELECT")


def finish():
    if not (src / "Grille_Surface.png").exists() or "--grille" in sys.argv:
        grille()
    sc = setup()
    export(sc)
    bpy.ops.wm.save_as_mainfile(filepath=str(tools / "Relay.blend"))


def hashes():
    files = [p for p in art.rglob("*") if p.suffix in [".png", ".exr", ".jpg", ".json", ".fbx", ".bytes"]]
    files.extend(
        tools / f
        for f in (
            "interior.py",
            "unwrap.py",
            "bake.py",
            "surfaces.py",
            "transport.cpp",
            "export_transport.py",
            "pack_lighting.py",
            "emitters.py",
            "relight.py",
        )
    )
    (tools / "bake.json").write_text(
        json.dumps(
            {
                str(f.relative_to(tools.parent)): hashlib.sha256(f.read_bytes()).hexdigest()
                for f in sorted(files)
            },
            indent=2,
        )
    )
