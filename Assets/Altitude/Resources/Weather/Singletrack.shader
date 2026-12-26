Shader "Altitude/Singletrack"{
    Properties{
        _Earth("Conifer soil",2D)="white"{}
        _Floor("Litter",2D)="white"{}
        _Normal("Soil normal",2D)="gray"{}
        _Scree("Scree",2D)="gray"{}
        _Face("Exposed seam",2D)="gray"{}
        _RockN("Stone grain",2D)="gray"{}
    }
    SubShader{
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass{
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosphere.hlsl"
            TEXTURE2D(_Earth);SAMPLER(sampler_Earth);
            TEXTURE2D(_Floor);SAMPLER(sampler_Floor);
            TEXTURE2D(_Normal);SAMPLER(sampler_Normal);
            TEXTURE2D(_Scree);SAMPLER(sampler_Scree);
            TEXTURE2D(_Face);SAMPLER(sampler_Face);
            TEXTURE2D(_RockN);SAMPLER(sampler_RockN);
            struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 lane:TEXCOORD2;half4 shade:COLOR;};
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 lane:TEXCOORD0,half4 shade:COLOR){
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);o.lane=lane;o.shade=shade;return o;
            }
            half4 Frag(V i):SV_Target{
                float3 p=i.p;
                float2 u=p.xz*.249;
                float d=length(_WorldSpaceCameraPos-p);
                half3 dirt=SAMPLE_TEXTURE2D(_Earth,sampler_Earth,u).rgb;
                half3 seed=SAMPLE_TEXTURE2D(_Floor,sampler_Floor,u*.83).rgb;
                half3 gravel=SAMPLE_TEXTURE2D(_Scree,sampler_Scree,u*float2(1.24,1.48)).rgb;
                half3 pattern=SAMPLE_TEXTURE2D(_Scree,sampler_Scree,p.xz*.045).rgb;
                float r=i.lane.x+pattern.r*1.13+seed.r*.46+.14*gravel.r;
                float wear=1-smoothstep(-.83,.32,r);
                float mud=smoothstep(-2.8,-.36,r);
                float track=abs(i.lane.y+sin(p.z*.039)*.28-sin(p.x*.15)*.071+pattern.r*.29);
                float rut=1-smoothstep(.015,.123,abs(track-.53));
                dirt*=float3(2.72,2.23,1.82);
                dirt*=.85+gravel.r*1.84;
                dirt*=1-rut*.185;
                float3 verge=lerp(seed*float3(1.27,1.04,.8),gravel*float3(1.17,1.21,.81),.29);
                float3 base=lerp(verge,dirt,wear);
                base*=.81+.99*pattern.r;
                float2 detail=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,u).rg-.5;
                // The older dirt trail is entirely opaque in the vertex data.
                // Worn slabs meet the organic verge along a broken edge.
                float slab=(1-i.shade.a)*(1-smoothstep(-.50,.47,r+.6*seed.r-.21*pattern.r));
                float2 face=float2(p.x*.72+p.z*.69,p.x*-.69+p.z*.72)*float2(.24,.165);
                float2 gx=ddx(face),gy=ddy(face);
                [branch] if (slab>.002) {
                    half3 chip=SAMPLE_TEXTURE2D_GRAD(_Face,sampler_Face,face,gx,gy).rgb;
                    half2 ridge=SAMPLE_TEXTURE2D_GRAD(_RockN,sampler_RockN,face*1.14,gx*1.14,gy*1.14).rg-.5;
                    float luma=dot(chip,float3(.29,.58,.13));
                    float mineral=saturate(luma*1.46+gravel.r*.68+.014);
                    float3 granite=mineral*float3(.78,.84,.92)*(.76+1.3*pattern.r);
                    float joint=smoothstep(.015,.068,luma);
                    granite*=lerp(.37,1,joint)*(1-.071*rut);
                    base=lerp(base,granite,slab);
                    detail=lerp(detail,float2(.72*ridge.x-.69*ridge.y,.69*ridge.x+.72*ridge.y),slab);
                }
                float3 n=normalize(i.n+float3(detail.x,.02,detail.y)*(.96+.61*mud));
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                AmbientOcclusionFactor ssao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                float3 light=_AirLow.rgb*(.94+.17*n.y)*ssao.indirectAmbientOcclusion
                    +sun.color*saturate(dot(sun.direction,n))*sun.shadowAttenuation*ssao.directAmbientOcclusion;
                float3 value=base*light*i.shade.rgb*WheelContact(i.p);
                float lightness=dot(value,float3(.2126,.7152,.0722));
                value=lerp(value,float3(1.03,1.03,1.04)*lightness,.16);
                return half4(Aerial(value,d,p.y),1);
            }
            ENDHLSL
        }
        UsePass "Altitude/Alpine/DepthOnly"
    }
}
