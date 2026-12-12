"""Cycles reference, probe captures and offline diffuse transport atlas."""
import bpy, json, hashlib, math, sys
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from math import pi, cos, sin
tools=Path(__file__).resolve().parent
art=tools.parent/'Assets/Art'
src=art/'Surfaces'
lighting=art/'Lighting'
models=art/'Models'
# Source, sRGB tint, metallic, roughness multiplier, normal strength, emission in linear units.
palette={
 'Boards':('Boards','fff5e8',0,.86,.65,0),
 'Trim':('Patina','9da698',0,1,.29,0),
 'Stucco':('Lime','f5eddc',0,.82,.32,0),
 'Lime':('Lime','e5dccc',0,.94,.6,0),
 'Damask':('Damask','b1bbb0',0,.86,.45,0),
 'Walnut':('Walnut','efdec9',0,.77,.47,0),
 'Oak':('Walnut','a28f7e',0,.8,.41,0),
 'Ink':('Patina','2a2520',.18,.68,.2,0),
 'Brass':('Patina','ebba78',.83,.59,.24,0),
 'Jade':('Patina','537972',.1,.48,.13,0),
 'Paper':('Lime','f7dfbb',0,.93,.18,0),
 'Leaf':('Patina','647345',0,1,.5,0),
 'Opal':('Lime','ffe5ba',0,.65,.12,8),
 'Prints':('Prints','dddddd',0,.41,0,0),
 'Night':('Prints','96abcd',.22,.23,0,.65),
 'Dial':('Dial','ffe9c0',.05,.38,0,.22),
 'Grille':('Grille','e1c393',.25,.88,.84,0),
}
def grille():
    # High-poly woven speaker cloth: project crossing warp and weft onto one UV tile.
    verts,faces=[],[]
    for axis in (0,1):
        for j in range(-1,10):
            for k in range(201):
                t=k/20-1
                c=.175*cos((t+j)*pi)*(-1 if axis else 1)
                i=len(verts)
                for l in range(24):
                    a=l*pi/12
                    p=(t,j+.335*cos(a),c+.17*sin(a))
                    verts.append((p[1],p[0],p[2]) if axis else p)
                    if k:
                        q=(i+l-24,i+l,i+(l+1)%24,i+(l+1)%24-24)
                        faces.append(q if axis else q[::-1])
    tree=BVHTree.FromPolygons(verts,faces)
    arr=np.empty((256,256,4),dtype=np.float32)
    for j in range(256):
        for i in range(256):
            hit,n,idx,d=tree.ray_cast(((i+.5)/32,(j+.5)/32,2),(0,0,-1))
            if hit is None:arr[j,i]=(.5,.5,.22,.94)
            else:
                if n.z<0:n.negate()
                arr[j,i]=(.5+.5*n.x,.5+.5*n.y,.65+hit.z*.92,.73+.12*n.y)
    arr=np.tile(arr,(2,8,1))
    for suffix,data in [('Surface.png',arr),('Base.jpg',np.dstack([arr[:,:,2]*.49,arr[:,:,2]*.422,arr[:,:,2]*.32,np.ones_like(arr[:,:,2])]))]:
        im=bpy.data.images.new(suffix,width=2048,height=512,alpha=True)
        im.colorspace_settings.name='Non-Color' if suffix.endswith('png') else 'sRGB'
        im.pixels.foreach_set(np.float32(data).ravel())
        im.filepath_raw=str(src/('Grille_'+suffix))
        im.file_format='PNG' if suffix.endswith('png') else 'JPEG'
        im.save()

def make(name):
    base,tint,metal,rough,norm,em=palette[name]
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    p=nodes.get('Principled BSDF')
    rgb=tuple(((x/255+.055)/1.055)**2.4 for x in bytes.fromhex(tint))+(1,)
    tx=nodes.new('ShaderNodeTexImage')
    tx.image=bpy.data.images.load(str(src/(base+'_Base.jpg')),check_existing=True)
    mul=nodes.new('ShaderNodeMixRGB')
    mul.blend_type='MULTIPLY'
    mul.inputs[0].default_value=1
    mul.inputs[2].default_value=rgb
    link(tx.outputs[0],mul.inputs[1])
    link(mul.outputs[0],p.inputs['Base Color'])
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    if em:
        link(mul.outputs[0],p.inputs['Emission Color'])
        p.inputs['Emission Strength'].default_value=em
    if norm:
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(src/(base+'_Surface.png')),check_existing=True)
        tex.image.colorspace_settings.name='Non-Color'
        tex.image.alpha_mode='CHANNEL_PACKED'
        normal=nodes.new('ShaderNodeNormalMap')
        normal.inputs[0].default_value=norm
        link(tex.outputs[0],normal.inputs['Color'])
        link(normal.outputs[0],p.inputs['Normal'])
        mult=nodes.new('ShaderNodeMath')
        mult.operation='MULTIPLY'
        mult.inputs[1].default_value=rough
        link(tex.outputs[1],mult.inputs[0])
        link(mult.outputs[0],p.inputs['Roughness'])
    return mat

def setup():
    bpy.ops.wm.open_mainfile(filepath=str(tools/'Geometry.blend'))
    sc=bpy.context.scene
    sc.render.engine='CYCLES'
    sc.cycles.max_bounces=4
    sc.cycles.diffuse_bounces=3
    sc.cycles.use_denoising=False
    sc.cycles.samples=12
    sc.world=bpy.data.worlds.new('Evening')
    sc.world.color=(.004,.006,.01)
    mats={k:make(k) for k in palette}
    for o in list(sc.objects):
        k=o.name.split('_')[-1]
        o.data.materials.append(mats[k])
        if k=='Opal':o.visible_shadow=False
    for x,y,z,w in [(-.725,2.65,2.08,28),(-.725,6.87,2.08,23),(3.49,9.085,2.08,26),(0,9.21,1.69,4)]:
        bpy.ops.object.light_add(type='POINT',location=(x,y,z))
        l=bpy.context.object.data
        l.color=(1,.783,.572) if w!=4 else (.27,.55,1)
        l.energy=w
        l.shadow_soft_size=.145 if w!=4 else .38
    # Low energy diffuse fill from the ceiling to retain detail below the dado.
    for x,y in [(0,2.9),(0,6.26),(3.5,8.39)]:
        bpy.ops.object.light_add(type="AREA",location=(x,y,2.49))
        fill=bpy.context.object.data
        fill.shape="DISK"
        fill.size=1.45
        fill.energy=5.5
        fill.color=(.72,.8,1)
        fill.specular_factor=0
    bpy.ops.object.camera_add()
    sc.camera=bpy.context.object
    sc.camera.data.lens=18.8
    return sc

def render(sc,name,pos,target,w,h,probe=False):
    sc.camera.location=pos
    sc.camera.rotation_euler=(Vector(target)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    sc.render.resolution_x=w
    sc.render.resolution_y=h
    sc.render.resolution_percentage=100
    sc.render.filepath=str((lighting if probe else tools)/name)
    sc.render.image_settings.file_format='OPEN_EXR' if probe else 'PNG'
    sc.render.image_settings.color_mode='RGB'
    sc.render.image_settings.color_depth='16' if probe else '8'
    bpy.ops.render.render(write_still=True)

def preview(sc):
    sc.view_settings.view_transform='AgX'
    render(sc,'Entry.png',(0,1,1.64),(0,6,1.48),1152,648)
    render(sc,'Console.png',(.41,5.21,1.52),(-.92,5.98,1.24),1152,648)
    render(sc,'Gallery.png',(-.26,8.4,1.64),(5.48,8.35,1.43),1152,648)

def export(sc):
    data={'materials':[],'meshes':[]}
    for k,(base,tint,metal,rough,norm,em) in palette.items():
        data['materials'].append(dict(name=k,baseMap=base,color=tint,metal=metal,rough=rough,strength=norm,emission=em))
    objs=[o for o in sc.objects if o.type=='MESH']
    for group in sorted({o.name.split('_')[0] for o in objs}):
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:
            if o.name.startswith(group+'_'):
                o.select_set(True)
                a,b=np.min(o.bound_box,axis=0),np.max(o.bound_box,axis=0)
                data['meshes'].append(dict(name=o.name,center=((a+b)/2)[[0,2,1]].tolist(),size=(b-a)[[0,2,1]].tolist(),triangles=len(o.data.polygons)))
        assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(models/(group+'.fbx')),use_selection=True,
            object_types={'MESH'},apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
            apply_unit_scale=True,bake_anim=False,use_mesh_modifiers=False,path_mode='STRIP')
    (art/'Interior.json').write_text(json.dumps(data,indent=2))
    bpy.ops.object.select_all(action='DESELECT')

def transport(sc):
    # Use a single bake target so padding cannot overwrite adjacent objects.
    sc.cycles.samples=24
    sc.cycles.use_adaptive_sampling=False
    objs=[o for o in sc.objects if o.type=='MESH' and not o.name.endswith('_Opal')]
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    bpy.ops.object.join()
    o=bpy.context.object
    image=bpy.data.images.new('Transport',width=2048,height=2048,alpha=False,float_buffer=True)
    image.colorspace_settings.name='Non-Color'
    for mat in o.data.materials:
        nodes=mat.node_tree.nodes
        # Leave micro-normals for the runtime response, bake macro geometry only.
        inp=nodes['Principled BSDF'].inputs['Normal']
        for link in list(inp.links):mat.node_tree.links.remove(link)
        node=nodes.new('ShaderNodeTexImage')
        node.image=image
        nodes.active=node
    o.data.uv_layers.active_index=1
    o.data.uv_layers[0].active_render=True
    sc.render.bake.margin_type='EXTEND'
    bpy.ops.object.bake(type='DIFFUSE',pass_filter={'DIRECT','INDIRECT'},margin=4,uv_layer='Lightmap')
    buf=np.empty(2048*2048*4,np.float32)
    image.pixels.foreach_get(buf)
    rgb=buf.reshape(-1,4)[:,:3]
    print('Irradiance percentiles',np.percentile(rgb,[1,25,50,90,99,100]),flush=True)
    assert np.isfinite(rgb).all() and np.mean(rgb)>.005
    # RGB square-root encoding preserves the dark part of the range in an ASTC texture.
    rgb[:]=np.sqrt(np.clip(rgb/4,0,1))
    image.pixels.foreach_set(buf)
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_depth='8'
    sc.render.image_settings.color_mode='RGB'
    sc.view_settings.view_transform='Raw'
    image.save_render(str(lighting/'Transport.png'),scene=sc)

def finish():
    if not (src/'Grille_Surface.png').exists() or '--grille' in sys.argv:grille()
    sc=setup()
    if '--preview' in sys.argv:
        preview(sc)
        return
    export(sc)
    sc.camera.data.type='PANO'
    sc.camera.data.panorama_type='EQUIRECTANGULAR'
    sc.cycles.samples=10
    for name,x,y in [('Entry',0,3.16),('Bend',0,7.87),('Gallery',4.21,8.36)]:
        render(sc,name+'.exr',(x,y,1.38),(x,y+1,1.38),1024,512,True)
    bpy.ops.wm.save_as_mainfile(filepath=str(tools/'Relay.blend'))
    transport(sc)
    import subprocess, os
    subprocess.run([os.getenv('ATLAS_PYTHON','python3'),str(tools/'finish_light.py'),str(lighting/'Transport.png')],check=True)
    hashes()

def hashes():
    files=[p for p in art.rglob('*') if p.suffix in ['.png','.exr','.jpg','.json','.fbx']]
    files.extend(tools/f for f in ('interior.py','unwrap.py','bake.py','surfaces.py','finish_light.py'))
    (tools/'bake.json').write_text(json.dumps({str(f.relative_to(tools.parent)):hashlib.sha256(f.read_bytes()).hexdigest() for f in sorted(files)},indent=2))
