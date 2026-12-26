Shader "Altitude/StormSky"
{
    Properties { _Sky("Sky",2D)="white"{} _Dusk("Dusk",Float)=1 }
    SubShader
    {
        Tags{"Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Sky); SAMPLER(sampler_Sky);
            float _Dusk;
            struct V{float4 pos:SV_POSITION; float3 dir:TEXCOORD0;};
            V Vert(float3 p:POSITION)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.dir=p;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 d=normalize(i.dir);
                float2 uv=float2(.5-atan2(d.z,d.x)*.1591549,.5+asin(clamp(d.y,-1,1))*.31830989);
                uv.x+=.058;
                uv.y=max(.504,uv.y+.031);
                float3 a=SAMPLE_TEXTURE2D(_Sky,sampler_Sky,uv).rgb;
                // Trace the lower rain deck against the same panorama as the coat.
                // The broad average removes the photographed sun. A smooth curve
                // compresses the horizon without smearing the bottom row across it.
                float2 bankUV=float2(uv.x+.054,.518+.46*smoothstep(-.123,.88,d.y));
                float3 layer=SAMPLE_TEXTURE2D_LOD(_Sky,sampler_Sky,bankUV,.5).rgb;
                float3 blur=SAMPLE_TEXTURE2D_LOD(_Sky,sampler_Sky,bankUV,6).rgb;
                float3 weight=float3(.2126,.7152,.0722);
                float edge=clamp(log2((dot(layer,weight)+.05)/(dot(blur,weight)+.05)),-.79,.79);
                edge*=smoothstep(-.085,.086,d.y);
                float lit=smoothstep(-.37,.32,edge);
                float window=pow(saturate(dot(d,normalize(float3(-1,.156,.164)))),13);
                float h=d.y-.031*edge;
                float3 dusk=lerp(float3(.088,.147,.33),float3(.039,.085,.200),smoothstep(.119,.282,h));
                dusk*=.67+.72*lit;
                float band=exp2(-41*abs(h-.121));
                float border=exp2(-29*abs(h-.166));
                dusk+=window*(1-smoothstep(.193,.291,h))*(band*float3(2.33,.61,.102)*(.31+.92*lit)
                    +border*float3(.242,.045,.052)*(.63+.93*lit));
                dusk=lerp(float3(.083,.127,.224),dusk,smoothstep(-.064,.127,d.y));
                float3 sky=lerp(float3(.44,.707,1.24),float3(.023,.155,.533),smoothstep(.035,.43,d.y));
                float dawn=pow(saturate(dot(d,normalize(float3(.77,.18,-.65)))),10);
                sky+=float3(1.83,1.09,.50)*dawn*exp(-5*abs(d.y-.165));
                return half4(lerp(sky*.84+a*.23,dusk,_Dusk),1);
            }
            ENDHLSL
        }
    }
}
