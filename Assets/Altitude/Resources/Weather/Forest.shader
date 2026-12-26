Shader "Altitude/Forest" {
    Properties{ _BaseMap("Branches",2D)="white"{} }
    SubShader{
        Tags{"Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Atmosphere.hlsl"
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        struct V{float4 clip:SV_POSITION;float3 w:TEXCOORD0;float2 uv:TEXCOORD1;half4 tint:COLOR;};
        V Vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR){
            V o;o.uv=uv;o.w=TransformObjectToWorld(p);
            o.w.x+=uv.y*sin(_HillTime*1.9+o.w.x*.1+o.w.z*.37)*.061;
            o.clip=TransformWorldToHClip(o.w);o.tint=c;return o;
        }
        ENDHLSL
        Pass{
            Tags{"LightMode"="UniversalForward"}
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            half4 Frag(V i):SV_Target{
                half4 b=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(b.a-.29);
                float d=distance(_WorldSpaceCameraPos,i.w);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.w));
                float2 contact=LedgeLight(i.w);
                AmbientOcclusionFactor ssao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip),false);
                float3 c=b.rgb*i.tint.rgb*(_AirLow.rgb*contact.x*ssao.indirectAmbientOcclusion
                    +sun.color*(.54+.47*i.uv.y)*sun.shadowAttenuation*contact.y*ssao.directAmbientOcclusion);
                c+=b.rgb*i.tint.rgb*HeadLightAt(i.w)*(.42+.35*i.uv.y);
                c*=.65+.61*i.uv.y;
                if(_AirLow.r>.22){
                    // Close larch needles and red bracken have much more visible
                    // surface than distant tree cards. Roll off the sunlit tips,
                    // and recover a little blue sky between unlit fir branches.
                    float nearby=1.-smoothstep(52.,230.,d);
                    float gold=smoothstep(.02,.21,b.r-b.b);
                    float hue=sin(dot(i.w.xz,float2(.39,.23))+.175*i.w.y);
                    float peak=max(c.r,max(c.g,c.b));
                    float luminance=dot(c,float3(.2126,.7152,.0722));
                    float3 local=lerp(c,luminance.xxx,.055+.071*gold);
                    local.g*=1.-gold*(.15-.087*hue);
                    local/=1.+(.49+.066*hue)*max(0.,peak-.52);
                    local+=float3(.004,.006,.008)*(1.-smoothstep(.012,.115,peak));
                    c=lerp(c,local,nearby);
                }
                return half4(Aerial(c,d,i.w.y),saturate(b.a*1.5));
            }
            ENDHLSL
        }
        Pass{
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(V i):SV_Target{clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-.29);return 0;}
            ENDHLSL
        }
        Pass{
            Tags{"LightMode"="ShadowCaster"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i):SV_Target{clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-.48);return 0;}
            ENDHLSL
        }
    }
}
