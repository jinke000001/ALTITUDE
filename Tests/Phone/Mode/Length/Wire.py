"""Test the integrated or fixed length bridge using synthetic input on one Mac."""
import argparse,subprocess,tempfile,sys,hashlib,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[4]
SRC=ROOT/'Tests/Phone'
MODE=SRC/'Mode'
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(SRC/'Offline'))
from package_hook import dotnet,require,source,verify,NATIVE,attach
BUNDLE='Assets/Altitude/Phone/Plugins/AltitudePhone.bundle'
MANAGED='Assets/Altitude/Phone/PhoneLink.cs'
CLIENT='Tools/Phone/iOS/AltitudePad/MotionSession.swift'
V05='e2db9db'
V05APP=ROOT/'Builds/0.1.34/ALTITUDE.app'
PREV='27842d6'
OLD=ROOT/'Builds/0.1.31/ALTITUDE.app'
VARIANTS=('both','prior-host','prior-bridge','prior-client','unknown-version','four-host','four-client','four-bridge')

def prepare(tmp,case,app,revision,hashes,delayed,route,confirmed,mask):
    # No edits in Builds. Only verified original files or short-lived copies.
    def read(name):return source(name,revision)
    sdk,env=dotnet(ROOT/'.work/Phone')
    scratch=tmp/'.work/Phone'
    scratch.mkdir(parents=True)
    target=ROOT/BUNDLE
    if app:target=app/'Contents/PlugIns/AltitudePhone.bundle'
    if case=='prior-host':target=OLD/'Contents/PlugIns/AltitudePhone.bundle'
    if case=='four-host':target=V05APP/'Contents/PlugIns/AltitudePhone.bundle'
    require(target.resolve()==target,'symlinked plugin')
    subprocess.run(['codesign','--verify','--strict',target],check=True)
    print(case,'bundle',hashlib.sha256((target/'Contents/MacOS/AltitudePhone').read_bytes()).hexdigest(),flush=True)
    stub=tmp/BUNDLE
    stub.parent.mkdir(parents=True)
    stub.symlink_to(target,target_is_directory=True)
    helper=(SRC/'FeedCheck.swift').read_text()
    client=(source(CLIENT,PREV) if case=='prior-client' else source(CLIENT,V05) if case=='four-client' else read(CLIENT)).decode()
    if case=='unknown-version':
        require(client.count('("X-Altitude-Input","2")')==1,'header')
        client=client.replace('("X-Altitude-Input","2")','("X-Altitude-Input","3")')
    cap='pad.display.offersLength' if case!='prior-client' else 'false'
    if case=='prior-client':require('offersLength' not in client,'old source unexpectedly supports length')
    helper=helper.replace('        switch f[0] {','''        switch f[0] {
        case "routes":print('''+cap+''' ? "available":"hidden");fflush(stdout)
        case "switch":print(pad.switchInput() ? "requested":"disabled");fflush(stdout)
        case "stick":pad.steer(Double(f[1])!,Double(f[2])!)''')
    if confirmed:
        require("var reportedRoute" in client,"route feedback requires a 09 client")
        helper=helper.replace('        switch f[0] {',r'''        switch f[0] {
        case "selected":print("\(pad.display.screen)-\(pad.display.sport)-\(pad.display.reportedRoute)");fflush(stdout)''')
    (tmp/'Feed.swift').write_text(helper)
    (tmp/'MotionSession.swift').write_text(client)
    base=(SRC/'BridgeCheck.cs').read_text().split('    // A fresh pedal press',1)[0]
    handoff=(MODE/'Handoff.cs.in').read_text()
    flow=(HERE/('Delayed.cs.in' if delayed else 'Wire.cs.in')).read_text()
    if confirmed:
        flow=(HERE/'Details09.cs.in').read_text().replace('MASK',str(mask))
        if confirmed=='report':
            require(b'bool full)' in read(MANAGED),'09 managed bridge required')
            before='p.SetState("menu",3);p.Open(true);'
            require(handoff.count(before)==1,'launch fixture changed')
            handoff=handoff.replace(before,'p.SetState("menu",3,true);p.Open(true);')
            flow=flow.replace('REPORT','true').replace('FULLARG','full')
        else:
            flow=flow.replace('REPORT','false').replace(',FULLARG','')
    body=handoff[:handoff.index('        if(mode=="legacy-client"')]+flow+'    }\n'+handoff[handoff.index('    public static int Main'):]
    has_wing = case!='four-bridge' and b'RouteMask <= 31' in read(MANAGED)
    limit=31 if has_wing else 15
    limit_case=15 if case in ('four-host','four-client','four-bridge') else 31 if case=='both' else 0
    body=body.replace('EXPECT_LIMIT',str(limit)).replace('EXPECT_PEER',str(limit_case))
    if delayed:
        # Drive the menu selection. An unintended change here would
        # correctly clear calibration and invalidate the launch test.
        require(body.count('p.SetState("play",3)')==1,'drive fixture changed')
        body=body.replace('p.SetState("play",3)',f'p.SetState("play",{route})')
        body=body.replace('p.SetState("menu",0)',f'p.SetState("menu",{route})')
    if case!='prior-bridge':
        body=body.replace('p.Open(true);','p.RouteMask=seconds;p.Open(true);')
    fixed=bool(app and case not in ('prior-bridge','four-bridge'))
    if fixed:
        base=base[:base.index('namespace UnityEngine')]+base[base.index('\nclass Check'):]
        body=body.replace('        NativeLibrary.SetDllImportResolver', '        Console.WriteLine("Runtime provider "+typeof(PhoneLink).Assembly.GetName().Name);\n        NativeLibrary.SetDllImportResolver')
    (tmp/'Bridge.cs').write_text(base+body)
    if not fixed:(tmp/'PhoneLink.cs').write_bytes(source(MANAGED,PREV) if case=='prior-bridge' else source(MANAGED,V05) if case=='four-bridge' else read(MANAGED))
    (tmp/'PadEvidence.cs').write_bytes(read('Assets/Altitude/Core/PadEvidence.cs'))
    (tmp/'LinkTransport.swift').write_bytes(read('Tools/Phone/Shared/LinkTransport.swift'))
    (tmp/'Length.csproj').write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost>
<NoWarn>CS0169;CS0649;CS0219</NoWarn><RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
</PropertyGroup></Project>""")
    if fixed:attach(tmp,app,SRC/'Offline',hashes)
    for f in sorted(tmp.glob('*.*')):
        if f.is_file():print(case,f.name,hashlib.sha256(f.read_bytes()).hexdigest())
    subprocess.run(['swiftc','-swift-version','5','-O','-whole-module-optimization','-o',scratch/'feed-check',tmp/'LinkTransport.swift','MotionSession.swift','Feed.swift'],cwd=tmp,check=True)
    subprocess.run([sdk,'build','-c','Release','--verbosity','quiet'],cwd=tmp,env=env,check=True)
    return [sdk,tmp/'bin/Release/net10.0/Length.dll',case,'0'],env

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--app',type=Path,help='use the actual managed and native bridge from a fixed build')
    parser.add_argument('--revision',help='matching revision for the Swift and C# test-side sources')
    parser.add_argument('--same-host',help='new synthetic evidence label, enables ephemeral local connection')
    parser.add_argument('--mask',type=int,default=15)
    parser.add_argument('--case',choices=(*VARIANTS,'matrix'),default='both')
    parser.add_argument('--confirmed',choices=('report','legacy-call'),help='09 selected route and fallback when using two-argument SetState')
    parser.add_argument('--delayed',action='store_true',help='simulate delayed menu polling and a fast second tap')
    parser.add_argument('--delay-route',type=int,choices=range(5),default=0,help='selected sport for the delayed case')
    args=parser.parse_args()
    require(not args.confirmed or (args.case=='both' and not args.delayed and 0<=args.mask<=31),
            '09 report needs the matching pair, no delay and mask 0 to 31')
    require(args.delayed or args.delay_route==0,'select --delayed when specifying the delayed sport')
    require(not args.delayed or (args.case=='both' and 0<args.mask<=31 and args.mask & (1 << args.delay_route)),
            'delayed checks require a matching pair and an enabled sport')
    require(bool(args.app)==bool(args.revision),'choose both --app and --revision or neither')
    require(0<=args.mask<=32,'integer mask in 0..32. Use 16,31,32 to probe legacy behavior.')
    app=args.app.resolve(strict=True) if args.app else None
    hashes=verify(app,args.revision) if app else {}
    if app:require(source(BUNDLE+'/Contents/MacOS/AltitudePhone',args.revision)==(app/NATIVE).read_bytes(),'plug-in revision mismatch')
    (ROOT/'.work/Phone').mkdir(parents=True,exist_ok=True)
    if args.same_host:
        require(re.fullmatch('[a-zA-Z0-9_-]{1,24}',args.same_host),'simple label')
        dest=ROOT/('Evidence/Phone/'+args.same_host+'-length-synthetic')
        dest.mkdir()
    failures=[]
    for case in VARIANTS if args.case=='matrix' else [args.case]:
        if case=='four-host':
            require(verify(V05APP,V05)[NATIVE]=='eed60abc17c20991b3f8805bb39d25e7122e50de7881f850ff6daf84e01c1e32','unexpected four-route version')
        if case=='prior-host':
            require(verify(OLD,PREV)[NATIVE]=='8dee11f7bd2f4e369d438802bc177f5642d5de189caa640769ed099c81356d16','unexpected prior version')
        with tempfile.TemporaryDirectory(dir=ROOT/'.work/Phone') as d:
            tmp=Path(d)
            cmd,env=prepare(tmp,case,app,args.revision,hashes,args.delayed,args.delay_route,args.confirmed,args.mask)
            cmd[-1]=str(args.mask)
            if not args.same_host:
                print('Prepared. No pairing requested.')
                continue
            folder=dest/case
            folder.mkdir()
            with (folder/'run.log').open('x') as log:
                result=subprocess.run([*cmd,str(folder)],cwd=tmp,env=env,stdout=log,stderr=subprocess.DEVNULL,timeout=75)
            print(case,'PASS' if result.returncode==0 else 'FAIL',flush=True)
            if result.returncode:failures.append(case)
    require(not failures,'Failed variants: '+str(failures))
if __name__=='__main__':main()
