"""Suppress isolated Monte Carlo fireflies without bleeding between neighbouring lightmap charts."""
import numpy as np
from scipy.ndimage import median_filter
from PIL import Image
from pathlib import Path
import sys
f=Path(sys.argv[1])
v=np.asarray(Image.open(f)).astype('float32')[:,:,:3]
m=median_filter(v,size=(3,3,1))
v=np.where(abs(v-m)>30,m,v)
total=v.copy()
weight=np.ones_like(v[:,:,:1])
for a in range(-2,3):
    for b in range(-2,3):
        p=np.roll(v,(a,b),axis=(0,1))
        w=np.exp(-((v-p)**2).mean(axis=-1,keepdims=True)/220-(a*a+b*b)/4)
        total+=w*p
        weight+=w
Image.fromarray(np.rint(total/weight).astype('uint8')).save(f)
