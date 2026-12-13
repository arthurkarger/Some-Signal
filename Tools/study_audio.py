"""Render the unvoiced room loop and close-miked door Foley before import."""
from pathlib import Path
import subprocess
import numpy as np
from scipy import signal

sr=32000
rng=np.random.default_rng(7607)
out=Path(__file__).resolve().parents[1]/'Assets/Resources/Audio'
def noise(t,lo,hi):
    b=signal.butter(3,[lo,hi],fs=sr,btype='bandpass',output='sos')
    a=signal.sosfilt(b,rng.normal(size=len(t)))
    return a/np.std(a)
def save(name,s):
    data=np.float32(s*(.79/abs(s).max()))
    subprocess.run(['ffmpeg','-loglevel','error','-y','-f','f32le','-ar',str(sr),'-ac','1','-i','-','-c:a','libvorbis','-q:a','5',str(out/(name+'.ogg'))],input=data.tobytes(),check=True)
def impact(t,start,freq,decay):
    u=np.maximum(0,t-start)
    modes=sum(np.sin(2*np.pi*f*freq*u)*np.exp(-decay*u*f**.45)/f**.63 for f in [1,1.64,2.53,4.09,8.37])
    return (1-np.exp(-u*2300))*(modes+.48*noise(t,260,6200)*np.exp(-u*138))
t=np.arange(sr)/sr
save("Latch",impact(t,.0,473,48)+.6*impact(t,.037,869,63)+.82*impact(t,.083,134,29))
save("Catch",impact(t,.0,91,17)+.42*impact(t,.008,413,49)+.27*impact(t,.056,781,47))
pitch=2*np.pi*np.cumsum(151+23*np.sin(11*t)+3*noise(t,10,43))/sr
gate=np.sin(np.pi*t)**1.9*(.43+.24*np.sin(33*t)+.09*noise(t,34,98))
save('Pivot',gate*(np.sin(pitch)+.44*np.sin(pitch*2)+.23*np.sin(3*pitch)+.73*noise(t,140,1400))+.3*impact(t,.14,151,14))
t=np.arange(16*sr)/sr
a=noise(t,74,394)*(.65+.12*np.sin(t*np.pi*.5))+.12*noise(t,459,2700)+.14*np.sin(2*np.pi*t*120)+.075*np.sin(2*np.pi*t*180)
a[:sr]=a[:sr]*np.linspace(0,1,sr)+a[-sr:]*np.linspace(1,0,sr)
save('StudyRoom',a[:-sr])

# Resonances of the wooden frame on the boards. Each contact is triggered by
# physics. This asset is never connected to the receiver or puzzle milestone.
t=np.arange(int(.58*sr))/sr
save('FrameImpact',impact(t,0,117,16)+.52*impact(t,.004,261,24)
     +.17*impact(t,.009,713,50)+.22*noise(t,105,1400)*np.exp(-t*26))
