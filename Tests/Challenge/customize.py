"""Apply reviewed source edits only to the local .work/Challenge copy."""
from pathlib import Path
import difflib,subprocess
def edit(s,old,new):
    if s.count(old)!=1:raise ValueError('ambiguous target '+old)
    return s.replace(old,new)

def bike(code,long_,stopping=7.1):
    at='trail.Decision(S)' if long_ else 'Choice'
    code=edit(code,'        float x,sideSpeed,','''        public bool Yielding {get;private set;}
        float ready,front;
        float x,sideSpeed,''')
    code=edit(code,'            Turn=Pump=brake=','            Yielding=false;ready=front=0;Turn=Pump=brake=')
    code=edit(code,'            float previous=compress;', '            Yielding=false;\n            float previous=compress;')
    start=code.index('                if(Speed<.2f)')
    insert='''                // The trail divides at a stream. If the front wheel still points
                // down the middle, feather the brakes before the unrideable gap.
                // Steering, an established line or lateral motion releases them.
                float approach=DECISION-S;
                if(approach>0&&approach<46){
                    // The front wheel keeps its pointing direction when
                    // stationary. Trail self-centring returns once rolling.
                    if(v<3&&Abs(turn)>.105f&&Abs(Turn)>.095f&&turn*Turn>0)front=Sign(Turn);
                    if(v>3.6f||brake>.76f&&Abs(turn)<.12f)front=0;
                    ready=v<3?Abs(front):Max(Abs(front),Max(Mix(Abs(Turn),.045f,.105f),ready-dt*.8f));
                    float projected=Abs(x+.43f*sideSpeed+.64f*Turn);
                    float caution=(1-Mix(projected,.31f,.55f))*(1-Mix(ready,.10f,.32f));
                    float allowance=Sqrt(2*LIMITf*Max(0,approach-.91f));
                    if(caution>0&&Speed>allowance){
                        Yielding=true;
                        Speed=Max(allowance,Speed-dt*9.4f*caution);
                    }
                }else ready=front=0;
'''.replace('DECISION',at).replace('LIMIT',str(stopping))
    code=code[:start]+insert+code[start:]
    centre='.5f*(trail.DirtLine(station)+trail.WoodLine(station))' if long_ else '.5f*(Loose(station)+Planks(station))'
    code=edit(code,'        public bool Yielding {get;private set;}','''        public bool Yielding {get;private set;}
        public bool RightAtFork=>FrontToRight(Offset,DECISION);
        bool FrontToRight(float physical,float station)
        {
            // The front axle leads by 62 cm. Avoid extrapolating a quarter
            // second through a reversal, which can swap an intended branch.
            float wheel=physical+.62f*sideSpeed/Max(4,Speed)+.15f*Turn;
            float split=CENTRE;
            return Speed<3.9f&&front!=0?front>0:wheel>split;
        }'''.replace('DECISION',at).replace('CENTRE',centre))
    return edit(code,'Wood=physical+.26f*sideSpeed>.14f;', 'Wood=FrontToRight(physical,'+('decision' if long_ else 'Choice')+');')

def air(code,cap=.14):
    code=edit(code,'            Craft.Reset(p,new Vector3(0,0,Next==0?46:43));','''            // A restart after the third checkpoint must face open air, not
            // the east buttress. This changes the departure pose only.
            var departure=new Vector3(0,0,Next==0?46:43);
            if(Next==3){
                p.y=Gates[2].Centre.y+3;
                var lane=Gates[3].Centre-p;lane.y=0;
                departure=lane.normalized*43;
            }
            Craft.Reset(p,departure);''')
    return edit(code,'            float tilt=Lerp(pitch,Min(.78f,bump),assist);','''            // Support a gradual climb over water; the steeper waterfall
            // climb needs the elevator. Manual commands retain priority.
            float authority=Lerp(.78f,CAPf,SmoothStep(0,1,InverseLerp(92,191,c.Position.z))
                            *(1-SmoothStep(0,1,InverseLerp(416,525,c.Position.z))));
            float tilt=Lerp(pitch,Min(authority,bump),assist);'''.replace('CAP',str(cap)))

def candidates(work,out,args):
    cap=next((float(a[4:]) for a in args if a.startswith("cap=")),.14)
    for file in ['BikeMotion.cs','ShortBikeMotion.cs','AirTrack.cs']:
        p=work/file
        a=p.read_text()
        if file=='AirTrack.cs':b=air(a,cap)
        else:b=bike(a,file=='BikeMotion.cs')
        p.write_text(b)
    if 'timed' in args:
        p=work/"AirTrack.cs"
        p.write_text(precision(p.read_text()))
        p=work/'FlightChecks.cs'
        s=p.read_text().replace('static float Precision(int n)=>21;','static float Precision(int n)=>AirTrack.PrecisionHeight(n);')
        p.write_text(s)

def downhill(code):
    code=edit(code,'bool right=cycle.Offset+.26f*cycle.SideSpeed>.14f;','bool right=cycle.RightAtFork;')
    code=edit(code,'前方分道    左边土坡，右边木道','转动车把选路    左土坡    右木道')
    return edit(code,'        public override string Hint\n        {\n            get{','''        public override string Hint
        {
            get{
                if(cycle.Yielding)return cycle.Speed<.5f?"轻转车把起步    ← 左线    右线 →":"分岔减速    向左或向右选路";''')

def scout(code):
    code=edit(code,'松杆平飞    靠近河心可辅助爬升','沿河平飞    过桥后抬头爬升')
    return edit(code,'                if(z>49&&z<178)return "三叠瀑    拉升";','''                if(z>49&&z<207&&Plane.Position.y<79)return "三叠瀑    抬头爬升";
                if(route.Next==3&&z<413){
                    if(Plane.Position.x> -3)return Plane.Position.y<96?"向左进入河谷    继续爬升":"沿河向左转弯";
                    if(Plane.Position.y<96)return "抬头爬升    飞过瀑布";
                }''')

def precision(code):
    return edit(code,'        public const float StartZ=', '''        public static float PrecisionHeight(int gate)=>gate==0?9:gate==1?8:gate<8?13:21;
        public const float StartZ=''')

def timed(code):
    code=edit(code,'        public override Vector3 Beacon=>route.Target.Centre;', '''        public override float HalfHeight=>Timed?AirTrack.PrecisionHeight(route.Next):base.HalfHeight;
        public override Vector3 Beacon=>route.Target.Centre;''')
    code=edit(code,'                var pass=route.Advance(before);','                float half=HalfHeight;\n                var pass=route.Advance(before);')
    return edit(code,'err<=HalfHeight;','err<=half;')

where=Path(__file__).resolve().parent
root=where.parents[1]
seed=root/'Evidence/Challenge/seed'
def baseline():
    # Preserve a clean local copy from the last version before both edits.
    revision='5ca054c3bb05f2dcea064f3666a45a0b2e847fb1'
    seed.mkdir(parents=True,exist_ok=True)
    for name in ['AirTrack','Scout','BikeMotion','BikePilot','Downhill']:
        p=seed/(name+'.cs')
        data=subprocess.check_output(['git','show',revision+':Assets/Altitude/Motion/'+p.name],cwd=root)
        if not p.exists():p.write_bytes(data)
        if p.read_bytes()!=data:raise ValueError('existing baseline differs '+str(p))
    return seed
west=root/'Tests/WestRide/Integration'
def bundles():
    for variant,base in (('BikeWest',west),('BikeShort',seed)):
        yield variant,[(base/'BikeMotion.cs',lambda s:bike(s,variant=='BikeWest')),(base/'Downhill.cs',downhill)]
    yield 'Air',[(seed/'AirTrack.cs',air),(seed/'Scout.cs',scout)]
    yield 'Precision',[(seed/'AirTrack.cs',precision),(seed/'Scout.cs',timed)]

def publish():
    for name,items in bundles():
        patch=''
        for original,f in items:
            a=original.read_text();b=f(a)
            address='Assets/Altitude/Motion/'+original.name
            patch+=''.join(difflib.unified_diff(a.splitlines(True),b.splitlines(True),'a/'+address,'b/'+address))
        (where/'Integration'/(name+'.patch')).write_text(patch)
        print(name,len(patch.splitlines()),'lines')

def verify(work,src,run,flags,unity,args):
    import subprocess,shutil
    stub=where/'Bindings/Stubs.cs'
    managed=['-r:'+str(unity.with_name('UnityEngine.'+n+'Module.dll')) for n in ('Audio','Physics')]
    motion=src/'Motion'
    components=[motion/(a+'.cs') for a in 'RiderRig Discipline AeroSport FieldAudio'.split()]
    common=[work/(a+'.cs') for a in 'AirPilot ValleyFlight CourseLine WestSlope HeadwaterLine HeadwaterPilot HeadwaterTrack'.split()]
    for name,base in [('BikeShort',seed),('BikeWest',west)]:
        folder=work/name
        target=folder/'Assets/Altitude/Motion'
        target.mkdir(parents=True)
        for f in ['BikeMotion.cs','Downhill.cs','BikePilot.cs']:shutil.copyfile(base/f,target/f)
        for f in ['AirTrack.cs','Scout.cs']:shutil.copyfile(seed/f,target/f)
        for patch in [name,'Air']+(['Precision'] if 'timed' in args else []):
            subprocess.run(['/usr/bin/patch','-p1','-f','-s','-i',where/'Integration'/(patch+'.patch')],cwd=folder,check=True)
        for f in ['BikeMotion.cs','AirTrack.cs']:
            expected=(work/f).read_text()
            if f=='BikeMotion.cs' and name=='BikeShort':
                expected=(work/'ShortBikeMotion.cs').read_text().replace('ShortBikeMotion','BikeMotion')
            if (target/f).read_text()!=expected:raise ValueError("patch mismatch "+f)
        files=[stub,*components,*common,src/'Adapted/SurfaceServo.cs',*target.glob('*.cs')]
        if name=='BikeWest':files.append(work/'WestRide.cs')
        run([*flags,*managed,'-langversion:9','-target:library','-out:'+name+'.dll',*files],'bind-'+name+'.log')
        print(name+' short or extended, patched sources checked and bound.')

if __name__=='__main__':baseline();publish()
