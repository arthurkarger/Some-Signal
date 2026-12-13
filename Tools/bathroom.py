"""Blender authoring for the side room. Run study.py with -- --bath."""
import bpy
from math import pi, sin, cos, copysign
import bake, interior as room
from interior import mill, turn, rail, sweep, part, face, mould

def at(tag,x,y,a=0):
    room.place("Bath",tag,x,y,a)

def key(folder):
    # 129 mm warded key with an open oval bow, turned collar and notched bit.
    at('Key',0,0)
    for radius,wire in [(.022,.0038),(.0168,.0016)]:
        sweep('Brass',[(radius*cos(i*pi/16),0,.042+radius*.84*sin(i*pi/16)) for i in range(33)],wire)
    turn('Brass',0,0,-.066,[(0,.004),(.003,.005),(.062,.005),(.063,.008),
         (.066,.008),(.067,.006),(.071,.006),(.072,.008),(.076,.008),
         (.078,.005),(.085,.007),(.094,.005)],16)
    for x,z,w,h in [(.009,-.049,.012,.022),(.017,-.056,.009,.008),(.018,-.042,.011,.006)]:
        mill('Brass',x,0,z,w,.005,h,.0008)
    obj=room.join_parts(('Bath','Key','Brass'),room.pools.pop(('Bath','Key','Brass')))
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(folder/'Key.fbx'),use_selection=True,object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False)
    bpy.data.objects.remove(obj,do_unlink=True)

def shell(transplant,reveal):
    at('Floor',1.11,3.4)
    for z,m in [(-.006,'Grout'),(2.58,'Stucco')]:
        part(m,[(0,0,z),(3,0,z),(3,2.6,z),(0,2.6,z)],[(0,1,2,3) if z<0 else (3,2,1,0)])
    # Octagonal encaustic field, small dark inserts, bevels and continuous grout bed.
    for i in range(15):
        for j in range(13):
            x,y=.1+.2*i,.1+.2*j
            pts=[(-.07,-.099),(.07,-.099),(.099,-.07),(.099,.07),(.07,.099),(-.07,.099),(-.099,.07),(-.099,-.07)]
            part('Bone',[(x+u,y+v,z) for z in (0,-.006) for u,v in pts],
                 [tuple(range(8))]+[(k,k+8,(k+1)%8+8,(k+1)%8) for k in range(8)],.0008)
            def inset(a,b):
                t=.027
                part('Jade',[(a-t,b,0),(a,b-t,0),(a+t,b,0),(a,b+t,0)],[(0,1,2,3)])
            if i and j:inset(x-.1,y-.1)
    for tag,x,y,angle,span in [('South',4.11,3.4,180,3),('North',1.11,6,0,3),
                                ('West',1.11,3.4,90,2.6),('East',4.11,6,-90,2.6)]:
        at(tag,x,y,angle)
        segments=[(0,span)]
        if tag=='West':
            segments=[(0,.84),(1.76,2.6)]
            face('Lime',1.3,0,2.345,.92,.47)
        if tag=='East':
            segments=[(0,.8),(1.8,2.6)]
            face('Lime',1.3,0,2.435,1,.29)
            face('Grout',1.3,0,.45,1,.9)
            segments.append((.8,1.8))
        for a,b in segments:
            under=tag=='East' and a==.8
            if not under:
                face('Lime',(a+b)/2,0,1.935,b-a,1.29)
                face('Grout',(a+b)/2,0,.645,b-a,1.29)
                mould('Celadon',a,b,[(1.248,.006),(1.26,.026),(1.283,.027),(1.298,.014),(1.305,0)])
            mould('Jade',a,b,[(0,.023),(.053,.023),(.064,.018),(.069,0)])
            n=round((b-a)/.25)
            width=(b-a)/n
            for row in range(7 if under else 10):
                for col in range(n+row%2):
                    l=max(0,col-.5*(row%2))
                    r=min(n,col+1-.5*(row%2))
                    mill('Jade' if row==9 else 'Celadon',a+width*(l+r)/2,-.006,.124+row*.12,
                         (r-l)*width-.003,.012,.117,.0015,omit=(1,))
        mould('Stucco',0,span,[(2.46,0),(2.46,.02),(2.49,.02),(2.5,.033),(2.54,.062),
                                (2.55,.086),(2.565,.086),(2.58,.11)])
    transplant(room.window,4.11,4.7,-90,0,9.32,'Sash')
    reveal(1.11,4.70)

def vessel(mat,x,y,profile,n=48,exponent=.8,closed=False):
    # Horizontal superellipses through the foot, outside, rolled rim and bowl.
    def shape(v):return copysign(abs(v)**exponent,v)
    pts=[(x+a*shape(cos(k*2*pi/n)),y+b*shape(sin(k*2*pi/n)),h)
         for h,a,b in profile for k in range(n)]
    m=len(pts)
    f=[(i+k,i+(k+1)%n,(i+(k+1)%n+n)%m,(i+k+n)%m) for i in range(0,m if closed else m-n,n) for k in range(n)]
    if not closed:f.extend([tuple(reversed(range(n))),tuple(range(m-n,m))])
    part(mat,pts,f,smooth=True)

def taps(x,y,z):
    for i in (-1,1):
        a=x+i*.102
        turn('Brass',a,y,z,[(0,.029),(.008,.029),(.014,.017),(.039,.016),(.042,.01),(.062,.009)])
        sweep('Nickel',[(a-.036,y,z+.06),(a+.036,y,z+.06)],.007)
        sweep('Nickel',[(a,y-.028,z+.06),(a,y+.028,z+.06)],.007)
        turn('Ivory',a,y,z+.064,[(0,.011),(.005,.01)])
    turn('Brass',x,y,z,[(0,.028),(.009,.028),(.019,.014),(.09,.014)])
    sweep('Brass',[(x,y,z+.08),(x,y,z+.136),(x,y-.014,z+.16),(x,y-.039,z+.174),
                   (x,y-.113,z+.174),(x,y-.154,z+.159),(x,y-.161,z+.127)],.012,14)
    turn('Nickel',x,y-.161,z+.116,[(0,.016),(.021,.016)])

def tub():
    at('Rolltop',3.06,5.54)
    vessel('Ivory',0,0,[(.13,.59,.255),(.154,.656,.28),(.24,.705,.309),(.56,.799,.361),
           (.589,.818,.384),(.596,.851,.396),(.619,.859,.4),(.639,.846,.393),
           (.643,.747,.361),(.635,.728,.337),(.589,.719,.329),(.271,.585,.255),
           (.215,.53,.212),(.19,.47,.169)],64,.79)
    for s in (-1,1):
        for t in (-1,1):
            turn('Bronze',s*.535,t*.216,0,[(0,.034),(.023,.046),(.053,.035),(.068,.022),(.154,.055),(.192,.068)],16,flute=.06)
    turn('Nickel',-.386,0,.19,[(0,.036),(.005,.036)],24)
    at('Shower',2.295,5.54,90)
    taps(0,0,.645)
    sweep('Brass',[(0,.049,.626),(0,.049,1.865),(0,.04,1.92),(0,-.017,1.955),
        (0,-.252,1.955),(0,-.286,1.914),(0,-.286,1.875)],.012,12)
    turn('Brass',0,-.286,1.818,[(0,.102),(.009,.105),(.018,.101),(.037,.06),(.065,.016)],32)
    at('Drape',3.06,5.144)
    turn('Nickel',-.93,0,2.122,[(0,.012),(1.86,.012)],16,'x')
    for x in (-.91,.91):turn('Nickel',x,0,2.122,[(0,.009),(.434,.009),(.437,.027),(.458,.027)])
    for j in range(9):
        sweep('Brass',[(.27+j*.076,.029*cos(k*pi/10),2.102+.049*sin(k*pi/10)) for k in range(21)],.0029)
    w,h=97,18
    folds=[]
    for j in range(h):
        v=j/(h-1)
        for i in range(w):
            u=i/(w-1)
            folds.append((.23+.68*u+.035*v*sin(u*5+1),.044*sin(16*pi*u+.43*v)+.012*sin(53*u+v)-.043*v,
                        2.061-v*1.786-.012*cos(16*pi*u)+.021*sin(u*10)*v))
    part('Linen',folds,[(i,i+w,i+w+1,i+1) for i in range(w*(h-1)) if i%w<w-1],
         uv=[(i/(w-1)*2,j/(h-1)*3) for j in range(h) for i in range(w)],smooth=True)

def vanity():
    at('Vanity',2.28,3.4,180)
    for x in (-.414,.414):
        for y in (-.09,-.464):
            turn('Oak',x,y,0,[(0,.029),(.043,.034),(.066,.022),(.147,.036)])
    mill('Walnut',0,-.269,.466,.971,.483,.68,.007)
    for s in (-1,1):
        mill('Oak',s*.236,-.519,.47,.463,.044,.611,.006)
        rail('Walnut',s*.236,-.545,.47,.408,.54,.026,.022,.004)
        turn('Brass',s*.061,-.545,.61,[(0,.024),(.011,.009),(.038,.018),(.044,.014)],16,'front')
    mill('Bone',0,-.294,.817,1.056,.557,.058,.012)
    vessel('Ivory',0,-.331,[(.844,.217,.124),(.891,.281,.17),(.936,.308,.193),(.952,.303,.189),
            (.955,.278,.171),(.948,.27,.163),(.883,.19,.104),(.866,.072,.044)])
    turn('Nickel',0,-.33,.866,[(0,.029),(.005,.029)])
    taps(0,-.103,.858)
    mill('Oak',0,-.06,1.578,.761,.077,.864,.008)
    face('Silver',0,-.101,1.578,.695,.79)
    for i in range(3):
        rail(('Walnut','Brass','Oak')[i],0,-.103,1.578,.775-i*.041,.88-i*.041,.021,.025-i*.004,.003)
    mill('Walnut',0,-.112,1.15,.845,.177,.026,.005)
    for x,y,h,r,m in [(-.399,-.195,.154,.047,'Jade'),(-.435,-.323,.112,.032,'Bronze'),(.382,-.132,.184,.039,'Ivory')]:
        turn(m,x,y,.846,[(0,r*.91),(.012,r),(h*.71,r),(h*.82,.018),(h,.018)],24)
        turn('Paper',x,y,.89,[(0,r+.001),(.047,r+.001)],24)
        turn('Brass',x,y,.846+h,[(0,.02),(.019,.02)])
    turn('Nickel',0,-.051,2.151,[(0,.066),(.035,.066),(.051,.018),(.146,.017)],24,'front')
    turn('Silk',-.276,-.184,2.151,[(0,.031),(.019,.044),(.537,.044),(.552,.031)],24,'x')
    for s in (-1,1):
        turn('Bronze',s*.277,-.184,2.151,[(-.017,.046),(.016,.046)],24,'x')

def plumbing():
    at('Cistern',3.52,3.4,180)
    mill('Ivory',0,-.151,.669,.439,.201,.433,.027)
    mill('Ivory',0,-.151,.896,.46,.218,.039,.012)
    turn('Nickel',.129,-.256,.807,[(0,.023),(.018,.023),(.024,.012)],20,'front')
    mill('Nickel',.167,-.281,.807,.097,.014,.018,.005)
    vessel('Ivory',0,-.415,[(0,.161,.206),(.03,.164,.21),(.065,.128,.174),(.174,.121,.157),
          (.29,.19,.238),(.385,.193,.248),(.403,.177,.223),(.39,.145,.193),(.225,.068,.113)],40,1)
    vessel('Oak',0,-.415,[(.414,.186,.241),(.436,.191,.247),(.45,.182,.241),
          (.45,.135,.18),(.423,.134,.178),(.414,.14,.18)],40,1,True)
    for s in (-1,1):mill('Nickel',s*.091,-.205,.415,.04,.083,.047,.006)
    at('Towel',1.11,3.817,90)
    for x in (-.271,.271):
        turn('Nickel',x,-.021,1.34,[(0,.031),(.012,.031),(.017,.009),(.116,.009)],16,'front')
    turn('Nickel',-.28,-.13,1.34,[(0,.009),(.56,.009)],16,'x')
    pts=[]
    path=[(-.102,.81),(-.107,1.31),(-.12,1.352),(-.138,1.353),(-.155,1.31),(-.159,.732)]
    for y,z in path:
        for i in range(25):
            u=i/24
            pts.append((-.23+.407*u,y+.013*sin(u*19),z+.011*sin(u*6)))
    part('Linen',pts,[(i,i+25,i+26,i+1) for i in range(len(pts)-25) if i%25<24],smooth=True)

lights=[((4.025,4.7,1.58),13,(.64,.79,1),.85,(-1,0,0)),
        ((2.28,3.65,2.15),15,(.95,.985,1),.45,(0,1,-.33))]

def build(transplant,reveal):
    bake.palette.update(Bone=('Lime','d9cdb4',0,.52,.22,0),Ivory=('Lime','fffbf0',0,.25,.068,0),
          Celadon=('Lime','adc2bc',0,.33,.15,0),Nickel=('Alloy','dfebea',.84,.55,.25,0),
          Grout=('Patina','756e66',0,1,.21,0),Silver=('Lime','dddeda',.98,.13,.02,0),
          Silk=('Lime','f1fcff',0,.38,.15,4))
    shell(transplant,reveal)
    tub()
    vanity()
    plumbing()
