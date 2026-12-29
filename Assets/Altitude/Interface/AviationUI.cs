using UnityEngine;
namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        void FlyHud(AeroSport air)
        {
            bool linking=air is Scout {LinkReady:true};
            void Cue(Vector3 point,bool alternate)
            {
                var view=chase.WorldToScreenPoint(point);
                if(view.z<0){
                    if(!alternate)Center(phoneActive?"目标在身后    转向或点手机复位":"目标在身后    转向或按退格键复位",sh-92,22,Bright);
                    return;
                }
                if(view.z<21)return;
                float x=view.x/scale,y=sh-view.y/scale;
                bool side=x<83||x>sw-83||y<66||y>sh-66;
                string arrow=x<83?"←":x>sw-83?"→":y<66?"↑":"↓";
                x=Mathf.Clamp(x,83,sw-83);y=Mathf.Clamp(y,66,sh-66);
                float alpha=Mathf.SmoothStep(0,.95f,Mathf.InverseLerp(21,83,view.z));
                var tone=Fade(alternate?Ice:linking?Bright:Paper,alpha);
                if(side){
                    if(!alternate)Text(arrow,x-32,y-31,64,62,38,tone,TextAnchor.MiddleCenter,false,true);
                    return;
                }
                float world=sh*.5f/(view.z*Mathf.Tan(.5f*chase.fieldOfView*Mathf.Deg2Rad));
                float w=Mathf.Clamp(air.Width*world,21,sw*.31f);
                float h=Mathf.Clamp(air.HalfHeight*world,17,sh*.29f);
                float line=linking?3.5f:2.1f;
                float haloWidth=linking?6.5f:4f;
                var border=Fade(Ink,(linking?.93f:.73f)*alpha);
                for(int i=-1;i<=1;i+=2){
                    float edge=x+w*i;
                    float lip=linking?Mathf.Clamp(w*.2f,9,28):Mathf.Clamp(w*.14f,6,18);
                    float height=linking?Mathf.Min(h*.32f,32):Mathf.Min(h*.23f,24);
                    for(int j=-1;j<=1;j+=2){
                        float dy=y+j*h;
                        Stroke(edge+1,dy+1,-i*lip,0,haloWidth,border);
                        Stroke(edge+1,dy+1,0,-j*height,haloWidth,border);
                        Stroke(edge,dy,-i*lip,0,line,tone);
                        Stroke(edge,dy,0,-j*height,line,tone);
                    }
                }
                if(!alternate&&view.z>113){
                    float lift=point.y-chase.transform.position.y;
                    string vertical=sport==Wing&&view.z>114&&Mathf.Abs(lift)>23? (lift<0?"目标低 ":"目标高 ")+Mathf.RoundToInt(Mathf.Abs(lift))+" m":null;
                    float baseY=Mathf.Clamp(y-h-39,20,sh-68);
                    Text(vertical??(Mathf.RoundToInt(view.z)+" m"),x-95,baseY,190,34,20,tone,TextAnchor.MiddleCenter,false,true);
                }
            }
            var goal=air.Beacon;
            var alt=air.Alternate;
            if(alt!=Vector3.zero&&Mathf.Abs(alt.y-chase.transform.position.y)<Mathf.Abs(goal.y-chase.transform.position.y)){
                var q=goal;goal=alt;alt=q;
            }
            // Free flight stays clear until the player starts a roll-to-gate link.
            // LinkReady ends on the first crossed gate, including a missed centre.
            bool guide=IsTimed||linking;
            if(guide&&air is Scout plane){
                var point=plane.Lead(goal!=air.Beacon);
                if(point!=Vector3.zero){
                    var near=chase.WorldToViewportPoint(point);
                    var far=chase.WorldToViewportPoint(goal);
                    var dx=near.x-far.x;var dy=near.y-far.y;
                    float bend=Mathf.Sqrt(dx*dx+.46f*dy*dy);
                    float alpha=Mathf.SmoothStep(0,.97f,Mathf.InverseLerp(.085f,.196f,bend));
                    if(far.z<0)alpha=1;
                    if(near.z>34&&near.x>.041f&&near.x<.959f&&near.y>.08f&&near.y<.92f&&alpha>.025f){
                        float x=near.x*sw,y=(1-near.y)*sh;
                        for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                            Stroke(x+1,y+10*j+1,10*i,-10*j,5,Fade(Ink,alpha*.81f));
                            Stroke(x,y+10*j,10*i,-10*j,2.9f,Fade(Paper,alpha));
                        }
                    }
                }
            }
            if(guide||sport==Wing)Cue(goal,false);
            if(alt!=Vector3.zero&&(guide||air is RidgeWingsuit))Cue(alt,true);
            if((IsTimed||sport==Wing)&&air.Status is string mode)Text(mode,55,58,289,36,19,Paper,TextAnchor.MiddleLeft,false,true);
            if((diagnostics||air.Altitude<20||sport==Wing)&&(sport!=Wing||elapsed>.85f)){
                Text("高度   "+Mathf.RoundToInt(air.Altitude)+" m",sw-341,sh-120,278,42,22,air.Altitude<15?Warm:Paper,TextAnchor.MiddleRight,false,true);
            }
        }
    }
}
