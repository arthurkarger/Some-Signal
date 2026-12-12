"""The relay house. Metres, Z up. Wall-local -Y points into the corridor."""
from math import pi, sin, cos, radians
import random
import bpy, bmesh
from mathutils import Vector, Matrix
from collections import defaultdict

rng=random.Random(4711)
H=2.58
pools=defaultdict(list)
lights=[]
def place(file,zone,x,y,angle=0):
    global transform,key
    key=file,zone
    transform=Matrix.Translation((x,y,0)) @ Matrix.Rotation(radians(angle),4,'Z')

def part(mat,verts,faces,bevel=0,uv=None,grain=None,smooth=False):
    pools[key+(mat,)].append(([transform @ Vector(v) for v in verts],faces,bevel,uv,grain,smooth))

def join_parts(k,parts):
    mesh=bpy.data.meshes.new('_'.join(k))
    bm=bmesh.new()
    tex=bm.loops.layers.uv.new('Surface')
    for verts,faces,b,uv,grain,smooth in parts:
        vv=[bm.verts.new(v) for v in verts]
        fs=[bm.faces.new([vv[i] for i in f]) for f in faces]
        if b:
            edges={e for f in fs for e in f.edges if e.is_manifold}
            bmesh.ops.bevel(bm,geom=list(edges),offset=b,segments=2 if b>=.006 else 1,affect='EDGES',profile=.5)
            # Bevel replaces original vertices, collect every newly created face.
            fs=[f for f in bm.faces if not f.tag]
        scale={'Boards':2.03,'Lime':2.,'Stucco':2.,'Damask':2.5,'Walnut':1.,'Oak':1.,'Trim':1.2}.get(k[2],.52)
        off=rng.uniform(0,4) if grain else 0
        for f in fs:
            f.tag=True
            f.normal_update()
            f.smooth=smooth and len(f.verts)==4
            nx,ny,nz=map(abs,f.normal)
            for j,l in enumerate(f.loops):
                x,y,z=l.vert.co
                if nz>=max(nx,ny): u,v=x,y
                elif nx>ny:u,v=y,z
                else:u,v=x,z
                if k[2]=='Boards':u,v=y,-x
                if grain=='h':u,v=v,-u
                vscale=.5 if k[2] in ('Walnut','Oak') else 1
                l[tex].uv=uv[j] if uv else (u/scale+off,v/(scale*vscale)+off)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(obj)
    return obj

def mill(m,x,y,z,w,d,h,b=.002,grain='v',omit=()):
    # Milled boards with selective open backs, not solid room primitives.
    vs=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    fs=[(0,1,5,4),(3,2,6,7),(2,0,4,6),(1,3,7,5),(4,5,7,6),(0,2,3,1)]
    part(m,vs,[f for i,f in enumerate(fs) if i not in omit],min(b,w*.36,d*.36,h*.36),grain=grain)

def face(m,x,y,z,w,h,tile=None):
    uv=None
    if tile is not None:
        s=1 if tile==-1 else .5
        u,v=(0,0) if tile==-1 else (s*(tile%2),s*(1-tile//2))
        uv=[(u+.003,v+.003),(u+s-.003,v+.003),(u+s-.003,v+s-.003),(u+.003,v+s-.003)]
    part(m,[(x-w/2,y,z-h/2),(x+w/2,y,z-h/2),(x+w/2,y,z+h/2),(x-w/2,y,z+h/2)],[(0,1,2,3)],uv=uv)

def turn(m,x,y,z,profile,n=16,axis='z',flute=0):
    # Profile samples are (axial distance, radius). Rings double as turned mouldings.
    vs=[]
    for a,r in profile:
        for j in range(n):
            R=r*(1+flute*(-1)**j)
            u,v=R*cos(2*pi*j/n),R*sin(2*pi*j/n)
            q=(u,v,a) if axis=='z' else ((u,-a,v) if axis=='front' else (a,u,v))
            vs.append((x+q[0],y+q[1],z+q[2]))
    fs=[(i+j,i+(j+1)%n,i+(j+1)%n+n,i+j+n) for i in range(0,len(vs)-n,n) for j in range(n)]
    fs.extend([tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))])
    part(m,vs,fs,smooth=not flute)

def sweep(m,path,r,n=8):
    vs=[]
    P=list(map(Vector,path))
    old=Vector((1,0,0))
    for i,p in enumerate(P):
        t=(P[min(len(P)-1,i+1)]-P[max(i-1,0)]).normalized()
        if abs(old.dot(t))>.99:old=t.orthogonal()
        w=t.cross(old).normalized()
        old=w.cross(t)
        vs.extend([p+r*(old*cos(2*pi*j/n)+w*sin(2*pi*j/n)) for j in range(n)])
    part(m,vs,[(i+j,i+(j+1)%n,i+(j+1)%n+n,i+j+n) for i in range(0,len(vs)-n,n) for j in range(n)],smooth=True)

def mould(m,a,b,section):
    # Open profile against wall, no hidden back or end caps.
    vs=[(x,-d,z) for z,d in section for x in (a,b)]
    part(m,vs,[(i,i+1,i+3,i+2) for i in range(0,len(vs)-2,2)],grain='h')

def run(a,b):
    x=(a+b)/2
    face('Lime',x,0,(H+.87)/2,b-a,H-.87)
    face('Damask',x,0,.435,b-a,.87)
    mould('Trim',a,b,[(0,.035),(.023,.035),(.032,.024),(.134,.024),(.14,.03),(.15,.03),(.156,.018),(.169,.014),(.174,0)])
    mould('Trim',a,b,[(.811,0),(.811,.018),(.827,.018),(.833,.027),(.854,.027),(.862,.039),(.88,.039),(.886,.027),(.893,0)])
    mould('Oak',a,b,[(.844,.0273),(.851,.0273)])

def wall(tag,x,y,angle,length,door=None,window=None):
    place('House',tag,x,y,angle)
    if door is not None:
        run(0,door-.46)
        run(door+.46,length)
        face('Lime',door,0,(H+2.11)/2,.92,H-2.11)
    elif window is not None:
        run(0,window-.5)
        run(window+.5,length)
        face('Lime',window,0,(H+2.29)/2,1,H-2.29)
        face('Damask',window,0,.45,1,.90)
        mould('Trim',window-.5,window+.5,[(0,.035),(.03,.035),(.04,.024),(.15,.024),(.17,0)])
    else:run(0,length)
    mould('Stucco',0,length,[(2.46,0),(2.46,.018),(2.48,.018),(2.488,.029),(2.5,.029),(2.514,.047),(2.538,.06),(2.548,.083),(2.56,.083),(2.56,.11),(H,.11)])

def rail(m,x,y,z,w,h,t,depth,b=.003):
    for i in (-1,1):
        mill(m,x+i*(w-t)/2,y,z,t,depth,h,b,omit=(1,))
        mill(m,x,y,z+i*(h-t)/2,w-2*t,depth,t,b,'h',(1,2,3))

def door(tag,x,y,angle):
    place('Door',tag,x,y,angle)
    face('Ink',0,.012,1.06,.94,2.12)
    for i in (-1,1):
        mill('Trim',i*.491,-.031,1.06,.097,.072,2.12,.006,omit=(1,5))
        mill('Oak',i*.516,-.069,1.065,.018,.019,2.13,.004,omit=(1,))
        mill('Walnut',i*.396,-.009,1.05,.09,.042,2.09,.004,omit=(1,))
        mill('Trim',i*.492,-.042,.108,.113,.086,.216,.004,omit=(1,5))
    mill('Trim',0,-.035,2.164,1.095,.079,.098,.006,'h',(1,))
    mill('Oak',0,-.068,2.199,1.126,.054,.026,.005,'h',(1,))
    mill('Walnut',0,-.009,1.05,.055,.042,2.09,.003,omit=(1,))
    for h,z in [(.138,.074),(.144,.95),(.099,2.046)]:
        mill('Walnut',0,-.009,z,.704,.042,h,.004,'h',(1,))
    for i in (-1,1):
        for z,h in [(.51,.738),(1.51,.979)]:
            x=i*.189
            face('Walnut',x,-.005,z,.328,h)
            rail('Oak',x,-.017,z,.325,h,.029,.033,.005)
            rail('Walnut',x,-.015,z,.256,h-.07,.023,.022,.004)
            mill('Walnut',x,-.011,z,.212,.024,h-.114,.005,omit=(1,))
    mill('Brass',.389,-.037,1.014,.065,.014,.197,.006,omit=(1,))
    turn('Brass',.389,-.043,1.047,[(0,.036),(.008,.036),(.012,.025),(.017,.016),(.044,.014),(.05,.025),(.067,.034),(.082,.035),(.094,.024),(.096,.012)],24,'front')
    turn('Ink',.389,-.044,.96,[(0,.006),(.002,.006)],12,'front')
    mill('Ink',.389,-.045,.952,.005,.002,.014,.0004)
    for z in (.23,1.06,1.88):
        turn('Brass',-.443,-.04,z,[(-.047,.009),(-.04,.011),(.04,.011),(.047,.009)],10)
    mill('Oak',0,-.06,.007,.89,.12,.014,.004,'h',(5,))

def picture(tag,x,y,a,z,w,h,index):
    place('Frame',tag,x,y,a)
    rail('Oak',0,-.035,z,w,h,.044,.06,.006)
    rail('Brass',0,-.061,z,w-.072,h-.072,.009,.012,.002)
    rail('Paper',0,-.036,z,w-.09,h-.09,.033,.012,.001)
    face('Prints',0,-.041,z,w-.152,h-.152,index)

def window():
    place('Window','Bay',0,9.32)
    face('Night',0,.128,1.595,1.025,1.41,3)
    rail('Trim',0,.047,1.595,1.092,1.485,.065,.169,.004)
    rail('Stucco',0,-.028,1.595,1.157,1.563,.061,.069,.004)
    for x in (-.165,.165):
        mill('Trim',x,.061,1.6,.032,.095,1.37,.003)
    for z in (1.244,1.58,1.92):
        mill('Trim',0,.035,z,.966,.075,.034,.003,'h')
    mill('Stucco',0,-.071,.902,1.226,.223,.061,.008,'h',(1,))
    mill('Trim',0,-.027,.836,1.077,.072,.079,.004,'h',(1,))
    for i in (-1,1):
        turn('Brass',i*.32,-.087,.934,[(0,.022),(.006,.025),(.009,.019),(.027,.013)],12)

def lamp(tag,x,y,angle,power):
    place('Sconce',tag,x,y,angle)
    turn('Brass',0,0,1.87,[(0,.094),(.015,.095),(.024,.083),(.027,.06),(.045,.047),(.053,.023)],28,'front')
    sweep('Brass',[(0,-.04,1.87),(0,-.075,1.85),(0,-.116,1.81),(0,-.164,1.803),(0,-.209,1.824),(0,-.233,1.86),(0,-.235,1.938)],.013,12)
    turn('Brass',0,-.235,1.928,[(-.044,.026),(-.024,.031),(-.019,.023),(0,.026),(.022,.079),(.029,.083),(.041,.083)],24)
    turn('Opal',0,-.235,1.965,[(0,.068),(.033,.093),(.078,.107),(.172,.109),(.22,.092),(.249,.066),(.26,.035)],40,flute=.026)
    turn('Brass',0,-.235,2.221,[(0,.042),(.012,.041),(.023,.021),(.034,.015),(.048,.009)],18)
    lights.append((transform @ Vector((0,-.235,2.083)),power))

def cabinet():
    place('Cabinet','Desk',-.96,5.93,90)
    for i in (-1,1):
        for y in (-.103,-.439):
            turn('Oak',i*.504,y,0,[(0,.032),(.018,.038),(.029,.033),(.043,.023),(.13,.039),(.15,.036),(.17,.047),(.205,.047)],12)
    mill('Walnut',0,-.268,.514,1.103,.413,.641,.008,omit=(1,4))
    for z in (.205,.8):
        mill('Oak',0,-.263,z,1.16,.462,.059,.008,'h',(1,))
    mill('Walnut',0,-.267,.85,1.208,.487,.05,.009,'h',(1,5))
    for j in range(3):
        z=.324+j*.18
        mill('Walnut',0,-.486,z,1.016,.044,.166,.005,'h',(1,))
        rail('Oak',0,-.508,z,.976,.138,.012,.013)
        for x in (-.28,.28):
            for i in (-1,1):
                turn('Brass',x+i*.05,-.508,z,[(0,.019),(.006,.018),(.013,.011),(.02,.009)],12,'front')
            sweep('Brass',[(x-.05,-.527,z),(x-.047,-.548,z-.019),(x-.031,-.551,z-.027),(x+.031,-.551,z-.027),(x+.047,-.548,z-.019),(x+.05,-.527,z)],.005)
    # Bakelite receiver, routed surround, silk-screen frequency scale, knurled knobs.
    mill('Ink',-.124,-.248,.89,.462,.21,.03,.006)
    mill('Walnut',-.124,-.25,1.034,.527,.234,.279,.018)
    rail('Brass',-.124,-.373,1.034,.496,.249,.011,.014)
    face('Grille',-.124,-.37,1.075,.468,.141,-1)
    mill('Ink',-.124,-.372,.962,.472,.013,.081,.003)
    face('Dial',-.124,-.38,.964,.296,.047,-1)
    for x in (-.32,.072):
        turn('Brass',x,-.373,.96,[(0,.033),(.011,.032),(.014,.029)],24,'front')
        turn('Ink',x,-.385,.96,[(0,.025),(.026,.025),(.028,.022)],32,'front',.045)
        turn('Brass',x,-.413,.96,[(0,.016),(.002,.015)],20,'front')
    for i in range(6):
        mill('Brass',-.28+.028*i,-.282,1.182,.021,.05,.023,.003)
    sweep('Ink',[(-.33,-.144,.976),(-.42,-.108,.907),(-.502,-.132,.883),(-.58,-.225,.883),(-.613,-.237,.858),(-.63,-.21,.629),(-.672,-.132,.075),(-.71,-.081,.019)],.004)
    for i in range(4):
        mill('Paper' if i%2 else 'Oak',.345+i*.004,-.281,.893+i*.036,.214,.254,.034,.002)
        mill('Paper',.345+i*.004,-.409,.893+i*.036,.193,.004,.022,.001)
    turn('Jade',.338,-.256,1.02,[(0,.041),(.012,.047),(.064,.069),(.092,.067),(.118,.041),(.151,.024),(.18,.025),(.184,.031),(.194,.031),(.195,.02)],24)
    for j in range(7):
        a=rng.random()*2*pi
        p=Vector((.338,-.256,1.21))
        end=p+Vector((.132*cos(a),.117*sin(a),rng.uniform(.15,.32)))
        sweep('Oak',[p,p.lerp(end,.45)+Vector((.017,0,0)),end],.002,5)
        for i in range(1,5):
            q=p.lerp(end,i/5)
            v=Vector((cos(a+i),sin(a+i),.6))
            u=Vector((-v.y,v.x,.3))*.015
            mid=q+v*.036
            leaf=[q,mid-u,q+v*.086,mid+u,mid+Vector((0,0,.009))]
            part('Leaf',leaf,[(k,(k+1)%4,4) for k in range(4)])

def radiator():
    place('Cabinet','Heat',4.26,7.4,180)
    for z in (.18,.644):
        turn('Trim',0,-.138,z,[(-.594,.024),(.594,.024)],14,'x')
    for i in range(13):
        x=(i-6)*.078
        mill('Trim',x,-.141,.414,.055,.162,.553,.023)
        mill('Trim',x,-.219,.415,.022,.016,.478,.006)
    for i in (-1,1):
        sweep('Brass',[(i*.587,-.138,.18),(i*.62,-.138,.17),(i*.63,-.138,.14),(i*.63,-.138,0)],.015)
        turn('Brass',i*.571,-.138,.644,[(-.033,.028),(0,.035),(.033,.028)],12)
        turn('Ink',i*.571,-.138,.66,[(0,.009),(.041,.009),(.045,.044),(.057,.044)],16,flute=.09)

def build():
    for i,(x0,y0,x1,y1) in enumerate([(-.96,0,.96,3.78),(-.96,3.78,.96,7.4),(-.96,7.4,.96,9.32),(.96,7.4,3.65,9.32),(3.65,7.4,6.6,9.32)]):
        place('House','Span'+str(i),0,0)
        for z,m in [(0,'Boards'),(H,'Stucco')]:
            pts=[(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)]
            part(m,pts,[(0,1,2,3) if not z else (3,2,1,0)])
    wall('In',.96,0,180,1.92,.96)
    wall('Left',-.96,0,90,4.25)
    wall('Desk',-.96,4.25,90,5.07)
    wall('Side',.96,7.4,-90,7.4,2.7)
    wall('Turn',-.96,9.32,0,2.74,window=.96)
    wall('Gallery',1.78,9.32,0,4.82)
    wall('Heat',6.6,7.4,180,5.64)
    wall('End',6.6,9.32,-90,1.92,.96)
    door('In',0,0,180)
    door('Side',.96,4.7,-90)
    door('End',6.6,8.36,-90)
    window()
    picture('Coast',.96,2.32,-90,1.526,.784,.607,0)
    picture('Woods',-.96,3.9,90,1.59,.507,.659,2)
    picture('Peak',-.96,5.91,90,1.714,.837,.531,1)
    picture('Pier',2.18,9.32,0,1.55,.57,.68,0)
    picture('Trees',5.14,9.32,0,1.562,.483,.528,2)
    cabinet()
    radiator()
    lamp('Entry',-.96,2.65,90,28)
    lamp('Desk',-.96,6.87,90,19)
    lamp('End',3.49,9.32,0,26)
    for tag,x,y,a in [('Power',.96,4.024,-90),('Plate',6.6,7.64,-90)]:
        place('Sconce',tag,x,y,a)
        mill('Stucco',0,-.01,1.163,.087,.021,.142,.005,omit=(1,))
        mill('Ink',0,-.022,1.163,.025,.012,.05,.002)
        mill('Trim',0,-.033,1.155,.012,.02,.024,.003)
        for z in (1.108,1.218):
            turn('Brass',0,-.021,z,[(0,.004),(.002,.003)],8,'front')
    return [join_parts(k,v) for k,v in pools.items()]
