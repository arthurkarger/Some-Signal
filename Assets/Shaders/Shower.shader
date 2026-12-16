Shader "Some Signal/Shower"
{
    Properties
    {
        _Flow("Pressure",Float)=0
        _Steam("Humidity",Float)=0
        _Noise("Turbulence",2D)="gray"{}
        _Probe("Bath HDR",Cube)=""{}
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURECUBE(_Probe); SAMPLER(sampler_Probe);
            CBUFFER_START(UnityPerMaterial)
            float _Flow,_Steam;
            CBUFFER_END
            float _RelayRoomPower,_BathLoss,_BathCapture;
            struct V {float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 info:TEXCOORD2;};
            V Vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float t=_Time.y;
                float f=frac(seed.x*31.33+seed.y*19.27);
                float a=seed.x*6.283;
                float2 dir=float2(cos(a),sin(a));
                float3 p=float3(2.581,1.815,5.54);
                float2 size;
                float alpha;
                float mode;
                if(seed.z<.73)
                {
                    mode=0;
                    float s=frac((1.92+.61*f)*t+seed.z*74);
                    float d=s*(.62+.38*s);
                    p.xz+=dir*(.02+.075*seed.y)*(1+d*.42)+float2(.092*d,.004*sin(9*t+a)*d);
                    p.y-=1.607*d;
                    size=float2(.00072+f*.0011,min(.034+.069*f,1.608*min(d,1-d)));
                    alpha=.38*_Flow;
                }
                else if(seed.z<.945)
                {
                    mode=1;
                    float s=frac(t*(2.7+seed.y)+f*16);
                    p+=float3(.09,-1.592,0);
                    p.xz+=dir*(.101+s*.13);
                    p.y+=s*(1-s)*(.27+seed.y*.31);
                    if(seed.z>.91)
                    {
                        p.x+=.18*(seed.y-.5);
                        p.z=5.74+.245*s;
                        p.y+=.39+.15*f;
                    }
                    size=float2(.0021,.0028+f*.004);
                    alpha=.50*_Flow*(1-s*s);
                }
                else
                {
                    mode=2;
                    float s=frac(t*(.074+f*.057)+seed.y);
                    float spread=s*_Steam;
                    p.xz+=dir*(.08+spread*1.32)+float2(.115*sin(1.2*t+a),-.97*spread);
                    p.xz=clamp(p.xz,float2(1.58,3.64),float2(3.98,5.58));
                    p.y=.76+1.64*s+.07*sin(a+t*.7);
                    size=float2(.32,.42)*(.62+spread+seed.y*.47);
                    alpha=.109*_Steam*sin(3.14159*s);
                }
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=mode==0?float3(-.058,1,0):UNITY_MATRIX_V[1].xyz;
                o.world=p+right*uv.x*size.x+up*uv.y*size.y;
                o.pos=TransformWorldToHClip(o.world);
                if(alpha<.0001 || (mode==2 && (_Steam<=.005 || _BathCapture>.5))) o.pos=float4(2,2,2,1);
                o.uv=float4(uv,seed.xy);
                o.info=float3(mode,alpha,o.pos.w);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 u=i.uv.xy;
                half fade=saturate(1-dot(u,u));
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 col;
                if(i.info.x>1.5)
                {
                    float2 q=i.uv.zw+.23*u+_Time.y*float2(.016,-.041);
                    half2 noise=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,q).rg;
                    float depth=LinearEyeDepth(SampleSceneDepth(i.pos.xy/_ScaledScreenParams.xy),_ZBufferParams);
                    fade*=fade*saturate((depth-i.info.z)*6)*smoothstep(.1,.65,i.info.z)*smoothstep(.21,.64,noise.x*.67+noise.y*.33);
                    fade*=saturate((5.99-i.world.z)*4)*saturate((i.world.z-3.4)*4)*saturate((2.58-i.world.y)*4);
                    half3 irradiance=SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,float3(.5,.7,-.5),5).rgb;
                    col=.32*irradiance+half3(.28,.30,.29);
                }
                else
                {
                    float3 n=normalize(view+UNITY_MATRIX_V[0].xyz*u.x+float3(0,.19*u.y,0));
                    half3 spec=SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,reflect(-view,n),2).rgb;
                    col=half3(.12,.15,.15)+.65*spec+.31*pow(saturate(1-abs(u.x-.31)),9);
                }
                return half4(col*_RelayRoomPower*(1-_BathLoss),fade*i.info.y);
            }
            ENDHLSL
        }
    }
}
