using System;

namespace Altitude
{
    /// Distances are horizontal metres. Local right, clockwise heading and right-down bank are positive.
    /// Curvature is integrated into the render mesh, so a change to a corner always changes the tyres too.
    public static class EchoRoute
    {
        public const float Length = 1790, Width = 4.8f, BridgeStart = 1480, BridgeEnd = 1776;
        public const float InitialYaw = -52 * (float)Math.PI/180;
        public const float FirstSplit = 564, SecondSplit = 1162, ExitTrap = 1479;
        public readonly struct Turn
        {
            public readonly float Start, Span, Degrees, Tightening, Transition;
            public float End => Start + Span;
            public float Sign => Math.Sign(Degrees);
            public Turn(float start, float span, float degrees, float tightening = 0, float transition=15)
            {
                Start=start; Span=span; Degrees=degrees; Tightening=tightening; Transition=transition;
            }
            public float Sample(float s)
            {
                var u = s - Start;
                if (u<=0 || u>=Span) return 0;
                // Linear entry and exit spirals preserve the specified change of heading.
                var blend = Math.Min(1, Math.Min(u,Span-u)/Transition);
                return Degrees*((float)Math.PI/180)/(Span-Transition)*blend*(1+Tightening*(2*u/Span-1));
            }
        }
        public static readonly Turn[] Corners = {
            new Turn(17,92,86,-.12f), new Turn(198,110,-60,.18f),
            new Turn(398,99,65), new Turn(564,115,-81,-.1f),
            new Turn(754,134,-132,.26f,20), new Turn(907,76,63,-.13f,12),
            new Turn(1037,85,-64,.1f,13), new Turn(1162,74,69,0,12),
            new Turn(1252,83,-109,.52f,11), new Turn(1363,92,125,-.25f,11),
            new Turn(1828,100,-53)
        };
        public static float Curvature(float s)
        {
            for(int i=0;i<Corners.Length;i++)
            {
                if(s<Corners[i].Start) break;
                if(s<Corners[i].End) return Corners[i].Sample(s);
            }
            return 0;
        }
        public static float Grade(float s)
        {
            if(s>=BridgeStart-3) return 0;
            s=Math.Max(s,0);
            var k=Math.Min(1,(BridgeStart-3-s)/77);
            // Preserve the steep drop off the start shelf. A longer rolling middle opens
            // a clean sightline over the outer rail to the deck across the valley.
            var terrace=Math.Min(1,Math.Max(0,Math.Min((s-72)/105,(1380-s)/157)));
            var scale=1-terrace*terrace*(3-2*terrace)*.431f;
            return -scale*(float)(.071 + .023*Math.Sin(s*.0135+.3) + .012*Math.Cos(s*.037))*k*k*(3-2*k);
        }
        public static float Bank(float s)
        {
            float curve=0;
            for(int i=-2;i<=2;i++) curve += Curvature(s+5*i)*(3-Math.Abs(i));
            return Math.Max(-.058f,Math.Min(.058f,curve*.286f));
        }
    }
}
