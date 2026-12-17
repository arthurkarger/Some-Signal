#ifndef SOME_SIGNAL_ENTRY_FILM
#define SOME_SIGNAL_ENTRY_FILM
// R dried paths, G normalized connected arrival time, BA tangent slopes.
// The floor keeps its original UV2 and uses the same GGX, probe and mirror paths.
TEXTURE2D(_EntryMap);
float4 _EntryFilm;     // strength, flood clock, width, depth
float4 _EntryFinish;   // perceptual roughness, ripple amplitude, flow rate

half EntryWet(float3 p,float2 screenX,float2 screenY,half3 geom,half joint,half patina,inout half3 albedo,inout half rough,inout half3 normal)
{
    bool turn=p.x>.47 && p.z>7.4;
    float s=turn?8.36+p.x:p.z;
    float lateral=turn?8.36-p.z:p.x;
    bool sill=_Floor<.5;
    if(sill && (abs(p.x)>.431 || p.z>.122 || p.z<.028 || p.y>.015))return 0;
    if(!sill && (abs(lateral)>.80 || s>14.83 || (!turn && s>8.52)))return 0;

    float2 strip=float2(clamp(lateral/1.48+.5,.02,.98),s);
    float lane=floor(s*.25);
    float2 atlas=float2((strip.x+lane)*.25,.5+(s-4*lane+.12917)*.1171875);
    float2 dx=(turn?float2(-screenX.y,screenX.x):screenX)*float2(.25/1.48,.1171875);
    float2 dy=(turn?float2(-screenY.y,screenY.x):screenY)*float2(.25/1.48,.1171875);
    float4 mask=SAMPLE_TEXTURE2D_GRAD(_EntryMap,sampler_Residue,atlas,dx,dy);
    half deposit=sill?0:mask.r;
    float2 relief=mask.ba-.5;
    if(turn)relief=float2(relief.y,-relief.x);
    float liquid=0;
    float drift=0;
    UNITY_BRANCH if(p.z<_EntryFilm.w && abs(p.x)<.5*_EntryFilm.z)
    {
        float2 uv=float2(p.x/_EntryFilm.z+.5,.005+.489*p.z/_EntryFilm.w);
        float2 scale=float2(1,.489)/_EntryFilm.zw;
        float4 flood=SAMPLE_TEXTURE2D_GRAD(_EntryMap,sampler_Residue,uv,screenX*scale,screenY*scale);
        float arrival=flood.g;
        float front=.089+.82*_EntryFilm.y;
        float seam=saturate(joint*1.65);
        float ripple=arrival*46-_Time.y*_EntryFinish.z*1.37+patina*.9;
        drift=sin(ripple)*.68+sin(.57*ripple+p.x*48)*.32;
        float difference=front-arrival+.026*seam+.006*drift;
        liquid=smoothstep(-.012,.014,difference);
        // Keep the stream inside the actual opening until it clears the oak stop.
        liquid*=1-smoothstep(.389,.433,abs(p.x))*(1-smoothstep(.115,.24,p.z));
        float lip=1-smoothstep(.0,.037,abs(difference));
        float2 slope=(flood.ba-.502)*4.5;
        relief=lerp(relief,slope*(.25*lip+.048*drift),liquid);
    }
    float body=saturate(max(deposit,liquid)*_EntryFilm.x);
    if(body<.003)return 0;
    float depth=saturate(.26+.43*body+.18*liquid+.28*joint+.27*(patina-.5)+.032*drift);
    half3 pigment=lerp(half3(.208,.021,.012),half3(.039,.0035,.003),depth);
    albedo=lerp(albedo,pigment,body*(.72+.27*depth));
    rough=lerp(rough,clamp(_EntryFinish.x+.084*(patina-.5)+.055*(1-liquid)+.014*drift,.125,.45),body);
    float3 wetNormal=normalize(geom+float3(relief.x,0,relief.y)*_EntryFinish.y);
    normal=normalize(lerp(normal,wetNormal,body*(.38+.48*liquid)));
    return body;
}
#endif
