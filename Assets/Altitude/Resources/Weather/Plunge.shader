Shader "Altitude/Plunge"{
    Properties { _Spray("Spray field",2D)="gray"{} }
    SubShader{
        Tags{"Queue"="Transparent-30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass{
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Atmosphere.hlsl"
            TEXTURE2D(_Spray);SAMPLER(sampler_Spray);
            struct Varyings {float4 clip:SV_POSITION;float4 uv:TEXCOORD0;float3 light:TEXCOORD1;};
            Varyings Vert(float3 p:POSITION,float4 c:COLOR,float2 uv:TEXCOORD0){
                Varyings o;
                // Centre and dimensions of a plume cell, shared by all views.
                float2 halfSize=c.rg*16;
                float2 plane=uv*2.-1.;
                float3 center=TransformObjectToWorld(p-float3(plane*halfSize,0.));
                float phase=c.b*47.;
                float age=_HillTime*(.51+.16*c.b)+phase;
                float3 right=UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up=UNITY_MATRIX_I_V._m01_m11_m21;
                center.x+=.33*sin(age*1.3);
                center.y+=.19*sin(age);
                float3 w=center+right*(plane.x*halfSize.x)+up*(plane.y*halfSize.y);
                o.clip=TransformWorldToHClip(w);
                float d=distance(center,_WorldSpaceCameraPos);
                float approach=smoothstep(4.,21.,d);
                float horizon=1.-smoothstep(480.,1330.,d);
                o.uv=float4(plane,phase,c.a*approach*horizon*(1.-unity_OrthoParams.w));
                o.light=Aerial(float3(.71,.886,.961)*(.86+.24*c.g),d,center.y);
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                float2 p=i.uv.xy;
                float t=_HillTime;
                float2 drift=float2(.009,-.083)*t;
                float2 uv=p*float2(.35,.23)+i.uv.z;
                float2 grain=SAMPLE_TEXTURE2D(_Spray,sampler_Spray,uv+drift).rg-.5;
                float2 fine=SAMPLE_TEXTURE2D(_Spray,sampler_Spray,uv.yx*1.67+drift.yx*.63+grain*.24).rg-.5;
                float d=saturate(1-dot(p,p));
                float a=d*d*saturate(.74+.93*grain.x+.9*fine.y+.75*grain.y);
                return half4(i.light,i.uv.w*a);
            }
            ENDHLSL
        }
    }
}
