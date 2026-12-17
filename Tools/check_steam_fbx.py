"""From the repo root: blender -b --python-exit-code 1 -P Tools/check_steam_fbx.py"""
import bpy
from pathlib import Path
from mathutils import Vector

models = Path(__file__).resolve().parents[1]/'Assets/Art/Models'


def load(relative):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(models/relative), use_image_search=False)


def verify_parts(label, names):
    load('Steam/'+label+'.fbx')
    objects = bpy.context.scene.objects
    assert all(name in objects for name in names)
    count = 0
    for obj in objects:
        mesh = obj.data
        assert mesh.uv_layers and mesh.polygons and not mesh.validate(), obj.name
        count += len(mesh.polygons)
    print(label, count, 'triangles')


verify_parts('Valve', ('Enamel', 'Cross'))
verify_parts('Reflection', ('Face', 'Coat', 'Hair', 'Eye', 'Hands', 'Boots', 'Brass', 'Binding'))
load('Bath/Bath.fbx')
deps = bpy.context.evaluated_depsgraph_get()
wall = bpy.data.objects['Bath_North_Celadon']
verts = [wall.matrix_world @ v.co for v in wall.data.vertices]
# Blender is Z up. A tile must move as a whole, including bevel and sides.
for i in range(4):
    eye = Vector((1.79, 4.98, 1.64))
    center = Vector((1.485+.5*(i % 2)+.125*(i//2), 5.988, 1.084-.12*(i//2)))
    ray = center-eye
    hit, point, _, _, obj, _ = bpy.context.scene.ray_cast(deps, eye, ray.normalized())
    assert hit and obj == wall and (point-center).length < .0001 and ray.length < 1.8
    selected = [abs(q.x-center.x) <= .125 and abs(q.z-center.z) <= .06 and q.y >= 5.98 for q in verts]
    assert sum(selected) == 20
    assert all(len(set(selected[j] for j in p.vertices)) == 1 for p in wall.data.polygons)
    print('Tile', i+1, round(ray.length, 4), 'm, no split faces')

eye = Vector((2.1, 4.71, 1.64))
ray = Vector((2.246, 5.46, 1.135))-eye
hit = bpy.context.scene.ray_cast(deps, eye, ray.normalized(), distance=ray.length-.04)[0]
assert not hit and ray.length < 1.8
print('Valve approach clear', round(ray.length, 4), 'm')
