"""Draw travel-time, wipe and meniscus channels, ceramic relief and tileable vapour noise."""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.interpolate import CubicSpline
from PIL import Image,ImageDraw
out=Path(__file__).resolve().parents[1]/'Assets/Art/Steam'
rand=np.random.default_rng(373)
def save(name,a):Image.fromarray(np.clip(a*255+.5,0,255).astype('uint8')).save(out/(name+'_Surface.png'))
# Stroke control points in tenths of a cap height, ordered by pen travel.
out.mkdir(parents=True,exist_ok=True)
letters={
 'E':'8070311213345434240618285877',
 'u':'141729486574777889',
 'a':'735333151729485673777989',
 'i':'2427385767 3021',
 'n':'141819355374777889',
 'd':'64432305182947548080676989',
 'c':'7453231517295877',
 'o':'533314162948677453',
 's':'745324354667583918',
 'g':'645323051829485674596:4<2;4:87',
 'r':'15181936437485',
 'v':'1427395974',
 'ê':'17365544331516395877 12204062',
 '0':'41311217294867745141',
 '1':'1332503949',
 '2':'132151735629183968',
 '3':'1221517244355577583918',
 '4':'50163776 6369',
 '5':'70101314345577593818',
 '6':'704123061828587665342507',
 '7':'12307083463829',
 '8':'34331330517253352407192958675634',
 '9':'747152311426466572776839',
 '.':'3839',
 'M':'18104154708089',
 'H':'1019 8079 1574',
 'z':'14347426381969',
}
def curves(seq):
 for path in seq.split():
  pts=np.array([(int(a),ord(b)-48) for a,b in zip(path[::2],path[1::2])],float)
  yield CubicSpline(np.arange(len(pts)),pts,bc_type='natural')(np.linspace(0,len(pts)-1,18*len(pts)))
mask=np.zeros((1024,1024,3))
def draw(paths,width,lo,hi):
 total=sum(len(p) for p in paths)
 k=0
 for path in paths:
  for x,y in path:
   rad=width*(1+.11*np.sin(k/25)+.06*np.cos(k/8))
   k+=1
   x0=max(0,int(x-2*width));y0=max(0,int(y-2*width))
   yy,xx=np.mgrid[y0:min(1024,int(y+2*width+1)),x0:min(1024,int(x+2*width+1))]
   d=np.hypot(xx-x,yy-y)/rad
   p=mask[yy,xx]
   inside=d<1.25
   strength=np.clip(2.7-2*d,0,1)
   new=inside & (p[:,:,1]==0)
   p[:,:,0][new]=lo+(hi-lo)*k/total
   p[:,:,1]=np.maximum(p[:,:,1],strength)
   p[:,:,2]=np.maximum(p[:,:,2],np.clip(1.68-d,0,1))
   mask[yy,xx]=p
paths=[]
for line,y in [('Eu ainda',106),('consigo',305),('ouvir você.',515)]:
 w=850/sum(5 if c==' ' else 6 if c in 'i.' else 8.4 for c in line)
 x=79
 for c in line:
  if c==' ':x+=5*w;continue
  h=15*rand.uniform(.91,1.09)
  base=y+rand.uniform(-8,9)+10*np.sin(x/151)
  for p in curves(letters[c]):
   a,b=p.T
   paths.append(np.column_stack((x+w*(a+.145*(8-b))+.76*np.sin(b*2),base+b*h-1.8*a)))
  x+=w*(6 if c in 'i.' else 8.4)
draw(paths,9,.01,.985)
for j,c in enumerate("0123456789.MHz"):
 draw([np.column_stack(((j+.15)*1024/14+5.76*(p[:,0]+.097*(8-p[:,1])),811+p[:,1]*16.5)) for p in curves(letters[c])],5.25,.015,.96)
mask[:,:,2]=np.maximum(0,mask[:,:,2]-mask[:,:,1])
save('Writing',mask)
# Four different faults, raised edges and separate tally channel.
fault=np.zeros((512,1024,4))
for j in range(4):
 im=Image.new('L',(512,256));pen=ImageDraw.Draw(im)
 def fissure(x,y,a,n,depth):
  for i in range(n):
   length=rand.uniform(4,13)
   angle=a+rand.normal(0,.42)
   u=x+length*np.cos(angle);v=y+length*np.sin(angle)
   pen.line((x,y,u,v),int(rand.uniform(92,221)),1 if depth else 2)
   if not depth and rand.random()<.12:fissure(u,v,a+rand.choice([-1,1])*.89,rand.integers(3,13),1)
   x,y=u,v
 fissure(rand.uniform(40,180),0,rand.uniform(.49,1.24),37,0)
 fissure(512,rand.uniform(80,239),rand.uniform(2.54,3.64),23,0)
 marks=Image.new('L',im.size);m=ImageDraw.Draw(marks)
 for i in range(j+1):
  x=256+24*(i-j/2)
  m.line((x+6,92+rand.integers(0,9),x,130,x-5,164+rand.integers(-8,7)),215,5)
 a,b=np.array(im)/255,np.array(marks)/255
 fault[j//2*256:j//2*256+256,j%2*512:j%2*512+512]=np.stack([gaussian_filter(a,.63),gaussian_filter(b,.86),gaussian_filter(a,3),gaussian_filter(b,3)],2)
save('Cracks',fault)
def fbm():
 y,x=np.mgrid[0:512,0:512]/512
 return .5+sum(map_coordinates(rand.normal(size=(n,n)),(x*n,y*n),mode='grid-wrap')*(.13*(5/n)**.66) for n in [5,10,20,40,80,160])
save('Mist',np.stack([fbm(),fbm(),rand.random((512,512))],2))
