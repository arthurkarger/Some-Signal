"""blender -b -P Tools/steam_models.py -- base.obj caucasian-male-young.target
MakeHuman base and target data (CC0). Only the clothed shoulder silhouette is needed in the mirror."""
import bpy as b,numpy as np,sys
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
b.ops.wm.read_factory_settings(use_empty=True)
v=[];faces=[];group=''
for row in open(sys.argv[-2]):
 a=row.split()
 if not a:continue
 if a[0]=='v':v.append(list(map(float,a[1:4])))
 if a[0]=='g':group=a[1]
 if a[0]=='f' and group=='body':faces.append([int(q.split('/')[0])-1 for q in a[1:]])
v=np.array(v);t=np.loadtxt(sys.argv[-1]);v[t[:,0].astype(int)]+=t[:,1:4]
v=v[:,[0,2,1]]*[1,-1,1]
v[:,2]-=v[faces,2].min();v*=1.77/v[faces,2].max()
print(v[faces,2].min(),v[faces,2].max())
def chunk(name,ff,scale=1):
 ids=sorted(set(i for f in ff for i in f));index={j:i for i,j in enumerate(ids)}
 return part(name,[(v[i][0]*scale,v[i][1]*scale,v[i][2]) for i in ids],[[index[i] for i in f] for f in ff])
chunk('Face',[f for f in faces if min(v[f,2])>1.477 and max(abs(v[f,0]))<.106])
shirt=[]
for f in faces:
 x,y,z=v[f].mean(0)
 if .63<z<1.51+.038*abs(x) and abs(x)<.515 and y>-.24:shirt.append(f)
coat=chunk('Coat',shirt,1.102)
for p in coat.data.vertices:
 x,y,z=p.co
 d=abs(x)-.188
 w=np.clip(d/.123,0,1)
 a=.68*w*w*(3-2*w)
 p.co.x=np.sign(x)*(.188+d*cos(a)+(z-1.363)*sin(a))
 p.co.z=1.363-d*sin(a)+(z-1.363)*cos(a)
 p.co.y+=.004*sin(137*x+46*z)+.004*sin(80*z-11*x)
 if abs(x)<.15 and z>1.44:p.co.z+=.008
 if abs(x)<.159 and y<-.04 and .76<z<1.46:
  p.co.y=min(p.co.y,-.125+.8*x*x+.009*sin(23*z))
# Soft folded collar and a narrow placket, fitted to the garment.
b.context.view_layer.update()
strip=[]
for h in np.linspace(.92,1.48,56):
 for x in [-.012,.012]:
  hit,q,_,_=coat.ray_cast(Vector((x,-.36,h)),Vector((0,1,0)))
  strip.append(q-Vector((0,.003,0)))
part('Placket',strip,[(i,i+1,i+3,i+2) for i in range(0,len(strip)-2,2)])
lathe('Collar',[(1.412,.092),(1.47,.135),(1.493,.127),(1.511,.114),(1.532,.094),(1.535,.092),(1.535,.036)],(0,-.019,0),(0,0,1))
hair=[]
for f in faces:
 x,y,z=v[f].mean(0)
 if z>1.66-.66*(y+.077)-1.4*x*x and z>1.58 and abs(x)<.122:hair.append(f)
cap=chunk('Hair',hair)
for p in cap.data.vertices:
 d=(p.co-Vector((0,-.073,1.652))).normalized()
 p.co+=d*(.008+.009*max(0,d.z)+.0021*sin(p.co.x*431)+.0024*sin(p.co.y*94))
for sign in [-1,1]:
 b.ops.mesh.primitive_uv_sphere_add(segments=18,ring_count=10,radius=.016,location=(sign*.02968,-.1321,1.66025))
 b.context.object.name='Eye'
 b.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=.0068,location=(sign*.02968,-.1465,1.66025))
 b.context.object.name='Iris'
 b.context.object.scale.y=.39
 # Trace each eyebrow just above the facial surface.
 face=b.data.objects['Face']
 b.context.view_layer.update()
 brow=[]
 for j in range(12):
  t=j/11
  x=sign*(.012+.043*t)
  z=1.673+.006*sin(3.5*t)-.0016*t
  for delta in [0,.005*(1-.76*t)]:
   hit,pt,_,_=face.ray_cast(Vector((x,-.4,z+delta)),Vector((0,1,0)))
   brow.append(pt-Vector((0,.0008,0)))
 strip=[(j,j+2,j+3,j+1) for j in range(0,22,2)]
 part('Brow',brow,[q if sign>0 else q[::-1] for q in strip])
for o in b.context.scene.objects:
 print(o.name,len(o.data.polygons))
export('Reflection')
