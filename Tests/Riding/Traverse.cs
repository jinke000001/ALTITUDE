using System;
using System.IO;
using Altitude;
using static System.MathF;

var path = new WestSlope();
const float dt=1f/120f;
int failures=0;
foreach(var mode in new[]{"gravity","hold","pump","deck","earth","keys","keys-dirt","jump-pull","jump-dive","lean","pulse","rescue","brake","mash"}){
    var bike=new BikeMotion(path);
    var board=mode!="earth"&&mode!="keys-dirt";
    var keys=mode.StartsWith("keys");
    bool forked=false, deck=false, lift=false, reset=false;
    int tick=0,hit=0,clean=0,jump=0;
    float height=0,velocity=0,edge=0,stop=10,turn=0,push=0,brake=0,pitch=0,upper=0,lower=60;
    using var file=new StreamWriter(Path.Combine(args[0],mode+".csv"));
    file.WriteLine("t,s,v,x,relative,vx,lean,steer,push,brake,pitch,air,h,phi,jump,impact,wood");
    while(bike.S<path.Length&&tick<21600){
        if(!keys||tick%12==0)BikePilot.Read(bike,path,board,out turn,out push,out brake,out pitch,keys);
        switch(mode){
            case "gravity":push=brake=turn=0;break;
            case "pump":turn=0;break;
            case "hold":push=1;turn=0;break;
            case "mash":push=(tick/52)%2;turn=0;break;
            case "jump-pull":pitch=1;break;
            case "jump-dive":pitch=-1;break;
            case "lean":turn=1;break;
            case "pulse":turn=bike.S>181&&bike.S<202?1:0;break;
            case "brake":if(tick>=600&&tick<1020)brake=1;break;
            case "rescue":if(!reset&&bike.S>237){bike.Reset(true);reset=true;continue;}break;
        }
        float prev=bike.S;
        bike.Step(dt,turn,push,brake,pitch,keys);
        if(mode=="brake"&&tick==1000)stop=bike.Speed;
        if(bike.S>222&&bike.S<273){
            forked=true;deck=bike.Wood;
            if(bike.DeckNow)edge=Max(edge,Abs(bike.Offset-bike.Side(bike.S)));
            if(!bike.DeckNow&&Abs(bike.Offset-WestSlope.Planks(bike.S))<1.5f)throw new Exception("Crossed routes");
        }
        if(bike.LastJump>.6f){jump++;if(bike.Clean)clean++;}
        if(bike.Impact>.04f)hit++;
        velocity=Max(velocity,bike.Speed);height=Max(height,bike.Height);
        lift|=bike.Released;
        upper=Max(upper,bike.Offset);lower=Min(lower,bike.Offset);
        if(!float.IsFinite(bike.Speed+bike.S+bike.Offset+bike.Lean+bike.Height)||bike.S<prev)throw new Exception("Invalid step");
        if(tick%12==0||bike.Impact>0||bike.LastJump>0||bike.Released)
            file.WriteLine($"{tick*dt:F3},{bike.S:F3},{bike.Speed:F3},{bike.Offset:F3},{bike.Offset-bike.Side(bike.S):F4},{bike.SideSpeed:F4},{bike.Lean:F1},{turn:F3},{push},{brake},{pitch},{bike.Air:F3},{bike.Height:F4},{bike.Angle:F1},{bike.LastJump:F2},{bike.Impact:F2},{bike.DeckNow}");
        tick++;
    }
    bool pass=forked&&bike.S>=path.Length&&height<5&&edge<1.4f;
    if(mode is "deck" or "earth" or "keys" or "keys-dirt" or "rescue")pass&=deck==board&&lift&&clean>0&&hit==0;
    if(mode=="brake")pass&=stop==0;
    if(mode=="lean")pass&=hit>0;
    if(mode=="gravity")pass&=!deck;
    if(mode=="pulse")pass&=deck;
    Console.WriteLine($"{mode,-10} s={bike.S:F1} t={tick*dt:F2} v={velocity*3.6f:F1} wood={deck,-5} hit={hit} x={lower:F2}..{upper:F2} dy={height:F2} clean={clean}/{jump} max={bike.Longest:F1} edge={edge:F2} {(pass?"ok":"FAIL")}");
    if(!pass)failures++;
}
return failures>0?1:0;
