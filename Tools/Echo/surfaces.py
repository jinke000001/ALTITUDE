"""Acquire the listed CC0 originals in the Unity project. No telemetry or credentials."""
from pathlib import Path
import hashlib, json, subprocess, concurrent.futures
base=Path(__file__).resolve().parents[2]
cache=base/'.work/poly'
out=base/'Assets/Altitude/Resources/Surfaces'
for d in (out,cache):d.mkdir(exist_ok=True,parents=True)
def get(url, path, md5=None):
    if path.exists() and (not md5 or hashlib.md5(path.read_bytes()).hexdigest()==md5):return
    tmp=cache/(path.name+'.part')
    subprocess.run(['curl','-fsSL','--connect-timeout','20','--max-time','220','--retry','2','-A','Altitude Game Production/1.0 (local Unity prototype)',url,'-o',str(tmp)],check=True)
    if md5 and hashlib.md5(tmp.read_bytes()).hexdigest()!=md5: raise ValueError(path)
    tmp.replace(path)
def asset(t):
    n,tag,quality,channels=t
    meta=cache/(n+'.json')
    get('https://api.polyhaven.com/files/'+n,meta)
    m=json.loads(meta.read_text())
    rows=[]
    for key,suffix in channels:
        ext='hdr' if key=='hdri' else 'jpg'
        entry=m[key][quality][ext]
        p=out/(tag+suffix+'.'+ext)
        get(entry['url'],p,entry['md5'])
        rows.append((p.name,n,entry['url'],hashlib.sha256(p.read_bytes()).hexdigest()))
        print(p.name,p.stat().st_size,flush=True)
    return rows
if __name__=='__main__':
    albedo=[('Diffuse','')]
    detail=albedo+[('nor_gl','N')]
    sky=[('hdri','')]
    jobs=[('asphalt_track','Road','1k',detail+[('Rough','R')]),('rock_face_04','Cliff','2k',detail),('belfast_sunset_puresky','Twilight','2k',sky),('lichen_rock','Granite','1k',detail),('forest_ground_06','Trail','1k',detail),('pine_bark','Bark','1k',albedo),('snow_02','Snow','1k',detail),('coated_pine','Wood','1k',albedo),('kloofendal_48d_partly_cloudy_puresky','Day','2k',sky),('leaves_forest_ground','Fallen','1k',albedo),('sparse_grass','Meadow','1k',detail)]
    result=[];failed=[]
    with concurrent.futures.ThreadPoolExecutor(3) as pool:
        futures={pool.submit(asset,t):t[0] for t in jobs}
        for future in concurrent.futures.as_completed(futures):
            try:result.extend(future.result())
            except Exception as ex:print(futures[future],ex,flush=True);failed.append(futures[future])
    p=base/'docs/PolyHaven.tsv'
    if not failed or not p.exists():
        p.write_text('file\tasset\tlicense\tpage\turl\tsha256\n'+''.join(f'{name}\t{n}\tCC0-1.0\thttps://polyhaven.com/a/{n}\t{url}\t{sha}\n' for name,n,url,sha in sorted(result)))
    if failed: raise SystemExit('Failed: '+str(failed))
