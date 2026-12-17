Shader "Some Signal/Relay Interior"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Albedo",2D)="white"{}
        [NoScaleOffset] _Surface("Normal XY / AO / Roughness",2D)="white"{}
        [NoScaleOffset] _Transport("Direct irradiance 0..3",2D)="black"{}
        [NoScaleOffset] _Direction("Bent normal / specular visibility",2D)="gray"{}
        [NoScaleOffset] _Secondary("Secondary",2D)="black"{}
        [NoScaleOffset] _Combined("Combined",2D)="black"{}
        [NoScaleOffset] _Bounce0("Bounce0",2D)="black"{}
        [NoScaleOffset] _Bounce1("Bounce1",2D)="black"{}
        [NoScaleOffset] _Bounce2("Bounce2",2D)="black"{}
        [NoScaleOffset] _SplitSum("SplitSum",2D)="black"{}
        [HideInInspector] _Loose("Local irradiance",Vector)=(0,0,0,0)
        _Tint("Tint",Color)=(1,1,1,1)
        _Rough("Roughness scale", Float)=1
        _Metal("Metalness", Float)=0
        _Strength("Normal strength",Float)=0
        _Glow("Emission",Float)=0
        [NoScaleOffset] _Residue("Dust / staining",2D)="gray"{}
        [NoScaleOffset] _EntryMap("Stain and arrival",2D)="black"{}
        [NoScaleOffset] _SprayMap("Entry impact / runoff / slopes",2D)="black"{}
        [HideInInspector] _MovingEntry("Hinged front",Float)=0
        _Floor("Varnished floor",Float)=0
        _Wear("Wall weathering",Float)=0
        _Glass("Cold window",Float)=0
        _Cloth("Linen",Float)=0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Culling",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "BakedInterior"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma multi_compile_instancing
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Loose;
                half _Rough, _Metal, _Strength, _Glow, _Wear, _Cull, _Floor, _Glass, _Cloth, _MovingEntry;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            TEXTURE2D(_Transport); SAMPLER(sampler_Transport);
            TEXTURE2D(_Direction); SAMPLER(sampler_Direction);

            TEXTURE2D(_Residue); SAMPLER(sampler_Residue);
            TEXTURE2D(_RelayMirror); SAMPLER(sampler_RelayMirror);
            float4x4 _RelayVP;
            float _RelayValid;

            #include "RelayLight.hlsl"
            #include "EntryFilm.hlsl"

            struct Attributes
            {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 baked : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 n : TEXCOORD2;
                half4 t : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = float4(v.uv,v.baked);
                o.n = TransformObjectToWorldNormal(v.normal);
                o.t = half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w*GetOddNegativeScale());
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb*_Tint.rgb;
                half4 surface = SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv.xy);
                half2 xy = (surface.rg*2-1)*_Strength;
                half3 n = normalize(i.n*sqrt(saturate(1-dot(xy,xy))) + i.t.xyz*xy.x + cross(i.n,i.t.xyz)*i.t.w*xy.y);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half rough = clamp(surface.a*_Rough,.16h,.96h);
                half ao = lerp(1.h,surface.b,.78h);
                // Attenuate sparkling from subpixel changes in the tangent frame.
                half3 dx = ddx(n), dy = ddy(n);
                rough = sqrt(saturate(rough*rough+min(.12h,.18h*(dot(dx,dx)+dot(dy,dy)))));
                float4 field = SAMPLE_TEXTURE2D(_Direction,sampler_Direction,i.uv.zw);
                float3 geo = SafeNormalize(i.n);
                float3 bent = SafeNormalize(field.rgb*2-1);
                float3 p = i.world;
                half stain = SAMPLE_TEXTURE2D(_Residue,sampler_Residue,float2(p.x+p.z,p.y+.36*p.x)*float2(.34,.51)).g;
                UNITY_BRANCH if (_Wear > 0)
                {
                    half skirting = saturate(1-p.y*3);
                    half reveal = saturate((p.z-8.9)*3)*saturate(1-abs(p.x)*1.55);
                    half damp = saturate(.62h-stain)*(.07h+.53h*skirting+.31h*reveal);
                    baseColor *= 1-damp*half3(.43,.45,.55);
                    rough = saturate(rough+.19h*damp);
                }
                UNITY_BRANCH if (_Glass > 0)
                {
                    // Residual condensation along cold glazing edges, preserving
                    // clear reflections in the middle of the two window sashes.
                    float2 frame = abs((p.xy-float2(0,1.595))/float2(.451,.688));
                    half film = smoothstep(.55h,1.02h,max(frame.x,frame.y)+.38h*(stain-.16h));
                    rough += film*(.13h+.44h*stain);
                    baseColor += film*half3(.006,.009,.012);
                }
                half entryWet=0;
                half metal = _Metal;
                // Take derivatives before any per-pixel projection decisions.
                // The spray belongs to the corridor face. Reconstruct its
                // closed position without changing world-space lighting or UV2.
                float3 filmPoint=p;
                UNITY_BRANCH if (_MovingEntry>.5)
                {
                    float2 offset=p.xz-_EntrySwing.xy;
                    filmPoint.xz=_EntrySwing.xy+float2(dot(offset,_EntrySwing.zw),
                        offset.y*_EntrySwing.z-offset.x*_EntrySwing.w);
                }
                float3 screenX=ddx(filmPoint),screenY=ddy(filmPoint);
                UNITY_BRANCH if (_EntryFilm.x>0 && filmPoint.z>=-.0001 && p.y>-.003)
                {
                    bool boards = _Floor>.5 || (_MovingEntry<.5 && p.z>=0 && p.y<.016 && p.z<=.122 && abs(p.x)<.432 && geo.y>.55);
                    // Restrict to the first span. Leave the sconce and loose props alone.
                    UNITY_BRANCH if (p.z<3.52 && abs(p.x)<.965 && p.y<=2.584 && _Glow==0 &&
                        (_Loose.w<.5 || abs(p.x)>.953) &&
                        !(p.x<-.54 && abs(p.z-2.65)<.14 && abs(p.y-2.02)<.28 && p.x>-.949))
                        entryWet=EntrySpray(filmPoint,screenX,screenY,geo,boards,stain,baseColor,rough,n,metal);
                    // The advancing pool and the long trail sit above the older impact.
                    UNITY_BRANCH if (boards)
                        entryWet=max(entryWet,EntryWet(p,screenX.xz,screenY.xz,geo,
                            saturate(1-surface.b+length(xy)*.4),stain,baseColor,rough,n));
                }
                float3 reflected = RelayIBL(p,reflect(-eye,n),rough);
                // No UV2 is valid on a newly exposed or detached surface.
                // Keep the corridor environment and roughness-dependent Fresnel.
                UNITY_BRANCH if (_Loose.w > .5)
                {
                    half2 split=SAMPLE_TEXTURE2D(_SplitSum,sampler_SplitSum,half2(saturate(dot(n,eye)),rough)).rg;
                    half3 reflectance=lerp(half3(.04,.04,.04),baseColor,metal);
                    half3 spec=saturate(reflectance*split.x+split.y);
                    half3 irradiance=_Loose.rgb*baseColor*(1-metal);
                    return half4(RelayCameraResponse(ao*(irradiance*(1-spec)+reflected*spec)),1);
                }
                float mirrorWeight = 0;
                UNITY_BRANCH if (_Floor > 0)
                {
                    // More polish along the worn route and dust close to the skirting.
                    half edge = saturate((max(min(abs(p.x),abs(p.z-8.36)),max(-p.x,p.z-8.36))-.66)*3.45);
                    half scuff = saturate(.55h-stain);
                    rough = clamp(rough+(1-entryWet)*(.095h*edge+.105h*scuff-.06h),.185h-.06h*entryWet,.69h);
                    baseColor *= 1.01h+.044h*edge+.1h*stain;
                    // Microdust obscures the reflection near the edge of each run.
                    reflected *= 1-.09h*edge;
                    UNITY_BRANCH if (_RelayValid>.5)
                    {
                        float4 planeClip = mul(_RelayVP,float4(p,1));
                        float2 uv = planeClip.xy/max(.0001,planeClip.w)*.5+.5;
                        half border = saturate(18*min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
                        uv += float2(dot(n,UNITY_MATRIX_V[0].xyz),-dot(n,UNITY_MATRIX_V[1].xyz))*.027;
                        half mip = clamp(rough*8.4h+.94h,2.h,6.2h);
                        half3 mirror = SAMPLE_TEXTURE2D_LOD(_RelayMirror,sampler_RelayMirror,uv,mip).rgb;
                        reflected = lerp(reflected,mirror*(1-.09h*edge),border);
                        mirrorWeight = border;
                    }
                }
                float3 f0 = lerp(lerp(float3(.04,.04,.04),float3(.025,.025,.025),entryWet),baseColor,metal);
                float3 albedo=baseColor*(1-metal);
                float4 first = SAMPLE_TEXTURE2D(_Transport,sampler_Transport,i.uv.zw);
                float2 last = SAMPLE_TEXTURE2D(_Secondary,sampler_Transport,i.uv.zw).rg;
                first=(exp2(first*10)-1)/32;
                last=(exp2(last*10)-1)/32;
                float weights[6]={first.x,first.y,first.z,first.w,last.x,last.y};
                float3 dd=0, ds=0;
                [unroll] for (int k=0;k<6;k++)
                {
                    float strength=weights[k]*_RelayGain[k].x;
                    UNITY_BRANCH if (strength>.00005)
                        RelaySource(k,strength,p,geo,n,eye,rough,f0,albedo,dd,ds);
                }
                // The reflected image already contains the luminous glass.
                ds*=1-mirrorWeight;
                float nv=saturate(dot(n,eye));
                float2 lut=SAMPLE_TEXTURE2D(_SplitSum,sampler_SplitSum,float2(nv,rough)).rg;
                float3 brdf=saturate(f0*lut.x+lut.y);
                // Macro visibility is integrated in the GI solve. Only fine-scale
                // material AO remains on diffuse. Bent visibility gates the IBL.
                float3 id=RelayIndirect(i.uv.zw)*albedo*(1-brdf)*ao;
                float visibility=saturate(field.a+dot(bent-geo,reflect(-eye,n))*.32);
                float3 env=reflected*brdf*lerp(visibility,1,mirrorWeight);
                float3 emission=RelayEmission(p,n,eye,baseColor);
                if (_Glow>2) { dd=0; ds=0; id=0; env=0; }
                if (_RelayDebug==1) return half4(dd,1);
                if (_RelayDebug==2) return half4(id,1);
                if (_RelayDebug==3) return half4(ds,1);
                if (_RelayDebug==4) return half4(env,1);
                if (_RelayDebug==5) return half4(visibility.xxx,1);
                if (_RelayDebug==6) return half4(saturate(4096*length(fwidth(i.uv.zw))*.15).xxx,1);
                if (_RelayDebug==7) return half4(emission,1);
                return half4(RelayCameraResponse(dd+id+ds+env+emission),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Loose;
                half _Rough, _Metal, _Strength, _Glow, _Wear, _Cull, _Floor, _Glass, _Cloth, _MovingEntry;
            CBUFFER_END
            struct DepthInput
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            float4 DepthVert(DepthInput v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.vertex.xyz);
            }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
