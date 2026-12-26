"""Verify East Pass probes against captured geometry, then check the fixed FBX wing separately."""
import csv,json,sys
import numpy as np
from foil import body,flight,gap,minima,root,surfaces
sys.path.insert(0,str(root/'Tests'/'QA'))
from air_geometry import SCOUT_SECTIONS

def review(path,mesh):
    rows=np.genfromtxt(path/'fly.csv',delimiter=',',names=True)
    report=(path/'events.tsv').read_text()
    assert '\tairframe\tscout-wing-2' in report and '\tinspection\teast pass descent' in report
    assert len(rows)==241 and np.array_equal(rows['tick'],np.arange(len(rows)))
    p,basis,hit=flight(path)
    key=path.name[5:]
    n=len(p)
    marks=rows['flags'].astype(int)
    assert np.array_equal(np.flatnonzero(marks&1),np.flatnonzero(marks&8)+1)
    assert len(np.flatnonzero(marks&1))==report.count('\treset\t')==int(hit)
    if hit:assert np.hypot(rows[n]['x']-7,rows[n]['z']+692)<2
    probes=np.array([(x,z,y) for x,y,z,r in SCOUT_SECTIONS])
    radii=np.array([v[3] for v in SCOUT_SECTIONS])
    tips=p[:,None,:]+probes@basis
    tips[:,:,1]-=radii[None,:]
    faces=surfaces(path)
    gaps=np.array([gap(*faces,q) for q in tips])
    tree=np.full(tips.shape[:2],np.inf)
    bounded='\tledge-crown\tbounded' in report
    trunk='\tledge-crown\ttrunk' in report
    under=[];beside=[]
    with (path/'pass-trees.tsv').open() as f:
        for item in csv.DictReader(f,delimiter='\t'):
            if item['batch']!='Maples -75':continue
            x,y,z,h=[float(item[k]) for k in ('x','y','z','h')]
            sp=int(item['species']) if 'species' in item else -1
            rad=min(9,max(.6,h*.171))
            d2=(x-tips[:,:,0])**2+(z-tips[:,:,2])**2
            ds=d2/rad**2
            side=ds<=1
            # Check the upper, not the lower, side of each section against
            # the lowest possible visible vertex of a tree card.
            ceil=tips[:,:,1]+2*radii[None,:]
            below=y-h*.075-ceil
            passed=side&(below>0)
            if passed.any():under.append(float(below[passed].min()))
            if bounded or trunk:side=side&~passed
            if trunk and sp in (1,2):
                uv=(ceil-y)/h+.075
                lo,hi=(.185,.245) if sp==1 else (.245,.410)
                spread=np.clip((uv-lo)/(hi-lo),0,1)
                reach=(.019*h)*(1-spread)+rad*spread
                cleared=side&(d2>reach**2)
                if cleared.any():beside.append(float(np.sqrt(d2[cleared]).min()))
                side=side&~cleared
            tree=np.minimum(tree,np.where(side,tips[:,:,1]-y-h*(.93-.56*ds),np.inf))
    first=lambda x:next((i for i,g in enumerate(x) if g<=0),None)
    rock=first(gaps[:,0]);crown=first(tree.min(axis=1))
    actual=minima(path,mesh,1)
    reported=rows[n-1]['clearance']
    if key in ('rock','corner','brush','stem'):
        # The nearest visible vertex should reach the bank in the impact step.
        valid=(hit and rock==n-1 and crown is None and abs(gaps[-1,0]-reported)<.003
               and actual['first']==n-1 and actual['previous_y']>0)
        if key=='brush':valid=valid and trunk and beside and min(beside)>.5
    elif key=='maple':
        valid=hit and crown==n-1 and rock is None and abs(tree[-1].min()-reported)<.004
    elif key=='hit':
        valid=hit and reported<0 and rock==crown==None
    elif key in ('low','verge','over','skim','trunk'):
        valid=not hit and rock==crown==actual['first']==None and min(rows['clearance'])>0
    else:raise ValueError(key)
    if key=='skim':
        valid=valid and (bounded or trunk) and under and min(under)>0 and 0<actual['vertical']<.25
    if key=='trunk':
        valid=valid and trunk and beside and min(beside)>1.1 and actual['vertical']>2
    actual.update(rock=rock,maple=crown,below_tree=round(min(under),5) if under else None,
                  beside_trunk=round(min(beside),5) if beside else None,reported=round(float(reported),5),
                  station=int(gaps[-1,2]) if rock!=None else None,min_clearance=round(float(rows['clearance'][:n].min()),5),
                  passed=bool(valid))
    return actual
if __name__=='__main__':
    if not __debug__:raise ValueError("assertions required")
    mesh,digest=body()
    ok=[]
    for case in sys.argv[2:]:
        record=review(root/'Evidence'/sys.argv[1]/('seam-'+case),mesh)
        print(json.dumps(record),flush=True)
        ok.append(record['passed'])
    assert ok and all(ok),ok
