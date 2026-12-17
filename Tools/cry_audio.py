"""Offline mastering. Input directory contains the two CC0 recordings listed in Docs/Cry.md.
Only contact noise and receiver interference are synthesized. No speech generation."""
from pathlib import Path
import subprocess
import sys
import numpy as np
from scipy.signal import butter, sosfilt
root=Path(__file__).resolve().parents[1]/'Assets/Audio/BehindDoor'
root.mkdir(exist_ok=True,parents=True)
src=Path(sys.argv[1])
fs=24000
rng=np.random.default_rng(73590)
def time(seconds):return np.arange(round(seconds*fs))/fs
def band(x,lo,hi):return sosfilt(butter(3,[lo,hi],btype='bandpass',fs=fs,output='sos'),x)
def noise(t,lo,hi):
    y=band(rng.standard_normal(len(t)),lo,hi)
    return y/y.std()
def take(n):
    return np.frombuffer(subprocess.check_output(['ffmpeg','-v','error','-i',str(src/(str(n)+'-hq.mp3')),'-ar',str(fs),'-ac','1','-f','f32le','-']),dtype='<f4')
def encode(name,y,fade=.1):
    y=y/(np.max(abs(y))+.00001)*.86
    ramp=np.sin(np.linspace(0,np.pi/2,int(fade*fs)))**2
    y[:len(ramp)]*=ramp
    y[-len(ramp):]*=ramp[::-1]
    subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(fs),'-ac','1','-i','-','-c:a','libvorbis','-q:a','4',str(root/(name+'.ogg'))],input=y.astype('<f4').tobytes(),check=True)
encode('WallSob',band(take(449439)[int(fs*4.2):int(fs*10.3)],125,6500),.28)
encode('Infant',band(take(690629),140,8500),.26)
t=time(3.28)
a=t*0
for at,d in [(0,.64),(.44,.33),(1.05,.88),(2.23,.76)]:
    for k in range(3):
        u=(t-at-rng.uniform(0,.049))/(d*rng.uniform(.86,1.1))
        grit=np.maximum(0,.48+noise(t,14,58)*.25+noise(t,65,135)*.4)
        y=noise(t,580,3200)*.32+noise(t,190,610)*.13
        y+=np.sin(2*np.pi*(rng.uniform(895,1310)*t+14*u**2)+.29*noise(t,9,86))*.14
        a+=np.sin(np.pi*np.clip(u,0,1))**.6*grit*y
encode('Grout',a)
t=time(6.24)
y=noise(t,52,172)*.45+noise(t,330,550)*.06+np.sin(2*np.pi*t*83+.38*np.sin(21*t))*.24
y=np.tanh(y*(.68+.16*np.sin(4*t)+.13*noise(t,.9,6)))
n=fs//4
w=np.linspace(0,1,n)
y[:n]=y[:n]*w+y[-n:]*(1-w)
encode('Carrier',y[:-n],.002)
