using System;
using System.Collections.Generic;
using StoryTools.PhoneWand;

// Upstream Core receives the exact JSON emitted by its relay Session in Node.
// A local pipe carries simulated poses and assertions. No socket or QR is used.
class Check {
    static int errors;
    static void Test(bool ok,string label) {
        if(ok)return;
        Console.WriteLine("FAIL "+label);
        errors++;
    }

    static (double,double) Angles(RigQuaternion q) {
        // Convert rig-space gravity into device frame, respecting the rig's
        // [right,up,forward] convention. Zero calculated separately per grip.
        var inverse = new RigQuaternion(-q.X,-q.Y,-q.Z,q.W);
        var g = inverse.Rotate(new RigVector3(0,-1,0));
        double side = g.Right < 0 ? 1:-1;
        return (Math.Atan2(-side*g.Forward,-side*g.Right)*180/Math.PI,
            Math.Atan2(g.Up,Math.Sqrt(g.Right*g.Right+g.Forward*g.Forward))*180/Math.PI);
    }

    static int Main() {
        var app=new PhoneWandCore();
        long prev=0,poses=0,last=0;
        int centers=0,down=0,up=0;
        double peakTurnError=0,peakPitchError=0;
        (double turn,double pitch) zero=default;
        app.UnhandledError=_=>Test(false,"relay error");
        app.ListenerError=_=>Test(false,"listener error");
        app.Button+=(eventData,player)=>{if(eventData.Down)down++;else up++;};
        app.Pose+=(pose,player)=>{
            Test(pose.Seq>prev,"duplicate or out-of-order packet reached client");
            prev=pose.Seq;
            poses++;
        };
        app.Calibrated+=(kind,player)=>{
            Test(kind==Calibration.Ray,"recentre event");
            zero=Angles(player.Pose.Rotation);
            centers++;
        };
        string line;
        while((line=Console.ReadLine())!=null){
            if(!line.StartsWith("#")){app.Handle(line);continue;}
            string[] a=line.Split(' ');
            Test(app.IsConnected && app.Players.Count==1,"one joined simulated handset");
            var p=app.Players[0];
            var q=p.Pose.Rotation;
            var (turn,pitch)=Angles(q);
            double dx=turn-zero.turn,dy=pitch-zero.pitch;
            if(a[0]=="#angles") {
                Test(p.Pose.Seq==long.Parse(a[1]),"wrong latest pose on client");
                peakTurnError=Math.Max(peakTurnError,Math.Abs(dx-double.Parse(a[2])));
                peakPitchError=Math.Max(peakPitchError,Math.Abs(dy-double.Parse(a[3])));
                last=p.Pose.Seq;
            } else if(a[0]=="#state"){
                bool active=p.State==PlayerState.Active;
                bool held=p.IsHeld(PhoneButton.Primary);
                Test(held==(a[2]=="1")&&active==(a[3]=="1"),"unexpected button or activity state");
                Console.WriteLine($"SIM {a[1]} state={p.State} held={held} cachedTurn={dx:F3}° cachedPitch={dy:F3}°");
            } else Test(false,"unrecognized sentinel");
        }
        Test(peakTurnError<.02&&peakPitchError<.02,"maximum angle error exceeds 0.02 degrees");
        Test(poses==246&&centers==2&&last==246&&down==2&&up==2,"counts");
        Console.WriteLine($"SIM poses={poses} recentres={centers} buttonDown={down} up={up}, max rotation error turn={peakTurnError:F5}° pitch={peakPitchError:F5}°");
        app.HandleClosed();
        Test(!app.IsConnected&&app.Players.Count==0,"HandleClosed removes players");
        Console.WriteLine(errors==0?"PASS in-process upstream TypeScript relay -> .NET package core":"FAIL errors="+errors);
        return errors==0 ? 0:2;
    }
}
