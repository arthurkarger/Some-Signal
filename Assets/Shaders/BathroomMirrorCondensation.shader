Shader "Some Signal/Wet silver"
{
    Properties
    {
        _Window("Reflected room",2D)="black"{}
        _Probe("Ambient",Cube)=""{}
        _Writing("Finger paths",2D)="black"{}
        _Mist("Droplets",2D)="gray"{}
        _Captured("Valid",Float)=0
        _Fog("Deposit",Float)=0
        _Written("Stroke clock",Float)=0
        _EntryWriting("Number only / opacity",Vector)=(0,1,0,0)
        _Digits("Station",Vector)=(0,0,0,0)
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
            float4 _Digits,_EntryWriting;
            float _Captured,_Fog,_Written;
            CBUFFER_END
            float _RelayRoomPower,_BathLoss;
            TEXTURE2D(_Window); SAMPLER(sampler_Window);
            TEXTURE2D(_Writing); SAMPLER(sampler_Writing);
            TEXTURE2D(_Mist); SAMPLER(sampler_Mist);
            TEXTURECUBE(_Probe); SAMPLER(sampler_Probe);
            struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;};
            V Vert(float3 p:POSITION)
            {
                V o;o.world=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.world);return o;
            }
            float3 writing(float2 uv)
            {
                float2 p=1-uv;
                if(_EntryWriting.x>.5)
                {
                    p=(p-.5)*float2(.87,.84)+float2(.5,.808);
                    if(p.y<=.66)return 0;
                }
                float3 path=SAMPLE_TEXTURE2D_LOD(_Writing,sampler_Writing,float2(p.x,1-p.y*.75/.66),0).rgb;
                float at=path.r*7.6;
                if(p.y>.66)
                {
                    float leading=step(.5,_Digits.x);
                    float x=(p.x-.5)/.096+(7+leading)*.5;
                    float j=floor(x)+1-leading;
                    float digit=j<1?_Digits.x:j<2?_Digits.y:j<3?_Digits.z:j<4?10:j<5?_Digits.w:j+6;
                    float v=(p.y-.668)/.281;
                    float2 coord=float2((digit+frac(x))/14,1-(.761+v*.238));
                    path=SAMPLE_TEXTURE2D_LOD(_Writing,sampler_Writing,coord,0).rgb;
                    if(x<0 || j>=8 || v<0 || v>1) path=0;
                    at=8.65+3.19*(floor(x)+path.r)/(7+leading);
                }
                return path*smoothstep(at,at+.043,_Written)*_EntryWriting.y;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=(i.world.xy-float2(1.9325,1.183))/float2(.695,.79);
                half3 ambient=SAMPLE_TEXTURECUBE_LOD(_Probe,sampler_Probe,reflect(-GetWorldSpaceNormalizeViewDir(i.world),float3(0,0,1)),4).rgb;
                ambient*=_RelayRoomPower*(1-_BathLoss);
                float3 grain=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,uv*1.8).rgb;
                float3 ink=writing(uv+(grain.rg-.5)*.004);
                float2 cells=uv*float2(59,18);
                float randCell=frac(sin(dot(floor(cells),float2(24.71,72.14)))*4375.6);
                float2 local=frac(cells)-.5;
                local.x+=(randCell-.5)*.55;
                float trail=frac(randCell+_Time.y*(.045+.14*randCell));
                local.y+=.84*(trail-.5);
                local.y*=2.15;
                float drop=(1-smoothstep(.025,.18,length(local)))*step(.66,randCell)*smoothstep(0,.13,min(trail,1-trail));
                float damp=saturate(_Fog*(.93+.48*(grain.g-.45)));
                float wipe=ink.g*(.96-.14*grain.b);
                float fog=damp*(1-wipe)*(1-.78*drop);
                float2 offset=damp*(.003*(grain.rg-.5)+local*drop*.055+.001*(grain.b-.5));
                half3 reflected=SAMPLE_TEXTURE2D_LOD(_Window,sampler_Window,uv+offset,5.45*fog).rgb;
                half3 col=lerp(ambient,reflected,_Captured);
                col=lerp(col,ambient*.52+_RelayRoomPower*(1-_BathLoss)*half3(.18,.198,.19),fog*.81);
                col+=(ink.b*.19+drop*.18+grain.b*.025)*damp*_RelayRoomPower*(1-_BathLoss);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
