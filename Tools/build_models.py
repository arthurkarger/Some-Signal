"""Original low-poly beveled props. Blender 3.6+; run from repository root."""
import bpy
from pathlib import Path
from math import radians
root=Path(__file__).resolve().parent.parent
out=root/'Assets'/'Art'/'Models'
out.mkdir(parents=True,exist_ok=True)
def reset():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
def box(name, x,y,z,w,h,d, bevel=.009):
    # Unity coordinates x,y-up,z-forward -> Blender x,-z,y-up
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x,-z,y))
    o=bpy.context.object;o.name=name;o.dimensions=(w,d,h)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Small edge bevel','BEVEL');mod.width=bevel;mod.segments=2
        for face in o.data.polygons:
            face.use_smooth=True
        if hasattr(o.data, 'use_auto_smooth'):
            o.data.use_auto_smooth=True
        mod=o.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
        mod.keep_sharp=True
    return o
def cyl(name,x,y,z,r,depth,axis='Z'):
    bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=r,depth=depth,location=(x,-z,y))
    o=bpy.context.object;o.name=name
    if axis=='Z':o.rotation_euler.x=radians(90)
    for f in o.data.polygons:f.use_smooth=len(f.vertices)==4
    return o
def door():
    box('wood door',0,1.05,.035,.89,2.10,.07)
    for i in range(2):
        yy=.54+i*.97
        box('wood raised panel',0,yy,.082,.66,.82,.035,.018)
        box('wood inner panel',0,yy,.10,.54,.70,.018,.012)
    for i in [-1,1]:box('wood jamb',i*.49,1.10,.05,.09,2.20,.10)
    box('wood header',0,2.18,.05,1.06,.09,.10)
    cyl('brass escutcheon',.32,1.05,.105,.04,.015)
    cyl('brass spindle',.32,1.05,.14,.014,.07)
    box('brass lever',.27,1.05,.18,.13,.026,.035,.009)
def frame():
    box('dark backing',0,0,.015,.48,.60,.025,.004)
    box('paper print',0,0,.035,.39,.51,.012,.002)
    for i in [-1,1]:
        box('wood rail',i*.22,0,.045,.04,.60,.045)
        box('wood rail',0,i*.28,.045,.40,.04,.045)
    box('dark ink silhouette',0,-.07,.043,.19,.18,.001,0)
def cabinet():
    box('wood case',0,.55,0,.79,.60,.36)
    box('wood top',0,.86,0,.86,.065,.40,.013)
    for i in [-1,1]:
        for j in [-1,1]:box('wood leg',i*.32,.15,j*.13,.06,.30,.06)
    for yy in [.39,.66]:
        box('wood drawer',0,yy,.188,.74,.245,.035,.007)
        box('brass pull',0,yy,.225,.14,.025,.05,.006)
def sconce():
    box('brass mount',0,0,.01,.20,.30,.04)
    box('brass arm',0,-.08,.12,.035,.04,.24)
    bpy.ops.mesh.primitive_cone_add(vertices=24,radius1=.13,radius2=.09,depth=.24,location=(0,-.17,.08))
    o=bpy.context.object;o.name='shade frosted'; 
    for f in o.data.polygons:f.use_smooth=len(f.vertices)==4
    cyl('brass cap',0,-.05,.17,.105,.025,axis='Y')
def export(name):
    bpy.ops.object.select_all(action='SELECT')
    # The scene contains only this prop (reset() removes all other objects).
    # Debian/Ubuntu builds can expose different FBX operator properties.
    op = bpy.ops.export_scene.fbx
    supported = set(op.get_rna_type().properties.keys())
    options = dict(filepath=str(out/(name+'.fbx')), apply_unit_scale=True,
                   axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
                   bake_anim=False, use_mesh_modifiers=True)
    if 'use_selection' in supported:
        options['use_selection'] = True
    if 'filepath' not in supported:
        raise RuntimeError('FBX exporter missing filepath property')
    result = op(**{k:v for k,v in options.items() if k in supported})
    target = out/(name+'.fbx')
    if 'FINISHED' not in result or not target.is_file() or target.stat().st_size < 128:
        raise RuntimeError('FBX export failed: '+name)
    print('Exported', target.name, target.stat().st_size, 'bytes')
    bpy.ops.wm.save_as_mainfile(filepath=str(root/'Tools'/(name+'.blend')))
for name,fn in [('Door',door),('Frame',frame),('Cabinet',cabinet),('Sconce',sconce)]:
    reset();fn();export(name)
