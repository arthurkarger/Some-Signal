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
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Rough, _Metal, _Strength, _Glow, _Wear, _Cull;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            TEXTURE2D(_Transport); SAMPLER(sampler_Transport);

            struct Attributes
            {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 baked : TEXCOORD1;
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
                half rough = clamp(surface.a*_Rough,.19h,1.h);
                half ao = lerp(1.h,surface.b,.85h);
                // Second scale breaks up repeating plaster, concentrated at the sill and skirting.
                UNITY_BRANCH if (_Wear > 0)
                {
                    float2 u = float2(i.world.x+i.world.z, i.world.y);
                    half stain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,u*float2(.293,.124)+.37).g;
                    half damp = saturate((.58h-stain)*2.h)*_Wear;
                    damp *= .26h+.56h*saturate(1.25h-i.world.y)+.18h*saturate(i.world.z-8.1);
                    baseColor *= 1-damp*half3(.48,.4,.52);
                    rough = saturate(rough+.1h*damp);
                }
                half3 energy = SAMPLE_TEXTURE2D(_Transport,sampler_Transport,i.uv.zw).rgb;
                energy = 4*energy*energy;
                // Preserve the broad light gradient. A weak cool floor keeps the toe of ACES readable.
                energy = max(energy,half3(.013,.016,.02));
                half3 diffuse = baseColor*(1-_Metal)*energy*ao;
                half3 reflected = GlossyEnvironmentReflection(reflect(-eye,n),i.world,rough,ao,GetNormalizedScreenSpaceUV(i.pos));
                half3 f0 = lerp(half3(.04,.04,.04),baseColor,_Metal);
                half grazing = Pow4(1-saturate(dot(n,eye)));
                half3 spec = reflected*lerp(f0,max(f0,1-rough),grazing)/(1+rough*rough*3);
                return half4(diffuse + spec + baseColor*_Glow,1);
            }
            ENDHLSL
        }
    }
}
