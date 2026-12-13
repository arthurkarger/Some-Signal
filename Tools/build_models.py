"""CI consumes a matched set of meshes, UVs, lightmaps and probes. Use -- --author to regenerate."""

import bpy, sys, os, json, hashlib, subprocess, tempfile
from pathlib import Path
from mathutils import Vector
import numpy as np

tools = Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
art = tools.parent / "Assets/Art"
models = art / "Models"
lighting = art / "Lighting"
src = art / "Surfaces"
manifest = tools / "bake.json"


def digest(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()


def verify():
    for name, h in json.loads(manifest.read_text()).items():
        assert digest(tools.parent / name) == h, "Bake out of sync: " + name
    data = json.loads((art / "Interior.json").read_text())
    finishes = {finish["name"]: finish for finish in data["materials"]}
    assert {piece["name"].split("_")[-1] for piece in data["meshes"]} == set(finishes)
    for finish in finishes.values():
        stem = finish["baseMap"]
        assert (src / (stem + "_Base.jpg")).is_file(), stem
        if finish["strength"]:
            assert (src / (stem + "_Surface.png")).is_file(), stem
    # A stale or colour-managed direction map can invert highlights even when
    # the FBX itself imports successfully. Check the linear and contact channels.
    image = bpy.data.images.load(str(lighting / "Direction.png"))
    image.colorspace_settings.name = "Non-Color"
    image.alpha_mode = "CHANNEL_PACKED"
    assert tuple(image.size) == (2048, 2048)
    field = np.empty(2048 * 2048 * 4, dtype=np.float32)
    image.pixels.foreach_get(field)
    rgba = field.reshape(-1, 4)
    assert np.isfinite(rgba).all() and np.ptp(rgba[:, 3]) > 0.5
    assert np.max(np.linalg.norm(2 * rgba[:, :3] - 1, axis=1)) < 1.02
    probes = json.loads((lighting / "Irradiance.json").read_text())["samples"]
    assert len(probes) == 192
    for name in ["Entry", "Bend", "Gallery"]:
        assert (lighting / (name + ".bytes")).stat().st_size == 4893364
    for sample in probes:
        assert sample["validity"] > 0.9 and len(sample["basis"]) == 6
        assert all(np.isfinite(sample[k][a]) for k in ("position", "dc", "x", "y", "z") for a in "xyz")
        assert min(sample["dc"].values()) > 0
    print("Verified offline Blender bake", len(finishes), "finishes", len(probes), "probes")


def generate():
    import interior

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    objs = interior.build()
    print("Geometry", len(objs), sum(len(o.data.polygons) for o in objs), flush=True)
    V, F = [], []
    for o in objs:
        d = o.data
        assert not d.validate(), o.name
        F.extend([[i + len(V) for i in p.vertices] for p in d.polygons])
        V.extend(tuple(v.co) for v in d.vertices)
    with tempfile.TemporaryDirectory() as temp:
        a, b = temp + "/mesh.npz", temp + "/uv.npy"
        np.savez(a, v=np.float32(V), f=np.uint32(F))
        subprocess.run([os.getenv("ATLAS_PYTHON", "python3"), str(tools / "unwrap.py"), a, b], check=True)
        uv = np.load(b)
    idx = 0
    for o in objs:
        d = o.data
        layer = d.uv_layers.new(name="Lightmap")
        end = idx + len(d.loops)
        layer.data.foreach_set("uv", uv[idx:end].ravel())
        d.uv_layers.active_index = 0
        d.uv_layers[0].active_render = True
        idx = end
    bpy.ops.wm.save_as_mainfile(filepath=str(tools / "Geometry.blend"))
    print("Geometry ready", flush=True)


if "--author" in sys.argv:
    generate()
elif "--finish" in sys.argv:
    import bake

    bake.finish()
    subprocess.run([os.getenv("ATLAS_PYTHON", "python3"), str(tools / "relight.py")], check=True)
else:
    verify()
