Shader "Altitude/Ridges"{
    Properties{
        _BaseMap("Granite",2D)="gray"{}
        _Ground("Tundra",2D)="white"{}
        _Normal("Outcrop",2D)="gray"{}
        _BedRock("Talus",Float)=0
        _Fluvial("Fractured river stone",Float)=0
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
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Ground);SAMPLER(sampler_Ground);
            TEXTURE2D(_Normal);SAMPLER(sampler_Normal);
            float _BedRock,_Fluvial;
            struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;half4 tint:COLOR;};
            V Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR){
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);o.tint=c;return o;
            }
            half4 Frag(V i):SV_Target{
                float3 n=normalize(i.n);
                float3 p=i.p;
                float d=distance(_WorldSpaceCameraPos,p);
                float3 w=pow(abs(n),4);w/=max(.01,dot(w,1.0));
                // Break the repeated diagonal on exposed walls. The coarse field
                // displaces all three projections before the fine rock detail.
                float2 warpUV=float2(p.x+.571*p.z,p.y+.357*p.x-.726*p.z)*.0039;
                float2 warp=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,warpUV).rg-.5;
                float2 bends=float2(sin(p.y*.054+.024*p.x),sin(.046*p.x-.018*p.y+.028*p.z));
                float2 fold=.46*warp+.23*bends;
                float2 uvX=p.zy*.059+fold,uvZ=p.xy*.059+fold.yx;
                uvX.y+=uvX.x*.32;uvZ.y-=uvZ.x*.27;
                float3 rock=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uvX).rgb*w.x
                    +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uvZ).rgb*w.z
                    +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz*.072).rgb*w.y;
                float2 q=float2(p.x+p.z*.62,p.y+p.z*.59-p.x*.31);
                float micro=SAMPLE_TEXTURE2D(_Ground,sampler_Ground,p.xz*.046).r*w.y
                    +SAMPLE_TEXTURE2D(_Ground,sampler_Ground,p.zy*.048+fold*.783).r*w.x
                    +SAMPLE_TEXTURE2D(_Ground,sampler_Ground,p.xy*.045+fold.yx*.783).r*w.z;
                float bands=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,(p.xz+p.yy*float2(.27,.5))*.0103).r;
                bands=.7*bands+.3*rock.g;
                float highland=smoothstep(1790,3630,length(p.xz));
                float west=smoothstep(520,1280,p.z)*(1-smoothstep(-465,-150,p.x));
                float level=lerp(531-126*west,720,highland);
                float ledge=((bands-.127)*265+(micro-.118)*95);
                float snow=smoothstep(level-67,level+59,p.y+ledge+76*(n.y-.87));
                float3 moss=lerp(float3(.031,.058,.045),float3(.174,.113,.046),smoothstep(.057,.214,bands));
                moss*=.43+micro*3;
                float flat=smoothstep(.62,.97,n.y+micro*.1);
                float day=saturate((_AirLow.r-.22)*5);
                float2 corner=float2(.742*p.z-.674*p.x+.18*p.y,.642*p.z+.733*p.x+.87*p.y);
                float macro=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,corner*.009).r;
                float breakUp=saturate(.71*macro+.9*bands+.32*micro);
                float scree=smoothstep(.53,.87,1-n.y);
                rock*=lerp(1,.32+1.78*breakUp+.24*saturate(1.-2.3*abs(fold.x+fold.y)),scree);
                float3 base=lerp(rock*float3(1.26,1.36,1.51),moss*lerp(1,float3(1.69,1.38,.98),day),flat*.90);
                base=lerp(base,(rock+.018)*float3(2.49,2.72,3.05),_BedRock);
                float face=smoothstep(.49,.82,n.y+.21*(bands-.08)+.16*(micro-.13));
                // Snow clings to benches and thins along exposed rock ribs. World-space
                // grain is coarse enough to remain visible from the valley floor.
                // Project along all three axes. A single diagonal projection
                // stretches into parallel lines where it grazes the ridge.
                float2 bankX=p.zy+float2(.16,-.24)*p.yz;
                float2 bankY=p.xz+float2(-.35,.31)*p.zx;
                float2 bankZ=p.xy+float2(.22,-.14)*p.yx;
                float3 ribs=float3(
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,bankX*.0028).r,
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,bankY*.0026).r,
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,bankZ*.0024).r);
                float3 pits=float3(
                    SAMPLE_TEXTURE2D(_Ground,sampler_Ground,bankX.yx*.0053).r,
                    SAMPLE_TEXTURE2D(_Ground,sampler_Ground,bankY.yx*.0046).r,
                    SAMPLE_TEXTURE2D(_Ground,sampler_Ground,bankZ.yx*.0051).r);
                float rockVeins=dot(w,ribs),cracks=dot(w,pits);
                float alpine=highland*smoothstep(393,860,p.y);
                float windward=dot(n.xz,float2(.05,.135));
                float frost=smoothstep(.56,.92,n.y+windward+1.29*(rockVeins-.13)+.82*(cracks-.132)+.29*(micro-.126));
                float snowMask=snow*lerp(face*.88+.12,.035+.965*frost,alpine);
                // Distant snow collects in gullies. Exposed terraces and sunlit
                // rock cut through the cap along the aspect of each spur.
                float massif=day*highland*(1.-_BedRock)*smoothstep(2480,3640,length(p.xz));
                float4 drift=sin(float4(p.x*.0044 + p.z*.0011,p.z*.0068-p.x*.0009,
                    p.x*.0115+p.z*.0063+p.y*.0013,p.z*.0147-p.x*.0086));
                float gully=dot(drift,float4(120,89,63,45));
                float needle=dot(n.xz,float2(.65,-.48));
                float gather=(rockVeins-.114)*768+(cracks-.128)*455+(macro-.13)*252+ledge*.62;
                float lip=848+gully+160*needle-465*(n.y-.77);
                float driftMask=smoothstep(lip-100,lip+102,p.y+gather);
                float ridges=smoothstep(.55,.99,n.y-.071*needle+.74*(rockVeins-.13)+.41*(cracks-.135));
                snowMask=lerp(snowMask,driftMask*(.095+.905*ridges),massif);
                base=lerp(base,float3(.083,.119,.183)*(.19+2.66*bands+micro*1.18+1.25*macro),highland*.78);
                // Once the survey footprint spans metres per pixel, the small
                // repeating granite reads as a grid. Carry the pits and ribs at
                // their true world scale and keep only a trace of fine grain.
                float pixelMetres=max(length(ddx(p)),length(ddy(p)));
                float distant=smoothstep(.12,1.18,pixelMetres)*smoothstep(54,258,d);
                float cliff=distant*(1.-smoothstep(.44,.79,n.y))*(1.-_BedRock);
                float cavity=saturate(.065+1.69*rockVeins+.78*cracks+.41*macro);
                float2 bedding=float2(p.x+p.y*.16+p.z*.51,p.y*.89-p.x*.61-p.z*.31);
                float2 walk=float2(rockVeins-.113,macro-.095);
                float seam=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,bedding*float2(.00099,.00332)+walk*.27).g;
                float notch=smoothstep(.031,.116,seam+.31*rockVeins);
                float3 slate=lerp(float3(.043,.052,.071),float3(.126,.128,.134),cavity);
                base=lerp(base,slate*(.29+.36*cavity+.52*notch),cliff*.92);
                base=lerp(base,float3(.84,.9,.99),snowMask);
                base*=.79+.42*micro+bands*.53;
                float2 m=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uvX).rg*w.x+SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uvZ).rg*w.z;
                n=normalize(n+float3(m.x-.5*(w.x+w.z),m.y-.5*(w.x+w.z),.014)*lerp(1.11,.54,snowMask)*(1-.84*cliff));
                float3 facet=normalize(cross(ddy(p),ddx(p)));
                facet*=sign(dot(facet,n));
                // Large triangles on the horizon cannot carry a separate lighting
                // normal on each side. Retain the fracture detail only at close range.
                float facets=lerp(.075,.25,1.-smoothstep(45.,260.,d));
                n=normalize(lerp(n,facet,facets*highland+.10*scree+_Fluvial*(.44-.17*distant)));
                float2 contact=LedgeLight(p);
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                AmbientOcclusionFactor ssao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                float3 blue=lerp(_AirLow.rgb,_AirLow.rgb*float3(.64,.77,1.02),snowMask);
                float3 c=base*(blue*contact.x*ssao.indirectAmbientOcclusion*(.65+.45*n.y)
                    +sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation*contact.y*ssao.directAmbientOcclusion);
                c*=lerp(1,.50+.45*max(0,dot(n,sun.direction))+.67*rockVeins+.47*cracks,highland);
                float lee=smoothstep(.05,.87,n.y*.38+n.x*.38+n.z*.73+.8*(rockVeins-.127));
                float exposure=massif*smoothstep(490,878,p.y);
                c*=lerp(1,lerp(float3(.44,.58,.81),float3(.79,.87,.96),lee),exposure);
                c*=i.tint.rgb;
                c*=lerp(1,.75+.40*smoothstep(.075,.19,bands),_BedRock);
                if(_Fluvial>.01){
                    // Light granite cleaves along beds. Break the edges with the
                    // same warped joint field as the enclosing bedrock.
                    float split=smoothstep(.059,.175,.52*bands+.33*rockVeins+.15*cracks);
                    float joint=abs(frac(dot(p,float3(.074,.293,-.087))+.42*warp.x+.57*macro)-.5);
                    float fissure=1.-smoothstep(.017,.087,joint);
                    fissure*=smoothstep(.06,.19,macro+.28*seam)*(1.-smoothstep(.21,.87,pixelMetres));
                    float bed=lerp(.67,1.18,split)*(1.-.49*fissure);
                    float white=smoothstep(.154,.255,rockVeins*.45+rock.b*.55+.016*n.y);
                    float3 stone=lerp(float3(.86,.97,1.09),float3(1.07,1.07,1.06),white);
                    float level=64.*(i.tint.a-.5)+(bands-.13)*5.+1.48*warp.y;
                    float wet=1-smoothstep(.48,2.38,level);
                    float3 view=normalize(_WorldSpaceCameraPos-p);
                    float3 r=reflect(-view,n);
                    float glint=pow(saturate(dot(r,sun.direction)),46.);
                    float edge=pow(1.-saturate(dot(n,view)),3.);
                    float3 shine=(_AirHigh.rgb*(.017+.155*edge)*saturate(r.y+.53)*contact.x+
                        glint*sun.color*.31*sun.shadowAttenuation*contact.y)*wet;
                    float3 surface=c*bed*stone*lerp(1.,float3(.39,.46,.53),wet)+shine;
                    c=lerp(c,surface,_Fluvial*(1.-snowMask));
                }
                if(_AirLow.r<.22){
                    float cold=smoothstep(610,1320,p.y)*smoothstep(1150,2640,d);
                    float snowLight=.54+.65*saturate(n.y-.45*n.x+.12*n.z)+.44*contact.y;
                    c*=lerp(1.,float3(.67,1.04,1.31)*(.62+.47*snowLight),cold*snowMask);
                }
                if(unity_OrthoParams.w>.5){
                    // 50-metre contours only in the orthographic mountain guide.
                    float dy=max(.001,fwidth(p.y));
                    float contour=abs(frac(p.y/50+.5)-.5)*50/dy;
                    float stroke=(1-smoothstep(.12,.95,contour))*(1-smoothstep(6,22,dy));
                    c*=1-.23*stroke;
                    c*=lerp(1.0,1.22,smoothstep(.61,.95,n.y));
                }
                return half4(Aerial(c,d,p.y),1);
            }
            ENDHLSL
        }
        UsePass "Altitude/Alpine/DepthOnly"
        UsePass "Altitude/Alpine/ShadowCaster"
    }
}
