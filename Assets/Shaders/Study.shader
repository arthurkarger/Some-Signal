Shader "Some Signal/Study"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Base",2D)="white"{}
        [NoScaleOffset] _Surface("Normal XY / AO / Roughness",2D)="white"{}
        [NoScaleOffset] _LightField("Cycles irradiance",2D)="black"{}
        [NoScaleOffset] _Probe("Study HDR",Cube)=""{}
        [NoScaleOffset] _SplitSum("BRDF",2D)="white"{}
        [HideInInspector] _ListenerNeck("Neck pivot and yaw",Vector)=(0,0,0,0)
        _RoomMin("Room minimum",Vector)=(6.75,0,6.34,0)
        _RoomMax("Room maximum",Vector)=(10.65,2.58,10.38,0)
        _Capture("Probe position",Vector)=(8.31,1.49,8.36,0)
        _Tint("Tint",Color)=(1,1,1,1)
        _Rough("Roughness scale",Float)=1
        _Metal("Metal",Float)=0
        _Strength("Normal",Float)=1
        _Glow("Emission",Float)=0
        _ProbeDiffuse("Dynamic receiver",Float)=0
        [HideInInspector] _LocalLight("Local probe irradiance",Vector)=(0,0,0,0)
        _Bath("Bathroom",Float)=0
        _Tiles("Pressed ceramic",Float)=0
        _Tallies("Engraved strokes",Float)=1
        _Faults("Crack atlas",2D)="black"{}
        _Glass("Window",Float)=0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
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
            #pragma shader_feature_local_fragment _GROOM_CLIP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            CBUFFER_START(UnityPerMaterial)
                float4 _RoomMin, _RoomMax, _Capture, _ListenerNeck, _LocalLight;
                half4 _Tint;
                half _Rough, _Metal, _Strength, _Glow, _Glass, _Cull, _ProbeDiffuse, _Bath, _Tiles, _Tallies;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            TEXTURE2D(_LightField); SAMPLER(sampler_LightField);
            TEXTURE2D(_SplitSum); SAMPLER(sampler_SplitSum);
            TEXTURECUBE(_Probe); SAMPLER(sampler_Probe);

            #include "SteamBath.hlsl"
            // Intersect the reflection ray with the actual plaster planes.
            float3 Parallax(float3 p, float3 ray)
            {
                float3 bounds = lerp(_RoomMin.xyz, _RoomMax.xyz, step(0,ray));
                float3 distanceToWall = abs(bounds - p) / max(abs(ray), .00001);
                return p + ray * min(distanceToWall.x,min(distanceToWall.y,distanceToWall.z)) - _Capture.xyz;
            }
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
                if (_Tiles>.5) o.world.z+=BathOffset(o.world);
                o.uv = float4(v.uv,v.baked);
                o.n = TransformObjectToWorldNormal(v.normal);
                o.t = half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w*GetOddNegativeScale());
                // Only the pooled Listener supplies a nonzero yaw. Bend from the shoulders
                // into a rigid skull using one world pivot for the five separate FBX parts.
                UNITY_BRANCH if (abs(_ListenerNeck.w) > .00001)
                {
                    float3 offset = o.world - _ListenerNeck.xyz;
                    float angle = _ListenerNeck.w * smoothstep(-.10,.115,offset.y);
                    float s,c;
                    sincos(angle,s,c);
                    float2x2 yaw = float2x2(c,s,-s,c);
                    o.world.xz = _ListenerNeck.xz + mul(yaw,offset.xz);
                    o.n.xz = mul(yaw,o.n.xz);
                    o.t.xz = mul(yaw,o.t.xz);
                }
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            float _RelayRoomPower, _RelaySpiritDim;
            half4 Frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
                #if defined(_GROOM_CLIP)
                    clip(albedo.a-.34h);
                #endif
                half3 baseColor = albedo.rgb*_Tint.rgb;
                half4 surface = SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv.xy);
                half2 xy = (surface.rg*2-1)*_Strength;
                half3 n = normalize(i.n*sqrt(saturate(1-dot(xy,xy))) + i.t.xyz*xy.x + cross(i.n,i.t.xyz)*i.t.w*xy.y);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half rough = clamp(surface.a*_Rough,.16h,.96h);
                UNITY_BRANCH if (_Bath>.5) BathFinish(i.world,baseColor,n,rough);
                half ao = _ProbeDiffuse > .5 ? 1.h : lerp(1.h,surface.b,.78h);
                // Attenuate sparkling from subpixel changes in the tangent frame.
                half3 dx = ddx(n), dy = ddy(n);
                rough = sqrt(saturate(rough*rough+min(.12h,.18h*(dot(dx,dx)+dot(dy,dy)))));
                half3 incident;
                // Moving subjects have no room lightmap UV. Use the broadest
                // directional lobe of the office HDR probe for diffuse light.
                UNITY_BRANCH if (_ProbeDiffuse > 1.5) incident=_LocalLight.rgb;
                else if (_ProbeDiffuse > .5)
                {
                    incident = SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,n,6).rgb;
                }
                else
                {
                    incident = SAMPLE_TEXTURE2D(_LightField,sampler_LightField,i.uv.zw).rgb;
                    incident = 2 * incident * incident;
                }
                half nv = saturate(dot(n,eye));
                half3 f0 = lerp(half3(.04,.04,.04),baseColor,_Metal);
                float3 r = Parallax(i.world,reflect(-eye,n));
                half3 sky = SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,r,rough*(10.2h-4.2h*rough)).rgb;
                half2 brdf = SAMPLE_TEXTURE2D(_SplitSum,sampler_SplitSum,float2(nv,rough)).rg;
                half3 spec = sky * (f0*brdf.x+brdf.y) * lerp(1.h,ao,rough);
                half3 diffuse = baseColor*(1-_Metal)*(1-f0)*incident*ao;
                half power = _RelayRoomPower * (1 - _RelaySpiritDim * step(6.0, _RoomMin.x));
                // Preserve the window contribution near the east sash during the local voltage dip.
                UNITY_BRANCH if (_Bath>.5 && _BathLoss>0)
                {
                    half fromWindow=smoothstep(2.5,4.05,i.world.x)*saturate(.42-.35*n.x);
                    power*=1-_BathLoss*(1-max(fromWindow,_Glass));
                }
                if (_Glass>.5) return half4((half3(.009,.017,.032) + spec)*power,1);
                return half4((diffuse + spec + _Glow*baseColor)*power,1);
            }
            ENDHLSL
        }
    }
}
