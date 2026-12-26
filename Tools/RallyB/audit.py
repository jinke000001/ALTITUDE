"""Re-open working source and position-interchange geometry in a fresh Blender process."""
import sys,math,json,bpy,re
from pathlib import Path
from mathutils import Matrix,Vector
from math import radians
from mathutils.bvhtree import BVHTree
root=Path(__file__).resolve().parents[2]
arg=sys.argv[sys.argv.index('--')+1:]
outdir=root/'.work'/'RallyB'/arg[0]
origin=root/arg[1]
labels={'Ivory','Stripe','Glass','Gasket','Trim','Carbon','Alu','Shadow','Stop','Filament','Brake','BrakeLens','Claret','Indicator','Lens','Steel','Tyre','Mud','Wheel','Decal','Seat'}
expected={'Wheel'+p+s:(x,y,.349) for p,y in [('F',1.12),('R',-1.45)] for s,x in [('L',-.814),('R',.814)]}
def minimums(points):return [min(p[i] for p in points) for i in range(3)]
def maximums(points):return [max(p[i] for p in points) for i in range(3)]
def compare(a,b,eps=.001):
    assert len(a)==len(b)
    assert max(abs(x-y) for x,y in zip(a,b))<eps,(a,b)
def inspect(file,verify,source=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if source:bpy.ops.wm.open_mainfile(filepath=str(file),load_ui=False,use_scripts=False)
    else:bpy.ops.import_scene.fbx(filepath=str(file))
    bpy.context.view_layer.update()
    objects={o.name:o for o in bpy.context.scene.objects if o.type=='MESH'}
    if verify:
        if source:
            assert set(['Shell',*expected]).issubset(c.name for c in bpy.data.collections)
        else:assert set(objects)==set(['Shell',*expected]),list(objects)
    points=[];tris=0;mats=set();frames={};bad_normals=0;grazes=0;duplicate=0;crossed=0
    totals={};geom={};bounds={};wheel_ground={}
    for name,obj in objects.items():
        mesh=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
        group=obj.users_collection[0].name if source else name
        if group not in geom:geom[group]=[[],[]]
        verts,faces=geom[group]
        mat=obj.matrix_world
        v=[mat@v.co for v in mesh.vertices]
        points.extend(v)
        if group in expected:
            compare(mat.translation,expected[group],.0001)
            frames[group]=list(mat.translation)
        mesh.calc_loop_triangles()
        tris+=len(mesh.loop_triangles)
        totals[group]=totals.get(group,0)+len(mesh.loop_triangles)
        bad_normals+=sum(1 for face in mesh.polygons if not math.isfinite(face.normal.length) or face.normal.length<.95)
        grazes+=sum(1 for face in mesh.loop_triangles if face.area<=1e-11)
        mats.update(m.name.split('.')[0] for m in mesh.materials)
        offset=len(verts)
        faces.extend(tuple(offset+i for i in tri.vertices) for tri in mesh.loop_triangles)
        verts.extend(v)
        if verify and not source:
            uv=mesh.uv_layers.active
            assert uv and len(uv.data)==len(mesh.loops)
            seen={}
            for face in mesh.polygons:
                for loop in face.loop_indices:
                    i=mesh.loops[loop].vertex_index
                    key=(i,tuple(round(a,5) for a in uv.data[loop].uv))
                    if key in seen and seen[key]!=face.material_index:crossed+=1
                    seen[key]=face.material_index
    dependencies=[i.name for i in bpy.data.images if i.source=='FILE' and i.users]
    libs=[l.name for l in bpy.data.libraries]
    if verify:
        assert not libs and not dependencies,(libs,dependencies)
        assert not [m for m in mats if m not in labels and not re.fullmatch('A_[0-9A-F]{6}',m)]
        assert {'Stop','Filament','Mud','Lens','Ivory','Stripe','Glass','Wheel','Tyre'}.issubset(mats)
        assert tris<40000 and crossed==0,(tris,crossed)
    collisions={};floor={}
    if verify:
        shell=BVHTree.FromPolygons(*geom['Shell'],all_triangles=True)
        for group,pivot in expected.items():
            v,faces=geom[group]
            z0=min(p.z for p in v);diam=max(p.z for p in v)-z0
            assert abs(z0)<.001 and abs(diam-.698)<.001,(group,z0,diam)
            wheel_ground[group]=[z0,diam]
            hits=[]
            # Revolve wheels in a scratch transform, steering only the front pair.
            for angle,spin in [(0,0),(0,90),(11,31),(-11,64),(32,210),(-32,310)]:
                steer=angle if group[5]=='F' else 0
                p=Vector(pivot)
                transform=Matrix.Translation(p)@Matrix.Rotation(radians(steer),4,'Z')@Matrix.Rotation(radians(spin),4,'X')@Matrix.Translation(-p)
                w=[transform@a for a in v]
                tree=BVHTree.FromPolygons(w,faces,all_triangles=True)
                hit=shell.overlap(tree)
                hits.append([steer,spin,len(hit)])
                compare(transform@p,p,.000001)
                assert all(math.isfinite(a.length) for a in w)
            collisions[group]=hits
        floor=minimums(geom['Shell'][0])
    lo=minimums(points);hi=maximums(points)
    return {'file':file.name,'objects':len(objects),'triangles':tris,'by_mesh':totals,'bounds':[lo,hi],
            'size':[b-a for a,b in zip(lo,hi)],'frames':frames,'wheel_ground_and_diameter':wheel_ground,
            'materials':sorted(mats),'image_dependencies':dependencies,'external_links':libs,
            'bad_normals':bad_normals,'zero_area_triangles':grazes,'vertices_sharing_uv_between_finishes':crossed,
            'overlaps_with_shell_steer_spin_pairs':collisions}
base=inspect(root/'Assets/Altitude/Resources/Models/ZY4.fbx',False)
blend=inspect(origin/'ZY4B.blend',True,True)
fbx=inspect(origin/'ZY4B.fbx',True)
for part in ('by_mesh','materials'):assert blend[part]==fbx[part],part
for a,b in zip(blend['bounds'],fbx['bounds']):compare(a,b,.0001)
for name,value in [('baseline',base),('blend',blend),('fbx',fbx)]:
    print(name,'tri',value['triangles'],'objects',value['objects'],'size',value['size'],
            'normals',value['bad_normals'],'degenerate',value['zero_area_triangles'],'intersections',value['overlaps_with_shell_steer_spin_pairs'])
    (outdir/(name+'.json')).write_text(json.dumps(value,indent=2)+'\n')
assert not fbx['bad_normals'] and not fbx['zero_area_triangles']
assert all(not n for group in fbx['overlaps_with_shell_steer_spin_pairs'].values() for _,_,n in group),'wheel collision'
print('PASS wheel clearance at rest, 11 and 32 degrees')
print('PASS geometry consistency, tyres, origins, surface labels, external links and image dependencies')
