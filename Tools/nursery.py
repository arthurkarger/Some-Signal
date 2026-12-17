"""Blender 4.3: blender -b --python-exit-code 1 -P Tools/nursery.py
Run nursery_surfaces.py first. ATLAS_PYTHON must provide xatlas and NumPy.
Blender Y is Unity Z. The threshold is at zero, the cot faces the player.
"""
import bpy, sys, os, math, json, random, subprocess, tempfile
import numpy as np
from math import sin,cos,pi
from mathutils import Vector
from pathlib import Path
tools=Path(__file__).resolve().parent
sys.path.insert(0,str(tools))
import interior as room, bake
from interior import mill,turn,sweep,part,face,rail,mould
bpy.ops.wm.read_factory_settings(use_empty=True)
art=bake.art
(art/'Models/Nursery').mkdir(exist_ok=True,parents=True)
(art/'Lighting').mkdir(exist_ok=True,parents=True)
rng=random.Random(63)
bake.palette.update({
 'Wallpaper':('Swallows','fbfbf6',0,.94,.39,0),
 'Maple':('Boards','fff4dd',0,.69,.31,0),
 'Milk':('Lime','fff9ed',0,.6,.16,0),
 'Sage':('Lime','a4b8ad',0,.71,.21,0),
 'Honey':('Lime','efb762',0,.59,.16,0),
 'Clay':('Lime','c57e65',0,.65,.12,0),
 'Blue':('Lime','799197',0,.73,.2,0),
 'Teddy':('Boucle','c28654',0,1,.7,0),
 'Paw':('Boucle','ffdeb2',0,1,.6,0),
 'Pile':('Boucle','e7e0ce',0,1,.68,0),
 'Hem':('Boucle','789991',0,.97,.57,0),
 'Cotton':('Linen','fcf7e4',0,1,.38,0),
 'Beads':('Patina','221914',.1,.35,.1,0),
 'Shade':('Linen','ffda9b',0,.89,.26,2.3),
 'Pane':('Lime','8499b2',0,.5,.02,.66),
})
def zone(name,x=0,y=0,a=0):room.place('Nursery',name,x,y,a)

def oval(m,x,y,z,a,b,c,n=14,tilt=0,rag=0):
    v=[]; f=[]
    for j in range(9):
        t=(j/8-.5)*(pi-.09)
        for i in range(n):
            u=i*2*pi/n
            k=1+rag*rng.uniform(-1,1)
            xx=a*cos(t)*cos(u)*k
            zz=c*sin(t)*k
            v.append((x+xx*cos(tilt)+zz*sin(tilt),y+b*cos(t)*sin(u)*k,z+zz*cos(tilt)-xx*sin(tilt)))
    for j in range(8):
        for i in range(n):
            k=j*n+i;l=j*n+(i+1)%n
            f.append((k,l,l+n,k+n))
    f.extend([tuple(reversed(range(n))),tuple(range(8*n,9*n))])
    part(m,v,f,smooth=True)

def wall(x,y,a,w,door=False):
    zone('Shell',x,y,a)
    spans=[(0,2.74),(3.66,w)] if door else [(0,w)]
    if door: face('Wallpaper',3.2,0,2.50,.92,.78)
    for l,r in spans:
        face('Wallpaper',(l+r)/2,0,1.875,r-l,2.03)
        face('Sage',(l+r)/2,0,.43,r-l,.86)
        mould('Milk',l,r,[(0,.032),(.117,.032),(.137,.019),(.15,.019),(.16,0)])
        mould('Milk',l,r,[(.81,0),(.825,.022),(.851,.022),(.865,.044),(.88,.044),(.892,0)])
        n=round((r-l)/.81)
        for j in range(n):
            rail('Sage',l+(j+.5)*(r-l)/n,-.01,.484,(r-l)/n-.094,.543,.022,.018)
    mould('Milk',0,w,[(2.72,0),(2.74,.035),(2.767,.039),(2.81,.075),(2.82,.106),(2.89,.106)])

def architecture():
    wall(-3.2,-.16,0,6.4,True)
    wall(3.2,-6.2,180,6.4)
    wall(-3.2,-6.2,90,6.04)
    wall(3.2,-.16,-90,6.04)
    zone('Shell')
    for z,m in ((0,'Boards'),(2.89,'Stucco')):
        part(m,[(-3.2,-6.2,z),(3.2,-6.2,z),(3.2,-.02,z),(-3.2,-.02,z)],
             [(0,1,2,3) if not z else (3,2,1,0)])
    zone('Threshold')
    for s in (-1,1):
        mill('Milk',s*.486,-.087,1.056,.072,.168,2.112,.003)
        mill('Milk',s*.50,-.183,1.066,.113,.045,2.132,.005)
        mill('Maple',s*.534,-.203,1.066,.016,.016,2.132)
    mill('Milk',0,-.10,2.116,1.10,.211,.042,.004)
    mill('Milk',0,-.18,2.163,1.11,.065,.108,.007)
    mill('Walnut',0,-.081,.005,.9,.17,.01,.002)
    # Opaque backing of the existing walnut leaf. Only this face looks into the room.
    zone('Leaf')
    mill('Walnut',0,-.009,1.054,.881,.025,2.084,.003)
    for i in (-1,1):
        for z,h in [(.51,.738),(1.51,.979)]:
            rail('Oak',i*.189,-.028,z,.325,h,.029,.03)
            rail('Walnut',i*.189,-.026,z,.256,h-.07,.023,.019)
    mill('Brass',-.389,-.027,1.014,.065,.015,.197,.004)
    turn('Brass',-.389,-.036,1.047,[(0,.036),(.009,.036),(.02,.015),(.045,.015),(.06,.033),(.078,.035),(.094,.022),(.097,.008)],24,'front')

def cot():
    zone('Cot',0,-3.85,180)
    for s in (-1,1):
        for f in (-1,1):
            turn('Maple',s*.702,f*.374,.023,[(0,.029),(.04,.034),(.08,.025),(.154,.035),(.922,.035),(.944,.042),(.96,.041),(.974,.029)],16)
            oval('Maple',s*.702,f*.374,1.019,.037,.037,.038)
            turn('Brass',s*.702,f*.403,.325,[(0,.007),(.007,.007)],10,'front')
        for z,d in [(.312,.106),(.925,.054)]:
            mill('Maple',0,s*.374,z,1.38,.047,d,.008,'h')
            mill('Maple',s*.702,0,z,.046,.717,d,.008)
        for j in range(-4,5):
            mill('Milk',s*.702,j*.075,.623,.023,.031,.56,.006)
        for j in range(-8,9):
            # Individual identical turned spindles. Bake their contact shadows as well.
            zone('Spindle%02d'%((s+1)*9+j+8),0,-3.85,180)
            turn('Milk',j*.078,s*.374,.35,[(0,.012),(.033,.013),(.055,.010),(.485,.010),(.51,.013),(.56,.012)],10)
        zone('Cot',0,-3.85,180)
    mill('Maple',0,0,.307,1.38,.704,.049,.006)
    mill('Cotton',0,0,.405,1.345,.684,.147,.048)
    # Piped edge around a perfectly empty fitted sheet.
    for s in (-1,1):
        sweep('Cotton',[(-.64,s*.341,.452),(.64,s*.341,.452)],.004)
    zone('Mobile',0,-3.85,180)
    sweep('Maple',[(.703,.08,.9),(.703,.08,1.51),(.674,.08,1.635),(.56,.08,1.72),(.43,.08,1.75),(.016,.08,1.75)],.013,12)
    sweep('Cotton',[(.016,.08,1.75),(.016,.08,1.588)],.002)
    oval('Honey',.016,.08,1.60,.036,.036,.036)
    for i in range(5):
        a=2*pi*i/5+.34
        x,y=.016+.245*cos(a),.08+.245*sin(a)
        h=1.35+.072*cos(2*a)
        sweep('Maple',[(.016,.08,1.59),(x,y,1.55)],.005)
        sweep('Cotton',[(x,y,1.55),(x,y,h)],.0017)
        if i in [0,3]:
            for j in (-1,0,1):
                oval('Cotton',x+.036*j,y,h-.018*abs(j),.042,.026,.043-.01*abs(j),10)
        else:
            m=['Sage','Clay','Honey','Blue','Sage'][i]
            oval(m,x,y,h,.05,.046,.057)
            for j in (-1,1):sweep('Maple',[(x+j*.022,y,h-.04),(x+j*.013,y,h-.07)],.002)
            mill('Maple',x,y,h-.081,.034,.034,.024,.004)

def bear(name,x,y,bottom,k,a):
    zone(name,x,y,a)
    def plush(m,x,y,z,w,d,h,t=0):
        oval(m,x*k,y*k,bottom+z*k,w*k,d*k,h*k,16 if w>.05 else 10,t,.027 if m!='Beads' else 0)
    plush('Teddy',0,0,.159,.128,.097,.152)
    plush('Paw',0,-.072,.151,.081,.036,.09)
    for s in (-1,1):
        plush('Teddy',s*.143,-.025,.175,.051,.059,.105,-s*.41)
        plush('Teddy',s*.102,-.073,.064,.068,.105,.069,s*.19)
        plush('Paw',s*.102,-.156,.067,.045,.024,.046)
        plush('Teddy',s*.109,.003,.419,.058,.039,.061,s*.3)
        plush('Paw',s*.108,-.03,.419,.035,.014,.035)
    plush('Teddy',0,0,.346,.152,.125,.126,.04)
    plush('Paw',0,-.106,.317,.08,.046,.056)
    plush('Beads',0,-.148,.337,.029,.012,.018)
    for s in (-1,1):
        plush('Beads',s*.058,-.113,.369,.010,.011,.011)
        plush('Blue',s*.032,-.105,.239,.033,.017,.024,s*.32)
        sweep('Beads',[(u*k,v*k,bottom+w*k) for u,v,w in [(0,-.151,.326),(0,-.151,.304),(s*.013,-.15,.296),(s*.025,-.148,.301)]],.002*k,6)

def rocker():
    zone('Rocker',1.72,-4.52,145)
    for s in (-1,1):
        for dx in (-.009,.009):
            sweep('Walnut',[(s*.29+dx,u*.05,.025+.34*(u*.05)**2) for u in range(-10,12)],.022,10)
        for f in (-1,1):
            sweep('Walnut',[(s*.29,f*.252,.048),(s*.249,f*.222,.384)],.022,10)
        sweep('Walnut',[(s*.263,-.199,.43),(s*.303,-.216,.646)],.019)
        sweep('Walnut',[(s*.28,.17,.398),(s*.28,.247,.725),(s*.292,.371,1.19)],.026)
        sweep('Walnut',[(s*.28,.24,.687),(s*.305,-.14,.664),(s*.305,-.295,.631)],.035,12)
    mill('Walnut',0,0,.411,.61,.564,.066,.023)
    mill('Cotton',0,-.019,.476,.52,.497,.081,.038)
    for i in range(-3,4):
        x=.069*i
        sweep('Walnut',[(x,.217,.421),(x,.206,.683),(x,.329,1.13+.04*cos(i*.5))],.014,10)
    sweep('Walnut',[(i*.03,.35,1.167-.50*(i*.03)**2) for i in range(-10,11)],.048,16)
    oval('Hem',0,.105,.62,.247,.082,.14,20,.08)

def storage():
    for i,(label,x,y,a) in enumerate([('Chest',-2.835,-4.62,90),('Changing',-2.83,-2.13,90)]):
        zone(label,x,y,a)
        for s in (-1,1):
            for q in (-1,1):mill('Maple',s*.588,q*.232,.093,.066,.066,.186,.005)
        mill('Milk',0,0,.516,1.325,.566,.776,.01)
        mill('Maple',0,0,.912,1.388,.621,.06,.009)
        for j in range(3):
            z=.268+.243*j
            mill('Milk',0,-.298,z,1.231,.044,.224,.007)
            rail('Milk',0,-.32,z,1.174,.17,.016,.014)
            for s in (-1,1):turn('Brass',s*.367,-.321,z,[(0,.022),(.021,.011),(.03,.024),(.051,.021)],14,'front')
        if i:
            mill('Cotton',-.125,0,.983,.985,.54,.086,.04)
            for s in (-1,1):mill('Cotton',-.125,s*.231,1.041,.974,.084,.114,.04)
            for j in range(3):
                turn(['Honey','Milk','Sage'][j],.524,-.18+.163*j,.945,[(0,.058),(.106,.058),(.119,.051),(.121,.035),(.16,.035)],16)
                turn('Milk',.524,-.18+.163*j,1.105,[(0,.037),(.018,.037)],16)
        else:
            turn('Maple',.39,0,.94,[(0,.125),(.019,.127),(.037,.079),(.08,.032),(.34,.018)],24)
            turn('Shade',.39,0,1.195,[(0,.189),(.014,.188),(.251,.119),(.266,.12)],48,flute=.027)
            for j in range(3):mill(['Blue','Clay','Cotton'][j],-.10,.07,.966+.042*j,.314,.202,.04,.004)
    bear('Cub',-2.775,-5.078,.943,.84,82)
    bear('Bear',-2.11,-4.98,.006,1.23,125)
    zone('Shelves',0,-6.2,180)
    for z in (.554,1.035):
        mill('Maple',-1.937,-.174,z,1.748,.338,.045,.006)
        for s in (-1,1):mill('Milk',-1.937+s*.716,-.16,z-.116,.044,.244,.198,.007)
    for j in range(7):
        h=rng.uniform(.16,.31)
        mill(['Blue','Milk','Clay','Sage','Honey'][j%5],-2.62+.058*j,-.143,1.058+h/2,.052,.193,h,.004)
        mill('Maple',-2.62+.058*j,-.243,1.092,.042,.006,.017)
    for j in range(5):
        turn(['Blue','Sage','Honey','Clay','Milk'][j],-1.86,-.18,1.06+.058*j,[(0,.128-.016*j),(.012,.139-.016*j),(.046,.139-.016*j),(.057,.13-.016*j)],22)
    oval('Honey',-1.86,-.18,1.386,.05,.05,.05)
    for i in range(3):
        x=-2.49+.45*i
        mill('Maple',x,-.157,.662,.377,.159,.078,.01)
        mill(['Clay','Blue','Sage'][i],x,-.157,.777,.258,.151,.161,.013)
        for s in (-1,1):turn('Walnut',x+s*.116,-.238,.643,[(0,.061),(.032,.061)],16,'front')
    bear('Small',1.39,-6.01,1.06,.69,188)
    zone('Basket',2.50,-1.65)
    turn('Pile',0,0,.005,[(0,.23),(.37,.28),(.4,.275),(.394,.247),(.056,.196)],32,flute=.018)
    for i in range(3):oval(['Sage','Clay','Honey'][i],.124*cos(2*i),.117*sin(2*i),.37,.123,.114,.127)

def details():
    zone('Window',3.2,-3.44,-90)
    mill('Pane',0,-.024,1.658,2.41,.05,1.692,.003)
    rail('Milk',0,-.068,1.663,2.55,1.779,.084,.14,.01)
    mill('Milk',0,-.098,.788,2.72,.224,.076,.007)
    for i in (-1,0,1):mill('Milk',i*.599,-.065,1.66,.045,.081,1.637,.006)
    mill('Milk',0,-.065,1.68,2.41,.087,.039,.005)
    sweep('Brass',[(-1.626,-.205,2.644),(1.626,-.205,2.644)],.019)
    for s in (-1,1):
        oval('Maple',s*1.66,-.205,2.644,.052,.052,.052)
        for i in range(8):
            x=s*(.72+.113*i)
            turn('Brass',x,-.202,2.618,[(0,.022),(.046,.022)],10)
        v=[];f=[]
        for i in range(29):
            t=i/28
            for j in range(65):
                u=j/64
                a=2*pi*(7*u+.066*cos(5*t+8*u)+.14*t)
                x=s*(1.1+(u-.5)*(.86+.26*(1-t)**3-.32*sin(pi*t)**2)+.12*sin(t*pi))
                v.append((x,-.218+.061*cos(a)-.048*sin(t*5+u)*sin(pi*t),.061+2.565*t+.028*(1-t)*sin(a)))
                if i and j:
                    k=len(v)-1
                    q=(k-66,k-65,k,k-1)
                    f.append(q if s>0 else q[::-1])
        part('Linen',v,f,smooth=True)
    # Small framed cut-paper landscapes and balloon prints.
    for i,(x,y,a) in enumerate([(0,-6.2,180),(-.837,-6.2,180),(.837,-6.2,180),(-3.2,-2.15,90),(-3.2,-4.58,90)]):
        zone('Framed',x,y,a)
        h=1.902 if i==0 else 1.831
        rail('Maple',0,-.044,h,.576,.756,.042,.065,.006)
        face('Paper',0,-.025,h,.537,.723)
        face('Prints',0,-.027,h,.413,.589,i%4)
    zone('Rug',0,-3.21)
    turn('Pile',0,0,.003,[(0,1.727),(.01,1.729),(.019,1.72)],96)
    for radius,mat in [(1.648,'Hem'),(1.576,'Paw'),(1.41,'Hem'),(.438,'Paw')]:
        sweep(mat,[(radius*cos(i*pi/64),radius*sin(i*pi/64),.022) for i in range(129)],.008,6)
    for j in range(54):
        a=2*pi*j/54
        sweep('Hem',[(r*cos(a+d),r*sin(a+d),.022) for r,d in [(1.466,-.035),(1.558,0),(1.466,.035)]],.009,5)
    zone('Pendant',.18,-2.77)
    turn('Bronze',0,0,2.395,[(0,.018),(.419,.005),(.445,.076),(.495,.084)],20)
    turn('Shade',0,0,2.162,[(0,.149),(.051,.224),(.146,.282),(.235,.259),(.318,.187),(.344,.072)],56,flute=.024)
    for z,r in [(2.162,.149),(2.48,.187)]:turn('Maple',0,0,z,[(0,r),(.013,r)],36)
    zone('Hook',-1.71,-.16)
    mill('Maple',0,-.045,1.4,1.14,.08,.127,.012)
    for i in range(-2,3):turn('Milk',i*.211,-.065,1.4,[(0,.018),(.059,.018),(.079,.03)],12,'front')

architecture()
cot()
rocker()
storage()
details()
objs=[];v=[];f=[]
for key,parts in room.pools.items():
    o=room.join_parts(key,parts)
    mod=o.modifiers.new("Weighted bevel normals",'WEIGHTED_NORMAL')
    mod.keep_sharp=True
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.modifier_apply(modifier=mod.name)
    d=o.data
    assert not d.validate(),o.name
    assert all(p.area>0 for p in d.polygons),o.name
    f.extend([[i+len(v) for i in p.vertices] for p in d.polygons])
    v.extend(tuple(a.co) for a in d.vertices)
    objs.append(o)
print('Nursery geometry',len(objs),len(f),flush=True)
preview='--preview' in sys.argv
if not preview:
    with tempfile.TemporaryDirectory() as tmp:
        a,b=tmp+'/mesh.npz',tmp+'/uv.npy'
        np.savez(a,v=np.float32(v),f=np.uint32(f))
        subprocess.run([os.getenv('ATLAS_PYTHON','python3'),str(tools/'unwrap.py'),a,b],check=True)
        uv=np.load(b)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.max_bounces=6
sc.cycles.diffuse_bounces=4
sc.cycles.use_denoising=False
sc.cycles.sample_clamp_indirect=1.5
sc.world=bpy.data.worlds.new('Dusk')
sc.world.color=(.009,.012,.02)
mats={};idx=0
for o in objs:
    d=o.data
    k=o.name.split('_')[-1]
    if k not in mats:
        # Use the original board normal in Unity. Only albedo affects the diffuse bake.
        m=bake.palette[k]
        if m[0]=='Boards':bake.palette[k]=(*m[:4],0,m[5])
        mats[k]=bake.make(k)
        bake.palette[k]=m
    d.materials.append(mats[k])
    if k in ('Shade','Pane'):o.visible_shadow=False
    if not preview:
        layer=d.uv_layers.new(name="Lightmap")
        end=idx+len(d.loops)
        layer.data.foreach_set('uv',uv[idx:end].ravel())
        d.uv_layers.active_index=0
        d.uv_layers[0].active_render=True
        idx=end
if not preview:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(art/'Models/Nursery/Nursery.fbx'),use_selection=True,object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False,use_mesh_modifiers=False,path_mode='STRIP')
    info=[dict(name=k,baseMap=b,color=t,metal=m,rough=r,strength=n,emission=e) for k,(b,t,m,r,n,e) in bake.palette.items() if k in mats]
    (art/'Nursery.json').write_text(json.dumps(dict(materials=info,triangles=len(f)),indent=2))
lights=[((3.035,-3.44,1.716),56,(.62,.79,1),1.52,(-1,0,-.24)),
        ((.18,-2.77,2.255),32,(1,.842,.664),.218,None),
        ((-2.835,-4.23,1.282),10,(1,.678,.416),.112,None)]
for loc,power,color,size,axis in lights:
    bpy.ops.object.light_add(type='AREA' if axis else 'POINT',location=loc)
    light=bpy.context.object
    light.data.energy=power
    light.data.color=color
    if axis:
        light.rotation_euler=Vector(axis).to_track_quat('-Z','Y').to_euler()
        light.data.size=size
    else:light.data.shadow_soft_size=size
bpy.ops.object.camera_add()
sc.camera=bpy.context.object
if not preview:bpy.ops.wm.save_as_mainfile(filepath=str(tools/'Nursery.blend'))
sc.cycles.samples=10 if preview else 24
sc.camera.data.lens=17.5
sc.view_settings.exposure=.58
bake.render(sc,'Nursery.png',(0,-.485,1.59),(0,-3.94,1.057),1152,680)
