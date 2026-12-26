using UnityEngine;
namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        readonly bool[] fullLength=new bool[5];
        const int RouteMask=(1<<Rally)|(1<<Ski)|(1<<Bike)|(1<<Air)|(1<<Wing);
        bool HasLongRoute(int id)=>id>=0&&id<fullLength.Length&&(RouteMask&(1<<id))!=0;
        bool LongRoute(int id)=>HasLongRoute(id)&&fullLength[id];
        bool Full=>LongRoute(sport);
        float EchoMetres=>car.S-path.EchoStart;
        float FirstLine=>Full?EastRoute.FirstSplit:EchoRoute.FirstSplit;
        float SecondLine=>Full?EastRoute.SecondSplit:EchoRoute.SecondSplit;
        float SpeedGate=>Full?EastRoute.ExitTrap:EchoRoute.ExitTrap;
        string RouteType=>sport==Wing?(Full?"双岸归航":"双石门"):Full?"全程":"短线";
        string RangeName=>sport switch{
            Rally when !Full=>"望桥台    —    白石村",
            Ski when Full=>"北脊风口    —    雪鞍站",
            Air when Full=>"回青湖    —    冰川源头",
            _=>Places[sport]
        };
        string RouteMetric=>sport switch{
            Rally=>Full?"14.56 km":"1.79 km",
            Ski=>Full?"6.41 km":"1.15 km",
            Bike=>Full?"4.00 km":"0.90 km",
            Air=>Full?"17.14 km":"2.31 km",
            _=>""
        };
        string RouteHint=>RouteType+(sport==Wing?"":"   "+RouteMetric)+"      "+(phoneActive?(sport==Wing?"点路线切换":"点短线 / 全程"):"L   切换");
        string ResultName=>Names[sport]+(HasLongRoute(sport)?" · "+RouteType:"");
        void ToggleLength()
        {
            if(state!=ScreenState.Menu||!HasLongRoute(sport))return;
            fullLength[sport]=!fullLength[sport];
            navigation?.Clear();
            Select();
            log.Event("distance-choice",$"sport={sport} full={Full}");
        }
        void ReadLength()
        {
            for(int i=0;i<fullLength.Length;i++)
                fullLength[i]=!log.Auto&&!testProfile&&PlayerPrefs.GetInt("long."+i,0)!=0;
            if(log.Auto){
                bool overview=(log.Command=="map"||log.Command=="switch")&&RunEvidence.Arg("-altLong")=="1";
                fullLength[Rally]=log.Command=="east"||overview;
                fullLength[Ski]=log.Command=="north"||overview;
                fullLength[Bike]=log.Command=="west"||overview;
                fullLength[Air]=log.Command=="river"||overview;
                fullLength[Wing]=log.Command=="ridge"||overview;
            }
        }
    }
}
