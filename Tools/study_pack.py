from pathlib import Path
import sys
import numpy as np,cv2
tools=Path(__file__).resolve().parent
name='Bath' if '--bath' in sys.argv else 'Study'
v=np.load(tools/(name+'Light.npy'))
assert np.isfinite(v).all() and np.mean(v>0)>.4
# Keep the lightmap in linear-data import mode. Encode the square root
# before quantizing to retain the shadow range of the four diffuse bounces.
a=np.sqrt(np.maximum(v,0)/2)
a=cv2.bilateralFilter(cv2.medianBlur(a,3),7,.062,2.35)*.8+a*.2
assert cv2.imwrite(str(tools.parent/'Assets/Art/Lighting'/(name+'.png')),np.uint8(np.clip(a[:,:,::-1]*255+.5,0,255)))
