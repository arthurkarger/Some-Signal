#ifndef RELAY_LIGHT_INCLUDED
#define RELAY_LIGHT_INCLUDED

// Each direct-light texel stores E/pi for six sources. Receiver cosine,
// inverse-square falloff and finite-source occlusion are already integrated.
TEXTURE2D(_Secondary);
TEXTURE2D(_Combined);
TEXTURE2D(_Bounce0);
TEXTURE2D(_Bounce1);
TEXTURE2D(_Bounce2);
TEXTURE2D(_SplitSum); SAMPLER(sampler_SplitSum);
TEXTURE2D_ARRAY(_RelayEnvironment); SAMPLER(sampler_RelayEnvironment);
float4 _RelayPositions[6], _RelaySpectra[6], _RelayGain[6];
float _RelayFull;
float _RelayDebug;
float _RelayLinearCapture;

// The review readback and the virtual reflected camera must see the original
// radiance. Compress only the upper stops of the viewing camera before ACES.
// The curve has unit slope at the join and preserves RGB ratios.
float3 RelayCameraResponse(float3 radiance)
{
    float y=dot(radiance,float3(.2126,.7152,.0722));
    float excess=max(0,y-.46);
    float mapped=min(y,.46)+excess/(1+excess/1.18);
    float scale=(y>.46 && _RelayLinearCapture<.5)?mapped/max(y,.46):1;
    return radiance*scale;
}


float3 RelayIndirect(float2 uv)
{
    float3 result=float3(0,0,0);
    UNITY_BRANCH if (_RelayFull>.5)
    {
        float3 g = SAMPLE_TEXTURE2D(_Combined,sampler_Transport,uv).rgb;
        result=2*g*g;
    }
    else
    {
        float2 low=uv*float2(1,.5), high=low+float2(0,.5);
        float3 a=SAMPLE_TEXTURE2D(_Bounce0,sampler_Transport,low).rgb;
        float3 b=SAMPLE_TEXTURE2D(_Bounce0,sampler_Transport,high).rgb;
        float3 c=SAMPLE_TEXTURE2D(_Bounce1,sampler_Transport,low).rgb;
        float3 d=SAMPLE_TEXTURE2D(_Bounce1,sampler_Transport,high).rgb;
        float3 e=SAMPLE_TEXTURE2D(_Bounce2,sampler_Transport,low).rgb;
        float3 f=SAMPLE_TEXTURE2D(_Bounce2,sampler_Transport,high).rgb;
        result=2*(a*a*_RelayGain[0].y+b*b*_RelayGain[1].y+c*c*_RelayGain[2].y+
                  d*d*_RelayGain[3].y+e*e*_RelayGain[4].y+f*f*_RelayGain[5].y);
    }
    return result;
}

float3 RelayEnvironmentLayer(float2 uv, int index, float mip)
{
    float3 code = SAMPLE_TEXTURE2D_ARRAY_LOD(_RelayEnvironment,sampler_RelayEnvironment,uv,index,mip).rgb;
    return (exp2(code*9)-1)/64;
}

float3 RelayBox(float3 p,float3 r, float3 origin, float3 lo,float3 hi,int first,float mip)
{
    float3 signR=lerp(-1.0,1.0,step(0,r));
    float3 farPlane=(lerp(lo,hi,step(0,r))-clamp(p,lo,hi))*signR/max(abs(r),.0001);
    float3 d=SafeNormalize(p+r*min(farPlane.x,min(farPlane.y,farPlane.z))-origin);
    float2 uv=float2(atan2(d.x,d.z)*0.1591549431+.5,asin(clamp(d.y,-1,1))*INV_PI+.5);
    float3 result=float3(0,0,0);
    UNITY_BRANCH if (_RelayFull>.5)
    {
        result=RelayEnvironmentLayer(uv,first+6,mip);
    }
    else
    {
        [unroll] for (int k=0;k<6;k++)
            result += _RelayGain[k].y * RelayEnvironmentLayer(uv,first+k,mip);
    }
    return result;
}
float3 RelayIBL(float3 p,float3 r,float rough)
{
    float mip=6*rough;
    float3 result=0;
    float bend=smoothstep(4.62,5.34,p.z), end=smoothstep(.61,1.19,p.x)*smoothstep(7.28,7.45,p.z);
    UNITY_BRANCH if (bend<1)
        result+=(1-bend)*RelayBox(p,r,float3(0,1.38,3.16),float3(-.96,0,0),float3(.96,2.58,5.42),0,mip);
    UNITY_BRANCH if (bend>0 && end<1)
        result+=bend*(1-end)*RelayBox(p,r,float3(0,1.38,7.92),float3(-.96,0,4.52),float3(1.24,2.58,9.32),7,mip);
    UNITY_BRANCH if (end>0)
        result+=end*RelayBox(p,r,float3(4.21,1.38,8.36),float3(.56,0,7.28),float3(6.6,2.58,9.32),14,mip);
    return result;
}

float3 RelaySchlick(float3 f0,float v)
{
    float t=1-saturate(v);
    return f0+(1-f0)*(t*t*t*t*t);
}

void RelaySource(int k, float e, float3 p, float3 geom, float3 n, float3 v,
                 float rough, float3 f0, float3 albedo, inout float3 diffuse, inout float3 specular)
{
    float3 l=_RelayPositions[k].xyz-p;
    float d2=max(.0001,dot(l,l));
    l*=rsqrt(d2);
    float nl=saturate(dot(n,l));
    float ng=saturate(dot(geom,l));
    float nv=max(.001,saturate(dot(n,v)));
    float3 h=SafeNormalize(l+v);
    float3 f=RelaySchlick(f0,dot(h,v));
    // Only apply the residual between the geometric and normal-mapped cosines.
    float3 incident=e*_RelaySpectra[k].rgb*clamp((.16+nl)/(.16+ng),.35,1.7);
    diffuse+=incident*(1-f)*albedo;
    // Cook-Torrance with Trowbridge-Reitz NDF and height-correlated Smith G2.
    // Broaden the lobe in proportion to the solid angle of the diffuser.
    float radius=_RelayPositions[k].w;
    float a2=clamp(rough*rough*rough*rough+.25*radius*radius/d2,.00065,1);
    float nh=saturate(dot(n,h));
    float q=nh*nh*(a2-1)+1;
    float D=a2/(PI*q*q);
    float gv=nl*sqrt(nv*nv*(1-a2)+a2);
    float gl=nv*sqrt(nl*nl*(1-a2)+a2);
    float vis=.5/max(.002,gv+gl);
    specular+=incident*f*(PI*D*vis)*saturate(nl*40);
}

float3 RelayEmission(float3 p,float3 n,float3 viewDir,float3 baseColor)
{
    if (_Glow<=0) return 0;
    if (_Glow<2) return baseColor*_Glow*(_Glass>.5?_RelayGain[5].x:_RelayGain[4].x);
    int k=p.y<1.5?4:(p.y>2.22?3:(p.x>1?2:(p.z<4.76?0:1)));
    float4 spectrum=_RelaySpectra[k];
    float z=(p.y-_RelayPositions[k].y)*(k==4?40:(k==3?10.85:7.49));
    float edge=saturate(1-z*z);
    float profile=(.37+.94*edge)*(.7+.38*saturate(dot(n,viewDir)));
    return spectrum.rgb*spectrum.w*profile*_RelayGain[k].x;
}
#endif
