Shader "Altitude/HeadlightBeam"
{
    SubShader
    {
        Tags{"Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Blend One One
        ZWrite Off Cull Back
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Atmosphere.hlsl"
            struct A { float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; };
            V Vert(A i)
            {
                V o;
                o.world=TransformObjectToWorld(i.p);
                o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                if(_CarPos.w<.5)return 0;
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float3 n=normalize(i.n);
                // Soft edge melt so no geometric cone silhouette ever shows.
                float rim=pow(saturate(abs(dot(n,v))),1.70);
                float along=i.uv.y; // 0 at lens, 1 at 26 m tip
                float fadeIn=smoothstep(0.,.055,along);
                float fadeOut=exp(-along*1.95)*(1.-smoothstep(.72,1.,along));
                // Soft depth intersection against road and cliff geometry.
                float2 screenUV=GetNormalizedScreenSpaceUV(i.clip);
                float sceneZ=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                float fragZ=LinearEyeDepth(i.clip.z,_ZBufferParams);
                float soft=saturate((sceneZ-fragZ)*.42);
                // Subtle drifting rain-mist density streaks inside the light cone.
                float3 q=i.world;
                float mist=.80+.13*sin(q.x*.65+q.z*.42+_HillTime*2.8)
                    +.09*sin(q.y*1.4-q.z*.73+_HillTime*5.4);
                float density=rim*fadeIn*fadeOut*soft*mist;
                half3 warm=lerp(half3(1.,.86,.64),half3(.88,.72,.50),along);
                return half4(warm*(density*.135),0);
            }
            ENDHLSL
        }
    }
}
