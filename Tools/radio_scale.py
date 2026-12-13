"""Print the RX-47 face in instrument coordinates. No changes to the house dial atlas."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import numpy as np
out=Path(__file__).resolve().parents[1]/'Assets/FM'
rng=np.random.default_rng(47)
y,x=np.indices((512,2048))
v=np.clip(1-((x-1024)/1230)**4-((y-200)/300)**2,.18,1)
pixels=np.array([19,21,18])+v[:,:,None]*[33,26,14]+rng.normal(0,3,(512,2048,1))
im=Image.fromarray(np.uint8(np.clip(pixels,0,255)))
d=ImageDraw.Draw(im)
ivory='#ffe3a5'
gold='#ddbb74'
def text(x,y,s,size,color=ivory):
    d.text((x,y),s,anchor='mm',font=ImageFont.truetype("DejaVuSansCondensed-Bold.ttf",size),fill=color)
for inset,col in [(9,'#87764f'),(17,'#544e3b')]:
    d.rectangle((inset,inset,2047-inset,399-inset),outline=col,width=3)
text(195,62,'F M    /    MHz',37)
text(1024,62,'S  I  N  A  L     •     R X    4 7',44)
text(1821,62,'FREQUÊNCIA',31,gold)
for start,end in [(350,708),(1340,1654)]:d.line((start,63,end,63),gold,2)
for i in range(206):
    f=875+i
    t=round(96+i*1856/205)
    h=86 if f%10==0 or i==0 else 58 if f%5==0 else 30
    d.line((t,244,t,244-h),ivory if f%5==0 else gold,4 if f%5==0 else 2)
    if f%20==0 or i==0:
        text(t-(16 if not i else 0),128,'87,5' if i==0 else str(f//10),33 if i==0 else 43)
d.line((88,245,1960,245),gold,3)
for i,name in enumerate(['GELO','NORTE','COSTA','VALE','PORTO','SERRA','FAROL','LAGO']):
    text(176+i*242,314,name,38,gold)
for n,name in enumerate(['POWER','VOL','TUNING']):
    t=n*400
    d.rectangle((t,400,t+399,511),'#41362a')
    d.rectangle((t+5,405,t+394,506),outline='#96764f',width=4)
    text(t+200,456,name,67)
for n,c in enumerate(['#ff5022','#ffe5ac','#8c391f','#a28753']):
    d.rectangle((1230+n*185,411,1400+n*185,503),c)
im.save(out/'RX47.png',optimize=True)
