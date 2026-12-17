"""Offline data checks. Requires PyYAML, NumPy, Pillow, SoundFile and SciPy."""
from pathlib import Path
import json
import numpy as np
import soundfile as sf
import yaml
from PIL import Image
from scipy import ndimage
from entry_spray import FACES

root=Path(__file__).resolve().parents[1]/'Assets'
def guid(path):
    return yaml.safe_load(Path(str(path)+'.meta').read_text())['guid']
settings=root/'BehindDoor.asset'
cfg=yaml.safe_load(settings.read_text().split('&11400000')[1])['MonoBehaviour']
assert cfg['m_Script']['guid']==guid(root/'Scripts/BehindDoorSettings.cs')
ids={guid(settings),cfg['m_Script']['guid']}
for field in ('wallLine','doorLine'):
    if cfg[field]['fileID']!=0:
        assert any(guid(p)==cfg[field]['guid'] for p in (root/'Audio/BehindDoor').glob('*')
                   if p.suffix.lower() in ('.wav','.ogg','.mp3','.aiff'))
for field,name in [('sob','WallSob'),('infant','Infant'),('grout','Grout'),('carrier','Carrier')]:
    path=root/'Audio/BehindDoor'/(name+'.ogg')
    ref=guid(path)
    assert ref==cfg[field]['guid'] and ref not in ids
    ids.add(ref)
    a,r=sf.read(path)
    assert a.ndim==1 and r==24000 and np.isfinite(a).all() and .35<np.abs(a).max()<.999
    if field in ('infant','carrier'):assert max(abs(a[0]),abs(a[-1]))<.015
    print(name,'seconds',round(len(a)/r,3),'peak',round(np.abs(a).max(),3))
meshes={m['name']:m for m in json.loads((root/'Art/Interior.json').read_text())['meshes']}
handle=meshes['Door_In_Brass']
p=np.array([-.389,1.047,.108])
assert (abs(p-np.array(handle['center']))<=np.array(handle['size'])*.5).all()
assert 'new Vector3(-.389f,1.047f,.108f)' in (root/'Editor/SteamBuilder.cs').read_text()
assert cfg['poolWidth']/2<.83 and cfg['poolDepth']<3.78
spans=[meshes['House_Span%d_Boards'%i] for i in range(5)]
atlas=np.asarray(Image.open(root/'Art/Steam/Entry_Surface.png'))[::-1]
assert atlas.shape==(2048,1024,4)
field=atlas[:1024,:,1]/255
assert field[0,512]<.06 and np.all(field[:,:6]>.97) and np.all(field[:,-6:]>.97)
sizes=[]
for cutoff in (.089,.25,.5,.70,.91):
    area=field<cutoff
    label,_=ndimage.label(area)
    main=label[0,512]
    assert main>0 and (label==main).sum()>.97*area.sum()
    sizes.append(int(area.sum()))
assert all(a<b for a,b in zip(sizes,sizes[1:]))
# Map strip center samples back to the five authored board spans.
points=[]
for i in range(4):
    layer=atlas[1024:,i*256:(i+1)*256,0]
    z,x=np.where(layer>60)
    s=i*4+z/240-.12917
    side=(x/256-.5)*1.48
    turn=s>8.83
    px=np.where(turn,s-8.36,side)
    pz=np.where(turn,8.36-side,s)
    valid=(turn | (s<8.52)) & (s<14.83)
    px=px[valid];pz=pz[valid]
    inside=np.zeros(px.shape,dtype=bool)
    for part in spans:
        c,d=part['center'],part['size']
        inside|=(abs(px-c[0])<d[0]/2)&(abs(pz-c[2])<d[2]/2)
    assert len(px)>0 and inside.all()
    points.extend(s[valid])
print('Entry film: occupied texels',sizes,'trail span',round(min(points),2),round(max(points),2))
assert min(points)<.6 and max(points)>14

# Check the uploaded data itself, including Unity's bottom-left UV convention.
spray=np.asarray(Image.open(root/'Art/Steam/Spray_Surface.png'))[::-1]
assert spray.shape==(2048,2048,4)
assert np.isclose(meshes['House_Span0_Stucco']['center'][1],FACES['door'][5])
assert np.isclose(spans[0]['size'][0],FACES['door'][4])
assert FACES['floor'][5]<spans[0]['size'][2]
for name,(x,y,w,h,width,height) in FACES.items():
    pixels=spray[y:y+h,x:x+w]
    border=spray[y-16:y+h+16,x-16:x+w+16]
    assert np.array_equal(border,np.pad(pixels,((16,16),(16,16),(0,0)),mode='edge')),name
    r,g,u,v=pixels.transpose(2,0,1)/255.
    assert np.all(g<=r) and np.std(u)>.025 and np.std(v)>.025,name
    painted=r>.2
    if name=='door':
        # The leaf is 88 cm wide. Test both jambs independently.
        assert painted[:,int(w*.28):int(w*.72)].mean()>.38
        for edge in (.47,1.45):
            assert painted[:,int(w*edge/width):int(w*(edge+.04)/width)].mean()>.24
    else:
        axis=1 if name in ('left','right') else 0
        bands=[a.mean() for a in np.array_split(painted,4,axis=axis)]
        assert bands[0]>.2 and bands[0]>bands[1]>bands[2]>bands[3] and bands[3]<.08,name
    if name in ('door','left','right'):
        assert painted[:int(h*.15/height)].mean()>.08,name
        # Static impact is already present at t=0. Only vertical runs advance.
        shown=[np.count_nonzero(painted & (g<=r*t)) for t in (0,.33,.66,1)]
        assert 0<shown[0]<shown[1]<shown[2]<shown[3],name
    else:
        assert not g.any(),name
    print('Entry spray',name,'coverage',round(100*painted.mean(),1),'%')
