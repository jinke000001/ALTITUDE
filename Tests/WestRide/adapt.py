from pathlib import Path
import subprocess
p=Path(__file__).resolve().parent
revision='5ca054c3bb05f2dcea064f3666a45a0b2e847fb1'
def baseline(name):
    return subprocess.check_output(['git','show',revision+':Assets/Altitude/'+name],cwd=p.parents[1],text=True)
def write(name,s):(p/'Integration'/name).write_text(s)
def sub(s,replacements):
    for a,b in replacements:
        if a not in s:raise ValueError(a)
        s=s.replace(a,b)
    return s
name='BikeMotion.cs'
s=baseline('Motion/'+name)
s=sub(s,[('readonly WestSlope trail;','readonly WestRide trail;\n        internal WestRide Route=>trail;'),
('public BikeMotion(WestSlope trail){','public BikeMotion(WestSlope trail):this(new WestRide(trail,false)){}\n        public BikeMotion(WestRide trail){'),
('Raised(S)','trail.Board(S)'),('Planks(s)','trail.WoodLine(s)'),('Loose(s)','trail.DirtLine(s)'),('Loose(S)','trail.DirtLine(S)'),
('Rollers(','trail.Rolls('),('if(S<Choice)','if(S<trail.Decision(S))'),('float lip=ToLip(S);','float lip=trail.ToLip(S);'),
('Window(S,181,190,204,214)','Window(trail.Ramp(S),-18,-9,5,15)'),
('TrailHalf(S)','trail.Half(S)'),('Fork(S)','trail.Rough(S)'),
('if(prev<Choice&&S>=Choice)','''float decision=trail.Decision(prev);
            if(trail.OnLoop(prev)&&decision!=trail.Decision(S))Wood=false;
            if(prev<decision&&S>=decision)'''),
('float assist=onBoard?1.0f:.72f;', 'float assist=onBoard?1.0f:trail.OnLoop(S)?.47f:.72f;'),
('if(!onBoard)rolling+=.028f*locked;','''if(!onBoard)rolling+=.028f*locked;
                if(trail.OnLoop(S)&&!onBoard){
                    float demand=Mix(Abs(corner),1.22f,4.5f);
                    float outside=Max(0,-Sign(corner)*x);
                    rolling+=demand*Mix(outside,.14f,1.02f)*.52f;
                    if(Wood)rolling-=trail.Rough(S)*.4f;
                }'''),
('float pedal=1.24f*(1-Mix(v,1.3f,6.5f))*(1-brake);','''float pedal=1.24f*(1-Mix(v,1.3f,6.5f))*(1-brake);
                if(trail.OnLoop(S))pedal=Max(pedal,Min(3.45f,5.6f/Max(1.60f,v))*(1-Mix(v,9,12))*(1-brake)*(1-.29f*locked*Mix(v,2,5)));''')])
s=s.replace("trail.Line.Grade(s,1.72f)+(trail.Rolls(s+1f)-trail.Rolls(s-1f))*.5f;","trail.GradeAt(s);")
write(name,s)
name='BikePilot.cs'
s=baseline('Motion/'+name)
s=sub(s,[('WestSlope path','WestRide path'),('s>=178&&s<BikeMotion.Choice','path.Ramp(s)>=-21&&path.Ramp(s)<0'),
('Window(s,179,192,201,204)','Window(path.Ramp(s),-20,-7,2,5)'),('s>=BikeMotion.Choice&&s<293','path.Ramp(s)>=0&&path.Ramp(s)<94'),
('BikeMotion.ToLip(s)','path.ToLip(s)')])
s=s.replace("        public static void Read(BikeMotion bike,WestRide", """        public static void Read(BikeMotion bike,WestSlope path,bool boards,out float turn,out float press,out float brake,out float pitch,bool keys=false)
            =>Read(bike,bike.Route,boards,out turn,out press,out brake,out pitch,keys);
        public static void Read(BikeMotion bike,WestRide""")
write(name,s)
name='Downhill.cs'
s=baseline('Motion/'+name)
s=sub(s,[('readonly WestSlope path;','readonly WestRide path;\n        public float Length=>path.Length;\n        public bool Extended=>path.Extended;'),
('bool tour):base','bool tour,bool extended=false):base'),('path=w.land.West;','path=new WestRide(w.land.West,extended&&!tour);'),
('Distance>=140&&Distance<BikeMotion.Choice','path.Ramp(Distance)>=-59&&path.Ramp(Distance)<0'),
('if(Distance<164)return "前方分道    左边土坡，右边木道";','''if(Extended&&path.Decision(Distance)==WestRide.Slab)return "左侧松土    右侧石板";
                    if(path.Ramp(Distance)<-35)return "前方分道    左边土坡，右边木道";'''),
('BikeMotion.ToLip(','path.ToLip('),('Planks(','path.WoodLine('),('Loose(','path.DirtLine('),
('if(last<BikeMotion.Choice&&Distance>=BikeMotion.Choice){','''float decision=path.Decision(last);
                if(last<decision&&Distance>=decision){'''),
('Notice=cycle.Wood?"木道    守住中线":"土坡    顺弯加速";','''Notice=cycle.Wood?(decision==WestRide.Slab?"石板    放松转向":"木道    守住中线"):"土坡    顺弯加速";'''),
('Sector=Distance>=592?2:Distance>=307?1:0;','Sector=Extended?(Distance>=2410?2:Distance>=1284?1:0):(Distance>=592?2:Distance>=307?1:0);'),
('=>n==1?"溪谷分道":"松针弯";','=>Extended?(n==1?"雪溪弯":"西坡谷底"):(n==1?"溪谷分道":"松针弯");'),
('Raised(','path.Board('),('OnWood(','path.OnPlank('),
('float wake=Window(Distance,194,224,278,298);','float wake=path.Decision(Distance)==WestRide.Slab?0:Window(path.Ramp(Distance),-5,25,79,99);'),
('Window(Distance,154,179,204,220)','Window(path.Ramp(Distance),-45,-20,5,21)')])
s=sub(s,[('readonly bool timber,digital;', 'readonly bool timber,digital;\n        readonly string sequence;'),
('timber=RunEvidence.Arg("-altBranch","wood")=="wood";','''sequence=RunEvidence.Arg("-altBranch","wood");
            timber=sequence=="wood";'''),
('BikePilot.Read(cycle,path,timber,','''bool high=timber;
                if(Extended&&sequence.Length==3){
                    float marker=path.Decision(cycle.S);
                    int leg=marker==WestRide.Slab?0:marker==WestRide.Creek?1:2;
                    high=sequence[leg]=='R'||sequence[leg]=='r';
                }
                BikePilot.Read(cycle,path,high,''')])
write(name,s)
# Only produce a reviewable diff. Never edit the shared Unity project.
import difflib
original=baseline('World/NeedleTrail.cs')
patch=sub(original,[('            p.y+=Mix(edge,-.85f,2.62f)*','''            float strength=s<114&&WestCut.Clear(p.x,p.z,8)?Mix(Mathf.Abs(x),3.1f,5.4f):1;
            p.y+=strength*Mix(edge,-.85f,2.62f)*'''),('            return BedY(s,x,p);','''            float y=BedY(s,x,p);
            return s<=114&&Mathf.Abs(x)>=2.8f?WestCut.Open(s,x,p,y,land.Height(p.x,p.z)):y;'''),
('''                    if(R(0,1)>.42f||Mathf.Abs(x)<6.8f)trees.Near(p,size,(int)R(10,80000),gold);
                    else trees.Tree(p,size,gold?1:0,R(.01f,3.1f),R(.79f,1),3);''','''                    bool clear=s<114&&WestCut.Clear(p.x,p.z,10);
                    if(R(0,1)>.42f||Mathf.Abs(x)<6.8f){
                        int seed=(int)R(10,80000);
                        if(!clear)trees.Near(p,size,seed,gold);
                    }else{
                        float angle=R(.01f,3.1f),tone=R(.79f,1);
                        if(!clear)trees.Tree(p,size,gold?1:0,angle,tone,3);
                    }'''),
('var rocks=new Geometry();var flecks=new Geometry();','var rocks=new Geometry();var flecks=new Geometry();Geometry offPath=null;'),
('                    t.Block(rocks,p,new Vector3(r*1.11f','''                    var visible=s<114&&WestCut.Clear(p.x,p.z,8)?(offPath??=new Geometry()):rocks;
                    t.Block(visible,p,new Vector3(r*1.11f'''),
('trees.Underbrush(p,size,R(.1f,6.28f),plant,tone);','''float turn=R(.1f,6.28f);
                    if(!(s<114&&WestCut.Clear(p.x,p.z,7)))trees.Underbrush(p,size,turn,plant,tone);'''),
('                    flecks.Quad(p-a,p+b,p+a,p-b,c);','                    if(!(s<114&&WestCut.Clear(p.x,p.z,7)))flecks.Quad(p-a,p+b,p+a,p-b,c);')])
write("NeedleTrail.patch",''.join(difflib.unified_diff(original.splitlines(True),patch.splitlines(True),'a/Assets/Altitude/World/NeedleTrail.cs','b/Assets/Altitude/World/NeedleTrail.cs')))
