"""Author a single linear, world-aligned film atlas. No runtime fluid solver.
R is deposited film, G arrival time, BA normal slope. Rows are flipped for Unity.
The lower square belongs to the sill, then four padded strips cover both hall runs."""
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from PIL import Image

rng=np.random.default_rng(97841)

def noise(n,k):
    a=nd.zoom(rng.standard_normal((k,k)),n/k,order=3)
    return a/a.std()

def flood(n=384):
    # Cheapest connected paths over a heterogeneous absorbent floor. The start
    # line sits underneath the original 88 cm leaf, inside the jambs.
    z,x=np.mgrid[0:n,0:n]/(n-1)
    x=x-.5
    vein=x+.037*np.sin(17*z)-.042*np.sin(7*z)
    channels=np.exp(-((vein-.11)/.042)**2)+.74*np.exp(-((vein+.195)/.022)**2)
    cost=np.clip(1+.27*noise(n,9)+.2*noise(n,24)+.13*noise(n,67)-.49*channels,.23,2)
    cost+=.23*np.cos(31*x+5*z)+.22*np.sin(73*x+7*z)
    cost=np.maximum(.14,cost)
    cost+=np.maximum(0,abs(x)-.235-.059*np.sin(15*z+3*x)-.054*noise(n,8)+.17*z**2)**2*155+np.maximum(0,z-.86)**2*12
    cost+=2.7*np.exp(-((x+.04)/.108)**2-((z-.687)/.12)**2)+2*np.exp(-((x-.24)/.07)**2-((z-.42)/.15)**2)
    cost+=np.exp(-((z-.108)/.039)**2)*np.exp(-((x+.063)/.068)**2)*3
    idx=np.arange(n*n).reshape(n,n)
    a=[]; b=[]; w=[]
    for dz,dx in [(1,0),(0,1),(1,1),(1,-1)]:
        cur=idx[:n-dz,max(-dx,0):n-max(dx,0)].ravel()
        other=cur+dx+dz*n
        a.extend([cur]);b.extend([other])
        w.append((cost.ravel()[cur]+cost.ravel()[other])*.5*np.hypot(dz*1.13,dx)/n)
    graph=coo_matrix((np.concatenate(w),(np.concatenate(a),np.concatenate(b))),shape=(n*n,n*n)).tocsr()
    src=idx[0,abs(x[0])<.21]
    t=dijkstra(graph,directed=False,indices=src,min_only=True).reshape(n,n)
    t=nd.zoom(t,1024/n)
    fine=noise(1024,96)*.0038+noise(1024,236)*.0013
    t=(t+fine)/np.min(t[-62])
    return np.clip(t,0,1)

def drops(h,w,scale,start,end):
    mark=np.zeros((h,w))
    def stamp(x,z,r,stretch,angle,level):
        mx=w*(.5+x/scale)
        mz=h*(z-start)/(end-start)
        sx=r*w/scale
        sz=r*h/(end-start)*stretch
        pad=max(2,int(max(sx,sz)*1.65)+1)
        i,j=round(mx),round(mz)
        l,b=max(0,i-pad),max(0,j-pad)
        right,top=min(w,i+pad+1),min(h,j+pad+1)
        if right<=l or top<=b:return
        v,u=np.mgrid[b:top,l:right]
        u=u-mx;v=v-mz
        c,s=np.cos(angle),np.sin(angle)
        a=(u*c+v*s)/sx
        y=(v*c-u*s)/sz
        theta=np.arctan2(y,a)
        rim=.09*np.sin(theta*3+angle*5)+.055*np.cos(5*theta+.8)+.035*np.sin(11*theta)
        d=np.hypot(a,y)+rim+.12*y
        patch=mark[b:top,l:right]
        np.maximum(patch,level*np.clip((1-d)*3,0,1)**.58*(1-.19*d),out=patch)
    z=.25
    while z<15:
        k=(1-z/16)**1.6
        x=.145*np.sin(1.8*z)+.107*np.sin(3.1*z)+rng.normal(0,.066)
        if 8.14<z<9.22:
            x=.1
        if start-.15<z<end+.15:
            r=rng.uniform(.008,.016)+rng.uniform(.01,.052)*k
            angle=rng.uniform(-.87,.87)
            stamp(x,z,r,1+rng.random()*1.38,angle,rng.uniform(.7,1))
            for j in range(int(5+16*k)):
                lateral=x+rng.normal(0,.077)
                length=z+rng.normal(.022,.083)
                stamp(lateral,length,max(.003,r*rng.uniform(.063,.43)),rng.uniform(1,2),angle*.7,rng.uniform(.53,.95))
        z+=rng.uniform(.065,.24)+.24*(1-k)
    return mark

def pack(r,g):
    slope=nd.gaussian_filter(np.maximum(r,np.clip((.982-g)*19,0,1)),1.4)
    v,u=np.gradient(slope)
    b=np.stack([r,g,.5-1.5*u,.5-1.5*v],axis=-1)
    return np.uint8(np.round(np.clip(b,0,1)*255))

def main():
    t=flood()
    # Guard the outer border, including the narrow space beside the threshold.
    t[:,0:7]=1;t[:,-7:]=1
    assert t[-1].min()>.96 and t[:,0].min()==1 and t[:,-1].min()==1
    pool=pack(np.zeros_like(t),t)
    # A quantized local flow field avoids screen derivatives near the advancing front.
    dz,dx=np.gradient(nd.gaussian_filter(t,3))
    for i,component in enumerate((dx,dz)):
        code=np.round(np.clip(component*182,-1,1)*9)
        pool[:,:,2+i]=np.uint8(128+13*code)
    # 4 m per strip with 128 mm overlap at each seam.
    r=drops(4032,256,1.48,-.4,16.4)
    trail=np.hstack([pack(r[i:i+1024],np.ones((1024,256))) for i in range(65,3000,960)])
    assert trail.shape==pool.shape
    atlas=np.vstack([pool,trail])
    out=Path(__file__).resolve().parents[1]/'Assets/Art/Steam/Entry_Surface.png'
    Image.fromarray(atlas[::-1]).save(out,compress_level=9)
    print('pool occupancy',[(v,round((t<v).mean(),4)) for v in (.15,.45,.75,.97)],'deposits',nd.label(r>.25)[1])

if __name__=='__main__':main()
