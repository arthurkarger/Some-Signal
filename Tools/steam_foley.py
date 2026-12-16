"""Offline Foley only. Never generates a voice or a hummed programme."""
from pathlib import Path
import numpy as np
from scipy.signal import butter,sosfilt
import subprocess
out=Path(__file__).resolve().parents[1]/'Assets/Resources/Audio/Steam'
out.mkdir(parents=True,exist_ok=True)
fs=32000
r=np.random.default_rng(1824)
def grid(s):return np.arange(round(fs*s))/fs
def noise(t,a,b):
 x=sosfilt(butter(3,[a,b],fs=fs,btype='bandpass',output='sos'),r.normal(size=len(t)))
 return x/x.std()
def drops(t,rate,low,high):
 x=t*0
 for j in range(int(rate*t[-1])):
  k=r.integers(0,len(t));s=t[:min(len(t)-k,4000)]
  f=r.uniform(low,high);v=r.uniform(.003,.022)
  x[k:k+len(s)]+=r.uniform(.09,.86)*(np.sin(6.283*f*s*(1+s*6))+.26*noise(s,1100,9000))*np.exp(-s/v)*np.minimum(s*2100,1)
 return x
def save(name,x,loop=True):
 if loop:
  k=fs//5;f=np.linspace(0,1,k)
  x[:k]=x[-k:]*np.sqrt(1-f)+x[:k]*np.sqrt(f)
  x=x[:-k]
 x=x/np.max(np.abs(x))*.87
 subprocess.run(['ffmpeg','-loglevel','error','-y','-f','f32le','-ar',str(fs),'-ac','1','-i','-','-c:a','libvorbis','-q:a','4',str(out/(name+'.ogg'))],input=x.astype('<f4').tobytes(),check=True)
t=grid(6)
save('Spray',(noise(t,2300,12500)+.28*noise(t,550,1800))*(1+.04*np.sin(t*23)+.06*np.sin(t*9)))
save('Basin',.37*noise(t,430,5100)+drops(t,730,700,3600)+.09*noise(t,150,530))
save('Drops',drops(t,56,600,3200))
save('Drain',drops(t,28,170,490)+.15*noise(t,110,570)*(.8+.29*np.sin(t*5)))
save('Pipes',.2*noise(t,71,155)+.04*noise(t,280,850)+.09*np.sin(553*t+.54*np.sin(12*t)))
save('Glass',noise(t,1200,5400)*(.25+.2*np.sin(t*19+np.cos(t*12)))+.13*np.sin(9800*t+22*np.sin(t*53))*np.maximum(0,np.sin(t*14))**8)
t=grid(.68)
for name,tones,life in [('Valve',[240,765,1600,3700],.06),('Tile',[490,1120,2200,3541],.028),('Knock',[103,162,228,426],.086)]:
 x=t*0
 for offset,vol in [(0,1),(.064,.32)]:
  u=np.maximum(0,t-offset)
  x+=vol*np.minimum(1,u*2400)*(noise(t,250,8700)*np.exp(-u/.006)+sum(np.sin(6.283*f*u)*np.exp(-u/life/(j+1)**-.57)/(j+1) for j,f in enumerate(tones)))
 if name=='Valve':x+=.29*noise(t,440,1950)*np.maximum(0,np.sin(7*t))*(.5+.45*np.cos(t*117))
 save(name,x,False)
