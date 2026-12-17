"""blender -b Tools/Nursery.blend -t 8 --python-exit-code 1 -P Tools/nursery_bake.py"""
import bpy, sys, numpy as np
from pathlib import Path
tools=Path(__file__).resolve().parent
sys.path.insert(0,str(tools))
import bake
sc=bpy.context.scene
sc.camera.data.type='PANO'
sc.camera.data.panorama_type='EQUIRECTANGULAR'
sc.cycles.samples=16
bake.render(sc,'Nursery.exr',(-.15,-2.43,1.48),(.85,-2.43,1.48),768,384,True)
sc.cycles.samples=32
sc.cycles.use_adaptive_sampling=False
n=2048
target=bpy.data.images.new('Radiance',width=n,height=n,float_buffer=True,alpha=True)
target.colorspace_settings.name='Non-Color'
bpy.ops.object.select_all(action='DESELECT')
for obj in list(sc.objects):
    if obj.type!='MESH':continue
    # Do not bake a permanently closed door at the entrance.
    if obj.name.startswith('Nursery_Leaf_'):
        bpy.data.objects.remove(obj,do_unlink=True)
        continue
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
bpy.ops.object.join()
obj=bpy.context.object
for m in set(obj.data.materials):
    graph=m.node_tree
    uv=graph.nodes.new('ShaderNodeUVMap')
    uv.uv_map='Surface'
    for node in list(graph.nodes):
        if node.type=='TEX_IMAGE':graph.links.new(uv.outputs[0],node.inputs[0])
        if node.type=='NORMAL_MAP':node.uv_map='Surface'
        if node.type=='BSDF_PRINCIPLED':
            node.inputs['Metallic'].default_value=0
            for link in list(node.inputs['Normal'].links):graph.links.remove(link)
    t=graph.nodes.new('ShaderNodeTexImage')
    t.image=target
    graph.nodes.active=t
obj.data.uv_layers.active_index=1
obj.data.uv_layers[1].active_render=True
bpy.ops.object.bake(type='DIFFUSE',pass_filter={'DIRECT','INDIRECT'},margin=4,margin_type='EXTEND',uv_layer='Lightmap')
a=np.empty(n*n*4,'f')
target.pixels.foreach_get(a)
a=a.reshape(n,n,4)[::-1,:,:3]
print("Bake",np.percentile(a,[25,50,80,99,100]))
np.save(str(tools/'NurseryLight.npy'),a)
