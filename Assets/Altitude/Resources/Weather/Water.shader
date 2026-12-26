Shader "Altitude/Water"{
    Properties {
        _Creek("Narrow stream",Float)=0
        _Waves("Broken surface",2D)="gray"{}
        _Foam("Fine mist",2D)="gray"{}
    }
    SubShader{
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass{
            Tags{"LightMode"="UniversalForward"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosphere.hlsl"
            float _Creek;
            TEXTURE2D(_Waves);SAMPLER(sampler_Waves);
            TEXTURE2D(_Foam);SAMPLER(sampler_Foam);
            struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float2 edge:TEXCOORD1;float3 flowMap:TEXCOORD2;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 tint:COLOR)
            {
                V o;o.p=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.p);o.edge=uv;o.flowMap=tint.rgb;return o;
            }
            float2 Waves(float2 uv){return SAMPLE_TEXTURE2D(_Waves,sampler_Waves,uv).rg-.497;}
            half4 Frag(V i):SV_Target{
                float3 p=i.p;float t=_HillTime;
                float2 uv=p.xz+float2(.021,.89)*p.y;
                float channel=smoothstep(-65,162,p.z);
                float2 drift=float2(.23,.3+.93*channel)*t;
                float2 a=Waves((uv+drift)*float2(.016,.042));
                float2 b=Waves((float2(uv.x*1.7+uv.y*.31,uv.y)-float2(-.55,.77)*drift)*float2(.004,.013));
                float2 c=Waves((uv.yx+drift.yx*.65)*float2(.118,.043));
                float3 v=normalize(_WorldSpaceCameraPos-p);
                float2 ripple=a*.42+b*.52+c*.19;
                float3 n=normalize(float3(ripple.x,1,ripple.y));
                float3 r=reflect(-v,n);
                Light sun=GetMainLight();
                float fres=pow(1-saturate(dot(v,n)),4);
                float day=saturate((_AirLow.r-.22)*5);
                float d=distance(_WorldSpaceCameraPos,p), edge=abs(i.edge.x);
                float shore=smoothstep(.42,.99,edge+.25*b.x+a.y*.19);
                float3 deep=lerp(float3(.006,.077,.11),float3(.007,.196,.216),day);
                float3 green=lerp(float3(.022,.114,.106),float3(.024,.36,.31),day);
                float3 base=lerp(deep,green,saturate(.18+.45*b.x+.44*edge+channel*.19));
                base*=.94+a.x*.53+b.y*.47+c.y*.36;
                // Broken reflections of the arch, pine banks and sky. Rays travel
                // toward the mirrored bank; steep slopes leave less sky visible.
                float bank=smoothstep(-.18,.36,r.y*.69+.15-b.y*.52-abs(r.x)*.17-edge*.13);
                float3 dark=float3(.016,.048,.067)*(.51+.62*day);
                float3 reflected=lerp(dark,_AirHigh.rgb*float3(.34,.37,.41),bank);
                float ray=-p.z/(r.z+(r.z>=0?.001:-.001));
                float rx=p.x+ray*r.x,ry=ray*r.y;
                float arch=57.8-36*rx*rx/(119*119);
                float cover=saturate((122-abs(rx))*.19)*smoothstep(0,4,ray)*(1-smoothstep(144,315,ray));
                float truss=max(1-smoothstep(1.5,3.8,abs(ry-arch)),1-smoothstep(1.3,3.6,abs(ry-64)));
                reflected=lerp(reflected,float3(.43,.079,.027)*(.42+.65*day),cover*truss*.86);
                float3 color=lerp(base,reflected,.105+.63*fres);
                color*=1-.39*shore;
                float3 spark=normalize(float3(.34,.36,.87));
                float glint=pow(saturate(dot(r,sun.direction)),190)*3+pow(saturate(dot(r,spark)),72)*.62;
                color+=glint*sun.color*(.55+1.27*saturate(c.y*4+.21));
                float shade=1-smoothstep(0,17,abs(p.z-18.4));
                color*=1-shade*.43;
                float dusk=1-smoothstep(.18,.31,_AirLow.r);
                float front=abs(p.z-6);
                float lights=pow(saturate(.5+.5*cos((p.x+a.x*6)*.314159)),9);
                color+=float3(.83,.26,.04)*lights*(1-smoothstep(10,126,front))*dusk*saturate(b.y*2+.38)*(1-smoothstep(122,168,abs(p.x)));
                float upstream=smoothstep(2632,2780,i.edge.y);
                float flow=_Creek>.5?.24:(i.edge.y>2?i.flowMap.x:i.edge.y);
                float pool=0.;
                if(_Creek<.5&&i.edge.y<=1.01)pool=smoothstep(.08,.93,i.flowMap.b+.67*b.x+.23*a.y);
                float foam=smoothstep(.88,1.01,edge+.18*a.y+.21*b.x);
                // Thin broken strands down each rock ledge, then swirling foam on
                // the downstream lip. Do not fill the entire channel with white.
                float2 stripe=float2(p.x*2.72+sin(p.z*.09+p.x*.13)*1.36,(p.z+p.y)*.39+t*4.57);
                float stria=SAMPLE_TEXTURE2D(_Foam,sampler_Foam,stripe*.039).r;
                float ribbon=Waves(stripe*float2(.028,.015)).y;
                float froth=clamp(.13+stria*3.9+ribbon*1.76+b.x*.59+c.y*.37,0,1);
                float white=saturate(flow*(.16+.74*froth)+max(pool,.68*foam)*(.13+froth*.81));
                color=lerp(color,float3(.025,.242,.23)*(.43+.99*day),flow*.85);
                color=lerp(color,_AirHigh.rgb*float3(.93,.88,.78)*(.43+.63*day)*(.32+.66*froth),white);
                // The rapids fall along the channel, not across the screen.
                // Crest lines remain tied to the bed while water accelerates
                // through a second field of narrower sunlit filaments.
                if(flow>.24&&i.edge.y<=1.01&&_Creek<.5){
                    float branch=1-step(.5,i.flowMap.r);
                    float across=lerp(p.x+1.07*sin(p.z*.054+p.x*.165),i.edge.x*20.,branch);
                    float down=p.y+p.z*.56;
                    float lane=across+.44*sin(down*.12+across*.35)+.19*a.y;
                    float2 jet=Waves(float2(lane*.056,down*.005+t*.026));
                    float2 falls=float2(lane+.77*jet.y+.33*c.y,down+t*14.+a.x*2.7);
                    float mist=SAMPLE_TEXTURE2D(_Foam,sampler_Foam,falls*float2(.137,.0128)).g;
                    float thread=smoothstep(.024,.159,mist+.31*jet.x+.17*ribbon);
                    float gap=smoothstep(-.11,.21,jet.y+.30*a.x+.21*c.y);
                    float lace=saturate(.29+.82*gap+.39*froth)*thread;
                    float3 torrent=lerp(float3(.014,.126,.146),float3(.181,.465,.475),saturate(.42+jet.y*2.+.27*froth));
                    float3 curtain=lerp(torrent,float3(.73,.87,.89)*(.65+1.5*mist),lace);
                    float amount=smoothstep(.25,.83,flow);
                    color=lerp(color,curtain*lerp(.32,1.21,day),.86*amount);
                }
                float boil=saturate(pool*(.52+.76*froth+1.15*c.y));
                color=lerp(color,float3(.70,.88,.91)*(.52+day*.66)*(.62+.51*froth),boil*.91);
                // Break the long smooth banks into backwaters and white riffles.
                // Use a station coordinate here, rather than world north.
                if(upstream>.001){
                    float bankMeters=i.flowMap.y*160;
                    float2 along=float2(i.edge.x*bankMeters,i.edge.y);
                    float2 shoal=Waves((along+float2(.25,t*2.6))*float2(.009,.0042));
                    float2 curling=along+float2(shoal.y*14+b.y*6,shoal.x*8+a.y*5);
                    float grain=SAMPLE_TEXTURE2D(_Foam,sampler_Foam,(curling+float2(0,t*4.1))*float2(.043,.013)).r;
                    float wash=smoothstep(.016,.21,flow);
                    float margins=smoothstep(.26,.85,edge+shoal.x*.81+a.x*.32);
                    float rolls=saturate(.25+1.56*shoal.y+b.y-abs(i.edge.x)*.29);
                    float broken=smoothstep(.09,.29,grain+.28*shoal.x+.22*c.y);
                    float caps=saturate((margins*.87+rolls*wash)*broken+.2*wash*rolls);
                    float riverShade=.87+.16*shoal.y+.17*rolls-.36*margins;
                    float3 wet=lerp(color*riverShade,float3(.18,.53,.62)*(.5+day*.51),.17*rolls);
                    float3 spray=float3(.64,.82,.85)*(.35+.60*day)*(.71+grain*1.67);
                    color=lerp(color,lerp(wet,spray,caps*.85),upstream);
                }
                if(_Creek>.5){
                    // Use metres down this particular bend to carry foam past
                    // the piles, not the northward coordinates of the main river.
                    float2 rippleUV=float2(i.edge.x*4.4,i.edge.y);
                    float2 wave=Waves(rippleUV*float2(.28,.18)-t*float2(.024,.25));
                    float2 swirl=rippleUV+float2(wave.y*.56+c.y*.39,wave.x*.49+a.y*.88);
                    float streak=SAMPLE_TEXTURE2D(_Foam,sampler_Foam,(swirl-float2(0,t*1.92))*float2(.43,.31)).r;
                    float turbulence=saturate(.17+1.3*wave.x+.76*b.y+.26*edge+.19*sin(i.edge.y*2.4));
                    float frosty=smoothstep(.067,.205,streak+wave.y*.18)*turbulence;
                    float pile=length(float2(abs(rippleUV.x)-.98,(frac((i.edge.y-19)*.28535+.5)-.5)*3.51));
                    float apron=1-smoothstep(.1,.58,pile+wave.y*.17);
                    float shade=lerp(.43,1,smoothstep(.18,.57,edge+.12*wave.x));
                    float3 melt=lerp(float3(.026,.108,.124),float3(.187,.33,.31),.45+wave.y+.32*a.y);
                    color=lerp(melt,color,.32)*shade;
                    color=lerp(color,float3(.66,.78,.83)*(.79+streak),saturate(frosty+.42*apron)*(.63+shade*.37));
                }
                float2 contact=LedgeLight(p);
                color*=lerp(float3(1,1,1),lerp(float3(.29,.39,.46),float3(1,1,1),contact.y)*contact.x,smoothstep(25,190,p.z));
                // The lake is seen from 600 m as well as from the bridge.
                float basin=1-smoothstep(-175,82,p.z);
                float bands=sin((.016*p.x-.024*p.z)+a.x*1.36)+sin(.013*p.z+.006*p.x+b.x);
                color*=1+basin*(bands*.073-.128*shore);
                return half4(Aerial(color,d,p.y),1);
            }
            ENDHLSL
        }
        UsePass "Altitude/Alpine/DepthOnly"
    }
}
