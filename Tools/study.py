"""Relay house study, Blender 4.3. Metres, +Z up, keyed to the existing End jamb."""
from pathlib import Path
import bpy, sys, os, math, random, subprocess, tempfile, json
from math import sin,cos,pi
from mathutils import Vector, Matrix
import numpy as np
tools=Path(__file__).resolve().parent
sys.path.insert(0,str(tools))
import interior as room, bake
from interior import mill,turn,rail,sweep,face,part,place
art=bake.art
rng=random.Random(181)
bpy.ops.wm.read_factory_settings(use_empty=True)

def zone(label,x,y,a=0):
    place("Study",label,x,y,a)

def transplant(fn, x,y,angle,ox,oy,label):
    # Use the house's moulding and fabric profiles, in a new coordinate system.
    old=room.pools
    room.pools=type(old)(list)
    fn()
    m=Matrix.Translation((x,y,0))@Matrix.Rotation(math.radians(angle),4,'Z')@Matrix.Translation((-ox,-oy,0))
    for (_,_,mat),parts in room.pools.items():
        for v,*rest in parts:
            old["Study",label,mat].append(([m@q for q in v],*rest))
    room.pools=old

def reveal(x,y):
    zone('Reveal',x,y,90)
    for s in [-1,1]:
        mill('Trim',s*.47,.07,1.055,.058,.16,2.11,.003)
        mill('Trim',s*.49,-.026,1.065,.095,.059,2.13,.006)
        mill('Oak',s*.518,-.057,1.065,.016,.018,2.13)
    mill('Trim',0,.051,2.125,1.08,.208,.07,.006)
    mill('Oak',0,.083,.006,.91,.197,.012,.003,'h')
    # Reverse of the same fielded door, including a solid core and the inside knob.
    zone('Leaf',x-.122,y,90)
    mill('Walnut',0,.008,1.054,.881,.028,2.084,.003)
    for i in (-1,1):
        for z,h in [(.51,.738),(1.51,.979)]:
            x=i*.189
            rail('Oak',x,-.017,z,.325,h,.029,.033,.005)
            rail('Walnut',x,-.015,z,.256,h-.07,.023,.022,.004)
            mill('Walnut',x,-.011,z,.212,.024,h-.114,.005)
    mill('Brass',-.389,-.016,1.014,.065,.015,.197,.005)
    turn('Brass',-.389,-.023,1.047,[(0,.036),(.009,.036),(.02,.015),(.045,.015),(.06,.033),(.078,.035),(.094,.022),(.097,.008)],28,'front')

def shell():
    room.wall("North",6.75,10.38,0,3.9)
    room.wall("South",10.65,6.34,180,3.9)
    room.wall("East",10.65,10.38,-90,4.04,window=1.58)
    room.wall("West",6.75,6.34,90,4.04,door=2.02)
    zone("Planks",0,0)
    for z,mat in [(0,'Boards'),(2.58,'Stucco')]:
        part(mat,[(6.75,6.34,z),(10.65,6.34,z),(10.65,10.38,z),(6.75,10.38,z)],[(0,1,2,3) if not z else (3,2,1,0)])
    transplant(room.window,10.65,8.8,-90,0,9.32,'Sash')
    transplant(room.curtains,10.65,8.8,-90,0,9.32,'Curtains')
    reveal(6.75,8.36)
    room.picture("StudyEtching",7.49,10.38,0,1.51,.71,.87,1)
    room.picture("StudyHill",6.75,7.21,90,1.57,.48,.67,2)
    zone("Rug",8.82,8.56,-4)
    mill("Indigo",0,0,.004,1.74,2.14,.008,.002)
    for s in (-1,1):
        for t in (0,.049,.064):
            mill("Flap",s*(.824-t),0,.0084,.007,2.052-t*2,.0006,0)
            mill("Flap",0,s*(1.024-t),.0084,1.648-t*2,.007,.0006,0)

def handle(x,y,z):
    for s in (-1,1):
        turn('Brass',x+s*.053,y,z,[(0,.015),(.004,.015),(.008,.008)],12,'front')
    sweep('Brass',[(x-.053,y,z),(x-.053,y-.027,z-.012),(x-.034,y-.032,z-.026),(x+.034,y-.032,z-.026),(x+.053,y-.027,z-.012),(x+.053,y,z)],.004)

def desk():
    zone('Bureau',9.76,8.72,-90)
    for x in (-.663,.663):
        for y in (-.26,.26):
            turn('Oak',x,y,.008,[(0,.037),(.032,.041),(.046,.028),(.103,.039),(.135,.046)],16)
        mill('Oak',x,0,.424,.393,.616,.57,.006)
        for z in (.143,.69):
            mill('Walnut',x,0,z,.429,.668,.044,.006,'h')
        for j in range(3):
            z=.249+j*.168
            mill('Walnut',x,-.316,z,.372,.045,.155,.004,'h')
            rail('Oak',x,-.339,z,.34,.126,.014,.009,.002)
            handle(x,-.34,z)
    mill('Oak',0,.275,.493,1,.032,.36)
    mill('Walnut',0,-.012,.648,.921,.599,.111,.004,'h')
    for x in (-.29,.29):handle(x,-.315,.65)
    mill('Walnut',0,0,.738,1.814,.74,.066,.009,'h')
    mill('Oak',0,0,.771,1.84,.751,.023,.008,'h')
    mill('Jade',0,-.035,.784,.78,.5,.003,.001)
    for i in range(5):
        zone('Notes',9.68+rng.uniform(-.026,.02),8.78+rng.uniform(-.044,.044),-90+rng.uniform(-12,11))
        sheet(.787+i*.0012)
    zone('Pens',9.68,8.43,-114)
    turn('Ink',0,0,.795,[(-.071,.004),(-.06,.007),(.064,.007),(.076,.002)],12,'x')
    turn('Brass',0,0,.795,[(.032,.0075),(.037,.0075)],12,'x')
    turn('Porcelain',.27,-.086,.784,[(0,.041),(.007,.043),(.099,.047),(.102,.045),(.101,.041),(.022,.035)],28)
    turn('Ink',.27,-.086,.849,[(0,.041),(.002,.041)],24)
    sweep('Porcelain',[(.305,-.086,.87),(.337,-.086,.864),(.345,-.086,.84),(.336,-.086,.817),(.305,-.086,.812)],.006)
    zone('Task',9.97,9.28,-64)
    turn("Bronze",0,0,.783,[(0,.104),(.012,.105),(.027,.083),(.032,.049),(.05,.029)],32)
    sweep('Brass',[(0,0,.803),(0,0,1.132),(0,-.017,1.18),(0,-.047,1.21),(0,-.08,1.22),(0,-.184,1.22),(0,-.195,1.207)],.009)
    turn('Jade',0,-.195,1.09,[(0,.139),(.013,.14),(.023,.13),(.087,.079),(.093,.062),(.12,.03)],36)
    turn('Silk',0,-.195,1.087,[(0,.124),(.006,.124)],32)
    for i in range(3):
        zone('Ledger',9.66,9.36,-85+i*6)
        mill(['Oak','Indigo','Wine'][i],0,0,.804+i*.043,.193,.278,.042,.004)
        mill('Paper',.002,-.006,.804+i*.043,.18,.273,.032,.001)

def sheet(z):
    w,h=.106,.143
    part('Copy',[(-w,-h,z),(w,-h,z),(w,h,z),(-w,h,z)],[(0,1,2,3)],uv=[(0,0),(1,0),(1,1),(0,1)])

def chair():
    zone('Chair',8.742,8.545,75)
    for s in (-1,1):
        for d in (-1,1):
            turn('Oak',s*.199,d*.188,.009,[(0,.019),(.04,.024),(.053,.018),(.354,.027),(.409,.026)],12)
        mill('Walnut',s*.193,0,.371,.043,.41,.078,.004)
        sweep('Oak',[(s*.202,.19,.376),(s*.21,.223,.72),(s*.21,.26,.958)],.021,12)
        mill('Oak',0,s*.18,.38,.41,.04,.064)
        mill('Oak',s*.20,0,.156,.021,.37,.027)
    mill('Walnut',0,0,.426,.478,.449,.052,.013)
    mill('Wine',0,-.008,.464,.44,.418,.064,.022)
    mill('Walnut',0,.258,.922,.479,.051,.103,.013)
    for i in range(-3,4):
        x=i*.052
        sweep('Oak',[(x,.192,.44),(x,.234,.65),(x,.221,.8),(x,.251,.902)],.011,10)
    for i in range(15):
        turn('Brass',(i-7)*.028,-.218,.462,[(0,.004),(.003,.003)],8,'front')

def phone():
    zone('Telephone',9.722,8.078,-104)
    turn('Ink',0,0,.784,[(0,.118),(.013,.127),(.029,.121),(.062,.097),(.086,.093)],40)
    turn('Bronze',0,-.014,.87,[(0,.078),(.006,.077),(.009,.067)],36)
    turn('Flap',0,-.014,.88,[(0,.047),(.002,.047)],32)
    for j in range(10):
        a=j*.52
        x,y=.055*sin(a),-.014+.055*cos(a)
        turn('Ink',x,y,.88,[(0,.011),(.002,.011)],12)
    for s in (-1,1):
        mill('Ink',s*.077,.067,.901,.022,.05,.105,.007)
        turn('Ink',s*.119,.055,.892,[(0,.039),(.012,.041),(.018,.038),(.026,.033),(.069,.023)],20)
    sweep('Ink',[(-.119,.055,.941),(-.102,.055,.967),(-.084,.055,.981),(0,.055,.986),(.084,.055,.981),(.102,.055,.967),(.119,.055,.941)],.018,14)
    sweep('Ink',[(.12,.053,.94),(.173,.055,.938),(.191,.057,.875),(.19,.051,.814)]+[(.188+.008*sin(i*.93),.05-i*.001,.797+.008*cos(i*.93)) for i in range(173)]+[(.16,-.154,.788),(.102,-.146,.79),(.084,-.075,.81)],.0027,6)

def library():
    for k in range(3):
        zone("Stack"+str(k),7.51+k*.981,6.56,180)
        mill("Oak",0,.154,1.096,.976,.036,2.172,.002)
        for s in [-1,1]:
            mill("Walnut",s*.464,0,1.1,.051,.326,2.2,.006)
            mill("Oak",s*.464,-.166,1.1,.033,.022,2.13,.003)
        for z,w in [(.077,.079),(.14,.032),(2.18,.054),(2.224,.051)]:
            mill("Walnut",0,-.016,z,.98,.396,w,.005,'h')
        for j in range(6):
            h=.17+j*.334
            mill("Walnut",0,0,h,.89,.339,.027,.003,'h')
            mill("Oak",0,-.171,h,.89,.014,.032,.003,'h')
            x=-.431
            stop=rng.uniform(.205,.409)
            if (j+k)%4==0:
                stop=.064
                for t in range(2):
                    mill('Flap',.274,-.016,h+.08+t*.136,.287,.263,.13,.003)
                    mill('Bronze',.274,-.151,h+.08+t*.136,.101,.007,.05)
                    mill('Paper',.274,-.156,h+.08+t*.136,.085,.004,.038)
            group=rng.choice(['Indigo','Wine','Oak','Jade','Ink'])
            while x<stop:
                w=rng.uniform(.029,.072)
                height=rng.uniform(.182,.295)
                if rng.random()<.36:group=rng.choice(['Indigo','Wine','Oak','Jade','Ink','Bronze'])
                y=rng.uniform(-.159,-.112)
                z=h+.014+height*.5
                mill(group,x+w/2,y+.105,z,w,.21,height,.003)
                mill('Flap',x+w/2,y+.11,z+height*.5,w-.006,.201,.001,0)
                for t in (.22,.77):
                    mill('Brass',x+w/2,y-.0006,h+.014+t*height,w-.005,.001,.003,0)
                if rng.random()<.33:mill("Paper",x+w/2,y-.001,z,w*.68,.001,.043,0)
                x+=w+.0015
    zone('Transmitter',9.167,10.025)
    mill('Walnut',0,0,.41,1.57,.49,.74,.008)
    mill('Oak',0,0,.798,1.66,.565,.06,.007)
    for x in [-.52,0,.52]:
        mill("Walnut",x,-.26,.414,.502,.04,.653,.004)
        rail("Oak",x,-.282,.414,.456,.603,.03,.024)
        handle(x,-.291,.65)
    mill('Ink',-.313,.009,1.05,.804,.391,.442,.014)
    rail('Bronze',-.313,-.19,1.05,.8,.434,.029,.043)
    mill('Jade',-.313,-.194,1.05,.749,.027,.376,.005)
    face('Dial',-.401,-.209,1.151,.422,.083,-1)
    for i in range(9):
        x=-.64+.079*i
        turn('Brass',x,-.207,.971,[(0,.031),(.009,.03)],16,'front')
        turn('Ink',x,-.214,.971,[(0,.024),(.029,.025),(.036,.02)],24,'front',.055)
        mill("Flap",x,-.251,.982,.002,.001,.011,0)
        mill("Bronze",x,-.21,.904,.046,.008,.014)
    turn('Ink',-.059,-.208,1.147,[(0,.081),(.03,.08),(.042,.073)],36,'front',.025)
    turn('Brass',-.059,-.251,1.147,[(0,.05),(.003,.048)],36,'front')
    for i in range(2):
        mill('Walnut',.393,.013,.979+i*.289,.538,.354,.279,.012)
        face('Grille',.393,-.166,1.02+i*.289,.475,.151,-1)
        face('Dial',.393,-.166,.904+i*.289,.28,.054,-1)
        for s in [-1,1]:
            turn('Brass',.393+s*.193,-.166,.902+i*.289,[(0,.034),(.034,.032),(.04,.029)],24,'front')
    for i in range(12):
        mill("Bronze",-.57+.039*i,0,1.273,.017,.23,.006,.001)
    sweep("Ink",[(.6,.078,1.4),(.659,.136,1.54),(.641,.152,1.66),(.518,.21,1.732),(.125,.246,1.76),(-.136,.24,1.534),(-.131,.138,1.26)],.006)
    # Carbon microphone on a cast stand with a slotted front.
    turn('Bronze',.146,-.19,.83,[(0,.072),(.017,.073),(.028,.046),(.033,.01),(.266,.009)],24)
    mill('Bronze',.146,-.19,1.149,.083,.062,.134,.021)
    for i in range(7):mill('Ink',.146,-.222,1.11+.013*i,.056,.004,.005)
    zone("Board",9.128,10.316)
    mill("Walnut",0,0,1.918,1.58,.038,.71)
    rail("Oak",0,-.024,1.918,1.596,.737,.035,.033)
    for i in range(7):
        zone('Post',8.51+i*.20,10.29-i*.002)
        h=rng.uniform(1.86,2)
        face("Copy" if i%3 else "Prints",0,0,h,.19,.26,-1 if i%3 else i%4)
        turn('Brass',0,0,h+.109,[(0,.006),(.007,.006)],10,'front')

def overhead():
    zone("Shade",8.562,8.387)
    turn("Bronze",0,0,2.199,[(0,.037),(.074,.027),(.08,.006),(.301,.006),(.325,.09),(.381,.09)],32)
    turn("Silk",0,0,2.057,[(0,.047),(.015,.109),(.079,.185),(.122,.187),(.146,.124),(.15,.031)],48,flute=.033)
    turn("Bronze",0,0,2.14,[(0,.19),(.015,.192),(.022,.187)],48)
    turn("Brass",0,0,2.038,[(0,.014),(.01,.019),(.023,.053)],24)

bath='--bath' in sys.argv
name='Bath' if bath else 'Study'
folder=art/'Models/Bath' if bath else art/'Models'
folder.mkdir(exist_ok=True)
if bath:
    import bathroom
    bathroom.key(folder)
    bathroom.build(transplant,reveal)
else:
    bake.palette.update(Indigo=('Linen','455365',0,1,.42,0),Wine=('Patina','792f23',0,.85,.27,0),Copy=('Copy','fffaf0',0,.84,0,0))
    shell()
    desk()
    chair()
    phone()
    library()
    overhead()
objs=[]
for (_,tag,mat),parts in room.pools.items():
    obj=room.join_parts((name,tag,mat),parts)
    objs.append(obj)
    mod=obj.modifiers.new("Weighted bevel normals",'WEIGHTED_NORMAL')
    mod.keep_sharp=True
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
print(name,len(objs),sum(len(o.data.polygons) for o in objs),'triangles',flush=True)
v,f=[],[]
for o in objs:
    f.extend([[i+len(v) for i in p.vertices] for p in o.data.polygons])
    v.extend(tuple(a.co) for a in o.data.vertices)
with tempfile.TemporaryDirectory() as tmp:
    a,b=tmp+'/mesh.npz',tmp+'/uv.npy'
    np.savez(a,v=np.float32(v),f=np.uint32(f))
    subprocess.run([os.getenv('ATLAS_PYTHON','python3'),str(tools/'unwrap.py'),a,b],check=True)
    uv=np.load(b)
idx=0
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.max_bounces=6
sc.cycles.diffuse_bounces=4
sc.cycles.samples=32
sc.cycles.use_denoising=False
sc.world=bpy.data.worlds.new('November')
sc.world.color=(.002,.003,.005)
mats={}
for o in objs:
    d=o.data
    k=o.name.split('_')[-1]
    if k not in mats:mats[k]=bake.make(k)
    d.materials.append(mats[k])
    if k=='Silk':o.visible_shadow=False
    layer=d.uv_layers.new(name="Lightmap")
    end=idx+len(d.loops)
    layer.data.foreach_set('uv',uv[idx:end].ravel())
    d.uv_layers.active_index=0
    d.uv_layers[0].active_render=True
    idx=end
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False,use_mesh_modifiers=False,path_mode='STRIP')
info=[dict(name=k,baseMap=b,color=t,metal=m,rough=r,strength=n,emission=e) for k,(b,t,m,r,n,e) in bake.palette.items() if k in mats]
(art/(name+'.json')).write_text(json.dumps(dict(materials=info,triangles=len(f)),indent=2))
lights=[
    ((10.58,8.8,1.64),17,(.61,.78,1),.94,(-1,0,0)),
    ((8.562,8.387,2.145),13,(.93,.972,1),.159,None),
    ((9.795,9.192,1.077),4,(1,.893,.748),.207,(0,0,-1))]
for loc,power,color,size,axis in (bathroom.lights if bath else lights):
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
bpy.ops.wm.save_as_mainfile(filepath=str(tools/(name+'.blend')))
sc.cycles.samples=8
sc.camera.data.lens=18
if bath:
    sc.camera.data.lens=14
    bake.render(sc,'Bath.png',(1.19,4.67,1.59),(3.58,4.66,1.15),1120,650)
else:
    bake.render(sc,'Study.png',(6.92,8.37,1.61),(9.76,8.58,1.23),1040,570)
