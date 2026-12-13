from PIL import Image,ImageDraw,ImageFont
import numpy as np
from pathlib import Path
rng=np.random.default_rng(5)
a=Image.fromarray(np.clip(np.array([223,210,176])+rng.normal(0,5,(768,576,1)),0,255).astype('uint8'))
d=ImageDraw.Draw(a)
font=lambda n: ImageFont.truetype('DejaVuSansMono.ttf',n)
d.text((39,39),'RELAY   /   RECEIVING STATION',font=font(25),fill='#453932')
d.text((42,93),'DAILY LOG    03    |    SHORT WAVE       RX-04',font=font(16),fill='#66584e')
for j in range(21):
    y=148+j*26
    d.line((38,y,538,y),'#8a8176',1)
    if j<16:
        s=' UTC     MHz    MODE    S     Q     NOTES' if j==0 else f' {19+j//5:02}:{j*11%60:02}  {rng.uniform(3,13):6.3f}   AM     {rng.integers(1,6)}     {rng.integers(1,6)}     '+rng.choice(['FADE','CLEAR','-','QRM','-'])
        d.text((42,y+4),s,font=font(17),fill='#48403c')
for x in [38,129,226,313,373,438,538]:d.line((x,148,x,668),'#88796e')
a.save(Path(__file__).resolve().parents[1]/'Assets/Art/Surfaces/Copy_Base.jpg',quality=94)
