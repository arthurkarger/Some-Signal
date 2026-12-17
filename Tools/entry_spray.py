"""Bake five unique metre-space projections into one linear RGBA atlas.
Run offline with Python, Pillow, NumPy and SciPy. No source images required.
R: mass/coverage, G: mass-weighted runoff arrival on the existing pool clock, BA: normal XY.
Each island has a 16 px dilated gutter. Coordinates match EntryFilm.hlsl.
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

OUT = Path(__file__).resolve().parents[1]/'Assets/Art/Steam/Spray_Surface.png'
# Pixel origin from bottom left, usable dimensions, physical span.
FACES = {
    'left': (16,16,992,992,3.52,2.58),
    'right': (1040,16,992,992,3.52,2.58),
    'door': (16,1040,672,992,1.92,2.58),
    'floor': (720,1040,656,992,1.92,3.52),
    'ceiling': (1408,1040,624,992,1.92,3.52),
}

class Field:
    def __init__(self, name, seed):
        _,_,w,h,width,height = FACES[name]
        self.w, self.h = w,h
        self.sx, self.sy = 2*w/width, 2*h/height
        self.rand = np.random.default_rng(seed)
        self.image = Image.new('L',(2*w,2*h))
        self.pen = ImageDraw.Draw(self.image)

    def spot(self,x,y,r,a,length,mass):
        """Taper the tail in the direction of travel. Stretch in metres."""
        c,s = math.cos(a)*r, math.sin(a)*r
        if r < .005:
            self.pen.ellipse(((x-r)*self.sx,(y-r)*self.sy,(x+r)*self.sx,(y+r)*self.sy),mass)
            return
        count = 15 if r<.023 else 42
        phase = self.rand.uniform(0,6.28)
        pts = []
        for i in range(count):
            t = math.tau*i/count
            k = 1+.13*math.sin(3*t+phase)+.085*math.cos(5*t-phase)+self.rand.uniform(-.11,.11)
            u,v = k*math.cos(t)*length,k*math.sin(t)*(1-.33*math.cos(t))
            pts.append(((x+c*u-s*v)*self.sx,(y+s*u+c*v)*self.sy))
        self.pen.polygon(pts,mass)

    def impact(self,x,y,r,angle,stretch,reach,count):
        """A broken sheet, ligaments and fast fine satellites."""
        rng = self.rand
        c,s = math.cos(angle), math.sin(angle)
        self.spot(x,y,r,angle,stretch,218)
        for _ in range(22):
            u,v = rng.normal(0,.79,2)*r
            self.spot(x+u*c*stretch-v*s,y+u*s*stretch+v*c,r*rng.uniform(.12,.71),
                      angle+rng.normal(0,.6),rng.uniform(1,2.4),int(rng.integers(165,256)))
        for _ in range(count):
            a = angle+rng.normal(0,.53) if rng.random()<.7 else rng.uniform(-math.pi,math.pi)
            d = rng.uniform(.12,1)**2*reach
            dx,dy = math.cos(a),math.sin(a)
            px,py = x+r*rng.normal(0,.66),y+r*rng.normal(0,.66)
            size = rng.uniform(.023,.15)*r*(1-.69*d/reach)
            # Streaks break into increasingly fine droplets, off the central axis.
            for j in range(int(rng.integers(4,14))):
                dist = d*rng.uniform(.31,1.17)
                cross = rng.normal(0,.014*dist+size*.48)
                rad = max(.0011,size*rng.uniform(.08,1.2))
                self.spot(px+dx*dist-dy*cross,py+dy*dist+dx*cross,
                          rad,a+rng.normal(0,.13),rng.uniform(1,4.3),int(rng.integers(112,256)))
        for _ in range(count*6):
            u,v = rng.normal(.28,.34),rng.normal(0,.27)
            self.spot(x+(c*u-s*v)*reach,y+(s*u+c*v)*reach,
                      rng.uniform(.001,.0046),angle,1,int(rng.integers(98,230)))

    def noise(self,period):
        n = self.rand.standard_normal((round(self.h/period),round(self.w/period)))
        return nd.zoom(n,(self.h/n.shape[0],self.w/n.shape[1]),order=3)

    def runs(self,mass):
        """Gravity lines start on lower rims and have independent release delays."""
        rng = self.rand
        time = np.zeros_like(mass)
        for x in range(6,self.w-6,4):
            x += int(rng.integers(-1,2))
            if rng.random()>.61: continue
            rims = np.where((mass[1:,x]>.52)&(mass[:-1,x]<=.52))[0]+1
            if not len(rims): continue
            weights = np.array([mass[y:y+30,x-4:x+5].mean() for y in rims])**2
            start = rng.choice(rims,p=weights/weights.sum())
            supply = min(1, math.sqrt(weights[rims==start][0])*2.2)
            if supply < .08: continue
            length = int((.024+1.14*supply*rng.random()**2)*self.sy*.5)
            t = np.arange(min(length,start+1))
            f = t/length
            mid = x+np.cumsum(rng.normal(0,.115,len(t)))+rng.uniform(-4,4)*f
            width = rng.uniform(.64,1.35+1.65*supply)*(1-.43*f+.15*np.sin(t*.19)+.97*np.exp(-((f-.983)*length/3)**2))
            idx = np.round(mid).astype(int)[:,None]+np.arange(-6,7)
            idx = np.clip(idx,0,self.w-1)
            row = (start-t)[:,None]
            line = np.clip(width[:,None]+.55-abs(idx-mid[:,None]),0,1)*rng.uniform(.68,1)
            arrival = rng.uniform(.0,.14)+rng.uniform(.13,.81)*f**1.45
            if rng.random()<.42: arrival *= 0
            time[row,idx] = np.where((mass[row,idx]<.19)&(line>.01),arrival[:,None],time[row,idx])
            mass[row,idx] = np.maximum(mass[row,idx],line)
        return time

    def finish(self,face):
        r = np.array(self.image.resize((self.w,self.h),Image.Resampling.BOX))/255.
        grid = np.indices(r.shape,dtype=float)
        for axis in grid:
            axis += 6*self.noise(47)+1.45*self.noise(8)+.54*self.noise(2)
        r = nd.map_coordinates(r,grid,order=1,mode='nearest')
        if face in ('left','right'):
            r *= np.clip((self.w-np.arange(self.w)-15)/86,0,1)
        if face in ('floor','ceiling'):
            r *= np.clip((self.h-np.arange(self.h)-15)/86,0,1)[:,None]
        if face == 'floor':
            # Leave the travelling tongue of the original under-door pool legible.
            z,x = np.indices(r.shape,dtype=float)
            z,x = z/self.h, x/self.w-.5
            channel = abs(x+.031*np.sin(z*27)+.027*self.noise(48))
            r *= .08+.92*np.clip((channel-.115+z*.28+.054*self.noise(69)+.018*self.noise(11))*32,0,1)
            r = nd.gaussian_filter(r, .65)
            r = np.maximum(r,.94*np.clip((nd.gaussian_filter(r,11)-.33)*3.8,0,1))
        g = self.runs(r) if face not in ('floor','ceiling') else np.zeros_like(r)
        # Dry islands, clot ridges and a thin wicking margin.
        r = np.clip(r*(1+.093*self.noise(33)+.042*self.noise(6)),0,1)
        r = np.maximum(r,.37*nd.gaussian_filter(r,1.36))
        dv,du = np.gradient(nd.gaussian_filter(r,1.07))
        rgba = np.stack((r,g*r,.5-1.78*du,.5-1.78*dv),axis=2)
        return np.uint8(np.rint(np.clip(rgba,0,1)*[31,63,16,16])*[255/31,255/63,255/16,255/16])

# Impact centres in metres from lower left. Side walls run away from the sill.
# Asymmetric fans: one high on the latch side, a low diagonal on the return.
IMPACTS = {
 'door':[(.72,1.31,.255,.49,1.63,1.44,222),(1.32,1.62,.124,.61,2.14,.89,95),
         (.29,.87,.105,-2.3,1.84,.86,98),(1.53,.32,.14,2.89,1.76,.8,91),
         (.83,.18,.095,.29,1.68,.85,74),(.36,1.94,.054,1.92,1.86,.57,58)],
 'left':[(.36,1.14,.205,.37,1.92,1.84,186),(.84,1.5,.098,.58,2.56,1.65,112),
         (1.57,1.91,.043,.35,2.86,1.39,58),(.32,.23,.104,-.19,2.54,1.43,113),
         (1.21,.58,.039,-.28,2.6,1.32,55)],
 'right':[(.26,1.73,.164,-.51,2.21,1.53,164),(.83,.91,.15,-.38,2.05,1.77,173),
          (1.68,.58,.055,-.25,2.84,1.29,75),(.51,.095,.102,.08,2.53,1.15,75),
          (1.34,1.66,.037,.12,2.4,1.91,63)],
 'floor':[(.69,.38,.34,1.06,1.81,1.47,198),(1.49,.72,.233,1.85,1.93,1.5,165),
          (.42,1.35,.19,1.39,1.87,1.46,148),(.86,1.8,.122,1.18,2.21,1.43,95),
          (1.24,2.28,.078,1.81,2.54,1.29,85),(.37,2.68,.044,1.25,1.91,.8,51)],
 'ceiling':[(1.03,.51,.165,2.05,1.58,1.39,168),(.56,1.13,.072,1.94,2.16,1.76,109),
            (1.69,.72,.052,.94,2.35,1.16,84),(1.17,1.86,.037,1.3,2.38,1.29,52)]
}

def main():
    atlas = np.zeros((2048,2048,4),np.uint8)
    for i,(name,(x,y,w,h,_,_)) in enumerate(FACES.items()):
        field = Field(name,7174+i)
        for args in IMPACTS[name]: field.impact(*args)
        pixels = field.finish(name)
        atlas[y-16:y+h+16,x-16:x+w+16] = np.pad(pixels,((16,16),(16,16),(0,0)),mode='edge')
    Image.fromarray(atlas[::-1]).save(OUT,compress_level=9)

if __name__=='__main__':
    main()
