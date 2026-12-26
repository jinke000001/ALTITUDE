"""Fixed WingMotion reference. Reconstruct the six sampled 10 Hz flights and audit 372 summaries."""
from collections import Counter
from math import hypot
from pathlib import Path
import hashlib

from air_geometry import DT, Grid, LAUNCH, MEADOW, bridge_at, wing_portals
from sports import STORE, digest, num, rows, safe

PIN={
    'Tests/Wing/Revision/WingMotion.cs':'ac7c4f78629b3f58a211034dca233519a05f7abc96a16775dee370935938a978',
    'Tests/Wing/Candidate/WingPilot.cs':'4b502f3941170d895f9ab11ae0f499e169cea9e15680c5f831e8e248497e8d3a',
    'Assets/Altitude/Adapted/WingsuitPhysics.cs':'dd09516a9751efd079a291d6045fc6b24e46c5745a0d0561a1a31e1b20c90f68',
    'Evidence/0.1.18/firn-b/surface.bin':'b6c8967632350168a5e8790c5a1107881399f4737c2a20532966c3e964a00400'
}


def reference_sample(file,second,grid):
    gates=wing_portals(second)
    hits=[]
    previous=LAUNCH
    time=deploy=n=peak_error=peak_pos=0
    armed_at=opening=full=None
    issues=set()
    for r in rows(file,'t x y z v vx vy vz bank gas armed deploy clearance range'):
        # Probe emits zero-based step time with *post-step* coordinates.
        end=(round(num(r['t'])/DT)+1)*DT
        if not time<end<=time+.10001:
            issues.add('sample_order')
        p=tuple(num(r[k]) for k in 'xyz')
        v=tuple(num(r['v'+k]) for k in 'xyz')
        if abs(num(r['v'])-hypot(*v))>.015 or hypot(*v)>86.01:
            issues.add('speed')
        if n:
            for i in range(3):
                # At 10 Hz positions are rounded to cm. Track error, do not assume linear motion.
                err=abs(p[i]-previous[i]-(v[i]+lastv[i])*(end-time)*.5)
                peak_pos=max(peak_pos,err)
        floor=grid.floor(p,reference=True)
        if floor is None:
            issues.add('terrain_coverage')
        else:
            peak_error=max(peak_error,abs(p[1]-floor-num(r['clearance'])))
        radius=hypot(p[0]-MEADOW[0],p[2]-MEADOW[2])
        if abs(radius-num(r['range']))>.014:
            issues.add('pad_radius')
        if len(hits)<3:
            gate=gates[len(hits)]
            crossing=gate.cross(previous,p)
            if crossing and crossing['forward']:
                crossing['time_s']=time+crossing['fraction']*(end-time)
                if not crossing['inside']:
                    issues.add('sampled_missed_gate')
                if len(hits)==2 and bridge_at(crossing['point'])!='over':
                    issues.add('not_over_bridge')
                hits.append(crossing)
        a=num(r['deploy'])
        if a<deploy or not 0<=a<=1:
            issues.add('nonmonotone_canopy')
        if r['armed']=='True' and armed_at is None:
            armed_at=end
        if a>0 and opening is None:
            opening=end
            if len(hits)!=3:
                issues.add('early_canopy')
        if a==1 and full is None:
            full=end
        previous,lastv,time,deploy=p,v,end,a
        n+=1
    if n<2:
        raise ValueError('Missing wing samples')
    if (len(hits)!=3 or deploy!=1 or radius>42 or not 0<-v[1]<6.8 or hypot(*v)>=16.6
            or abs(num(r['bank']))>=30 or abs(num(r['clearance']))>.06):
        issues.add('unsafe_touch')
    if peak_error>.045:
        issues.add('field_disagrees')
    return dict(trace=file.name,sha256=digest(file),rows=n,touch_s=time,gate_hits=hits,
                max_clearance_difference_m=peak_error,max_component_quadrature_error_m=peak_pos,
                first_armed_sample_s=armed_at,first_deploy_sample_s=opening,first_full_sample_s=full,
                radius_m=radius,speed_mps=hypot(*v),sink_mps=-v[1],issues=sorted(issues))


def reference():
    base=STORE/'Wing/accepted'
    gridfile=STORE/'0.1.18/firn-b/surface.bin'
    declaration=safe(base/'sha256.txt').read_text().splitlines()
    for path,expected in PIN.items():
        source=STORE.parent/path
        if (source.resolve()!=source or hashlib.sha256(source.read_bytes()).hexdigest()!=expected or
                expected+'  '+path not in declaration):
            raise ValueError('Reference is for pinned motion, pilot, upstream physics and terrain only')
    grid=Grid(gridfile)
    traces=[reference_sample(base/f'{second}-{kind}.csv',second,grid)
            for second in (-4,41,97) for kind in ('axis','keys')]
    issues=[r['trace'] for r in traces if r['issues']]
    result=Counter()
    group=Counter()
    f=base/'field.csv'
    for i,row in enumerate(rows(f,'mode keys period delay seed t g1x g1y g2x g2y bx by unlocked pressed deployed x y z r speed sink maxspeed maxbank minimum landed crash')):
        def vals(*names):
            return tuple(num(row[k]) for k in names)
        x,y,z,radius,speed,sink=vals('x','y','z','r','speed','sink')
        opened,full,unlock=[int(row[k]) for k in ('pressed','deployed','unlocked')]
        x1,y1,x2,y2,bx,by=vals('g1x','g1y','g2x','g2y','bx','by')
        legal=max(abs(x1),abs(x2))<39 and min(y1,y2)>=-50 and max(y1,y2)<=48 and abs(bx)<118 and by>74
        landed=row['landed']=='True'
        crash=row['crash']=='True'
        if (legal!=(unlock>=0) or (opened>=0 and (not legal or opened<unlock+24 or full-opened!=232))
                or (opened<0 and full!=-1) or (opened>=0 and (full+1)*DT>num(row['t'])+.0006)):
            issues.append(f'field_deploy_{i}')
        if (landed==crash or abs(radius-hypot(x-MEADOW[0],z-MEADOW[2]))>.015 or
                landed and not (abs(y-65)<.01 and radius<=42 and speed<16.6 and 0<sink<6.8 and full>=0)):
            issues.append(f'field_touch_{i}')
        if num(row['maxspeed'])>86.01 or num(row['maxbank'])>84.01:
            issues.append(f'field_limits_{i}')
        if row['mode']=='ideal' and int(row['delay'])==0 and int(row['period'])==(12 if row['keys']=='True' else 1):
            sample=traces[-1 if row['keys']=='True' else -2]
            a,b,c=sample['gate_hits']
            pairs=((a['side_m'],x1),(a['relative_y_m'],y1),(b['side_m'],x2),(b['relative_y_m'],y2),
                   (c['point'][0],bx),(c['point'][1],by))
            if (max(abs(k-v) for k,v in pairs)>.025 or abs(c['time_s']-unlock*DT)>DT+.0006 or
                    abs(num(row['t'])-sample['touch_s'])>.0006):
                issues.append(f'field_trace_disagrees_{i}')
        result['total']+=1
        result['landed' if landed else 'crash']+=1
        result['gate_unlocked']+=int(legal)
        result['canopy_full']+=int(full>=0)
        group[(row['mode'],'landed' if landed else 'crash')]+=1
    if result['total']!=372:
        issues.append('incomplete_fields')
    return dict(scope='offline 10 Hz post-step summaries. No device, frame, interactive game, or mesh contact proof.',
                pin=PIN,field_sha256=digest(f),counts=dict(result),
                by_case={a+'/'+k:v for (a,k),v in sorted(group.items())},traces=traces,
                issues=issues,status='fail' if issues else 'reference_review')
