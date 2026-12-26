Shader "Altitude/Mist"{
    Properties { _MistColor ("Tint", Color) = (1,1,1,.5) }
    SubShader{
        Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass{
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _MistColor;
            struct V {float4 p:SV_POSITION;half4 col:COLOR;float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,half4 c:COLOR,float2 uv:TEXCOORD0){
                V o;o.p=TransformObjectToHClip(p);o.col=c*_MistColor;o.uv=uv;return o;
            }
            half4 Frag(V i):SV_Target{float2 b=i.uv*2-1;float a=saturate(1-dot(b,b));return half4(i.col.rgb,i.col.a*a*a);}
            ENDHLSL
        }
    }
}
