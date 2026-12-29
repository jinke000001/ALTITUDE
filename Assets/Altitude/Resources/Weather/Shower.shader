Shader "Altitude/Shower"{
    SubShader{
        Tags{"Queue"="Transparent+2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass{
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Atmosphere.hlsl"
            float _RoadSpeed;
            float4 _WheelLoad;
            struct V {float4 p:SV_POSITION;half4 col:COLOR;float3 uv:TEXCOORD0;};
            V Vert(float3 seed:POSITION, half4 random:COLOR, float2 uv:TEXCOORD0){
                V o;
                float3 pos;
                float2 v=uv*2-1;
                float3 across=UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up=UNITY_MATRIX_I_V._m01_m11_m21;
                float time=_HillTime;
                if(random.a>.5){
                    float3 size=float3(49,18,49);
                    float3 wind=float3(-4.7,-14.2-6.3*random.r,1.75);
                    float3 delta=(frac(seed+(.5*size+time*wind-_WorldSpaceCameraPos)/size)-.5)*size;
                    float range=max(.01,length(delta));
                    float3 dir=wind-_CarAim.xyz*_RoadSpeed*.46;
                    float3 axis=normalize(cross(dir,delta));
                    float width=max(.0031,range*.00062)*(.70+.65*random.r);
                    pos=_WorldSpaceCameraPos+delta+axis*(width*v.x)+v.y*dir*(.0042+.0085*random.g);
                    float opacity=smoothstep(1.2,3.8,range)*(1-smoothstep(12,26,range));
                    half3 headLit=HeadLightAt(pos);
                    float litBoost=saturate(headLit.r*.52);
                    half3 rainRgb=half3(.50,.63,.88)+headLit*.85;
                    o.col=half4(rainRgb,opacity*(.085+.145*random.b+.34*litBoost));
                    // The high pass is close to the freezing level. Individual
                    // flakes cross-fade into the existing rain population.
                    float flurry=smoothstep(662,866,_CarPos.y);
                    if(flurry>0 && random.r<.654){
                        float cold=smoothstep(random.r,random.r+.30,flurry);
                        float3 sleetWind=float3(-3.6,-1.69-random.g*1.24,1.3);
                        float3 box=float3(42,18,42);
                        float3 flake=(frac(seed+(.5*box+time*sleetWind-_WorldSpaceCameraPos)/box)-.5)*box;
                        flake.x+=.19*sin(seed.y*39.61+time*2.65);
                        flake.y+=.12*cos(seed.x*27.98+time*2.88);
                        float depth=length(flake);
                        float3 flight=sleetWind-_CarAim.xyz*_RoadSpeed*.51;
                        float3 crosswise=normalize(cross(flight,flake));
                        float sizePx=clamp(.0127+random.b*.0094,.013,.023)*(.63+.064*depth);
                        float3 grain=crosswise*sizePx*v.x+flight*(.0038*v.y)+up*sizePx*.47*v.y;
                        // No velocity interpolation across a change of weather.
                        // Fade through transparent as each particle changes type.
                        if(cold>.5){
                            pos=_WorldSpaceCameraPos+flake+grain;
                            float haze=smoothstep(1.7,4.,depth)*(1-smoothstep(11,20,depth));
                            half3 lit=half3(.76,.83,.96)+.36*HeadLightAt(pos);
                            o.col=half4(lit,haze*(.29+.38*random.b)*(2*cold-1));
                        }else o.col.a*=1-2*cold;
                    }
                }else{
                    // Multi-layer photographic wheel spray: translucent swirling mist hugging
                    // the rear wheel arches plus fine ballistic water streaks, preserving wet road reflections.
                    float life=frac(time*(2.7+random.g*2.6)+seed.x);
                    float side=seed.y>.5?1:-1;
                    float speed=smoothstep(2.0,26.,_RoadSpeed);
                    float load=saturate(.50+side*_WheelLoad.x*1.15);
                    float wet=.52+.23*sin(_WheelLoad.z*.48+side*1.254)+.17*sin(_WheelLoad.z*.77+side*.81+_WheelLoad.w*.97);
                    float film=.38+.48*wet+.34*load;
                    float trail=life*lerp(1.25,3.75,speed)*(.42+seed.z*.58+.16*load);
                    float kick=smoothstep(.39,.73,abs(_WheelLoad.y))*speed;
                    float drift=-trail*_WheelLoad.y*(1.35-.61*kick);
                    float swirl=sin(life*7.2+seed.x*31.4)*(.05+.14*life);
                    float width=.09+life*(.32+speed*.48);
                    float x=side*(.83+(.14+.46*random.g)*life)+width*(random.r*2-1)+drift+swirl;
                    float y=.05+life*(.26+random.b*.56)*(.52+.34*speed+.24*load+.75*kick)-.34*life*life;
                    float3 roadUp=cross(_CarAim.xyz,_CarSide.xyz);
                    pos=_CarPos.xyz-_CarAim.xyz*(1.68+trail)+_CarSide.xyz*x+roadUp*y;
                    float flow=smoothstep(2.0,14.,_RoadSpeed)*smoothstep(0.,.08,life)*(1.-smoothstep(.34,1.,life))*film;
                    flow*=1.+kick*(1.34+.88*load);
                    float lampReach=exp(-trail*1.15)*exp(-abs(abs(x)-.74)*2.1);
                    half3 redGlow=half3(.72,.038,.005)*lampReach*(.36+saturate(_StopAmount*3.2)*1.25);
                    if(seed.z>.50){
                        float3 streak=-_CarAim.xyz*(.030+.062*random.g)+_CarSide.xyz*(side*.013+(random.r-.5)*.038)+roadUp*(.008-.030*life);
                        pos+=across*(v.x*(.0026+.0050*random.b))+streak*v.y;
                        float a=flow*(.052+.098*speed)*(.40+random.g)*(.35+.65*smoothstep(.04,.28,life));
                        o.col=half4(half3(.68,.75,.88)+redGlow*.75,a);
                    }else{
                        float puff=(.085+.40*life)*(.72+.50*random.b);
                        pos+=(across*v.x+up*v.y*.62)*puff;
                        float a=flow*sqrt(life)*(.0048+speed*.0076)*(1.-.42*life);
                        o.col=half4(half3(.42,.50,.66)+redGlow*.95,a);
                    }
                }
                o.p=TransformWorldToHClip(pos);o.uv=float3(v,random.a);return o;
            }
            half4 Frag(V i):SV_Target{
                float r2=dot(i.uv.xy,i.uv.xy);
                float a=saturate(1-r2);
                float shape=i.uv.z>.5?a*a:a*a*a;
                return half4(i.col.rgb,i.col.a*shape);
            }
            ENDHLSL
        }
    }
}
