using System;
using System.IO;
using UnityEngine;
using static System.Math;
namespace Altitude
{
    static partial class Trial
    {
        static string output;
        static readonly MountainPath old=new MountainPath();
        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            output=args[0];east=new EastPath(old);
            foreach(float s in new[]{-160,-120,-80,-40,0,17,112,390,564,850,1162,1480,1776,1790}){
                var p=old.Point(s);
                Console.WriteLine($"Short {s,7:F1}   x={p.x,9:F3} y={p.y,8:F3} z={p.z,9:F3} heading={old.Bearing(s)*180/PI,7:F3} grade={old.Grade(s):F5} bank={old.Bank(s):F5}");
            }
            Suite(args);
        }
    }
}
