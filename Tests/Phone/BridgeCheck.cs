using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Altitude;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

// Replace texture allocation and QA launch arguments. Exercise the exact
// PhoneLink, PadEvidence, Mac plug-in, and either Swift or Chromium client.
namespace Altitude
{
    public sealed class RunEvidence
    {
        public string Folder;
        public static string Arg(string key,string fallback="") => key=="-altRecord"?"1":fallback;
    }
}
namespace UnityEngine
{
    public enum FilterMode { Point }
    public enum HideFlags { HideAndDontSave }
    public enum TextureWrapMode { Clamp }
    public enum TextureFormat { RGBA32 }
    public class Object
    {
        public static implicit operator bool(Object o) => o!=null;
        public static void Destroy(Object o) {
            if(o is Texture2D t && t.pixels != null) Array.Clear(t.pixels);
        }
    }
    public class Texture2D : Object
    {
        public int width;
        public byte[] pixels;
        public string name;
        public HideFlags hideFlags;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
        public Texture2D(int w,int h, TextureFormat format,bool mip){width=w;}
        public void LoadRawTextureData(byte[] bytes) { pixels=(byte[])bytes.Clone(); }
        public void Apply(bool mip,bool readback) { }
    }
}

class Check
{
    static readonly PhoneLink p=new PhoneLink();
    static readonly Process client=new Process();
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static int failures;
    static bool touch, streamTest, firstPress;
    static PadEvidence writer;
    static string folder;
    static readonly double[] trace=new double[PhoneLink.TraceWidth*32];
    static int total,raw,flags;
    static double lastMs=-1;
    static bool neutral => p.Steer==0 && p.Pitch==0 && p.Throttle==0 && p.Brake==0 && !p.Trick;
    static void Test(bool ok,string label) {
        if(!ok)failures++;
        Console.WriteLine((ok?"PASS ":"FAIL ")+label);
    }
    static void Require(bool ok,string label) {
        if(!ok)throw new InvalidOperationException(label);
    }
    static void Send(string command) { client.StandardInput.WriteLine(command);client.StandardInput.Flush(); }
    static void Poll() {
        p.Poll();
        if(writer!=null){writer.Drain(p);return;}
        int n;
        while((n=p.ReadSamples(trace))!=0) {
            for(int i=0;i<n;i++) {
                int ix=i*PhoneLink.TraceWidth;
                Require(trace[ix]==++total && trace[ix+2]>=lastMs,"monotonic trace");
                Require(trace[ix+6]==(touch?0:1),"trace source matches");
                lastMs=trace[ix+2];
                raw+=(int)trace[ix+5];
                flags=(int)trace[ix+18];
            }
        }
    }
    static void Until(string what,Func<bool> ready) {
        long start=clock.ElapsedMilliseconds;
        do {
            Poll();
            if(ready())return;
            Thread.Sleep(4);
        } while(clock.ElapsedMilliseconds-start<3000);
        throw new InvalidOperationException("Timeout "+what+" / "+p.Status);
    }
    static void Pump(int ms) {
        long start=clock.ElapsedMilliseconds;
        do {Poll();Thread.Sleep(4);}while(clock.ElapsedMilliseconds-start<ms);
    }
    static void Action(int code,string edge) {
        Pump(108);Send("tap "+code);
        Until(edge,()=>p.TakeAction()==edge);
        Require(p.TakeAction()==null,"one-shot "+edge);
    }
    // A fresh pedal press may beat the first unpressed sensor update on
    // resume. Drive the real client callback, not a fabricated wire packet.
    static void EarlyPedal()
    {
        foreach (int mask in new[]{1,2,3}) {
            string turn=mask==2?"-23 12":"23 -12";
            Send("grip "+turn);
            Until("tilted",()=>Math.Abs(p.Steer)>.40&&Math.Abs(p.Pitch)>.4);
            p.SetState("pause",0);Pump(120);
            Send("first "+mask);
            var armed=client.StandardOutput.ReadLineAsync();
            Until("ready to simulate first press",()=>armed.IsCompleted);
            Require(armed.Result=="armed","client pause mismatch");
            if(mask!=2)Action(3,"ok");
            var pressed=client.StandardOutput.ReadLineAsync();
            p.SetState("play",0);
            Until("first press acknowledgement",()=>pressed.IsCompleted);
            Require(pressed.Result=="first-press","client press rejected");
            long start=clock.ElapsedMilliseconds;
            bool held=true;
            do {
                Poll();
                held&=neutral&&p.WaitingForCenter&&p.SampleAgeMs<0&&p.Connected&&!p.Lost;
                Thread.Sleep(4);
            } while(clock.ElapsedMilliseconds-start<550);
            Test(held,"first press mask "+mask+" stays locked for 550 ms without a stale-control watchdog reset");
            Send("pedal 1 0");Send("pedal 2 0");
            Until("first visible control age",()=>p.SampleAgeMs>=0);
            Pump(85);
            Test(neutral&&p.WaitingForCenter,"tilt still blocked after release mask "+mask);
            Send("grip 0 12");Pump(80);
            Test(neutral&&p.WaitingForCenter,"pitch alone still blocks activation");
            Send("grip 0 0");
            Until("neutral after first press",()=>!p.WaitingForCenter&&neutral);
            Send("grip "+turn);Send("pedal 1 1");
            Until("new press accepted",()=>Math.Abs(p.Steer)>.4&&Math.Abs(p.Pitch)>.4&&p.Throttle==1);
            Test(!p.Lost,"new press works mask "+mask);
        }
    }

    static void Continuous()
    {
        Send("pedal 1 0");Send("grip 0 0");Pump(100);
        Action(8,"calibrate");
        Console.WriteLine("SIM 120s dual-process steering between two sport-0 in-play center markers");
        long start=clock.ElapsedMilliseconds;
        int frames=0,side=0,changes=0;
        float maxAge=0;
        Send("wave 1");
        while(clock.ElapsedMilliseconds-start<120000) {
            Poll();frames++;
            Require(p.Connected && p.Calibrated && !p.Lost && !p.WaitingForCenter,"stream interrupted");
            maxAge=Math.Max(p.SampleAgeMs,maxAge);
            int direction=p.Steer>.45f?1:p.Steer<-.45f?-1:0;
            if(direction!=0 && side!=direction) {changes++;side=direction;}
            Thread.Sleep(16);
        }
        Send("wave 0");Pump(90);
        Action(8,"calibrate");
        Test(changes>70 && neutral,"stream polls="+frames+" direction changes="+changes+" max observed age ms="+maxAge);
    }

    static void Run() {
        Console.WriteLine("SIM standalone .NET, texture stub, actual PhoneLink and Mac plug-in. No Unity or iPhone.");
        Console.WriteLine(touch?"Synthetic touch on real Chromium client":"Synthetic gravity on encrypted Swift client");
        string staged=Environment.GetEnvironmentVariable("ALT_STAGED_PHONE");
        if(staged!=null)Require(Regex.IsMatch(staged,@"^mac\.[a-zA-Z0-9]{8}\z"),"invalid staging directory");
        string bundleRoot=staged==null?"Assets/Altitude/Phone/Plugins":Path.Combine(".work","Phone",staged);
        NativeLibrary.SetDllImportResolver(typeof(PhoneLink).Assembly,(name,assembly,search)=> {
            if(name!="AltitudePhone")return IntPtr.Zero;
            return NativeLibrary.Load(Path.GetFullPath(Path.Combine(bundleRoot,"AltitudePhone.bundle/Contents/MacOS/AltitudePhone")));
        });
        p.SetState("menu",0);p.Open(!touch);
        Until("QR",()=>p.QR && p.SecondsToExpiry>0);
        Require(p.Motion==!touch && !p.Connected && !p.Lost && neutral,"passive invite");
        string series=Environment.GetEnvironmentVariable("SERIES");
        if(!string.IsNullOrEmpty(series)){
            Require(Regex.IsMatch(series,@"^[A-Za-z0-9_-]{1,40}$"),"use a simple SERIES");
            folder=Path.Combine("Evidence","Phone",series+"-bridge-"+(touch?"touch":"motion")+"-synthetic");
            Require(!Directory.Exists(folder),"SERIES exists, choose a new one");
            Directory.CreateDirectory(folder);
            writer=new PadEvidence(new RunEvidence{Folder=folder});
            writer.Begin(p);
        } else p.Capture(true);
        client.StartInfo=new ProcessStartInfo(touch?"node":".work/Phone/feed-check",touch?"Tests/Phone/FeedTouch.cjs":""){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true
        };
        client.Start();
        var stream=client.StandardInput.BaseStream;
        stream.WriteByte((byte)p.QR.width);
        stream.Write(p.QR.pixels);
        stream.Flush();
        Until("client receives QR",()=>p.Connected && !p.QR);
        Test(!p.Calibrated && neutral,"on connection inputs at rest and QR removed");
        if(touch){
            Action(12,"vehicle");
            Test(!p.Calibrated && neutral,"web rally vehicle selection alone never arms input");
        }
        Action(2,"next");
        // The game requires centering before launch; exercise its actual UI order.
        Test(!p.Calibrated && neutral,"menu navigation available before first center");
        Action(8,"calibrate");Action(3,"ok");
        p.SetState("lost",0);
        Action(8,"calibrate");Action(3,"ok");
        Test(p.Calibrated && neutral,"center before continue");
        p.SetState("countdown",0);Pump(100);
        Send("pedal 1 1");
        Until("held gas in countdown",()=>p.Throttle==1);
        p.SetState("play",0);
        Test(p.Throttle==1,"same sport countdown -> play immediately preserves throttle");
        Poll();
        Test(p.Throttle==1,"next poll retains throttle");
        // Keep the original 80ms observation as a separate timing assertion.
        // A slow test driver can leave the pedal down until after the sample.
        // Confirm the browser processed the small motion before testing its deadzone.
        long issued=clock.ElapsedMilliseconds;
        Send("pedal 1 0");Send("grip 0.7 -1");
        if(touch)Send("checkCenter");
        var ack=touch?client.StandardOutput.ReadLineAsync():null;
        long up=-1, dispatched=-1;
        Until("release, move and fresh telemetry",()=>{
            long elapsed=clock.ElapsedMilliseconds-issued;
            if(p.Throttle==0 && up<0)up=elapsed;
            if(dispatched<0 && (ack==null||ack.IsCompleted)) {
                if(touch)Require(ack.Result=="at-center","client deadzone check");
                dispatched=elapsed;
            }
            Require(!p.Lost&&p.Connected,"deadzone stream intact");
            return elapsed>=80 && up>=0 && dispatched>=0 &&
                p.SampleAgeMs>=0 && p.SampleAgeMs+1<elapsed-dispatched;
        });
        Console.WriteLine("Synthetic command to first release = "+up+"ms"+
            (touch?", Chromium gesture acknowledgement = "+dispatched+"ms":"")+
            ". Driver timing, not motion-to-screen.");
        Test(up<=80,"pedal released within original 80ms observation");
        Test(neutral,"small movements inside both deadzones after fresh sample");
        if(touch) {
            Send("grip 0 0");Send("pedal 4 1");
            Until("handbrake independent of both pedals",()=>p.Trick&&p.Brake==0&&p.Throttle==0);
            Action(5,"reset");
            Pump(145);
            Test(neutral&&p.WaitingForCenter,"held handbrake cannot rearm after reset");
            Send("pedal 4 0");
            Until("new released sample",()=>!p.WaitingForCenter&&neutral);
        }
        Send("pedal 1 1");Send("pedal 2 1");Send("grip 16 -14");
        Until("both axes and pedals held",()=>p.Steer>.3 && p.Pitch<-.5 && p.Throttle==1 && p.Brake==1);
        Action(5,"reset");
        Test(neutral,"reset edge instant neutral");
        Pump(160);
        Test(neutral,"held controls stay locked pending release after reset");
        Send("pedal 1 0");Send("pedal 2 0");Pump(65);
        Test(neutral,"releasing pedals alone keeps tilted axes locked");
        Send("grip 0 0");Pump(80);Send("pedal 1 1");Send("grip 23 10");
        Until("new press after reset",()=>p.Throttle==1&&p.Steer>0.42&&p.Pitch>0.3);
        p.SetState("pause",0);
        Test(neutral,"pause immediate neutral");
        Pump(145);
        Console.WriteLine("Pause held grip axes = "+p.Steer+", "+p.Pitch+", "+p.Throttle+", "+p.Brake);
        Test(neutral,"pause holds neutral without releasing the wheel");
        Action(3,"ok");
        p.SetState("play",0);Poll();
        Test(p.WaitingForCenter==!touch,"motion waits through transition zeros, touch releases on pause");
        Pump(155);
        Console.WriteLine("Resume held grip axes = "+p.Steer+", "+p.Pitch+", "+p.Throttle+", "+p.Brake);
        Test(neutral,"resume requires wheel neutral before accepting held grip");
        Send("grip 0 0");Pump(90);
        Test(!p.WaitingForCenter,"fresh neutral unlocks control");
        Send("pedal 1 1");Send("grip 20 12");
        Until("fresh input after resume",()=>p.Steer>.3&&p.Pitch>.25&&p.Throttle==1);
        Test(true,"fresh input after pause accepted");
        if(touch){
            Send("pedal 4 1");
            Until("steer + throttle + handbrake",()=>p.Trick&&p.Steer>.3&&p.Throttle==1);
            p.SetState("pause",0);
            Test(neutral,"pause clears handbrake immediately");
            Send("grip 0 0");Pump(90);
            p.SetState("menu",3);Pump(100);
            Action(8,"calibrate");Action(12,"vehicle");
            Test(p.Calibrated && neutral,"web plane vehicle selection preserves center");
            Action(3,"ok");p.SetState("play",3);Pump(120);
            Send("pedal 4 1");
            Until("roll",()=>p.Trick);
            Test(p.Brake==0&&p.Throttle==0,"roll independent of both pedals");
            Send("grip 0 0");Until("release roll",()=>neutral);
        }
        if(firstPress)EarlyPedal();
        if(streamTest)Continuous();
        p.SetState("menu",5);Pump(80);
        Test(neutral && !p.Calibrated && !p.Lost,"new sport clears held keys and bias");
        Send("grip 0 0");Action(8,"calibrate");Action(3,"ok");
        p.SetState("play",5);Pump(100);
        Send("pedal 1 1");Send("grip 20 10");
        Until("input before suspend",()=>p.Throttle==1&&p.Pitch>0.3);
        long t=clock.ElapsedMilliseconds;
        Send("suspend");
        Until("suspend",()=>p.Lost && !p.Connected && neutral);
        Test(clock.ElapsedMilliseconds-t<500,"injected suspend neutral within 0.5s");
        p.SetState("lost",5);Send("grip 0 0");Send("resume");
        Until("reconnect",()=>p.Connected && p.Lost && !p.Calibrated);
        Pump(120);
        Test(neutral && (writer!=null||flags==5),"reconnection locked and neutral");
        Action(8,"calibrate");Action(3,"ok");
        p.SetState("play",5);Pump(95);
        Send("pedal 1 1");Send("grip 13 5");
        Until("input before silence",()=>p.Throttle==1&&p.Steer>.23);
        t=clock.ElapsedMilliseconds;
        if(!touch){
            p.SetState("pause",5);Pump(85);p.SetState("play",5);
            Test(p.WaitingForCenter,"tilted before sensor silence");
        }
        t=clock.ElapsedMilliseconds;
        Send("sample 0");
        Until("stalled sensor",()=>p.Lost && neutral);
        Test(clock.ElapsedMilliseconds-t<500,"injected stream silence neutral within 0.5s");
        if(writer!=null){
            writer.Drain(p);
            writer.Dispose();writer=null;
            var log=File.ReadLines(Path.Combine(folder,"phone.csv"));
            Require(log.First()==PhoneLink.TraceHeader,"real PadEvidence header");
            bool lockSeen=false;
            foreach(var row in log.Skip(1)){
                var values=row.Split(',').Select(s=>double.Parse(s,CultureInfo.InvariantCulture)).ToArray();
                Require(values.Length==20 && values[0]==++total && values[2]>=lastMs,"record order");
                Require(values[18]==1||values[18]==3||values[18]==5,"trace flags contain connection state only");
                lastMs=values[2];raw+=(int)values[5];lockSeen|=values[18]==5;
            }
            Test(lockSeen,"PadEvidence contains reconnect lock");
        }
        Test(!p.WaitingForCenter,"watchdog replaces centering prompt after sensor stall");
        p.Capture(false);
        Test(total>40 && raw>35 && (touch||raw<total),"accepted telemetry "+total+" frames, "+raw+" distinct samples");
        p.Close();p.Poll();
        Test(!p.Connected && neutral && !p.Motion && !p.QR,"shutdown leaves no QR or input");
    }
    public static int Main(string[] args){
        touch=args.Contains("--touch");
        streamTest=args.Contains("--stream") && !touch;
        firstPress=args.Contains("--early-pedal") && !touch;
        // CSV stores delivered pedals only. Suppressed keys are deliberately
        // absent, so the pre-release scenario is a separate live assertion.
        if(firstPress && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SERIES"))) {
            Console.WriteLine("Run --early-pedal separately without SERIES");
            return 2;
        }
        try { Run(); }
        catch(InvalidOperationException e) { Test(false,e.Message); }
        finally {
            writer?.Dispose();
            p.Close();
            try{client.StandardInput.Close();client.WaitForExit(1600);}catch(InvalidOperationException){}
            client.Dispose();
        }
        Console.WriteLine("failures="+failures);
        return failures>0?2:0;
    }
}
