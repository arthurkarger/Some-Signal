"""Blender round-trip checks. The rig is only required for the optional authoring file."""

import sys
from pathlib import Path
import bpy
import math
import numpy as np
from mathutils import Matrix, Vector

root = Path(__file__).resolve().parents[2]


def positions(o):
    return np.array([o.matrix_world @ v.co for v in o.data.vertices])


def check(kind):
    mesh = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    assert set(mesh) == {
        "Face",
        "Eye",
        "Coat",
        "Hair",
        "Hands",
        "Boots",
        "Brass",
        "Binding",
    }, set(mesh)
    n = 0
    for o in mesh.values():
        assert o.data.uv_layers and not o.data.validate(), o.name
        assert np.isfinite(positions(o)).all()
        uv = np.array([loop.uv for loop in o.data.uv_layers[0].data])
        assert np.isfinite(uv).all() and uv.min() >= -0.002 and uv.max() <= 1.003, (
            o.name,
            uv.min(),
            uv.max(),
        )
        n += sum(len(f.vertices) - 2 for f in o.data.polygons)
    eyes = positions(mesh["Eye"])
    assert abs(eyes[:, 2].mean() - 1.675) < 0.006 and eyes[:, 1].mean() < -0.11
    assert 1.782 < positions(mesh["Hair"])[:, 2].max() < 1.86
    boots = positions(mesh["Boots"])
    assert abs(boots[:, 2].min()) < 0.001 and boots[:, 2].max() < 0.26
    assert positions(mesh["Hands"])[:, 2].min() > 0.70
    print(kind, n, "triangles, eyes", eyes.mean(0), "m")
    if kind == "FBX":
        assert n < 70000
        neck = Vector((0, -0.06, 1.617))
        anchor = Vector((0, -0.132, 1.675))
        # Both eyes must stay aligned with the camera throughout the pitch range.
        for pitch in range(-17, 16):
            rot = Matrix.Rotation(math.radians(pitch), 3, "X")
            center = rot @ (Vector(eyes.mean(0)) - neck) + neck
            shift = rot @ (anchor - neck) + neck
            assert (center - shift).length < 0.01
        return
    rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    assert len(rig.data.bones) == 54
    for o in mesh.values():
        assert any(m.type == "ARMATURE" and m.object == rig for m in o.modifiers)
        assert all(
            abs(sum(g.weight for g in v.groups) - 1) < 0.001 for v in o.data.vertices
        ), o.name
    for name, part in [
        ("Head", "Eye"),
        ("LeftLowerArm", "Hands"),
        ("RightLowerLeg", "Boots"),
        ("RightIndexProximal", "Hands"),
    ]:
        q = rig.pose.bones[name]
        q.rotation_mode = "XYZ"
        q.rotation_euler.x = 0.22
        bpy.context.view_layer.update()
        o = mesh[part]
        moved = positions(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        assert np.linalg.norm(moved - positions(o), axis=1).max() > 0.002, name
        q.rotation_euler.x = 0
    print("Pose, hierarchy and weights OK")


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(
    filepath=str(root / "Assets/Art/Models/Steam/Reflection.fbx"),
    use_image_search=False,
)
check("FBX")
if "--rig" in sys.argv:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(
        disable_bone_shape=True, filepath=str(root / "Some_Signal_Protagonista.glb")
    )
    check("GLB")
