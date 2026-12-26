#ifndef ALTITUDE_WET_VEHICLE
#define ALTITUDE_WET_VEHICLE
TEXTURE2D(_CoatPan);SAMPLER(sampler_CoatPan);
TEXTURE2D(_CoatSky);SAMPLER(sampler_CoatSky);
float4x4 _CoatVP;
float _CoatOn;

// Project directions, not positions. The rear glass and paint share the
// vehicle capture, with the same equirectangular sky as the main view.
half3 BodyLight(float3 r,float lod)
{
    float2 skyUV=float2(.558-atan2(r.z,r.x)*.15915494,.531+asin(clamp(r.y,-1,1))*.31830989);
    half3 a=SAMPLE_TEXTURE2D_LOD(_CoatSky,sampler_CoatSky,skyUV,lod).rgb;
    float ridgeline=smoothstep(.06,.28,r.y);
    half3 base=(.6*a*_AirHigh.rgb+.15*_AirLow.rgb)*(.13+.87*ridgeline);
    if(_CoatOn>.5){
        float4 proj=mul(_CoatVP,float4(r,0));
        float2 u=proj.xy/max(.01,proj.w);
        float fade=(1-smoothstep(.76,.987,max(abs(u.x),abs(u.y))))*saturate(proj.w*4);
        half3 ray=SAMPLE_TEXTURE2D_LOD(_CoatPan,sampler_CoatPan,.5+.5*u,lod).rgb;
        base=lerp(base,ray,fade);
    }
    return min(base,3.8);
}

float3 DropHash(float2 cell)
{
    float3 p=frac(cell.xyx*float3(.1031,.1030,.0973));
    p+=dot(p,p.yxz+33.33);
    return frac((p.xxy+p.yzz)*p.zyx);
}
// Object-space runs on the hatch glass, with a glint on the lower meniscus.
float3 RainDots(float2 uv,float scale,float speed)
{
    float2 grid=uv*float2(scale,scale*.81);
    float3 seed=DropHash(floor(grid));
    float t=frac(_HillTime*speed*lerp(.1,1.0,seed.b)+seed.r);
    float2 p=frac(grid)-.5+(seed.xy-.5)*.57;
    p.y+=.21*t*t;
    p.y*=.82;
    float r=dot(p,p)/(.002+.021*seed.g*seed.g);
    float drop=(1-smoothstep(.61,1.3,r))*(1-smoothstep(.89,1.,t))*smoothstep(.01,.075,t);
    drop*=smoothstep(.19,.23,seed.b);
    return float3(p*drop*2.33,drop*(.04+.61*smoothstep(.0,.075,-p.y)));
}

half3 WetWindow(float3 loc,float3 n,float3 v,float3 lat,float3 up,half3 base,half3 light)
{
    float2 uv=loc.xy+float2(.38,.095)*loc.z;
    float3 beads=RainDots(uv,24,.067)+RainDots(uv+51.3,56,.17)*.73;
    float2 grain=SAMPLE_TEXTURE2D(_Pepper,sampler_Pepper,uv*.19).rg-.5;
    float lane=saturate((-loc.z-1)*3.2);
    float2 bend=float2(loc.x*.122+.02, .52*(loc.y-1.24))*lane;
    float2 slope=bend+grain*.079+beads.xy*.36;
    float3 normal=normalize(n+lat*slope.x+up*slope.y);
    float3 ray=reflect(-v,normal);
    float fres=pow(1-saturate(dot(v,normal)),4);
    half3 gloss=BodyLight(ray,.94);
    // Defroster filaments and the darkened strip under the spoiler.
    float filament=abs(frac(uv.y*23.9)-.5);
    float wire=(1-smoothstep(.016,.125,filament))*lane;
    float band=.43+.57*(1-smoothstep(1.15,1.30,loc.y));
    half3 glass=base*light*.21+gloss*(.186+.66*fres)*band;
    glass+=float3(.009,.014,.023)*(.38+.61*saturate(1.6-loc.y));
    glass+=float3(.017,.012,.007)*wire;
    glass+=beads.z*(float3(.32,.43,.58)+gloss*.67);
    return glass;
}
#endif
