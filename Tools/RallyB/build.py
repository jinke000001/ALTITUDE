from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from forge import *
from drive import assemble
rev,*args=sys.argv[sys.argv.index('--')+1:]
out=root/'.work'/'RallyB'/rev
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.render.threads_mode='FIXED';scene.render.threads=2
assemble()
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for name,objects in parts.items():
    collection=bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    for obj in objects:
        scene.collection.objects.unlink(obj);collection.objects.link(obj)
        if name in centers:
            obj.data.transform(Matrix.Translation(-centers[name]));obj.location=centers[name]
bpy.ops.wm.save_as_mainfile(filepath=str(out/'ZY4B.blend'),compress=True,check_existing=False)
final=[]
for name,objects in parts.items():
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join()
    obj=bpy.context.object;obj.name=name;obj.data.name=name
    # CarModel.cs assigns sRGB colours per triangle index. Give material
    # boundaries distinct UVs to keep the Unity importer from welding them.
    mesh=obj.data
    uv=mesh.uv_layers.new(name='Finish')
    for polygon in mesh.polygons:
        base=polygon.material_index*.03125
        for index in polygon.loop_indices:
            x,y,z=mesh.vertices[mesh.loops[index].vertex_index].co
            uv.data[index].uv=(base+.014+.006*(x+.41*y),.4+.145*(z+.217*y-.053*x))
    final.append(obj)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=str(out/'ZY4B.fbx'),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE')
stats={o.name:dict(vertices=len(o.data.vertices),triangles=sum(len(p.vertices)-2 for p in o.data.polygons),materials=[m.name for m in o.data.materials],pivot=list(o.location)) for o in final}
(out/'counts.json').write_text(json.dumps(stats,indent=2))
print('ZY4B',sum(t['triangles'] for t in stats.values()),stats,flush=True)
if args:
    import studio
    studio.render(out,args)
