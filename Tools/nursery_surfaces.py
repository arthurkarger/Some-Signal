"""Generate linear microrelief and matching repeatable textile and paper maps."""
from pathlib import Path
from math import sin,cos,pi
from PIL import Image,ImageDraw
from scipy import ndimage as nd
import numpy as np

root=Path(__file__).resolve().parents[1]/'Assets/Art/Surfaces'
rng=np.random.default_rng(731)
n=512
def grain(p):
    v=nd.gaussian_filter(rng.normal(size=(n,n)),p,mode='wrap')
    return v/v.std()

def material(name,c,h,rough):
    dy,dx=[(np.roll(h,1,i)-np.roll(h,-1,i))*.5 for i in range(2)]
    length=np.sqrt(1+dx*dx+dy*dy)
    packed=np.stack((.5+.5*dx/length,.5-.5*dy/length,.96+.085*h,rough-.025*h),axis=2)
    Image.fromarray(np.uint8(np.clip(c,0,255))).save(root/(name+'_Base.jpg'),quality=95)
    Image.fromarray(np.uint8(np.clip(packed,0,1)*255)).save(root/(name+'_Surface.png'))

# Faded block print on the lime paper. A two-metre repeat.
paper=Image.new('RGB',(n,n),(221,213,195))
pen=ImageDraw.Draw(paper)
for j in range(8):
    for i in range(8):
        x=i*64+21+j%2*22
        y=j*64+31
        if (i+j)%3==0:
            pen.ellipse((x-9,y-9,x+9,y+9),fill=(191,168,132))
            pen.ellipse((x-5,y-11,x+11,y+5),fill=(221,213,195))
        else:
            pen.polygon([(x-15,y-6),(x-5,y-4),(x,y),(x+9,y-7),(x+16,y-7),
                         (x+4,y+1),(x+2,y+6),(x-3,y+3)],fill=(169,177,165))
        for a,b in [(x+11,y+18),(x-13,y-22)]:
            pen.polygon([(a-3,b),(a-1,b-1),(a,b-4),(a+1,b-1),(a+3,b),(a,b+4)],fill=(193,170,138))
p=grain(.55)+.53*grain(4)+.38*grain(16)
material('Swallows',np.asarray(paper)+p[:,:,None]*3,.17*p,.83)
# Looped pile shared by the bears, woven mat and small cushions.
y,x=np.mgrid[:n,:n]
f=.66*grain(.44)+.44*grain(1.5)+.36*grain(5)
f+=.32*np.sin((x+np.sin(y*pi/4))*pi/2)*np.cos(y*pi/2)
material('Boucle',np.array([201,192,175])+18*f[:,:,None],.87*f,.93)
