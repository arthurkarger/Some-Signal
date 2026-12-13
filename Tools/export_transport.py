"""Read only the shipping FBX assets, including their original UV2 and vertex positions."""

from pathlib import Path
from mathutils import Vector
import sys, bpy, json, numpy as np

tools = Path(__file__).resolve().parent
art = tools.parent / "Assets/Art"
bpy.ops.wm.read_factory_settings(use_empty=True)
for path in sorted((art / "Models").glob("*.fbx")):
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False)
spec = json.loads((art / "Interior.json").read_text())
mats = {v["name"]: v for v in spec["materials"]}
out = Path(sys.argv[-1])
tex = []
for mat in mats.values():
    im = bpy.data.images.load(str(art / "Surfaces" / (mat["baseMap"] + "_Base.jpg")))
    im.scale(512, 512)
    data = np.empty(512 * 512 * 4, np.float32)
    im.pixels.foreach_get(data)
    tint = np.power((np.array(list(bytes.fromhex(mat["color"]))) / 255 + 0.055) / 1.055, 2.4)
    tex.append(data.reshape(-1, 4)[:, :3] * tint)
    bpy.data.images.remove(im)
np.float32(tex).tofile(out / "albedo.bin")
faces = []
for o in sorted(bpy.context.scene.objects, key=lambda obj: obj.name):
    m = o.data
    k = o.name.split("_")[-1]
    mid = list(mats).index(k)
    light = -1
    if k in ("Opal", "Silk", "Night", "Emerald", "Dial"):
        light = {"Entry": 0, "Desk": 1, "End": 2, "Pendant": 3, "Reading": 4}.get(
            o.name.split("_")[1], 5 if k == "Night" else 4
        )
    for f in m.polygons:
        assert len(f.vertices) == 3
        values = [
            mid,
            mats[k]["metal"],
            light,
            int(k in ("Opal", "Silk")),
            int(k in ("Linen", "Leaf")),
            int(k == "Emerald"),
            int(k == "Dial"),
        ]
        for j in f.loop_indices:
            pt = o.matrix_world @ m.vertices[m.loops[j].vertex_index].co
            values.extend((*pt, *m.uv_layers[0].data[j].uv, *m.uv_layers[1].data[j].uv))
        faces.append(values)
assert len(faces) == sum(m["triangles"] for m in spec["meshes"])
np.float32(faces).tofile(out / "mesh.bin")
print(len(faces), "triangles extracted from shipping FBX")
