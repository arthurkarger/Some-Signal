"""Render original mono, loopable receiver signals. Requires NumPy, SciPy, FFmpeg."""
from pathlib import Path
import subprocess
import numpy as np
from scipy import signal
out=Path(__file__).resolve().parents[1]/'Assets/FM'
sr=24000
rng=np.random.default_rng(470)
def time(length):
    return np.arange(round(length*sr))/sr
def bp(x,lo,hi):
    return signal.sosfilt(signal.butter(3,(lo,hi),fs=sr,btype='bandpass',output='sos'),x)
def noise(t,a,b):
    u=bp(rng.normal(size=t.size),a,b)
    return u/np.std(u)
def write(name,x,rms=.144):
    x=bp(x,105,7350)
    x=np.tanh(x*rms/(np.mean(x*x)**.5))
    # Match the two ends of the loop, including the filter state.
    x[:72]*=np.linspace(0,1,72)
    x[-72:]*=np.linspace(1,0,72)
    print(name,round(len(x)/sr,2),round(np.std(x),4),round(np.max(abs(x)),4))
    subprocess.run(['ffmpeg','-loglevel','error','-y','-f','f32le','-ac','1','-ar',str(sr),'-i','-','-c:a','libvorbis','-q:a','4',str(out/(name+'.ogg'))],input=np.float32(x).tobytes(),check=True)
def perform(name,bpm,bars,voice):
    beat=60/bpm
    x=np.zeros_like(time(beat*4*len(bars)))
    def mix(y,b):
        i=round(b*beat*sr)%len(x)
        n=min(len(x)-i,len(y))
        x[i:i+n]+=y[:n]
        x[:len(y)-n]+=y[n:]
    def play(b,n,d,g,v):
        t=time(d*beat+.27)
        a=440*2**((n-69)/12)
        phase=2*np.pi*a*t+.014*np.sin(29*t)
        partials=[(1,.28,.15,.04),(1,.54,.16,.11,.12,.09),(1,.05,.35,.062,.24),(1,.5,.24,.12),(1,.54,.21)][v]
        attack=[.013,.002,.13,.025,.006][v]
        damp=[1.46,2.4,.19,.47,3][v]
        y=sum(l*np.sin(phase*h*(1+.00003*h*h)+.11*h)*np.exp(-damp*t*(.78+.22*h)) for h,l in enumerate(partials,1))
        if v==0:y+=.34*np.sin(phase*1.002)+.16*np.sin(phase*6.97)*np.exp(-9*t)
        if v==1:y+=.038*noise(t,800,4100)*np.exp(-33*t)
        if v==3:y+=.5*np.sin(phase*.993)+.08*np.sin(phase*2.01)
        mix(g*y*(1-np.exp(-t/attack))*np.exp(-17*np.maximum(0,t-d*beat)),b)
    for i,chord in enumerate(bars):
        b=4*i
        if voice!=2:
            play(b,chord[0],1.7,.64,4)
            play(b+2,chord[0]+7,1.6,.44,4)
        if voice in (0,3):
            for e,g in [(0,.26),(1.52,.16),(2.68,.2)]:
                for j,n in enumerate(chord[1:]):play(b+e+j*.02,n,1.18,g,voice)
            for j,idx in enumerate([2,3,4,2,1,3,2,4][i%4:][:3]):
                play(b+[.63,1.94,3.2][j],chord[idx]+12,.76,.24,0)
            for j in range(8):
                t=time(.25)
                mix(noise(t,3150,7220)*np.exp(-39*t)*(.038 if j%2 else .015),b+j*.5)
                if j%4==2:mix(.057*noise(t,385,4800)*np.exp(-17*t),b+j*.5)
        if voice==1:
            for j,n in enumerate([1,2,3,2,4,3,2,3]):
                play(b+j/2,chord[n]+(12 if i%3==2 and j==4 else 0),1,.48,1)
        if voice==2:
            for j,n in enumerate(chord):
                play(b+j*.031,n,3.83,.3,2)
            play(b+1,chord[3]+12,2,.13,3)
    for delay,g in [(.037,.23),(.091,.14),(.196,.092),(.312,.055)]:x+=np.roll(x,int(delay*sr))*g
    write(name,x)
a=[(41,53,57,60,64),(38,53,57,60,65),(43,53,58,62,67),(36,52,58,62,67),
   (41,52,57,60,64),(45,52,55,60,64),(43,50,55,59,62),(36,52,55,58,62)]
b=[(40,52,55,59,64),(36,52,55,60,64),(43,50,55,59,62),(38,50,54,57,62),
   (40,52,55,59,64),(45,52,57,60,64),(38,50,54,57,62),(35,51,54,59,63)]
perform('Lago',82,a,0)
perform('Costa',109,b,1)
perform('Vale',68,b[1:]+b[:1],2)
perform('Serra',117,[tuple(n+3 for n in c) for c in a[::-1]],3)
t=time(7)
write('Static',noise(t,390,8200)*(.93+.07*np.sin(2*np.pi*1.3*t))+.16*noise(t,110,900),.104)
phase=2*np.pi*np.cumsum(640+110*np.sin(12*t)+43*noise(t,5,55))/sr
write('Flutter',(.52*np.sin(phase)+.15*np.sin(phase*2.01)+noise(t,160,2600))*(.52+.36*np.sin(33*t)+.21*noise(t,2,21)),.093)
t=time(.22)
y=0
for start,fr,g in [(.003,623,1),(.042,238,.76),(.058,990,.19)]:
    u=np.maximum(0,t-start)
    y+=g*(u>0)*np.exp(-57*u)*(np.sin(2*np.pi*fr*u)+1.8*noise(t,450,6000)*np.exp(-191*u))
write('Detent',y,.10)
