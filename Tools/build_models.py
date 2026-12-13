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
    print("Verified offline Blender bake")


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
else:
    verify()
