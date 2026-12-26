Shader "Altitude/Pavement"
{
    Properties {
        _BaseMap("Asphalt",2D)="gray"{}
        _Normal("Aggregate",2D)="gray"{}
        _Bumps("Rivulets",2D)="gray"{}
        _Rough("Moisture",2D)="gray"{}
        _Leaf("Windfall",2D)="black"{}
    }
    SubShader
    {
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
            TEXTURE2D(_Bumps); SAMPLER(sampler_Bumps);
            TEXTURE2D(_Rough); SAMPLER(sampler_Rough);
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            float4 _RoadEye;
            float4x4 _RoadMirrorVP;
            TEXTURE2D(_RoadMirrorMap); SAMPLER(sampler_RoadMirrorMap);
            float _RoadMirror;
            struct V {float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
                V o;o.clip=TransformObjectToHClip(p);o.n=TransformObjectToWorldNormal(n);o.uv=uv;
                o.world=TransformObjectToWorld(p); return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.world;
                float dist=distance(p,_WorldSpaceCameraPos);
                float3 view=normalize(_WorldSpaceCameraPos-p);
                float2 uv=float2((i.uv.x-.5)*9.96,i.uv.y);
                float2 tile=uv/2.86;
                float3 stone=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,tile).rgb;
                float2 grain=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,tile).rg*2-1;
                float wood=SAMPLE_TEXTURE2D(_Rough,sampler_Rough,uv*.092+grain*.017).r;
                float2 shingle=SAMPLE_TEXTURE2D(_Bumps,sampler_Bumps,uv*float2(.116,.062)).rg-.50;
                float2 band=SAMPLE_TEXTURE2D(_Bumps,sampler_Bumps,uv*float2(.32,.57)).rg-.50;
                float2 ripple=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uv*float2(.54,1.24)).rg*2-1;
                float mottling=saturate((stone.g-.006)*27);
                float track=1-smoothstep(.12,.46,abs(abs(abs(uv.x)-2.02)-.83)+shingle.x*.11);
                float wet=smoothstep(.278,.617,shingle.y*1.22+wood*.55+grain.y*.27-.092*track);
                float stripe=saturate((.076-abs(abs(uv.x)-4.426)+.046*grain.x)/max(.006,fwidth(uv.x))+.5);
                float2 uneven=grain*.67+band*.33+shingle*.19+ripple*.27;
                float3 n=normalize(i.n+float3(uneven.x,0,uneven.y)*(.81-wet*.36));
                float nv=1-saturate(dot(n,view));
                float fres=nv*nv*nv;
                float3 refl=reflect(-view,n);
                float3 d=p-_CarPos.xyz;
                float x=dot(d,_CarSide.xyz),z=dot(d,_CarAim.xyz);
                float3 head=HeadLightAt(p);
                float shadow=GetMainLight(TransformWorldToShadowCoord(p)).shadowAttenuation;
                AmbientOcclusionFactor ssao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                float3 sky=lerp(float3(.011,.018,.033),float3(.24,.32,.49),smoothstep(-.09,.67,refl.y));
                // Wet asphalt absorbs more diffuse light while sharpening mirror Fresnel response.
                float dampDark=lerp(1.,.58,wet);
                float3 base=lerp(stone*1.48*dampDark,float3(.72,.68,.63)*(.64+mottling),stripe);
                float3 c=base*(.21*ssao.indirectAmbientOcclusion+head*1.38*ssao.directAmbientOcclusion+shadow*.15*ssao.directAmbientOcclusion)
                    +sky*(.10+.74*fres)*(.46+.54*wet)*ssao.indirectAmbientOcclusion;
                c*=1-.23*track;
                float flakes=clamp(.40+.82*wet+mottling*.64+uneven.x*4.1+band.y*1.25,.16,1.82);
                float2 h=float2(abs(x)-.74,z-11.2);
                float spread=1.02+max(0,z)*.108;
                float sharp=exp(-5.1*h.x*h.x/(spread*spread)-.062*h.y*h.y);
                float glint=pow(saturate(dot(refl,normalize(float3(-x*.35,.68,max(2.,z*.28))))),42.)*smoothstep(2.,10.,z)*(1.-smoothstep(24.,58.,z));
                c+=head*(.009+.048*wet+.26*max(0,refl.y)+.31*sharp+.24*glint*wet)*flakes;
                float contact=(1-smoothstep(.75,1.29,abs(x)))*(1-smoothstep(1.71,2.39,abs(z)));
                c*=1-contact*.93;
                float tailz=-z-2;
                float tx=abs(x-uneven.x*.95)-.657*(1-.138*tailz);
                float tail=exp(-tx*tx/(.007+.021*max(0,tailz)));
                float halo=tail*smoothstep(-.04,.16,tailz)*(1-smoothstep(.47,4.1,tailz));
                c+=float3(1.15,.046,.007)*halo*(.24+.64*wet+uneven.x*.62)*(.92+_StopAmount*1.75)*flakes;
                float u=abs(uv.x);
                // Reflect the fixed row of individual delineators in the wet road, then break
                // the reflection up with surface relief. Heights determine the projected distance.
                float2 eye=float2(_RoadEye.y,_RoadEye.x);
                float2 mirrored=uv+(uv-eye)*(.614/max(1.3,_RoadEye.z));
                float lampS=8*round(mirrored.y/8);
                float visible=1-smoothstep(38,118,dist);
                float dz=mirrored.y-lampS;
                float dx=abs(mirrored.x)-4.761;
                float signActive=lampS< -80 ? 1 : mirrored.x>0 ? step(720,lampS) : 1-step(880,lampS)*(1-step(1200,lampS));
                float smear=dx+uneven.x*.74+shingle.x*.29;
                float lamp=exp(-smear*smear/(.009+.00056*dist)-dz*dz/(.92+.048*dist));
                c+=float3(1.08,.24,.044)*lamp*(.45+1.16*wet)*flakes*visible*signActive;
                if(uv.y>1450&&uv.y<1790){
                    float bridge=smoothstep(1450,1481,uv.y)*(1-smoothstep(1759,1790,uv.y));
                    float2 tall=uv+(uv-eye)*(5.8/max(1.3,_RoadEye.z));
                    float reach=frac((tall.y-8)/20+.5)*20-10;
                    float shaft=abs(tall.x)-4.13+uneven.x*3.6;
                    float hot=exp(-reach*reach*.026-1.95*shaft*shaft);
                    c+=float3(1.12,.54,.22)*hot*flakes*.82*visible*bridge;
                    c+=float3(.144,.089,.051)*bridge*(.67+wet*.47)*(.5+.5*cos((uv.y-8)*.314159));
                }
                if(_RoadMirror>.01&&dist<115){
                    float4 proj=mul(_RoadMirrorVP,float4(p,1));
                    float2 mirrorUV=proj.xy/max(.01,proj.w)*.5+.5;
                    float2 distUV=mirrorUV+float2(uneven.x*.052,uneven.y*.155+shingle.y*.056);
                    half3 scene=SAMPLE_TEXTURE2D_LOD(_RoadMirrorMap,sampler_RoadMirrorMap,distUV,.72-.62*wet).rgb;
                    float near=1-smoothstep(34,115,dist);
                    float polish=(.26+.58*wet+.22*mottling)*near*(.30+.70*fres);
                    float luminance=dot(scene,half3(.24,.68,.08));
                    float glow=smoothstep(.45,1.8,luminance);
                    c*=1-.72*polish;
                    c+=scene*polish*(.76+.82*glow)*(.60+.56*flakes);
                    if(_RoadMirror>1.5)c=SAMPLE_TEXTURE2D_LOD(_RoadMirrorMap,sampler_RoadMirrorMap,mirrorUV,0).rgb;
                }
                c*=1-.24*smoothstep(4.43,4.93,u);
                // Windrows of washed needles catch in cracks between the white
                // line and the edge, with individual leaves on the approach.
                float forest=(1-smoothstep(420,670,p.y))*(1-smoothstep(1452,1480,uv.y));
                float2 fuv=uv*float2(.38,.42)+float2(.043,.09)*uv.yx;
                float3 debris=SAMPLE_TEXTURE2D(_Leaf,sampler_Leaf,fuv).rgb;
                float fade=forest*(1-smoothstep(13,38,dist));
                float stain=shingle.x+.45*band.x+.21*grain.g;
                float edge=smoothstep(4.6,4.99,u+.23*stain);
                float gold=smoothstep(.259,.37,debris.r-debris.b);
                float loose=smoothstep(3.42,4.93,u+.52*stain)*(.53+.48*wood)*gold;
                float scatter=saturate(edge*.75+loose*.83)*(1-.96*stripe);
                float3 leaf=debris*(float3(.23,.196,.141)+.54*head)*(.82+.36*wood);
                leaf+=sky*(.066+.061*wet)+.08*c;
                c=lerp(c,leaf,fade*scatter);
                // Salt and slush survive at the edge of the ploughed route,
                // beyond the paint. Keep the main braking line dark and wet.
                float drift=smoothstep(682,863,p.y)*smoothstep(4.56,4.97,u+.17*shingle.x+.13*grain.y);
                c=lerp(c,float3(.187,.219,.278)*(.47+wood*.73+grain.y*.2)+head*.51,drift);
                return half4(Aerial(c,dist,p.y),1);
            }
            ENDHLSL
        }
        UsePass "Altitude/Alpine/DepthOnly"
    }
}
