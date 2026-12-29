"""Offline visual-mesh interference probe for the articulated control surfaces."""
import bpy,math,sys,json
from pathlib import Path
from mathutils import Matrix
from mathutils.bvhtree import BVHTree
from collections import Counter
rev=sys.argv[-1]
folder=Path(__file__).resolve().parents[1]/'Lansun'/rev
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=str(folder/'Lansun.fbx'),use_anim=False)
def mesh(n,a=0):
    o=bpy.data.objects[n];m=o.data
    ax='Y' if n=='Propeller' else 'Z' if n=='Rudder' else 'X'
    w=o.matrix_world@Matrix.Rotation(math.radians(a),4,ax)
    xyz=[w@v.co for v in m.vertices]
    fs=[tuple(p.vertices) for p in m.polygons]
    return BVHTree.FromPolygons(xyz,fs,all_triangles=True),[m.materials[p.material_index].name for p in m.polygons],xyz,fs
fixed,ms,xyz,fs=mesh('Fuselage')
data={}
for name in ['Propeller','AileronL','AileronR','Elevator','Rudder']:
    tests=[0,20,45,60,80,100,120] if name=='Propeller' else [-18,-9,0,9,18]
    data[name]={}
    for deg in tests:
        moving,mats,pts,tris=mesh(name,deg)
        hits=fixed.overlap(moving)
        c=Counter((ms[i],mats[j]) for i,j in hits)
        counts={a+'/'+b:n for (a,b),n in sorted(c.items())}
        data[name][str(deg)]={'intersecting_triangle_pairs':len(hits),'material_pairs':counts}
        print(name,deg,len(hits),counts,flush=True)
        if hits and deg==0:
            keys=set()
            for i,j in hits:
                if (ms[i],mats[j]) in keys:continue
                keys.add((ms[i],mats[j]))
                print(ms[i],mats[j],[tuple(round(t,3) for t in pts[q]) for q in tris[j]])
# Also sample every combination of local angles for every pair of moving parts.
import itertools,hashlib
pairs={}
cached={name:{deg:mesh(name,float(deg))[0] for deg in samples} for name,samples in data.items()}
for a,b in itertools.combinations(cached,2):
    ns=[len(t.overlap(u)) for t in cached[a].values() for u in cached[b].values()]
    pairs[a+' / '+b]={'samples':len(ns),'max_intersecting_triangle_pairs':max(ns)}
report={'file':'Lansun.fbx','sha256':hashlib.sha256((folder/'Lansun.fbx').read_bytes()).hexdigest(),'method':'Blender BVHTree surface overlap on triangulated FBX, sampled degrees about local pivots. Discrete samples, no continuous or aerodynamic simulation.','fixed_vs_moving':data,'moving_vs_moving':pairs}
report['fixed_pose_tests']=sum(len(v) for v in data.values())
report['moving_pair_tests']=sum(p['samples'] for p in pairs.values())
report['passed']=not any(p['max_intersecting_triangle_pairs'] for p in pairs.values()) and not any(rec['intersecting_triangle_pairs'] for samples in data.values() for rec in samples.values())
(folder/'clearance.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print('MOVING PAIR TESTS',report['moving_pair_tests'],'PASSED',report['passed'],flush=True)
assert report['passed']
