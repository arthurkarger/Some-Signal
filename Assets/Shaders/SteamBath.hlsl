#ifndef STEAM_BATH_INCLUDED
#define STEAM_BATH_INCLUDED
// Only materials of the bath receive this state. The lightmap is not rewritten.
float _BathLoss, _BathWet;
float4 _BathPush;
TEXTURE2D(_Faults); SAMPLER(sampler_Faults);
float3 BathTile(float3 p)
{
    float lower=1-step(1.024,p.y);
    float right=step(1.735+.125*lower,p.x);
    float2 center=float2(1.485+.125*lower+.5*right,1.084-.12*lower);
    float2 uv=(p.xy-center)/float2(.25,.12)+.5;
    float id=right+2*lower;
    if(p.z<5.98 || min(uv.x,uv.y)<0 || max(uv.x,uv.y)>1) id=-1;
    return float3(uv,id);
}
float BathOffset(float3 p)
{
    float id=BathTile(p).z;
    return id<0?0:id<1?_BathPush.x:id<2?_BathPush.y:id<3?_BathPush.z:_BathPush.w;
}
void BathFinish(float3 p, inout half3 baseColor, inout half3 n, inout half rough)
{
    float pool=1-smoothstep(.17,.87,length((p.xz-float2(2.635,5.54))*float2(.96,1.26)));
    float splash=pool*(1-smoothstep(.56,1.29,p.y));
    float wet=saturate(splash*_BathWet*(.91+.09*sin(p.z*111+p.x*62)));
    rough=lerp(rough,.17h,wet*.87);
    baseColor*=1-wet*.096;
    if(_Tiles>.5)
    {
        float3 t=BathTile(p);
        float2 atlas=(t.xy+float2(fmod(t.z,2),1-floor(t.z*.5)))*.5;
        half4 f=SAMPLE_TEXTURE2D(_Faults,sampler_Faults,atlas);
        float crack=f.r+_Tallies*f.g;
        float dirt=f.b+_Tallies*f.a;
        float edge=crack+dirt*.46;
        float2 slope=float2(ddx(edge),ddy(edge));
        if(t.z>=0)
        {
            n=normalize(n+half3(slope.x,-slope.y,0)*.41);
            rough=saturate(rough+.27*edge);
            baseColor*=1-saturate(.65*crack+.31*dirt);
        }
    }
}
#endif
