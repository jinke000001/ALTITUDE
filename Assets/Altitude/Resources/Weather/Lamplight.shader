Shader "Altitude/Lamplight"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 p:SV_POSITION;float2 xy:TEXCOORD0;half3 rgb:COLOR;};
            V Vert(float3 center:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                V o;
                float3 w=TransformObjectToWorld(center);
                float3 view=TransformWorldToView(w);
                float d=length(view);
                float across=smoothstep(5,82,d);
                float limit=1-smoothstep(750,2450,d);
                // The small luminous core has to survive minification across the lake.
                // The diffuse lobe stays attached to the luminaire behind the parapet.
                float size=(.87+min(6.5,d*.0068))*(.66+.34*color.a);
                o.xy=uv*2-1;
                view.xy+=o.xy*size;
                view.z+=min(.24,max(0,-view.z)*.03);
                o.p=mul(UNITY_MATRIX_P,float4(view,1));
                o.rgb=color.rgb*(.13+.87*across)*limit*color.a*(1-unity_OrthoParams.w);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float rr=dot(i.xy,i.xy);
                half air=.32*exp2(-7*rr)+.042*exp2(-2*rr);
                half hot=4.3*exp2(-109*rr);
                return half4((hot+air)*saturate(1-rr)*i.rgb,0);
            }
            ENDHLSL
        }
    }
}
