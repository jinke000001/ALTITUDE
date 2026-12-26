#ifndef ALTITUDE_AIR
#define ALTITUDE_AIR
float4 _AirLow,_AirHigh,_Mist,_CarPos,_CarAim,_CarSide;
float _StopAmount,_HillTime;
TEXTURE2D(_RidgeVisibility);SAMPLER(sampler_RidgeVisibility);
TEXTURE2D(_FarVisibility);SAMPLER(sampler_FarVisibility);
float4 _RidgeFrame,_FarFrame;
float2 ReliefLight(float3 p,float4 mask,float broad)
{
    float y=dot(mask.ba,float2(4080,15.9375))-512;
    float above=max(0,p.y-y-1.1);
    float relief=mask.r*283.333-above;
    float ambient=1-.58*mask.g*(1-smoothstep(0,54,above));
    float sun=1-(.90-.075*broad)*smoothstep(1.4+2*broad,10.7+18*broad,relief);
    return float2(ambient,sun);
}
float2 LedgeLight(float3 p)
{
    float2 uv=(p.xz-_RidgeFrame.xy)*_RidgeFrame.zw;
    if(_RidgeFrame.z<=0)return float2(1,1);
    float2 boundary=min(uv,1-uv);
    float inset=min(boundary.x,boundary.y);
    float2 nearLight=float2(1,1);
    if(inset>0){
        float4 mask=SAMPLE_TEXTURE2D_LOD(_RidgeVisibility,sampler_RidgeVisibility,uv,0);
        nearLight=ReliefLight(p,mask,0);
    }
    if(inset>.036||_FarFrame.z<=0)return nearLight;
    float2 farUV=(p.xz-_FarFrame.xy)*_FarFrame.zw;
    float2 edge=min(farUV,1-farUV);
    float influence=smoothstep(0,.04,min(edge.x,edge.y));
    float4 outer=SAMPLE_TEXTURE2D_LOD(_FarVisibility,sampler_FarVisibility,farUV,0);
    float2 farLight=lerp(float2(1,1),ReliefLight(p,outer,1),influence);
    return lerp(farLight,nearLight,smoothstep(0,.036,inset));
}
float4 _TyreTrack, _TyreAxis;
float WheelContact(float3 p)
{
    float2 offset=p.xz-_TyreTrack.xz;
    float u=dot(offset,_TyreAxis.xy);
    float v=dot(offset,_TyreAxis.zw);
    float w=abs(u)-.62;
    float tyre=exp2(-w*w*21-v*v*66);
    float rider=exp2(-u*u*1.16-v*v*3.39);
    return 1-_TyreTrack.w*(tyre*.57+rider*.38);
}
half3 Aerial(half3 base,float dist,float y)
{
    float depth=max(dist-14,0)*_Mist.w;
    float fog=(1-exp(-depth))*.58+(1-exp(-depth*.22))*.4;
    fog*=lerp(1.07,.83,smoothstep(100,950,y));
    float high=smoothstep(327,934,y)*smoothstep(2070,4650,dist);
    float3 air=lerp(_Mist.rgb,_Mist.rgb*float3(1.16,1.11,1.025),high);
    // The rain curtain sits over the lake, leaving the high bowls clear.
    // Let the bases of distant ridges recede before their colder crests.
    if(_AirLow.r<.22){
        float valley=1-smoothstep(90,440,y);
        float across=smoothstep(430,3560,dist);
        float opening=across*(1-smoothstep(120,327,y));
        fog*=.64+.19*across+.24*valley;
        air=lerp(float3(.018,.054,.134),float3(.104,.200,.420),across);
        air*=.80+.09*valley+.34*opening;
    }
    return lerp(base,air,saturate(fog*(1-.48*high)));
}
half3 HeadLightAt(float3 world)
{
    float3 d=world-_CarPos.xyz;
    float f=dot(d,_CarAim.xyz),side=abs(dot(d,_CarSide.xyz));
    float height=d.y-_CarAim.y*f;
    float width=1.22+max(0,f)*.366;
    float ellipse=pow(abs(side-.7)/width,2)+pow(abs(height+.06*f-.72)/(.9+max(0,f)*.162),2);
    float falloff=exp(-ellipse*1.15)*smoothstep(1.87,4.29,f)*(1-smoothstep(11,46,f));
    float cutoff=1-smoothstep(.95+f*.047,1.21+f*.104,height);
    return _CarPos.w*half3(3.33,2.14,1.12)*falloff*(.24+.76*cutoff);
}
#endif
