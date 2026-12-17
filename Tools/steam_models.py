"""Generate the bathroom valve. The separate reflection comes from Protagonist/model.py."""
import bpy as b
from pathlib import Path
from math import pi,cos,sin
from mathutils import Vector
out=Path(__file__).resolve().parents[1]/"Assets/Art/Models/Steam"
out.mkdir(parents=True,exist_ok=True)
def export(name):
 for obj in b.context.scene.objects:
  mesh=obj.data
  if mesh.uv_layers:continue
  uv=mesh.uv_layers.new()
  for poly in mesh.polygons:
   axis=max(range(3),key=lambda i:abs(poly.normal[i]))
   for loop in poly.loop_indices:
    pos=mesh.vertices[mesh.loops[loop].vertex_index].co
    uv.data[loop].uv=(.5+pos[(axis+1)%3],.5+pos[(axis+2)%3])
 b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),object_types={'MESH'},apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False,use_triangles=True)
def part(n,v,f,smooth=True):
 m=b.data.meshes.new(n);m.from_pydata(v,[],f);m.update()
 o=b.data.objects.new(n,m);b.context.scene.collection.objects.link(o)
 for p in m.polygons:p.use_smooth=smooth
 return o
def lathe(n,profile,origin=(0,0,0),direction=(0,-1,0),k=36):
 q=Vector((0,0,1)).rotation_difference(Vector(direction))
 return part(n,[Vector(origin)+q@Vector((r*cos(i*2*pi/k),r*sin(i*2*pi/k),z)) for z,r in profile for i in range(k)],[(a+i,a+(i+1)%k,a+(i+1)%k+k,a+i+k) for a in range(0,k*(len(profile)-1),k) for i in range(k)])
b.ops.wm.read_factory_settings(use_empty=True)
lathe('Escutcheon',[(-.012,.001),(-.009,.024),(.005,.027),(.009,.025),(.01,.015),(.057,.014),(.06,.019),(.073,.021),(.084,.019),(.086,.016),(.086,.0001)])
for a in range(4):
 lathe('Spoke',[(.011,.009),(.026,.009),(.04,.006),(.056,.009),(.064,.011),(.069,.009),(.071,.0001)],(0,-.071,0),(cos(a*pi/2),0,sin(a*pi/2)),16)
b.ops.object.select_all(action='SELECT');b.context.view_layer.objects.active=b.context.scene.objects[0];b.ops.object.join()
b.context.object.name='Cross'
lathe('Enamel',[(.085,.015),(.087,.015),(.089,.013),(.09,.0001)])
export('Valve')
