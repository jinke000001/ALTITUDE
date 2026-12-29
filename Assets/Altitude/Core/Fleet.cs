using UnityEngine;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        // Session choices only. Retry, route length and switching sports retain
        // them, but a new app launch still opens with the original equipment.
        bool coupe,falcon;
        bool AlternateVehicle=>sport==Rally?coupe:sport==Air&&falcon;
        string VehicleID=>sport==Rally?(coupe?"r2":"zy4"):sport==Air?(falcon?"falcon":"scout"):"standard";
        string VehicleLabel=>sport==Rally?(coupe?"岚脊 R2   /   后驱跑车":"ZY-4   /   四驱拉力"):
            falcon?"岚隼   /   运动型":"巡谷   /   教练型";
        void ToggleVehicle()
        {
            if(state!=ScreenState.Menu||(sport!=Rally&&sport!=Air))return;
            if(!AlternateVehicle&&!Resources.Load<GameObject>(sport==Rally?"Models/R2":"Actors/Falcon")){
                Alert("这款机型或车款尚未装入");return;
            }
            if(sport==Rally)coupe=!coupe;
            else falcon=!falcon;
            navigation?.Clear();
            atlasOpen=false;
            Select();
            log.Event("vehicle-choice",$"sport={sport} vehicle={VehicleID} full={Full} record={ScoreID}");
        }
        void PreviewVehicleTrial()
        {
            if(!log.Auto)return;
            string target=RunEvidence.Arg("-altVehicle");
            if(target=="")return;
            // Exercise the exact live menu transition, including a round-trip
            // to the original machine before the measured lap.
            if(target!=VehicleID){
                AcceptInput("vehicle");
                AcceptInput("vehicle");
                AcceptInput("vehicle");
            }
            if(target!=VehicleID||AlternateVehicle!=loadedVariant)
                throw new System.InvalidOperationException("Unavailable test vehicle");
        }
    }
}
