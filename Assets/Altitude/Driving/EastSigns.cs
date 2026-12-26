using System;

namespace Altitude
{
    /// The three pieces of information printed on a board are direction, type
    /// and recommended speed in km/h. Distances are long-course horizontal metres.
    public static class EastSigns
    {
        public readonly struct Sign
        {
            public readonly int Index, Direction, Kph, Level;
            public readonly bool Hairpin, Tightens;
            public readonly float Start, End, Show, Clear;
            internal Sign(int index, EchoRoute.Turn turn, float offset, int kph, float earliest)
            {
                Index=index;
                Direction=turn.Degrees>0 ? 1 : -1;
                Kph=kph;
                Level=Kph<=55 ? 1 : Kph<=65 ? 2 : Kph<=75 ? 3 : Kph<=90 ? 4 : Kph<=105 ? 5 : 6;
                Hairpin=Math.Abs(turn.Degrees)>=125;
                Tightens=turn.Tightening>=.17f;
                Start=turn.Start+offset;
                End=turn.End+offset;
                // Keep both the lead and the repeat visible, but never require a third card.
                float lead=Kph<=65 ? 185 : Kph<=80 ? 160 : Kph<=95 ? 140 : 115;
                Show=Math.Max(earliest,Start-lead);
                Clear=End-12;
            }
            public float Distance(float s)=>Math.Max(0,Start-s);
            public int Metres(float s)=>5*(int)Math.Round(Distance(s)/5);
            public bool Brake(float s,float speed)
            {
                float target=Kph/3.6f;
                return speed>target+1.4f && Distance(s)<=(speed*speed-target*target)/11f+speed*.72f+5;
            }
        }

        // Authored after a separate driving pass. No live curvature, ideal trajectory
        // or tyre model is used to set these labels. The old short stage follows last.
        static readonly byte[] Advisory={
             95, 85, 80,115,115, 90,120, 55, 90, 95, 55, 80, 85, 85, 90, 70, 85,
             85, 55,100,110, 80, 95, 60,105,100, 80, 55, 90, 80,115,
             65, 85, 70, 85, 80, 55,100, 85,120,100, 70,100,
             55, 95, 70,120, 55,105, 90,105,120, 55, 90, 95, 55,110, 85, 75,
             80, 80,100, 80, 55,105,115, 80, 90,
             65, 85, 85, 80, 60, 70, 75, 70, 50, 55
        };
        static readonly Sign[] Signs=Build();

        static Sign[] Build()
        {
            var result=new Sign[Advisory.Length];
            int index=0;
            void Add(EchoRoute.Turn turn,float offset)
            {
                if(turn.Start+offset>=EastRoute.Length)return;
                if(index>=result.Length)throw new InvalidOperationException("Missing road advisory");
                float earliest=index<2 ? 0 : result[index-2].Clear;
                result[index]=new Sign(index,turn,offset,Advisory[index],earliest);
                index++;
            }
            foreach(var turn in EastRoute.Corners)Add(turn,0);
            foreach(var turn in EchoRoute.Corners)Add(turn,EastRoute.Offset);
            if(index!=result.Length)throw new InvalidOperationException("Road advisory count changed");
            return result;
        }
        public static int Count=>Signs.Length;
        public static Sign At(int index)=>Signs[index];

        /// First sign is the nearest bend still in view. A second is shown before a
        /// linked bend when its own warning point has been passed. No state to reset.
        public static bool Read(float s,out Sign sign,int skip=0)
        {
            int a=0,b=Signs.Length;
            while(a<b){
                int i=(a+b)>>1;
                if(Signs[i].Clear<=s)a=i+1;
                else b=i;
            }
            int n=a+skip;
            if(skip>=0 && skip<2 && n<Signs.Length && Signs[n].Show<=s){
                sign=Signs[n];return true;
            }
            sign=default;return false;
        }
    }
}
