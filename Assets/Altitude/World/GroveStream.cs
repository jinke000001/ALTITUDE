using System;

namespace Altitude
{
    // One bounded segment per 325 m forest tile. These are the cumulative draw
    // counts from groves-0.1.60. Preserve every tree of that course survey while
    // letting roads, lifts or clearings change independently between tiles.
    internal sealed class GroveStream
    {
        public const int Size=65;
        const int Columns=7,Seed=924;
        static readonly int[] Ends={
            7897,15926,20771,23979,29297,37020,43884,
            52519,60656,63702,63702,67245,73582,80123,
            88416,96985,100200,101186,108223,114925,120832,
            127823,134929,141752,145599,151745,157483,160465,
            166666,171491,179337,184149,189591,196661,199359,
            206364,210740,218322,222483,227643,233855,234485,
            242904,247720,256061,262031,268340,269150,269588,
            275453,280336,288257,293376,301194,303231,303231,
            303231,303939,308128,311938,316560,319751,319751,
        };

        Random main=new Random(Seed),extra;
        int position,end,tile=-1;

        public void Begin(int x,int z)
        {
            if(x<0||x>=Columns*Size||z<0||z>=Ends.Length/Columns*Size||x%Size!=0||z%Size!=0)
                throw new ArgumentOutOfRangeException(nameof(x),"Unexpected forest tile");
            tile=z/Size*Columns+x/Size;
            int start=tile==0?0:Ends[tile-1];
            end=Ends[tile];
            if(position>start){main=new Random(Seed);position=0;}
            while(position<start){main.NextDouble();position++;}
            extra=null;
        }

        public float Range(float min,float max)
        {
            if(tile<0)throw new InvalidOperationException("Begin a forest tile first");
            Random stream;
            if(position<end){position++;stream=main;}
            else stream=extra??=new Random(Seed+673*(tile+1));
            return min+(max-min)*(float)stream.NextDouble();
        }
    }
}
