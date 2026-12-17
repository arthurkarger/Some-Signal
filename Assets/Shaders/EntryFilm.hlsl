#ifndef SOME_SIGNAL_ENTRY_FILM
#define SOME_SIGNAL_ENTRY_FILM
// R dried paths, G normalized connected arrival time, BA tangent slopes.
// The floor keeps its original UV2 and uses the same GGX, probe and mirror paths.
TEXTURE2D(_EntryMap);
float4 _EntrySwing;    // hinge XZ, cosine and sine of the opening angle
float4 _EntryFilm;     // strength, flood clock, width, depth
float4 _EntryFinish;   // perceptual roughness, ripple amplitude, flow rate

// Five unique projections in one shared 2K data texture, authored in entry_spray.py.
// Positions choose the plane rather than interpolated normals so that bevels,
// recessed panels and mouldings keep the same pattern as their parent wall.
TEXTURE2D(_SprayMap);
half EntrySpray(float3 p,float3 dx,float3 dy,half3 geo,bool boards,half patina,
    inout half3 baseColor,inout half rough,inout half3 normal,inout half metal)
{
    bool ceiling = p.y>2.578 && geo.y<-.85;
    bool flatFace = boards || ceiling;
    bool endWall = !flatFace && p.z<.15 && p.z<.96-abs(p.x);
    if (!flatFace && !endWall && abs(p.x)<.841) return 0;

    float2 origin, scale, coord, gx, gy;
    if (flatFace)
    {
        origin = boards ? float2(720,1040) : float2(1408,1040);
        scale = float2(boards ? 656 : 624,992)/float2(1.92,3.52);
        coord = p.xz+float2(.96,0);
        gx=dx.xz; gy=dy.xz;
    }
    else if (endWall)
    {
        origin = float2(16,1040);
        scale = float2(672,992)/float2(1.92,2.58);
        coord = p.xy+float2(.96,0);
        gx=dx.xy; gy=dy.xy;
    }
    else
    {
        origin = float2(p.x<0 ? 16 : 1040,16);
        scale = float2(992,992)/float2(3.52,2.58);
        coord = p.zy;
        gx=dx.zy; gy=dy.zy;
    }
    float2 uv = (origin+coord*scale)/2048;
    float4 ink = SAMPLE_TEXTURE2D_GRAD(_SprayMap,sampler_Residue,uv,gx*scale/2048,gy*scale/2048);
    if (ink.r<.014) return 0;

    // Premultiplied arrival avoids detached hairlines ahead of a moving tip.
    // Use the persisted pool clock, including on load. Static pigment has G=0.
    float arrival = ink.g/max(ink.r,.014);
    float head = _EntryFilm.y-arrival;
    float shown = smoothstep(-.052,-.002,head);
    float bead = saturate(1-abs(head)*28)*saturate(arrival*24);
    half absorb = saturate(.67h*_Wear + .45h*rough - .29h*metal);
    half mass = saturate(ink.r + (patina-.5h)*.19h*ink.r + bead*.12);
    half cover = saturate(shown*_EntryFilm.x*smoothstep(.012h,.48h,mass));
    // Less film adheres to the polished, protruding knob than to the backplate.
    if (endWall) cover *= 1-.76h*metal*smoothstep(.055,.115,p.z);
    half fresh = saturate(.1h+mass*.97h+(boards ? .32h : 0.h)-.4h*absorb
                          +.38h*(patina-.5h)+.34h*saturate(arrival*20)+bead);
    half clot = smoothstep(.65h,.99h,mass)*(.45h+.55h*patina);
    half3 dry = half3(.108,.024,.011);
    half3 wet = lerp(half3(.24,.012,.009),half3(.072,.0028,.0045),mass);
    half3 dye = lerp(dry,wet,fresh)*(1-.46h*clot);
    // Thin edges transmit the original grain. Thick liquid levels the substrate.
    half3 through = baseColor*half3(.51,.086,.054);
    baseColor = lerp(baseColor,lerp(through,dye,.52h+.45h*mass),cover);
    metal *= 1-cover;
    half finish = lerp(.61h+.13h*absorb,_EntryFinish.x,fresh)+.13h*clot;
    rough = lerp(rough,clamp(finish+.11h*(patina-.5h)-.055h*bead,.14h,.84h),cover);
    half2 slope = ink.ba-.502h;
    half3 relief = flatFace ? half3(slope.x,0,slope.y) :
                   (endWall ? half3(slope,0) : half3(0,slope.y,slope.x));
    if (_MovingEntry>.5) relief.xz=relief.x*_EntrySwing.zw;
    half3 level = lerp(normal,geo,.47h*fresh*mass);
    normal = normalize(lerp(normal,level+relief*_EntryFinish.y*(1.6h+bead),cover));
    return cover*fresh;
}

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
