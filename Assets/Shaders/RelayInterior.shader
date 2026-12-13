Shader "Some Signal/Relay Interior"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Albedo",2D)="white"{}
        [NoScaleOffset] _Surface("Normal XY / AO / Roughness",2D)="white"{}
        [NoScaleOffset] _Transport("Cycles diffuse UV2",2D)="black"{}
        _Tint("Tint",Color)=(1,1,1,1)
        _Rough("Roughness scale", Float)=1
        _Metal("Metalness", Float)=0
        _Strength("Normal strength",Float)=0
        _Glow("Emission",Float)=0
        [NoScaleOffset] _Residue("Dust / staining",2D)="gray"{}
        _Floor("Varnished floor",Float)=0
        _Wear("Wall weathering",Float)=0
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Rough, _Metal, _Strength, _Glow, _Wear, _Cull, _Floor;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            TEXTURE2D(_Transport); SAMPLER(sampler_Transport);

            TEXTURE2D(_Residue); SAMPLER(sampler_Residue);
            TEXTURE2D(_RelayMirror); SAMPLER(sampler_RelayMirror);
            float4x4 _RelayVP;
            float _RelayValid;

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
            // Finite source approximation to the wall fixture's highlight. Only the
            // glossy lobe is evaluated here. Cycles already integrated diffuse light.
            half3 Fixture(float3 delta, half3 n, half3 eye, half rough, half3 f0, half3 energy)
            {
                float d2 = max(dot(delta,delta),.017);
                half3 l = delta*rsqrt(d2);
                half3 h = SafeNormalize(l+eye);
                float nh = saturate(dot(n,h));
                float a2 = max(.003,rough*rough*rough*rough + .011/d2);
                float denom = nh*nh*(a2-1)+1;
                float d = a2/(PI*denom*denom);
                half nl = saturate(dot(n,l));
                half nv = saturate(dot(n,eye));
                half k = .5h*rough*rough;
                half vis = nl/max(.04h,4*lerp(nl,1.h,k)*lerp(nv,1.h,k));
                half3 f = f0 + (1-f0)*Pow4(1-saturate(dot(h,eye)));
                return f * min(8.0,d*vis) * min(energy*1.8h,half3(1,.87,.72)*.62/d2);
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
                half3 energy = SAMPLE_TEXTURE2D(_Transport,sampler_Transport,i.uv.zw).rgb;
                energy = 4*energy*energy;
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
                half3 reflected = GlossyEnvironmentReflection(reflect(-eye,n),i.world,rough,ao,GetNormalizedScreenSpaceUV(i.pos));
                UNITY_BRANCH if (_Floor > 0)
                {
                    // More polish along the worn route and dust close to the skirting.
                    half edge = saturate((max(min(abs(p.x),abs(p.z-8.36)),max(-p.x,p.z-8.36))-.66)*3.45);
                    half scuff = saturate(.55h-stain);
                    rough = clamp(rough+.085h*edge+.09h*scuff-.038h,.185h,.69h);
                    baseColor *= .967h+.042h*edge+.11h*stain;
                    UNITY_BRANCH if (_RelayValid>.5)
                    {
                        float4 planeClip = mul(_RelayVP,float4(p,1));
                        float2 uv = planeClip.xy/max(.0001,planeClip.w)*.5+.5;
                        half border = saturate(18*min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
                        uv += float2(dot(n,UNITY_MATRIX_V[0].xyz),-dot(n,UNITY_MATRIX_V[1].xyz))*.027;
                        half mip = clamp(rough*10.2h+1.15h,2.h,6.4h);
                        half3 mirror = SAMPLE_TEXTURE2D_LOD(_RelayMirror,sampler_RelayMirror,uv,mip).rgb;
                        reflected = lerp(reflected,mirror*ao,border);
                    }
                }
                half3 f0 = lerp(half3(.04,.04,.04),baseColor,_Metal);
                half grazing = Pow4(1-saturate(dot(n,eye)));
                half3 spec = reflected*lerp(f0,max(f0,1-rough),grazing)/(1+rough*rough*2);
                float3 fixture = p.x>1 && p.z>7.32 ? float3(3.49,2.08,9.085) :
                    (p.z<4.76 ? float3(-.725,2.08,2.65) :
                     (p.z<7.52 ? float3(-.725,2.08,6.87) : float3(0,2.318,8.41)));
                if (_Floor < .5 && _Glow < .01)
                    spec += Fixture(fixture-p,n,eye,rough,f0,energy)*ao;
                half3 diffuse = baseColor*(1-_Metal)*energy*ao;
                if (_Glow>2)
                {
                    // Frosted glass has a luminous central band with cooler, darker rims.
                    half z = p.y>2.22 ? (p.y-2.307)*10.4 : (p.y>1.7 ? (p.y-2.078)*7.5 : (p.y-1.103)*19);
                    half band = saturate(1-z*z);
                    return half4(baseColor*(_Glow*(.19h+.81h*band)*(.48h+.52h*saturate(dot(n,eye)))),1);
                }
                return half4(diffuse + spec + baseColor*_Glow,1);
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
                half4 _Tint;
                half _Rough, _Metal, _Strength, _Glow, _Wear, _Cull, _Floor;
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
