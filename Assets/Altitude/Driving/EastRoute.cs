using System;
using Turn=Altitude.EchoRoute.Turn;

namespace Altitude
{
    /// East Pass in horizontal metres. The final 160 m approach and all of
    /// EchoRoute are delegated to the established short course without edits.
    public static class EastRoute
    {
        public const float Prefix=12610, Join=-160, Offset=Prefix-Join, Length=Offset+EchoRoute.Length;
        public const float Width=EchoRoute.Width;
        public const float ExitTrap=Offset+EchoRoute.ExitTrap;
        public const float BridgeStart=Offset+EchoRoute.BridgeStart, BridgeEnd=Offset+EchoRoute.BridgeEnd;
        public const float FirstSplit=4400, SecondSplit=8800;
        // Only the added corners. Old ones are still authored in EchoRoute.
        public static readonly Turn[] Corners={
            // High ridge
            new Turn(   72,141,  65,  0.12f,22),
            new Turn(  237,110, -61, -0.17f,18),
            new Turn(  367,138,  82,  0.26f,21),
            new Turn(  529,133, -43, -0.05f,23),
            new Turn(  700,174, -54,  0.18f,22),
            new Turn( 1048,112,  63,  0.02f,19),
            new Turn( 1178,154, -31, -0.09f,22),
            new Turn( 1447,109,-137,  0.17f,16),
            new Turn( 1616,103,  54,  0.16f,15),
            new Turn( 1766, 87, -42, -0.09f,15),
            new Turn( 1890,112, 149,  0.26f,13),
            new Turn( 2062,153,-104,  0.11f,21),
            new Turn( 2312, 97,  52,  0.17f,15),
            new Turn( 2434,115, -66, -0.17f,15),
            new Turn( 2680,121,  65,  0.13f,20),
            new Turn( 2904,112,-101,  0.11f,17),
            new Turn( 3067, 91,  55, -0.12f,13),
            // Broken granite
            new Turn( 3201,143, -86, -0.12f,19),
            new Turn( 3434,121, 149,  0.19f,17),
            new Turn( 3685,124,  51,  0.13f,18),
            new Turn( 3832, 96, -32,  0.10f,17),
            new Turn( 3948,120, -70,  0.20f,20),
            new Turn( 4180,101,  48,  0.13f,16),
            new Turn( 4347,125,-154,  0.16f,16),
            new Turn( 4566, 90,  37, -0.04f,15),
            new Turn( 4682,103,  40,  0.18f,15),
            new Turn( 4823, 99, -61, -0.12f,15),
            new Turn( 5064,120, 147,  0.21f,15),
            new Turn( 5296, 83, -42, -0.14f,15),
            new Turn( 5406, 99,  58,  0.20f,15),
            new Turn( 5530,138, -44, -0.04f,22),
            // Reservoir
            new Turn( 5889, 86, -83,  0.20f,12),
            new Turn( 6024,107,  66, -0.11f,15),
            new Turn( 6251, 85, -72,  0.17f,13),
            new Turn( 6360, 82,  50,  0.10f,12),
            new Turn( 6503,103, -66, -0.20f,15),
            new Turn( 6680,115, 152,  0.19f,14),
            new Turn( 7001,100, -39,  0.16f,15),
            new Turn( 7135, 78, -44, -0.16f,12),
            new Turn( 7238,216,  48, -0.08f,27),
            new Turn( 7522,158,  62,  0.17f,22),
            new Turn( 7729,101, -82, -0.20f,15),
            new Turn( 7864,118,  52,  0.08f,15),
            // Echo wall
            new Turn( 8084,115,-148,  0.16f,14),
            new Turn( 8325, 87,  41, -0.18f,13),
            new Turn( 8478, 79, -64,  0.09f,12),
            new Turn( 8593,105,  31,  0.13f,15),
            new Turn( 8784,137, 172,  0.16f,17),
            new Turn( 8996,133, -54,  0.07f,15),
            new Turn( 9267, 70,  35,  0.13f,12),
            new Turn( 9355,152, -62, -0.05f,22),
            new Turn( 9576,169,  39,  0.20f,26),
            new Turn( 9870,130,-160,  0.22f,14),
            new Turn(10048, 91,  44,  0.13f,15),
            new Turn(10158, 92, -41, -0.12f,15),
            new Turn(10322,119, 150, -0.15f,15),
            new Turn(10528,124,  44, -0.12f,15),
            new Turn(10751, 77, -45,  0.09f,13),
            new Turn(10871,110, -83, -0.16f,16),
            // Lake approach
            new Turn(11040,131,  85,  0.17f,21),
            new Turn(11246, 95,  55, -0.21f,15),
            new Turn(11485, 85, -37,  0.08f,11),
            new Turn(11598,110, -74, -0.18f,15),
            new Turn(11788,116, 152,  0.18f,14),
            new Turn(11954,126, -48,  0.10f,18),
            new Turn(12198, 74,  25, -0.05f,12),
            new Turn(12305,102, -65,  0.15f,14),
            new Turn(12480, 98,  52, -0.13f,15),
        };
        // (distance above old lead-in, descent as rise/run). The isolated
        // shallow climb on the dam gives braking and steering a short rest.
        static readonly (float at,float drop)[] Slope={
            (0,-EchoRoute.Grade(Join)),(200,.074f),(400,.041f),(640,.079f),
            (840,.038f),(1140,.066f),(1480,.099f),(1840,.044f),
            (2215,.037f),(2410,.068f),(2740,.046f),(2970,.092f),
            (3600,.089f),(3800,.043f),(4060,.074f),(4455,.045f),
            (4850,.083f),(5160,.11f),(5450,.068f),(5650,.036f),
            (5830,.039f),(6060,.082f),(6370,.113f),(6720,.073f),
            (6950,-.016f),(7100,.018f),(7400,.082f),(7540,.052f),
            (7870,.073f),(8160,.043f),(8500,.081f),(8860,.105f),
            (9120,.04f),(9380,.08f),(9800,.105f),(10200,.068f),
            (10600,.036f),(10870,.074f),(11150,.042f),(11680,.083f),
            (11900,.096f),(12330,.064f),(Prefix,.042f)
        };
        public static float Curvature(float s)
        {
            if(s>=Prefix)return EchoRoute.Curvature(s-Offset);
            int low=0,high=Corners.Length-1;
            while(low<=high){
                int i=(low+high)>>1;
                var c=Corners[i];
                if(s<c.Start)high=i-1;
                else if(s>=c.End)low=i+1;
                else return c.Sample(s);
            }
            return 0;
        }
        public static float Grade(float s)
        {
            if(s>=Prefix)return EchoRoute.Grade(s-Offset);
            float d=Prefix-Math.Max(s,0);
            int low=0,high=Slope.Length-1;
            while(high-low>1){
                int i=(low+high)>>1;
                if(d<Slope[i].at)high=i;
                else low=i;
            }
            var a=Slope[low];var b=Slope[high];
            float u=(d-a.at)/(b.at-a.at);
            return -a.drop+(a.drop-b.drop)*u*u*(3-2*u);
        }
        public static float Bank(float s)
        {
            if(s>=Prefix)return EchoRoute.Bank(s-Offset);
            float curve=0;
            for(int i=-2;i<=2;i++)curve+=Curvature(s+5*i)*(3-Math.Abs(i));
            return Math.Max(-.058f,Math.Min(.058f,curve*.286f));
        }
    }
}
