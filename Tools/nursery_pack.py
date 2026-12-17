"""Pack Cycles diffuse irradiance in the format used by Study.shader."""
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from PIL import Image
tools=Path(__file__).resolve().parent
out=tools.parent/'Assets/Art/Lighting'
v=np.load(tools/'NurseryLight.npy')
assert np.isfinite(v).all() and np.mean(v>0)>.28
a=np.sqrt(np.maximum(v,0)*.5)
# Edge-aware filtering in the square-root encoding used by Study.shader.
m=nd.median_filter(a,size=(3,3,1))
smooth=nd.gaussian_filter(m,(1.34,1.34,0))
b=smooth+np.clip(np.abs(smooth-m)*12,0,1)*(m-smooth)
Image.fromarray(np.uint8(np.clip((.84*b+.16*a)*255+.5,0,255))).save(out/'Nursery.png',compress_level=8)
