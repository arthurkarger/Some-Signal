"""blender -b Tools/Nursery.blend -P Tools/nursery_probes.py
Capture low-frequency indirect irradiance for the exposure meter and movable woodwork."""
from pathlib import Path
import bpy, numpy as np, json, tempfile
from mathutils import Vector
sc=bpy.context.scene
sc.camera.data.type='PANO'
sc.camera.data.panorama_type='EQUIRECTANGULAR'
sc.camera.rotation_euler=Vector((1,0,0)).to_track_quat('-Z','Y').to_euler()
sc.cycles.samples=12
sc.cycles.use_adaptive_sampling=False
sc.render.use_persistent_data=True
sc.render.resolution_x=96
sc.render.resolution_y=48
sc.render.resolution_percentage=100
sc.render.image_settings.file_format='OPEN_EXR'
sc.render.image_settings.color_depth='16'
out=Path(__file__).resolve().parents[1]/'Assets/Art/Lighting/NurseryProbes.json'
rows=[]
with tempfile.TemporaryDirectory() as tmp:
    sc.render.filepath=tmp+'/probe.exr'
    for x in (-2.17,-.91,0,.91,2.17):
        for z in (-.54,-2.09,-3.33,-4.97):
            for h in (.67,1.61):
                if (x==2.17 and z==-4.97) or (x==0 and z==-3.33 and h<1):continue
                sc.camera.location=(x,z,h)
                bpy.ops.render.render(write_still=True)
                tex=bpy.data.images.load(sc.render.filepath)
                a=np.empty(96*48*4,'f')
                tex.pixels.foreach_get(a)
                bpy.data.images.remove(tex)
                rgb=a.reshape(48,96,4)[:,:,:3].clip(0,1.65)
                w=np.sin((np.arange(48)+.5)*np.pi/48)
                dc=np.average(rgb.mean(axis=1),axis=0,weights=w)
                assert np.isfinite(dc).all() and dc.mean()>0
                rows.append(dict(position=dict(x=x,y=h,z=z),dc=dict(zip('xyz',np.round(dc,6)))))
out.write_text(json.dumps(dict(samples=rows),indent=2))
