"""Independent FBX roundtrip and source inspection in Blender 5.3."""
import sys,os,hashlib,json,re,math,collections
from pathlib import Path
from mathutils import Vector,Matrix
import bpy
from io_scene_fbx import parse_fbx
args=sys.argv[sys.argv.index('--')+1:]
asset,rev=args[:2];car=asset=='R2'
out=Path(__file__).resolve().parents[1]/asset/rev
fbx=out/(asset+'.fbx');blend=out/(asset+'.blend')
allowed=set('Ivory Stripe Glass Gasket Trim Carbon Alu Shadow Brake BrakeLens Stop Filament Claret Indicator Lens Steel Tyre Mud Wheel Decal Seat'.split())
if car:
    expected={'Shell':[0,0,0],'WheelFL':[-.814,1.12,.349],'WheelFR':[.814,1.12,.349],'WheelRL':[-.814,-1.45,.349],'WheelRR':[.814,-1.45,.349]}
    axes={n:'X' for n in expected if n!='Shell'}
else:
    expected={'Fuselage':[0,0,0],'Propeller':[0,2.246,0],'AileronL':[-3.91,-.827,-.092],'AileronR':[3.91,-.827,-.092],'Elevator':[0,-4.320,.392],'Rudder':[0,-4.398,.886]}
    axes={'Propeller':'Y','AileronL':'X','AileronR':'X','Elevator':'X','Rudder':'Z'}
def rounded(x):return [round(float(t),6) for t in x]
def bounds(pts):
    lo=Vector([min(v[i] for v in pts) for i in range(3)]);hi=Vector([max(v[i] for v in pts) for i in range(3)])
    return {'min':rounded(lo),'max':rounded(hi),'size':rounded(hi-lo)}
def audit():
    names={};allpts=[];mats=set();non=[];body=[]
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        if o.type!='MESH':non.append(o.name);continue
        mesh=o.data;mesh.calc_loop_triangles()
        verts=[o.matrix_world@v.co for v in mesh.vertices];allpts+=verts
        if o.name=='Shell':body=[v for v in verts if v.z<.878 or v.z>1.03 or v.y<.234 or v.y>.603]
        matnames=[m.name for m in mesh.materials];mats.update(matnames)
        used=[set() for v in mesh.vertices];count=collections.Counter()
        for f in mesh.polygons:
            for i in f.vertices:used[i].add(f.material_index)
        for t in mesh.loop_triangles:count[matnames[t.material_index]]+=1
        rec={'vertices':len(verts),'polygons':len(mesh.polygons),'triangles':len(mesh.loop_triangles),'origin':rounded(o.matrix_world.translation),'rotation_deg':rounded([math.degrees(c) for c in o.matrix_world.to_euler()]),'scale':rounded(o.matrix_world.to_scale()),'bounds':bounds(verts),'vertices_shared_between_materials':sum(len(a)>1 for a in used),'loose_vertices':sum(len(a)==0 for a in used),'degenerate_triangles':sum(t.area<1.e-11 for t in mesh.loop_triangles),'triangles_by_material':dict(sorted(count.items()))}
        if o.name in axes:
            ax=axes[o.name];rec['local_axis']=ax;i='XYZ'.index(ax)
            co=[v.co.copy() for v in mesh.vertices];off=[math.sqrt(sum(p[j]**2 for j in range(3) if j!=i)) for p in co]
            rec['radius_range_m']=rounded((min(off),max(off)))
            # Sample a local spin/deflection. Check origin drift against the loaded world transform.
            rot=Matrix.Rotation(math.radians(71 if car or o.name=='Propeller' else 15),4,ax)
            w=o.matrix_world.copy();o.matrix_world=w@rot;bpy.context.view_layer.update()
            rec['pivot_drift_m']=round((o.matrix_world.translation-w.translation).length,9)
            rec['max_vertex_displacement_m']=round(max((o.matrix_world@c-w@c).length for c in co),6)
            o.matrix_world=w;bpy.context.view_layer.update()
        names[o.name]=rec
    obs={'mesh_count':len(names),'non_mesh_objects':non,'objects':dict(sorted(names.items())),'total_triangles':sum(o['triangles'] for o in names.values()),'bounds':bounds(allpts),'invalid_materials':sorted(m for m in mats if m not in allowed and not re.fullmatch('A_[0-9A-F]{6}',m)),'material_names':sorted(mats)}
    if body:obs['body_width_excluding_mirror_region_m']=bounds(body)['size'][0]
    return obs
bpy.ops.wm.open_mainfile(filepath=str(blend),use_scripts=False)
source=audit()
bpy.ops.wm.read_factory_settings(use_empty=True)
status=bpy.ops.wm.fbx_import(filepath=str(fbx),use_custom_normals=True,use_anim=False,global_scale=1.,validate_meshes=True)
assert 'FINISHED' in status
dest=audit()
root,version=parse_fbx.parse(str(fbx))
g={p.props[0].decode():p.props[4] for a in root.elems if a.id==b'GlobalSettings' for el in a.elems if el.id==b'Properties70' for p in el.elems if p.props[0].endswith((b'Axis',b'Sign',b'Factor'))}
xyz={e.props[1].split(b'\0')[0].decode():rounded(p.props[4:]) for a in root.elems if a.id==b'Objects' for e in a.elems if e.id==b'Model' for pp in e.elems if pp.id==b'Properties70' for p in pp.elems if p.props[0]==b'Lcl Translation'}
checks={'fbx_axes_and_units':g['UpAxis']==1 and g['UpAxisSign']==1 and g['FrontAxis']==2 and g['FrontAxisSign']==1 and g['CoordAxis']==0 and g['CoordAxisSign']==1 and g['UnitScaleFactor']==100,'triangle_counts_match':source['total_triangles']==dest['total_triangles'],'triangulated_fbx':all(ob['triangles']==ob['polygons'] for ob in dest['objects'].values()),'materials_match':source['material_names']==dest['material_names']}
for label,report in [('blend',source),('fbx',dest)]:
    oo=report['objects'];size=report['bounds']['size']
    def test(n,v):checks[label+'_'+n]=v
    test('object_set',set(oo)==set(expected) and not report['non_mesh_objects'])
    test('pivots',all((Vector(o['origin'])-Vector(expected[n])).length<.00001 for n,o in oo.items()))
    test('spin_test',all(o['pivot_drift_m']<1e-5 and o['max_vertex_displacement_m']>.01 for k,o in oo.items() if k in axes))
    test('local_frames',all(max(map(abs,o['rotation_deg']))<.0001 and max(abs(t-1) for t in o['scale'])<.00001 for o in oo.values()))
    test('material_names',not report['invalid_materials'])
    test('material_vertex_isolation',sum(o['vertices_shared_between_materials'] for o in oo.values())==0)
    test('no_degenerate_triangles',sum(o['degenerate_triangles'] for o in oo.values())==0)
    test('no_loose_vertices',sum(o['loose_vertices'] for o in oo.values())==0)
    if car:
        test('main_paint','A_126266' in report['material_names'])
        test('car_envelope',size[0]<=2.2 and abs(size[1]-4.2)<.05 and abs(size[2]-1.34)<.018 and abs(report['body_width_excluding_mirror_region_m']-1.91)<.021)
        test('tyres',all(abs(x-.698)<.0001 for k in axes for x in oo[k]['bounds']['size'][1:]))
        test('tri_limit',report['total_triangles']<=65000)
    else:
        test('airframe_envelope',abs(size[0]-10.8)<.001 and abs(size[1]-7.34)<.001)
        test('hinge_geometry',all(o['radius_range_m'][0]<.025 for n,o in oo.items() if n in axes))
res={'asset':asset,'revision':rev,'blender':bpy.app.version_string,'units':'m','axes':'X right, Y forward, Z up in Blender','export':{'axis_forward':'-Z','axis_up':'Y','apply_scale_options':'FBX_SCALE_ALL','bake_space_transform':False},'fbx_version':version,'fbx_settings_raw':g,'fbx_translations_raw':xyz,'sha256':{f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in (blend,fbx)},'blend':source,'fbx_reimport':dest,'checks':checks,'passed':all(checks.values())}
(out/'inspection.json').write_text(json.dumps(res,ensure_ascii=False,indent=2),encoding='utf-8')
print('RESULT',dest['bounds'],dest['total_triangles'],dest.get('body_width_excluding_mirror_region_m'),flush=True)
print([(k,o['triangles'],o['degenerate_triangles'],o['vertices_shared_between_materials']) for k,o in dest['objects'].items()])
print('FAILED CHECKS:',[k for k,v in checks.items() if not v],flush=True)
if not res['passed']:raise RuntimeError('See inspection.json')
