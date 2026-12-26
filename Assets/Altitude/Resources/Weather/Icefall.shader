Shader "Altitude/Icefall"
{
    Properties{
        _Frost("Drift",2D)="white"{}
        _Blue("Ice crystals",2D)="gray"{}
    }
    SubShader{
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass{
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosphere.hlsl"
            TEXTURE2D(_Frost);SAMPLER(sampler_Frost);
            TEXTURE2D(_Blue);SAMPLER(sampler_Blue);
            struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 local:TEXCOORD2;half4 ice:COLOR;};
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 c:COLOR){
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);o.local=uv;o.ice=c;return o;
            }
            half4 Frag(V i):SV_Target{
                float3 p=i.p;
                float3 view=normalize(_WorldSpaceCameraPos-p);
                float d=distance(p,_WorldSpaceCameraPos);
                float3 n=normalize(i.n);
                float3 face=normalize(cross(ddy(p),ddx(p)));
                n=normalize(n+face*sign(dot(n,face))*.58);
                float2 drift=float2(i.local.x+.13*i.local.y,.76*i.local.y+.64*p.y);
                float2 detail=SAMPLE_TEXTURE2D(_Blue,sampler_Blue,drift*.0084).rg-.5;
                float2 strata=float2(i.local.x*.037,p.y*.068+.08*sin(i.local.x*.11)+.17*i.local.y*.09);
                float2 grain=SAMPLE_TEXTURE2D(_Blue,sampler_Blue,strata+.27*detail).rg-.5;
                float rime=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,drift*.048+detail).g;
                float flecks=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,strata*1.13+detail*.73).r;
                float shear=p.y+.67*i.local.y+.57*i.local.x+19*detail.y;
                float layer=sin(shear*.47+i.local.y*.038+6*detail.x+grain.y*8+3*rime);
                float ribbon=smoothstep(.34,.91,layer)*smoothstep(-.11,.18,grain.x+detail.y);
                float seam=smoothstep(.35,.98,i.ice.r+.12*grain.y);
                float dry=smoothstep(.28,.98,i.ice.g);
                float cap=smoothstep(.52,.98,n.y+.18*i.ice.a+detail.y*.86+.27*rime-.23-.62*seam)*dry;
                float deep=saturate(.41*i.ice.b+.23*n.y+.24*ribbon+.97*detail.x+.08);
                float3 ice=lerp(float3(.018,.081,.131),float3(.34,.63,.752),deep);
                ice*=.56+.36*flecks+.24*rime+.19*ribbon;
                float3 c=lerp(ice,float3(.7,.81,.88)*(.59+.24*flecks+.34*rime-.30*i.ice.r),cap);
                n=normalize(n+float3(grain.xy,.0)*(.76-.46*cap)+float3(detail.yx,.0)*.31);
                float2 ao=LedgeLight(p);
                Light sun=GetMainLight();
                float nl=saturate(dot(n,sun.direction));
                float spec=pow(saturate(dot(n,normalize(view+sun.direction))),38);
                float edge=pow(1-saturate(dot(n,view)),4);
                c*=(_AirLow.rgb*float3(.63,.91,1.04)*(.76+.32*n.y)*ao.x+sun.color*nl*ao.y*.52);
                c+=(1-cap)*(.14*edge*_AirHigh.rgb+sun.color*.39*spec*ao.y);
                c*=1-.56*seam;
                c=c/(.99+.43*c);
                return half4(Aerial(c,d,p.y),1);
            }
            ENDHLSL
        }
        UsePass "Altitude/Alpine/DepthOnly"
    }
}
