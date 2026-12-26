"""Encode consecutive Player readbacks for motion review during a display lock.
Only 1920 x 1080 offscreen captures from an automatic route are accepted.
These are cuts at simulation time, silent and without HUD or timing evidence.
"""
from pathlib import Path
import csv,sys,re,subprocess,json
root=Path(__file__).resolve().parents[2]
def encode(folder,rate):
    if rate not in (24,30,60):raise ValueError('Unsupported sampling rate')
    f=next((root/'.work/Review/vendor/imageio_ffmpeg/binaries').glob('ffmpeg-macos-*'))
    job=folder.resolve()
    if not job.is_relative_to(root/'Evidence'):raise ValueError('Expected local review folder')
    with (job/'events.tsv').open() as h:
        logs=list(csv.DictReader(h,delimiter='\t'))
    def events(k):return [r for r in logs if r['type']==k]
    shots=events('shot')
    if not shots or not events('offscreen') or not events('finish') or events('captureFailed'):
        raise ValueError('Missing or incomplete offscreen review')
    if events('replay-check') and any('same=True' not in r['value'] for r in events('replay-check')):
        raise ValueError('Divergent replay')
    if events('readbackTarget') and len(events('readbackTarget'))!=len(shots):
        raise ValueError('Missing readback')
    source=['ffconcat version 1.0']
    groups=[]
    for i,shot in enumerate(shots):
        filename=shot['value'].split()[0]
        pattern=r'r01-(\d+)-(\d+)\.png'
        match=re.fullmatch(pattern,filename)
        if not match or int(match[1])!=i:raise ValueError('Missing or unordered frame')
        p=job/filename
        with p.open('rb') as img:
            if img.read(24)[16:]!=b'\x00\x00\x07\x80\x00\x00\x048':raise ValueError('Unexpected resolution')
        source.extend(['file '+filename,'option framerate '+str(rate),f'duration {1/rate:.9f}'])
        t=int(match[2])*.001
        if i==0 or t-prev>.25:
            groups.append(dict(index=i,start=t,count=1))
        else:
            if abs(t-prev-1/rate)>.0011:raise ValueError(f'Cadence changed at {i} / {t-prev:.5f}')
            groups[-1]['count']+=1
        prev=t
    if min(g['count'] for g in groups)<rate//3:raise ValueError('Isolated frame in sequence')
    def write(p,contents):
        if (job/p).exists():
            if (job/p).read_text()!=contents:raise FileExistsError(p)
        else:(job/p).write_text(contents)
    write('study.ffconcat','\n'.join(source)+'\n')
    manifest={'source':'simulated Player time, no HUD or audio','run':job.name,
      'build':events('build')[0]['value'],'mode':events('offscreen')[0]['value'],
      'frames':len(shots),'rate':rate,'segments':groups}
    write('study.json',json.dumps(manifest,indent=2)+'\n')
    def invoke(*args):
        return subprocess.run([f,'-nostdin','-hide_banner','-loglevel','error','-xerror','-n',*args],cwd=job,check=True,capture_output=True,text=True).stdout
    if not (job/'study.mp4').exists():
        invoke('-f','concat','-safe','0','-i','study.ffconcat','-an','-vf',f'setpts=N/({rate}*TB),scale=in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p',
               '-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-threads','4',
               '-c:v','libx264','-preset','veryfast','-crf','16','-fps_mode','passthrough','-movflags','+faststart','study.mp4')
    info=invoke('-progress','pipe:1','-i','study.mp4','-fps_mode','passthrough','-f','null','-')
    read=int(re.findall(r'^frame=(\d+)',info,re.M)[-1])
    if read!=len(shots):raise ValueError(f'{read} of {len(shots)} decoded')
    print('Decoded',read,'frames in',len(groups),'segments',flush=True)
    print(job/'study.mp4')
if __name__=='__main__':
    try:encode(Path(sys.argv[1]),int(sys.argv[2]))
    except subprocess.CalledProcessError as e:
        print(e.stderr,file=sys.stderr)
        raise
