Shader "Altitude/Alpine"
{
    Properties {
        _BaseMap("Albedo",2D)="white"{}
        _Normal("Relief",2D)="gray"{}
        _Tuning("Detail Gloss Light Type",Vector)=(0,.06,0,0)
    }
    SubShader {
        Tags{"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back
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
            TEXTURE2D(_Normal);SAMPLER(sampler_Normal);
            TEXTURE2D(_DirtMap);SAMPLER(sampler_DirtMap);
            TEXTURE2D(_Pepper);SAMPLER(sampler_Pepper);
            #include "WetVehicle.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tuning;
            float4 _SkiBoots, _SkiAxis, _SkiAcross;
            CBUFFER_END
            struct A {float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 c:COLOR; };
            struct V {float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; half4 c:COLOR; };
            V Vert(A i){
                V o;
                o.world=TransformObjectToWorld(i.p);
                if(_Tuning.w>5.5 && _Tuning.w<6.5){
                    float pulse=_HillTime*4.6-6.75*i.uv.x+3.32*i.uv.y+o.world.x*.28;
                    float fold=.109*sin(pulse)+.056*cos(pulse*1.92-i.uv.y*5.15)+.03*sin(pulse*3.17);
                    o.world.z+=i.uv.x*i.uv.x*fold;
                    o.world.y+=.023*i.uv.x*sin(pulse*1.62);
                }
                o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.n); o.uv=i.uv;o.c=half4(SRGBToLinear(i.c.rgb),i.c.a);
                return o;
            }
            half4 Frag(V i):SV_Target{
                float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.world);
                float dist=length(_WorldSpaceCameraPos-i.world);
                float2 uv=i.uv;
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb*i.c.rgb;
                if(_Tuning.w>5.5 && _Tuning.w<6.5){
                    float2 textile=i.uv;
                    float u=textile.x;
                    float peaks=1-abs(frac((u-.105)*2.52)*2-1);
                    float a=max(.008,fwidth(textile.y)*1.07);
                    float fold=1-smoothstep(.017,.017+a,abs(textile.y-.556-peaks*.117));
                    float edge=smoothstep(.09,.13,u)*(1-smoothstep(.87,.91,u));
                    float stripe=1-smoothstep(.024,.024+a,abs(textile.y-.181-.08*u));
                    float3 inkColor=lerp(float3(1,.96,.83),float3(.83,.069,.004),step(.325,base.g));
                    base=lerp(base,inkColor,saturate(edge*fold+stripe));
                    float3 face=normalize(cross(ddy(i.world),ddx(i.world)));
                    n=dot(face,v)<0?-face:face;
                }
                if(_Tuning.w>8.5 && _Tuning.w<9.5){
                    // A cut can run almost horizontally into a sign recess,
                    // where a single strip would stretch one texel across a shelf.
                    float3 q=i.world*.158;
                    float3 a=q;
                    q.y+=.21*a.x-.166*a.z;
                    q.x+=.234*a.z;
                    q.z-=.234*a.x;
                    float3 faceN=cross(ddx(i.world),ddy(i.world));
                    faceN*=rsqrt(max(1.e-16,dot(faceN,faceN)));
                    // Trust the facet when an averaged vertex normal folds across
                    // two faces. Retain smooth weights over shallow changes.
                    float fold=saturate(2.4*(.92-abs(dot(faceN,n))));
                    float3 weight=lerp(n*n,faceN*faceN,fold);
                    weight*=weight;
                    weight/=max(1.e-4,weight.x+weight.y+weight.z);
                    float2 ux=q.zy+.32,uy=q.xz+.59,uz=q.xy;
                    half3 slate=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,ux).rgb*weight.x
                        +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uy).rgb*weight.y
                        +SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uz).rgb*weight.z;
                    float2 mx=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,ux).rg*2.-1.;
                    float2 my=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uy).rg*2.-1.;
                    float2 mz=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uz).rg*2.-1.;
                    float3 grad=weight.x*float3(0,mx.y,mx.x)
                        +weight.y*float3(my.x,0,my.y)+weight.z*float3(mz.x,mz.y,0);
                    float3 flow=float3(grad.x+.21*grad.y-.234*grad.z,grad.y,grad.z+.234*grad.x-.166*grad.y);
                    n=normalize(n+(flow-n*dot(n,flow))*_Tuning.x);
                    base=slate*i.c.rgb*1.23;
                }else if(_Tuning.x>0){
                    float3 dpdx=ddx(i.world),dpdy=ddy(i.world);
                    float2 dx=ddx(uv),dy=ddy(uv);
                    float3 u=cross(dpdy,n), w=cross(n,dpdx);
                    float3 t=u*dx.x+w*dy.x, b=u*dx.y+w*dy.y;
                    float inv=rsqrt(max(1e-10,max(dot(t,t),dot(b,b))));
                    half2 m=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uv).rg*2-1;
                    n=normalize(n+(t*m.x+b*m.y)*_Tuning.x*inv);
                    base*=1.23;
                }
                bool cottage=_Tuning.w>11.5 && _Tuning.w<12.5;
                bool footing=cottage && i.c.a<.375;
                if(footing){
                    float2 along=float2(n.z,-n.x);
                    uv=abs(n.y)>.5 ? i.world.xz : float2(dot(along,i.world.xz),-i.world.y);
                }
                if((_Tuning.w>10.5 && _Tuning.w<11.5)||footing){
                    // Mortared granite in metres. Fade joints by footprint so
                    // oblique walls don't crawl in a low pass.
                    float2 block=uv*float2(1.18,2.34);
                    float2 pixel=max(fwidth(block),float2(.017,.017));
                    block.x+=.5*frac(floor(block.y)*.5)*2;
                    float2 cell=floor(block);
                    float2 edge=abs(frac(block)-.5);
                    float2 bed=saturate((float2(.477,.454)-edge)/pixel+.5);
                    float joints=lerp(.874,bed.x*bed.y,1.-smoothstep(.13,.72,max(pixel.x,pixel.y)));
                    float variant=frac(52.982*frac(dot(cell,float2(.0671,.00584))));
                    float3 rock=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*.33).rgb;
                    base=i.c.rgb*lerp(float3(.24,.21,.194),(.32+rock*2.1)*(.81+.36*variant),joints);
                    if(footing)base*=.65+.62*smoothstep(49,62,i.world.y);
                }else if(cottage){
                    float2 tex=i.world.xz*.32+i.world.y*float2(.28,-.14);
                    float3 patina=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,tex).rgb;
                    if(i.c.a<.625){
                        float2 courses=uv*float2(32,14);
                        float2 pixel=max(fwidth(courses),float2(.018,.018));
                        float2 tile=frac(courses);
                        float cut=saturate((tile.y-.09)/pixel.y+.5);
                        float stone=.84+.24*cos(tile.x*6.283185);
                        float mask=(1.-smoothstep(.16,.95,max(pixel.x,pixel.y)))*smoothstep(.31,.65,n.y);
                        base=i.c.rgb*(.75+patina*1.57)*lerp(.86,stone*(.49+.79*cut),mask);
                    }else if(i.c.a<.875){
                        float water=1.-.28*pow(saturate(uv.y),11.);
                        base=i.c.rgb*(.845+patina*.68)*water;
                    }else base=i.c.rgb*(.74+patina*1.65);
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half nl=saturate(dot(n,sun.direction));
                float2 contact=LedgeLight(i.world);
                AmbientOcclusionFactor ssao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                half3 light=_AirLow.rgb*lerp(.37,1.2,n.y*.5+.5)*contact.x*ssao.indirectAmbientOcclusion
                    +sun.color*nl*sun.shadowAttenuation*contact.y*ssao.directAmbientOcclusion;
                float3 r=reflect(-v,n);
                half fres=pow(1-saturate(dot(n,v)),4);
                half3 reflected=lerp(_AirLow.rgb*.18,_AirHigh.rgb,smoothstep(-.28,.68,r.y));
                half sp=pow(saturate(dot(r,sun.direction)),lerp(24,110,_Tuning.y))*sun.shadowAttenuation;
                half3 head=HeadLightAt(i.world);
                light+=head*(.28+.72*saturate(dot(n,-_CarAim.xyz)))*ssao.directAmbientOcclusion;
                half3 c=base*light+_Tuning.y*(reflected*(.2+fres*1.6)*ssao.indirectAmbientOcclusion+sp*sun.color*.65);
                if(_Tuning.w>7.5 && _Tuning.w<8.5){
                    // Galvanised W-beam. The stamped profiles share road metres
                    // along their length, so laps and reflected studs stay fixed.
                    float s=i.uv.y;
                    float2 zincUV=float2(s*.54,i.world.y*1.83);
                    float scale=SAMPLE_TEXTURE2D(_DirtMap,sampler_DirtMap,zincUV).r;
                    float2 scuff=SAMPLE_TEXTURE2D(_Pepper,sampler_Pepper,zincUV*1.55).rg-.5;
                    float phase=(frac(s*.25+.5)-.5)*4;
                    float aa=max(fwidth(s),.002);
                    float joint=(1-smoothstep(.025,.032+aa,abs(phase+.162)))*saturate(.046/aa);
                    float top=smoothstep(.31,.89,n.y);
                    float rim=exp2(-abs(r.y-.16+scuff.x*.65)*11);
                    float grain=clamp(.72+scale*1.57+scuff.x*.78,.52,1.41);
                    float3 dull=base*light*(.82+1.5*scale);
                    float3 wet=reflected*(.091+.114*fres+.162*top)+_AirHigh.rgb*rim*.27;
                    float stud=abs(frac(s/8+.5)-.5)*8;
                    float warm=exp2(-8.9*max(0.,stud-.12));
                    c=(dull+wet)*grain*(1-.64*joint);
                    c+=float3(.82,.255,.06)*warm*(.119+.34*top+.57*rim);
                    // Rounded rivets are below a pixel outside the closest spans.
                    // Filter them continuously instead of extruding whole boxes.
                    float dv=min(i.uv.x,1.-i.uv.x)*.092;
                    float bolt=length(float2(phase-.163,dv));
                    float radius=max(aa,fwidth(dv));
                    float detail=saturate(.024/max(.001,radius))*(1-smoothstep(.65,.95,abs(n.y)));
                    float cap=(1-smoothstep(.015,.022+radius,bolt))*detail;
                    c=lerp(c,float3(.015,.019,.029)+.237*top*exp2(-1410*bolt*bolt),cap);
                }
                if((_Tuning.w>6.5 && _Tuning.w<7.5)||(_Tuning.w>8.5 && _Tuning.w<9.5)){
                    // Low-beam kick-up on the shoulder. Use the vehicle's
                    // local up axis so the cutoff follows grade and camber.
                    float3 delta=i.world-_CarPos.xyz;
                    float reach=dot(delta,_CarAim.xyz);
                    float across=abs(dot(delta,_CarSide.xyz));
                    float height=dot(delta,cross(_CarAim.xyz,_CarSide.xyz));
                    float ray=(across-.72)/max(.1,reach);
                    float band=(height-.48+reach*.018)/(.52+max(reach,0)*.059);
                    float spread=(ray-.19)*3.84;
                    float pool=exp2(-spread*spread-band*band*.92);
                    pool*=smoothstep(2.2,7.,reach)*(1-smoothstep(22.,48.,reach));
                    float lit=saturate(dot(n,normalize(-delta)));
                    float wet=pow(saturate(dot(r,normalize(-delta))),14);
                    float3 cut=base*(1.14+3.4*lit)+.018+.084*wet;
                    c+=_CarPos.w*pool*float3(3.4,2.06,.94)*cut;
                }
                if(_Tuning.w>0.5 && _Tuning.w<1.5){
                    // Enamel: clear coat, broad window of sky and a narrow horizon highlight.
                    float horizon=exp(-abs(r.y-.15)*15);
                    float3 rel=i.world-_CarPos.xyz;
                    float3 lat=_CarSide.xyz;
                    float3 up=cross(_CarAim.xyz,lat);
                    float3 loc=float3(dot(rel,lat),dot(rel,up),dot(rel,_CarAim.xyz));
                    float2 uv=loc.xy+loc.zy*float2(.37,.15);
                    float3 dirt=SAMPLE_TEXTURE2D(_DirtMap,sampler_DirtMap,uv*1.72).rgb;
                    float noise=SAMPLE_TEXTURE2D(_Pepper,sampler_Pepper,uv*.32).x;
                    float beads=smoothstep(.532,.602,noise);
                    float threshold=.46+abs(loc.x)*.19+.036*abs(loc.z)+dirt.r*.31+.07*(noise-.5);
                    float splash=saturate((threshold-loc.y)*6.5+(noise-.5)*6+(.19-dirt.r)*.66);
                    half coupe=1-i.c.a;
                    base=lerp(base,float3(.108,.067,.047)+dirt*.15,splash*(.76-.43*coupe));
                    float ao=.71+.29*saturate(n.y*.53+.53)+.08*loc.y;
                    c=(base*(.29+light*.84)+reflected*(.095+fres*.51)+horizon*_AirHigh.rgb*.19+sp*.72)*ao;
                    c+=beads*(.04+fres*.1);
                    c*=.935+noise*.073-splash*.13;
                    if(_CarPos.w>.5){
                        float3 paintDrops=RainDots(uv*1.15,30,.085);
                        float3 coatN=normalize(n+(lat*paintDrops.x+up*paintDrops.y)*.16);
                        float3 coatR=reflect(-v,coatN);
                        half coatFres=pow(1-saturate(dot(coatN,v)),4);
                        half3 coat=BodyLight(coatR,1.35);
                        float grit=saturate((threshold+.016-loc.y)*4.3+(noise-.514)*7.2);
                        float shade=saturate(.66+.28*loc.y+.135*n.y-.11*abs(loc.x));
                        float3 stain=lerp(float3(.185,.125,.087),float3(.053,.043,.04),dirt.g);
                        float3 bright=lerp(base,stain,grit*(.62-.37*coupe))*(.23+light*.85);
                        bright+=coupe*base*(.31+.25*saturate(n.y));
                        c=bright*shade+coat*(.185+coatFres*.68)*(.97-grit*.64);
                        c+=_AirHigh.rgb*horizon*.092+sp*.52+beads*.068+paintDrops.z*(float3(.14,.18,.24)+coat*.28)*(1-grit*.7);
                        float2 lampOffset=abs(abs(loc.xy)-lerp(float2(.685,.829),float2(.591,.665),coupe));
                        float lamps=exp(-10.5*length(max(0,lampOffset-float2(.083,.022))*float2(1,1.29)));
                        float falloff=lerp(1.,.33*smoothstep(1.86,2.07,-loc.z),coupe);
                        c+=float3(.82,.028,.004)*lamps*(1.16+2.6*saturate(_StopAmount*2))*saturate(-loc.z)*falloff;
                    }
                }
                if(_Tuning.w>1.5 && _Tuning.w<2.5){
                    float3 d=i.world-_CarPos.xyz;
                    if(_CarPos.w>.5){
                        float3 up=cross(_CarAim.xyz,_CarSide.xyz);
                        float3 loc=float3(dot(d,_CarSide.xyz),dot(d,up),dot(d,_CarAim.xyz));
                        c=WetWindow(loc,n,v,_CarSide.xyz,up,base,light);
                    }else{
                    float2 q=float2(dot(d,_CarSide.xyz)+dot(d,_CarAim.xyz)*.29,d.y);
                    float bead=SAMPLE_TEXTURE2D(_Pepper,sampler_Pepper,q*.43).x;
                    float overlap=sin(r.x*30+r.y*11)*.049+sin(r.x*47-r.y*50)*.021;
                    float ridgeY=.64+.15*sin(r.x*5)+overlap;
                    c=base*light*.48+reflected*(.065+fres*.4)*(.31+.69*smoothstep(ridgeY-.03,ridgeY+.03,r.y))+sp*.35;
                    c+=smoothstep(.544,.593,bead)*float3(.058,.061,.068);
                    }
                }
                if(_Tuning.w>2.5 && _Tuning.w<3.5){
                    half cone=saturate(dot(v,-_CarAim.xyz));
                    float face=saturate(abs(dot(n,v))*1.8);
                    half foil=smoothstep(.42,.71,max(base.r,base.g));
                    c+=base*(.23+.21*cone*cone+foil*face*(.94+.98*head.r));
                }
                if(_Tuning.w>3.5 && _Tuning.w<4.5){
                    // Opaque light groups use vertex alpha to separate the upper
                    // brake guides from the always-on running perimeter.
                    half brake=saturate(_StopAmount*5);
                    half core=smoothstep(.017,.084,base.g);
                    half3 led=lerp(half3(1,.0015,.0004),half3(1,.022,.004),core);
                    half3 running=led*(8.1+11*brake)+c*.21;
                    half3 stop=lerp(half3(1,.003,.0007),half3(1,.0015,.0004),base.r);
                    half3 inner=c*.43+stop*(.016+brake*lerp(1.6,14.0,base.r*base.r));
                    c=lerp(inner,running,i.c.a);
                }
                if(_Tuning.w>4.5&&_Tuning.w<5.5){
                    float grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).r;
                    float knots=SAMPLE_TEXTURE2D(_DirtMap,sampler_DirtMap,i.world.xz*.24).r;
                    float edge=.72+.28*smoothstep(.003,.043,abs(frac(uv.x*.7519)-.5));
                    c=grain*float3(2.6,1.85,1.37)*i.c.rgb*light*(.89+.75*knots)*edge;
                }
                if(_Tuning.w>9.5&&_Tuning.w<10.5){
                    // A narrow contact at each running edge over a much softer
                    // footprint. Project in the skier's frame on cambers and
                    // taper with height, including over the three launch lips.
                    float3 local=i.world-_SkiBoots.xyz;
                    float depth=dot(local,_SkiAxis.xyz);
                    float side=dot(local,_SkiAcross.xyz);
                    float up=abs(dot(local,cross(_SkiAxis.xyz,_SkiAcross.xyz)));
                    float edge=abs(side)-_SkiBoots.w+depth*_SkiAcross.w;
                    float2 q=float2(depth-.017,edge);
                    float grip=exp2(-dot(q*q,float2(1.63,111.))-up*7.);
                    float shade=exp2(-1.13*depth*depth-3.6*side*side-3.35*up);
                    float printStrength=1.-saturate(.58*grip+.31*shade)*step(.1,_SkiBoots.w);
                    // Break up the groomer's parallel stripes by following
                    // another grain at an angle to the direction of travel.
                    float2 wind=i.world.xz*.197+float2(.046,-.149)*i.world.y;
                    float chip=SAMPLE_TEXTURE2D(_Pepper,sampler_Pepper,wind).g;
                    float ice=smoothstep(.53,.67,chip)*(1.-smoothstep(6.,19.,dist));
                    float cold=1.-smoothstep(.08,.49,nl*sun.shadowAttenuation*contact.y);
                    c=c*lerp(float3(.95,.995,1.05),float3(.884,.931,1.025),cold);
                    c+=ice*float3(.24,.32,.43);
                    c*=printStrength;
                }
                if(_Tuning.w<3.5||_Tuning.w>4.5)c+=base*_Tuning.z;
                if(_Tuning.w>4.5&&_Tuning.w<5.5)c*=WheelContact(i.world);
                return half4(Aerial(c,dist,i.world.y),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma vertex VD
            #pragma fragment PD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 VD(float3 p:POSITION):SV_POSITION{return TransformObjectToHClip(p);}
            half PD():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 VS(float3 p:POSITION,float3 n:NORMAL):SV_POSITION
            {
                float3 world=ApplyShadowBias(TransformObjectToWorld(p),TransformObjectToWorldNormal(n),_LightDirection);
                float4 clip=TransformWorldToHClip(world);
                #if UNITY_REVERSED_Z
                clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }
            half4 PS():SV_Target{return 0;}
            ENDHLSL
        }
    }
}
