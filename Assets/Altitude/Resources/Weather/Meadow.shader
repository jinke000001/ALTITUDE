Shader "Altitude/Meadow"
{
    Properties{
        _Turf("Mown grass",2D)="white"{}
        _Thatch("Cut stem normal",2D)="gray"{}
        _Field("LZ",Vector)=(0,0,0,42)
    }
    SubShader{
        Tags{"Queue"="Geometry+8" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass{
            Tags{"LightMode"="UniversalForward"}
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosphere.hlsl"
            TEXTURE2D(_Turf);SAMPLER(sampler_Turf);
            TEXTURE2D(_Thatch);SAMPLER(sampler_Thatch);
            float4 _Field,_PilotFoot;
            struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;};
            V Vert(float3 p:POSITION){
                V o;o.p=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.p);return o;
            }
            float Stripe(float d,float width,float aa){
                return 1.-smoothstep(width-aa,width+aa,abs(d));
            }
            float Broken(float angle,float count,float fill,float tolerance){
                float offset=abs(frac(angle*count-.5*fill+.5)-.5);
                float t=clamp(tolerance,.001,.19);
                return 1.-smoothstep(fill*.5-t,fill*.5+t,offset);
            }
            half4 Frag(V i):SV_Target{
                float2 p=i.p.xz-_Field.xz;
                float dist=length(_WorldSpaceCameraPos-i.p);
                float r=length(p);
                float2 uv=p*.238;
                float3 grass=SAMPLE_TEXTURE2D(_Turf,sampler_Turf,uv).rgb;
                float2 fibres=SAMPLE_TEXTURE2D(_Thatch,sampler_Thatch,uv).rg-.5;
                float3 grassBed=SAMPLE_TEXTURE2D(_Turf,sampler_Turf,float2(p.x+.43*p.y,p.y-.43*p.x)*.058).rgb;
                float bands=sin(p.x*.85+p.y*.47+grass.g*.54);
                float dye=saturate(2.15*grass.r+1.85*grassBed.g+dot(fibres,float2(.61,.77)));
                float3 lawn=grass*float3(.76,1.48,1.28)*(.588+3.45*grassBed.g+.053*bands)+float3(.007,.013,.021);
                float day=saturate((_AirLow.r-.21)*6.);
                // Keep the familiar 12 and 4 interruptions in the two circles,
                // but let dry blades break through the chalk at close range.
                float a=atan2(p.y,p.x+.00001)*.15915494;
                float aa=clamp(fwidth(r)*.66,.012,.91);
                float radius=r+(dye-.36)*.076;
                float outside=Stripe(radius-_Field.w+.72,.72,aa)*Broken(a,12.,9./11.,aa*.045);
                float inside=Stripe(radius-11.325,.825,aa)*Broken(a,4.,28./33.,aa*.059);
                float2 span=abs(p);
                float2 arm=float2(min(span.x,span.y),max(span.x,span.y));
                float crosshair=Stripe(arm.x,.54,aa)*Stripe(arm.y-22.,6.5,aa);
                float chalk=max(outside,max(inside,crosshair));
                float along=dot(p,float2(.857493,.514496));
                float axis=abs(dot(p,float2(-.514496,.857493)));
                // Twin paint bars narrow toward the aiming point. A blank
                // centre keeps the pilot visible through the flare.
                float indicator=Stripe(axis-(1.95+.078*along),.44,aa);
                float bars=max(Stripe(along-8.,.18,aa),max(Stripe(along-15.,.26,aa),Stripe(along-22.,.33,aa)));
                float rust=Stripe(radius-4.45,1.29,aa);
                float toCenter=Stripe(radius-1.42,.108,aa);
                float dash=Stripe(arm.x,.155,aa)*Stripe(arm.y-2.42,.44,aa);
                chalk=max(chalk,max(dash,max(toCenter,bars*indicator)));
                float wear=saturate(.38+1.41*dye);
                float3 field=lerp(lawn,float3(.886,.091,.009)*(.67+.68*dye),rust*wear);
                field=lerp(field,float3(.71,.74,.716)*(.59+.69*dye),chalk*wear);
                field=lerp(lawn,field,lerp(.22,1.,day));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.p));
                float2 contact=LedgeLight(i.p);
                float3 n=normalize(float3(.56*fibres.x,1.,.56*fibres.y));
                float3 light=_AirLow.rgb*1.18*contact.x+
                    sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation*contact.y;
                // Local occlusion falls off as the feet leave the grass.
                float h=max(_PilotFoot.y-_Field.y-.96,0.);
                float2 delta=i.p.xz-_PilotFoot.xz;
                float radius2=.16+.63*h+.041*h*h;
                float shade=(.72*exp2(-dot(delta,delta)/radius2)+.12*exp2(-dot(delta,delta)*.41))
                    *exp2(-h*.85)*_PilotFoot.w;
                float3 c=field*(light+day*.061)*(1.-shade);
                float edge=1.-smoothstep(_Field.w+.1,_Field.w+3.,r+.3*(grassBed.r-.05));
                return half4(Aerial(c,dist,i.p.y),edge);
            }
            ENDHLSL
        }
    }
}
