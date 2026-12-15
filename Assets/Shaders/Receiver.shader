Shader "Some Signal/RX47"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Silkscreen",2D)="white"{}
        [NoScaleOffset] _Probe("Cabinet reflections",Cube)=""{}
        _Lamp("Pilot lamp",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Lamp;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURECUBE(_Probe); SAMPLER(sampler_Probe);
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            Varyings Vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.world=TransformObjectToWorld(positionOS);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=uv;
                return o;
            }
            float _RelayRoomPower, _RelaySpiritDim;
            half4 Frag(Varyings i):SV_Target
            {
                half power = _RelayRoomPower * (1 - _RelaySpiritDim);
                half3 ink=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                if(i.uv.y<.21875)
                    return half4(ink*power*(i.uv.x>.60 ? .82h : .37h),1);
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                half3 reflected=SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,reflect(-eye,float3(0,0,-1)),2.2).rgb;
                half fresnel=.038h+.34h*pow(1-saturate(-eye.z),5);
                half ends=abs(2*i.uv.x-1);
                half3 light=half3(.155,.17,.15)*power+_Lamp*(.85h+.45h*ends*ends)*half3(1,.78,.45);
                return half4(ink*light+reflected*fresnel*power,1);
            }
            ENDHLSL
        }
    }
}
