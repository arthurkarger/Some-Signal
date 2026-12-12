"""Prepare measured CC0 surfaces. Python 3, Pillow and NumPy. Source cache outside Assets."""
import hashlib, json, subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps, ImageDraw, ImageFont, ImageFilter
Image.MAX_IMAGE_PIXELS=None
raw=Path(sys.argv[1])
raw.mkdir(exist_ok=True)
out=Path('Assets/Art/Surfaces')
out.mkdir(exist_ok=True,parents=True)

def fetch(url,path):
    if not path.exists():
        subprocess.run(['curl','--retry','3','-fLsS',url,'-o',str(path)],check=True)
    return path

def scan(asset,k):
    meta=fetch('https://api.polyhaven.com/files/'+asset,raw/(asset+'.json'))
    spec=json.loads(meta.read_text())[k]['2k' if asset in ('painted_plaster_wall','old_wooden_floor_02') else '1k']['jpg']
    f=fetch(spec['url'],raw/(asset+'_'+k+'.jpg'))
    assert hashlib.md5(f.read_bytes()).hexdigest()==spec['md5']
    return np.asarray(Image.open(f).convert('RGB'),dtype=np.float32)

# Store +Y tangent normals in RG, ambient occlusion in B and roughness in A.
def save(name,rgb,packed):
    for suffix,arr in [('_Base.jpg',rgb),('_Surface.png',packed)]:
        Image.fromarray(np.clip(arr,0,255).astype('uint8')).save(out/(name+suffix),quality=96,subsampling=0)
for name,asset in [('Boards','old_wooden_floor_02'),('Lime','painted_plaster_wall'),('Walnut','wood_cabinet_worn_long'),('Patina','fine_grained_wood'),('Damask','decrepit_wallpaper')]:
    base=scan(asset,'Diffuse')
    n=scan(asset,'nor_gl')
    mask=scan(asset,'arm')
    if name=='Lime':
        base=base*[1.05,1.055,.96]
    if name=='Boards':
        base=base**.85*2.04*[.92,1.04,1.36]
    if name=='Patina':
        base=base.mean(axis=2,keepdims=True)*np.array([1.97,1.97,1.97])+64
        mask[:,:,1]=mask[:,:,1]*.68
    if name=='Walnut':
        base=base*[1.03,1.16,1.38]
        mask[:,:,1]=mask[:,:,1]*.7
    save(name,base,np.dstack([n[:,:,:2],mask[:,:,:2]]))

def crop(asset,u,v,w,h):
    f=fetch('https://dl.polyhaven.org/file/ph-assets/HDRIs/extra/Tonemapped%20JPG/'+asset+'.jpg',raw/(asset+'.jpg'))
    im=Image.open(f)
    im.draft('RGB',(4096,2048))
    x,y=im.size
    return im.crop((int(x*(u-w/2)),int(y*(v-h/2)),int(x*(u+w/2)),int(y*(v+h/2)))).resize((1024,1024),Image.Resampling.LANCZOS)
sheet=Image.new('RGB',(2048,2048))
for i,region in enumerate([('lake_pier',.238,.424,.157,.26),('drakensberg_solitary_mountain',.35,.51,.25,.25),('autumn_forest_01',.28,.49,.14,.32)]):
    img=ImageOps.grayscale(crop(*region))
    sheet.paste(ImageOps.colorize(img,'#231f19','#c8b999'),(i%2*1024,i//2*1024))
night=crop('lakeside_night',.68,.435,.155,.39).filter(ImageFilter.GaussianBlur(4))
sheet.paste(ImageOps.colorize(ImageOps.grayscale(night),'#060d13','#48627c'),(1024,1024))
sheet.save(out/'Prints_Base.jpg',quality=94)
dial=Image.new('RGB',(1024,128),'#191914')
d=ImageDraw.Draw(dial)
def label(x,y,txt,size):
    d.text((x,y),txt,font=ImageFont.truetype('DejaVuSans.ttf',size),fill='#d9be88')
for i in range(101):
    x=37+9.5*i
    d.line((x,56,x,56-(29 if i%5==0 else 14)),fill='#cfb689',width=2)
    if i%10==0:label(x-12,4,str(88+i//5),17)
for i,place in enumerate(['GELO','NORTE','COSTA','VALE','PORTO','SERRA','FAROL','LAGO']):
    label(25+125*i,69,place,17)
label(372,98,'S  I  N  A  L    /    R X   4 7',19)
d.line((644,1,644,97),fill='#ed5834',width=6)
dial.save(out/'Dial_Base.jpg',quality=98)
