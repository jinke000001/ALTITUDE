# Uses project-owned Tools/Actors/check.py topology and roundtrip checks.
"""Check articulated game geometry from source and a fresh FBX import, in factory Blender."""
from pathlib import Path
from collections import defaultdict
from mathutils import Vector, Matrix
import bpy, hashlib, json, math, re, sys
root=Path(__file__).resolve().parents[2]
name,revision=sys.argv[sys.argv.index('--')+1:]
assert name in ('Alpine','Swift','Chute') and revision.isdigit()
stage=root/'.work/Gliders/stage'/name/revision
src=stage/(name+'.blend')
fbx=stage/(name+'.fbx')
manifest=stage/(name+'.json')
meta=json.loads(manifest.read_text())
assert meta['name']==name and meta['revision']==revision

def components(mesh):
    # Partition by vertex adjacency. Count open shells separately (intentional flush paint decals).
    parents=[i for i in range(len(mesh.vertices))]
    def find(i):
        while parents[i]!=i:
            parents[i]=parents[parents[i]]
            i=parents[i]
        return i
    for e in mesh.edges:
        a,b=map(find,e.vertices)
        parents[max(a,b)]=min(a,b)
    counts=defaultdict(int); volumes=defaultdict(float); signs=defaultdict(int)
    total=open_count=bad=0
    for p in mesh.polygons:
        for a,b in p.edge_keys: counts[(a,b)]+=1
    opened=set(find(e[0]) for e,n in counts.items() if n!=2)
    for tri in mesh.loop_triangles:
        ids=tri.vertices
        key=find(ids[0]);origin=mesh.vertices[key].co
        a,b,c=[mesh.vertices[i].co-origin for i in ids]
        volumes[key]+=a.dot(b.cross(c))/6.0
    for idx,vol in volumes.items():
        total+=1
        if idx in opened: open_count+=1
        elif vol<0:
            print('INWARD',mesh.name,idx,round(vol,10))
            bad+=1
    return total,open_count,bad

def validate(kind):
    bpy.context.view_layer.update()
    objects=list(bpy.context.scene.objects)
    expected={p['name']:p for p in meta['parts']}
    assert sorted(o.name for o in objects)==sorted(expected),[o.name for o in objects]
    worst=0.;rows=[];islands=opened=inside=0
    for obj in objects:
        assert obj.type=='MESH'
        p=expected[obj.name]
        assert (obj.parent.name if obj.parent else None)==p['parent'],obj.name
        assert all(re.fullmatch('A_[0-9A-F]{6}',m.name) for m in obj.data.materials)
        assert sorted(m.name for m in obj.data.materials)==sorted(p['materials']),obj.name
        error=(obj.matrix_world.translation-Vector(p['origin_m'])).length
        assert error<.0005,(obj.name,error, obj.matrix_world[:])
        worst=max(worst,error)
        assert all(abs(obj.matrix_world[i][j]-int(i==j))<.0001 for i in range(3) for j in range(3)),(obj.name,obj.matrix_world[:])
        assert len(obj.data.loop_triangles)==p['triangles']>0,(obj.name,len(obj.data.loop_triangles),p['triangles'])
        rows.extend(obj.matrix_world@v.co for v in obj.data.vertices)
        n,a,b=components(obj.data)
        islands+=n;opened+=a;inside+=b
    bounds=[[op(pt[i] for pt in rows) for i in range(3)] for op in (min,max)]
    for lo,hi in zip(bounds,meta['bounds_m']): assert max(abs(a-b) for a,b in zip(lo,hi))<.0005,(lo,hi)
    print(kind,len(objects),'meshes',sum(len(o.data.loop_triangles) for o in objects),'triangles',len(set(m.name for o in objects for m in o.data.materials)),'materials',islands,'shells',opened,'open',inside,'inward','worst pivot error %.6f mm'%(1000*worst),flush=True)
    return inside
for path in (src,fbx,manifest): print(hashlib.sha256(path.read_bytes()).hexdigest(),path.name)
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(src),link=False) as (source,result):
    result.objects=source.objects
for o in result.objects: bpy.context.scene.collection.objects.link(o)
issues=validate('BLEND')
# Orientation of open overlays matters when the runtime enables backface culling.
def open_faces():
    def normals(name,mat,axis,sign):
        geo=bpy.data.objects[name].data
        faces=[p.normal[axis]*sign for p in geo.polygons if geo.materials[p.material_index].name==mat]
        assert len(faces)>0 and min(faces)>0.1,(name,mat,len(faces),min(faces))
        print('VISIBLE',name,mat,len(faces),'minimum outward dot',round(min(faces),3))
    if name in ['Alpine','Swift']:
        normals('Helmet','A_325775',1,1)
    if name=='Alpine':
        normals('Helmet','A_E69837',1,1)
        normals('Helmet','A_81443A',1,1)
    for obj in bpy.context.scene.objects:
        assert all(math.isfinite(v) for p in obj.data.vertices for v in p.co)
open_faces()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(fbx))
issues+=validate('FBX')
open_faces()
assert issues==0,'inside-out shells'
print('PASS',name,revision,flush=True)
