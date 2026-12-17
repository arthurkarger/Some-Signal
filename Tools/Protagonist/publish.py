"""Articulated glTF for authoring and a rigid, reduced mesh for the mirror."""

import bpy as b
import numpy as np
from anatomy import D, OUT, ROOT, joint
from mathutils import Vector


def merge(dst, *names):
    b.ops.object.select_all(action="DESELECT")
    active = b.context.view_layer.objects.active = b.data.objects[dst]
    for key in (dst,) + names:
        b.data.objects[key].select_set(True)
    b.ops.object.join()
    assert len(active.data.materials) == 1


def rig(scene, relax):
    def marker(name):
        return relax(np.array([joint(name)]))[0]

    arm = b.data.armatures.new("Signal")
    obj = b.data.objects.new("Protagonist", arm)
    scene.collection.objects.link(obj)
    b.context.view_layer.objects.active = obj
    obj.select_set(True)
    b.ops.object.mode_set(mode="EDIT")

    def bone(name, a, z, parent=None):
        q = arm.edit_bones.new(name)
        q.head = a
        q.tail = z
        if parent:
            q.parent = arm.edit_bones[parent]
        return name

    bone("Hips", marker("pelvis"), marker("spine-4"))
    bone("Spine", marker("spine-4"), marker("spine-2"), "Hips")
    bone("Chest", marker("spine-2"), marker("spine-1"), "Spine")
    bone("UpperChest", marker("spine-1"), (0, -0.016, 1.484), "Chest")
    bone("Neck", (0, -0.016, 1.484), marker("head"), "UpperChest")
    bone("Head", marker("head"), marker("head-2"), "Neck")
    for side, prefix in [("l-", "Left"), ("r-", "Right")]:

        def j(n):
            return marker(side + n)

        bone(prefix + "Eye", j("eye"), j("eye-target"), "Head")
        a = bone(prefix + "Shoulder", j("clavicle"), j("shoulder"), "UpperChest")
        a = bone(prefix + "UpperArm", j("shoulder"), j("elbow"), a)
        a = bone(prefix + "LowerArm", j("elbow"), j("hand"), a)
        a = bone(prefix + "Hand", j("hand"), j("finger-3-1"), a)
        for i, finger in enumerate(["Thumb", "Index", "Middle", "Ring", "Little"], 1):
            parent = a
            for k, seg in enumerate(["Proximal", "Intermediate", "Distal"], 1):
                parent = bone(
                    prefix + finger + seg,
                    j(f"finger-{i}-{k}"),
                    j(f"finger-{i}-{k+1}"),
                    parent,
                )
        a = bone(prefix + "UpperLeg", j("upper-leg"), j("knee"), "Hips")
        a = bone(prefix + "LowerLeg", j("knee"), j("ankle"), a)
        a = bone(prefix + "Foot", j("ankle"), j("foot-1"), a)
        bone(prefix + "Toes", j("foot-1"), j("foot-2"), a)
    b.ops.object.mode_set(mode="OBJECT")
    names = [q.name for q in arm.bones]

    def smooth(x, a, z):
        t = np.clip((x - a) / (z - a), 0, 1)
        return t * t * (3 - 2 * t)

    for o in [m for m in scene.objects if m.type == "MESH"]:
        p = np.array([tuple(q.co) for q in o.data.vertices])
        x, y, z = p.T
        weights = {}

        def w(key, a):
            weights[key] = np.broadcast_to(a, len(z))

        def body(amount):
            levels = [
                1,
                smooth(z, 1.012, 1.12),
                smooth(z, 1.127, 1.25),
                smooth(z, 1.28, 1.42),
                0,
            ]
            for i, name in enumerate(["Hips", "Spine", "Chest", "UpperChest"]):
                w(name, (levels[i] - levels[i + 1]) * amount)

        if o.name == "Face":
            k = smooth(z, 1.505, 1.589)
            w("Neck", 1 - k)
            w("Head", k)
        if o.name == "Hair":
            w("Head", 1)
        if o.name in ("Binding", "Brass"):
            body(1)
        if o.name == "Coat":
            sleeve = smooth(abs(x), 0.183, 0.232) * smooth(z, 0.86, 0.92)
            legs = (1 - sleeve) * (1 - smooth(z, 0.882, 0.99))
            body(1 - sleeve - legs)
        for side, prefix in [(x > 0, "Left"), (x <= 0, "Right")]:
            if o.name == "Eye":
                w(prefix + "Eye", side.astype(float))
            if o.name == "Coat":
                low = smooth(z, 1.26, 1.13)
                shoulder = smooth(z, 1.37, 1.492)
                w(prefix + "Shoulder", side * sleeve * shoulder)
                w(prefix + "UpperArm", side * sleeve * (1 - low - shoulder))
                w(prefix + "LowerArm", side * sleeve * low)
                k = smooth(z, 0.44, 0.623)
                w(prefix + "UpperLeg", k * side * legs)
                w(prefix + "LowerLeg", (1 - k) * side * legs)
            if o.name == "Boots":
                toes = smooth(y, -0.111, -0.189)
                ankle = smooth(z, 0.103, 0.21)
                w(prefix + "Toes", side * toes * (1 - ankle))
                w(prefix + "Foot", side * (1 - toes) * (1 - ankle))
                w(prefix + "LowerLeg", side * ankle)
            if o.name == "Hands":
                for q in arm.bones:
                    if q.name.startswith(prefix) and (
                        q.name.endswith(("Proximal", "Intermediate", "Distal"))
                        or q.name == prefix + "Hand"
                    ):
                        start = np.array(q.head_local)
                        axis = np.array(q.tail_local) - start
                        t = np.clip((p - start) @ axis / (axis @ axis), 0, 1)
                        dist = np.linalg.norm(p - start - t[:, None] * axis, axis=1)
                        w(q.name, side / ((0.006 + dist) ** 5))
        values = np.stack(list(weights.values()), axis=1).astype(float)
        keys = list(weights)
        indices = np.argsort(values, axis=1)[:, -4:]
        values = np.take_along_axis(values, indices, axis=1)
        assert np.all(values.sum(1) > 0)
        values /= values.sum(1)[:, None]
        groups = [o.vertex_groups.new(name=key) for key in keys]
        for i, ids in enumerate(indices):
            for j, k in enumerate(ids):
                if values[i, j] > 0:
                    groups[k].add([i], float(values[i, j]), "REPLACE")
        o.parent = obj
        o.modifiers.new("Skin", "ARMATURE").object = obj
    print("Skeleton:", len(names))
    return obj


def export(scene, relax):
    merge("Hair", "Loose", "Lids", "Brows")
    # Provide nondegenerate circular UV caps on snaps and pen. Blender's
    # tangent exporter also requires triangles or quads on every mesh.
    for key in ("Binding", "Brass"):
        o = b.data.objects[key]
        for poly in o.data.polygons:
            if len(poly.vertices) <= 4:
                continue
            for i, k in enumerate(poly.loop_indices):
                a = i * np.pi * 2 / len(poly.vertices)
                o.data.uv_layers.active.data[k].uv = (
                    0.5 + 0.47 * np.cos(a),
                    0.5 + 0.47 * np.sin(a),
                )
        b.context.view_layer.objects.active = o
        m = o.modifiers.new("Cap triangles", "TRIANGULATE")
        m.min_vertices = 5
        b.ops.object.modifier_apply(modifier=m.name)
    arm = rig(scene, relax)
    b.ops.export_scene.gltf(
        filepath=str(ROOT / "Some_Signal_Protagonista.glb"),
        export_format="GLB",
        export_tangents=True,
        export_skins=True,
        export_animations=False,
        export_yup=True,
        export_image_format="AUTO",
    )
    # Blender 4.3 exports hashed transparencies as BLEND. Store the same
    # cutout threshold as the Unity shader to avoid glTF draw-order artifacts.
    import json, struct

    path = ROOT / "Some_Signal_Protagonista.glb"
    buf = path.read_bytes()
    count = struct.unpack_from("<I", buf, 12)[0]
    meta = json.loads(buf[20 : 20 + count])
    # glTF applies skin matrices in world space. Expose the mesh nodes as
    # siblings of the identity armature to avoid ignored parent transforms.
    roots = meta["scenes"][0]["nodes"]
    parent = meta["nodes"][roots[0]]
    assert not set(parent).intersection({"translation", "rotation", "scale", "matrix"})
    for node in list(parent["children"]):
        if "skin" in meta["nodes"][node]:
            parent["children"].remove(node)
            roots.append(node)
    groom = next(m for m in meta["materials"] if m["name"] == "Groom")
    groom.update(alphaMode="MASK", alphaCutoff=0.34, doubleSided=True)
    meta["asset"][
        "copyright"
    ] = "Some Signal. Derived in part from MakeHuman CC0 assets and jartur69 CC0 skin."
    data = json.dumps(meta, separators=(",", ":")).encode()
    data += b" " * (-len(data) % 4)
    path.write_bytes(
        struct.pack(
            "<4sIII4s", b"glTF", 2, len(buf) - count + len(data), len(data), b"JSON"
        )
        + data
        + buf[20 + count :]
    )
    # No per-frame skinning in the small mirror. Reparent the rigid head at scene generation.
    for o in list(scene.objects):
        if o.type != "MESH":
            continue
        o.parent = None
        o.modifiers.clear()
        o.vertex_groups.clear()
        o.data.materials.clear()
        if o.name in ("Face", "Eye", "Coat"):
            b.context.view_layer.objects.active = o
            mod = o.modifiers.new("Mirror budget", "DECIMATE")
            mod.ratio = {"Face": 0.63, "Eye": 0.38, "Coat": 0.59}[o.name]
            b.ops.object.modifier_apply(modifier=mod.name)
        print(o.name, sum(len(f.vertices) - 2 for f in o.data.polygons))
    b.data.objects.remove(arm, do_unlink=True)
    fbx = ROOT / "Assets/Art/Models/Steam/Reflection.fbx"
    b.ops.export_scene.fbx(
        filepath=str(fbx),
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_anim=False,
        use_triangles=True,
    )
