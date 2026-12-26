"""Independent checks on fixed gameplay evidence. Reads no profiles or pairing files."""
from collections import Counter
from hashlib import sha256
from itertools import zip_longest
from pathlib import Path
import csv,subprocess,struct,math
ROOT=Path(__file__).resolve().parents[2]
STORE=ROOT/"Evidence"
PIN="af504d61fa5da53080ca309b2910ed2426e57d4f"
def git(pin,path):
    return subprocess.check_output(["git","show",pin+":"+path],cwd=ROOT)
def events(p,kinds):
    with (p/"events.tsv").open(encoding="utf-8-sig") as f:
        return [(e["type"],e["value"]) for e in csv.DictReader(f,delimiter="\t") if e["type"] in kinds]
def replay(old,new):
    p,q=STORE/old,STORE/new
    with (p/"axes.csv").open("rb") as f,(q/"axes.csv").open("rb") as g:
        head=f.readline().strip().decode("utf-8-sig").split(",")
        assert head==g.readline().strip().decode("utf-8-sig").split(",") and len(head)==18
        mismatches=Counter()
        for n,(one,two) in enumerate(zip_longest(f,g),1):
            assert one and two
            a,b=one.strip().split(b','),two.strip().split(b',')
            assert len(a)==len(b)==len(head) and int(b[1])==n-1
            for j,(x,y) in enumerate(zip(a,b)):
                if j not in (2,16) and x!=y:mismatches[head[j]]+=1
    kinds={'finish','split','reset','hit','trail-choice','air-gate','wing-gate','ski-gate','ski-finish'}
    a,b=events(p,kinds),events(q,kinds)
    assert any(k=='finish' for k,v in a) and any(k=='finish' for k,v in b)
    check=events(q,{'replay-check','replay-end'})
    assert len(check)==1 and check[0][1].startswith(f'same=True steps={n}/{n} first=-1 ')
    print(old,new,n,'differing_fields',dict(mismatches),'gate/reset/split/finish',a==b)
    assert not mismatches and a==b
    if (q/'fly.csv').exists():
        f,g=(p/'fly.csv').read_bytes(),(q/'fly.csv').read_bytes()
        print('  raw flight traces equal',f==g,'steps',g.count(b'\n')-1)
        if f!=g:
            left,right=f.splitlines(),g.splitlines()
            assert len(left)==len(right)==n+1 and left[0]==right[0]
            column=left[0].split(b',').index(b'clearance')
            gaps=[]
            for i,(x,y) in enumerate(zip(left[1:],right[1:])):
                if x==y:continue
                a,b=x.split(b','),y.split(b',')
                u,v=float(a.pop(column)),float(b.pop(column))
                assert a==b
                gaps.append((abs(u-v),i,min(u,v)))
            print('  clearance only:',len(gaps),'max difference/tick',max(gaps)[:2],
                  'lowest at any changed point',min(x[-1] for x in gaps))
def geometry(folder):
    f=(STORE/folder/'west-triangles.bin').open('rb')
    def integer():return struct.unpack('<i',f.read(4))[0]
    def label():
        v=0
        for j in range(5):
            b=f.read(1)[0];v|=(b&127)<<(7*j)
            if b<128:return f.read(v).decode()
        raise ValueError('invalid label')
    assert integer()==0x57535431
    route=label()
    assert route==('west' if folder.endswith('bridge') else 'bike')
    counts=Counter();hashes={};gate=[]
    while kind:=integer():
        title=label()
        nv,ni=integer(),integer()
        assert 0<nv<5000000 and 0<ni<15000000 and not ni%3
        v=f.read(12*nv);idx=f.read(4*ni)
        assert len(v)==12*nv and len(idx)==4*ni
        assert all(math.isfinite(x) for x in memoryview(v).cast('f'))
        assert max(memoryview(idx).cast('I'))<nv
        if kind==4:gate.extend(struct.iter_unpack('<fff',v))
        counts[kind]+=ni//3
        hashes.setdefault(kind,sha256()).update(title.encode()+v+idx)
    assert not f.read(1) and gate
    f.close()
    print(folder,dict(counts),'gate bbox',[(round(min(ax),3),round(max(ax),3)) for ax in zip(*gate)])
    return {k:v.hexdigest() for k,v in hashes.items()}
if __name__=='__main__':
    for old,new in [('49/free','light'),('40/wind','powder'),('54/brook','brook'),('54/weir','weir'),('54/needles','larch'),('45/clouds','clouds'),('45/east-feather','east'),('45/held','held')]:
        replay('0.1.'+old,'0.1.55/'+new)
    geo={}
    for route in ['bridge','station']:
        for rev in [58,59]:
            key=f'0.1.{rev}/{route}'
            geo[rev,route]=geometry(key)
            if route=='bridge':replay(f'0.1.54/brook',key)
    for v in (58,59):
        a=geo[v,'bridge'];b=geo[v,'station']
        print(v,'changed from long to short mesh classes',sorted(k for k in a if a[k]!=b[k]))
    print('58 to 59 long changed classes',sorted(k for k,v in geo[58,'bridge'].items() if v!=geo[59,'bridge'].get(k)))
    for trial in ['trim','changed','recover','refuse']:
        events_here=events(STORE/'0.1.55'/trial,{'finish','replay-check','replay-end','launchFailed'})
        print(trial,events_here)
        assert not any(k=='finish' for k,v in events_here)
        if trial=='refuse':
            assert events_here==[('launchFailed','InvalidDataException')]
        else:
            assert events_here[-1]==('replay-end','partial')
            assert events_here[0][1].startswith('same='+str(trial=='trim')+' ')
