#!/usr/bin/env python3
"""Isolated iPhone first-run probes. No camera, permissions, pairing, preferences or live server."""
from pathlib import Path
import argparse,hashlib,os,re,subprocess,tempfile
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
WORK=ROOT/'.work/Phone'
ios=Path('Tools/Phone/iOS/AltitudePad')
def require(x,msg):
    if not x:raise ValueError(msg)
def replace(body,old,new):
    require(body.count(old)==1,'fixture no longer matches selected source')
    return body.replace(old,new)
def consent(folder,read):
    app=read(ios/'AltitudePadApp.swift')
    status=read(ios/'MotionSession.swift')
    reader=read(ios/'QRReader.swift')
    stubs=(HERE.parent/'ModelCheck.swift').read_text().split('@main enum ModelCheck')[0]
    stubs=replace(stubs,'struct NativeInvite {}','struct NativeInvite {init?(_ text:String){if text != "approved" {return nil}}}')
    stubs=replace(stubs,'    static func requestAccess(for:MediaKind,completion:@escaping(Bool)->Void) { fatalError("camera access forbidden") }','''    static var pending=[(Bool)->Void]()
    static func requestAccess(for:MediaKind,completion:@escaping(Bool)->Void){pending.append(completion)}
    static func answer(_ allowed:Bool){pending.removeFirst()(allowed)}''')
    stubs=replace(stubs,'    func suspend(){}','    var suspends=0; func suspend(){suspends+=1}')
    stubs=replace(stubs,'    func resume(){}','    var resumes=0; func resume(){resumes+=1}')
    stubs=replace(stubs,'    func start(_ invite:NativeInvite){}','    var starts=0; func start(_ invite:NativeInvite){starts+=1}')
    failure=reader[reader.index('    private func failure('):reader.index('    override func viewDidLayoutSubviews')]
    delegate=reader[reader.index('    func metadataOutput('):reader.rindex('}')]
    status=status[status.index('struct MotionSample'):status.index('/// One main-queue socket')]
    app=app[app.index("private struct GripAdvice"):app.index("@main struct AltitudePadApp")]
    test=replace((HERE/'Consent.swift.in').read_text(),'    // INSERT METADATA HERE',delegate)
    test=replace(test,'    // INSERT REJECTION HERE',failure)
    body=stubs+'\n'+status+'\n'+app+'\n'+test
    require(not any('import '+x in body for x in ('UIKit','AVFoundation','Network','CoreMotion','Security')),'real devices forbidden')
    code=folder/'Consent.swift'
    code.write_text(body)
    return [code]

def native(folder,read):
    inputs=[]
    for path in [Path('Tools/Phone/Shared/LinkTransport.swift'),ios/'MotionSession.swift',ios/'PadViews.swift']:
        file=folder/path.name
        file.write_text(read(path))
        inputs.append(file)
    reader=read(ios/'QRReader.swift')
    app=read(ios/'AltitudePadApp.swift')
    denied=re.search(r'if !ok \{ self\.message = "([^"]+)"',app)[1]
    rejected=next(line.split('failure("')[1].split('"')[0] for line in reader.splitlines() if 'failure("' in line and ('浏览器' in line or '网页' in line))
    source=(HERE.parent/'Preview.swift').read_text()
    view=inputs[-1].read_text().split("struct Welcome: View {")[1].split("// Match the browser")[0]
    launch=source[:source.index('        for xy in ')]
    test=(HERE/'Welcome.swift.in').read_text().replace('CAMERA_MESSAGE',denied).replace('WEB_MESSAGE',rejected)
    test=replace(test,'MOTION_ARG',',motion:isMotion' if re.search(r'var motion\s*:\s*Bool',view) else '')
    file=folder/'Preview.swift'
    file.write_text(launch+test)
    return inputs+[file]

def web(folder,read):
    src=read('Tools/Phone/Web/Controller.html')
    stub=(HERE/'Inert.js').read_text()
    policy="""<meta http-equiv="Content-Security-Policy" content="default-src 'none'; connect-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'">"""
    src=replace(src,'<script>','<script>'+stub)
    src=replace(src,'<head>','<head>'+policy)
    src=replace(src,'const secret=location.hash.slice(1);',"""const secret=window.testSituation==='empty'?'':Array.from(crypto.getRandomValues(new Uint8Array(32)),x=>x.toString(16).padStart(2,'0')).join('');""")
    src=src.replace('__PAD_LENGTH__','11').replace('__PAD_ROUTE__','1')
    require('__PAD_SOCKET__' in src and 'window,"WebSocket"' in src,'missing inert harness')
    (folder/'Mock.html').write_text(src)
    return [HERE/'DeniedWeb.swift']

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('test',choices=['consent','native','web'])
    opt=ap.add_mutually_exclusive_group()
    opt.add_argument('--stage',help='simple isolated source folder under .work/Phone')
    opt.add_argument('--revision',help='fixed Git source tree')
    ap.add_argument('--series',help='fresh prefix for simulated screens only')
    opts=ap.parse_args()
    base=ROOT
    if opts.stage:
        require(re.fullmatch('[a-zA-Z0-9_-]{1,42}',opts.stage),'invalid stage')
        base=WORK/opts.stage
        require(base.resolve(strict=True)==base,'redirected stage')
    if opts.revision:require(re.fullmatch('[0-9a-f]{7,40}',opts.revision),'invalid Git revision')
    if opts.test!='consent':
        require(opts.series and re.fullmatch('[a-zA-Z0-9_-]{1,24}',opts.series),'new image prefix required')
        require(not any((ROOT/'Evidence/Phone').glob(opts.series+'-*.png')),'use an unused series')
    def read(name):
        if opts.revision:payload=subprocess.check_output(['git','show',opts.revision+':'+str(name)],cwd=ROOT)
        else:
            f=base/name
            require(f.resolve(strict=True)==f,'redirected source')
            payload=f.read_bytes()
        print(name,hashlib.sha256(payload).hexdigest(),flush=True)
        return payload.decode()
    with tempfile.TemporaryDirectory(dir=WORK) as temp:
        folder=Path(temp)
        exe=folder/'probe'
        files=globals()[opts.test](folder,read)
        subprocess.run(['swiftc','-swift-version','5','-parse-as-library','-whole-module-optimization',*files,'-o',exe],cwd=folder,check=True)
        env=dict(os.environ,SERIES=opts.series or '')
        res=subprocess.run(([exe,folder/'Mock.html'] if opts.test=='web' else [exe]),env=env,cwd=ROOT,timeout=25)
        raise SystemExit(res.returncode)
if __name__=='__main__':main()
