"""blender -b --python-exit-code 1 -P Tools/check_nursery.py
Round trip both halves of the entrance, including a capsule-width route."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector
art=Path(__file__).resolve().parents[1]/'Assets/Art'
bpy.ops.wm.read_factory_settings(use_empty=True)
objects=bpy.context.scene.objects
bpy.ops.import_scene.fbx(filepath=str(art/'Models/Nursery/Nursery.fbx'),use_image_search=False)
catalog=json.loads((art/'Nursery.json').read_text())
finishes={f['name'] for f in catalog['materials']}
assert sum(len(o.data.polygons) for o in objects)==catalog['triangles']
assert len([o for o in objects if '_Spindle' in o.name])==34
for m in catalog['materials']:
    base=art/'Surfaces'/m['baseMap']
    assert Path(str(base)+'_Base.jpg').is_file()
    if m['strength']:assert Path(str(base)+'_Surface.png').is_file(),m['name']
for obj in objects:
    d=obj.data
    assert len(d.uv_layers)==2 and d.uv_layers[1].name=='Lightmap'
    assert all(-.00001<=a<=1.00001 for l in d.uv_layers[1].data for a in l.uv)
    assert obj.name.split('_')[-1] in finishes and len(d.materials)==1
    d.calc_tangents(uvmap='Surface')
    center=sum((obj.matrix_world@Vector(c) for c in obj.bound_box),Vector())/8
    assert abs(center.x)<3.5 and -6.51<center.y<.14 and -.3<center.z<3.19,obj.name
for part in ('Cot_Maple','Cot_Cotton','Mobile_Maple','Bear_Teddy','Cub_Teddy','Small_Teddy',
             'Rocker_Walnut','Window_Linen','Shelves_Maple','Chest_Milk','Changing_Cotton',
             'Rug_Pile','Shell_Wallpaper','Framed_Prints','Leaf_Walnut'):
    assert objects.get('Nursery_'+part),part
assert len(json.loads((art/'Lighting/NurseryProbes.json').read_text())['samples'])>=30
for name,size in [('Nursery.png',(2048,2048)),('Nursery.exr',(768,384))]:
    assert tuple(bpy.data.images.load(str(art/'Lighting'/name)).size)==size
print('Room',len(objects),catalog['triangles'])
bpy.ops.import_scene.fbx(filepath=str(art/'Models/Door.fbx'),use_image_search=False)
moving=[]
seal=spindle=0
for o in objects:
    if o.name.startswith('Nursery_Leaf_'):
        moving.extend(o.matrix_world@v.co for v in o.data.vertices)
    if not o.name.startswith('Door_In_'):continue
    mat=o.name.split('_')[-1]
    for tri in o.data.polygons:
        pts=[o.matrix_world@o.data.vertices[i].co for i in tri.vertices]
        x,z,y=sum(pts,Vector())/3
        if mat=='Ink' and z<0:seal+=1;continue
        if mat=='Brass' and z>.059 and x<-.34:spindle+=1
        if (mat in ('Walnut','Ink') or (mat=='Brass' and x<.34) or
            (mat=='Bronze' and abs(x)<.42) or (mat=='Oak' and .03<y<2.09 and abs(x)<.40)):
            moving.extend(pts)
assert seal==2 and spindle>60 and len(moving)>1000
for angle in range(95):
    c=math.cos(math.radians(angle));s=math.sin(math.radians(angle))
    for p in moving:
        u,v=p.x-.443,p.y+.047
        x=.443+c*u-s*v
        z=-.047+s*u+c*v
        # Same inverse transform used for the blood projection.
        assert abs(.443+c*(x-.443)+s*(z+.047)-p.x)<1e-5
        if angle==94:assert x>.30,('blocked centre',x)
        if -.155<z<0:assert abs(x)<.452,('strike',angle,x,z)
print('Door',seal,'card triangles,',spindle,'grip triangles, 95 hinge angles')
