"""Reconstruct articulated FBX frames, never Unity captures. CPU, two threads."""
import sys,math,json,os,bpy
from pathlib import Path
from mathutils import Vector,Matrix
main=Path(__file__).resolve().parents[2]
args=sys.argv[sys.argv.index('--')+1:]
folder=main/'Evidence/WingView'/args[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
for label in ['Swift','Chute']:
    bpy.ops.import_scene.fbx(filepath=str(main/'Assets/Altitude/Resources/Gliders'/f'{label}.fbx'),use_anim=False)
bpy.context.view_layer.update()
objects=[o for o in scene.objects if o.type=='MESH']
bind={o.name:o.matrix_world.copy() for o in objects}
for ob in objects:
    m=bind[ob.name].copy();m.translation=(0,0,0)
    ob.data.transform(m);ob.parent=None;ob.matrix_world=Matrix.Identity(4)
def linear(s):
    x=int(s,16)/255
    return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
for mat in bpy.data.materials:
    if mat.name.startswith('A_'):
        v=mat.name[2:8]
        color=tuple(linear(v[i:i+2]) for i in (0,2,4))+(1.,)
        mat.diffuse_color=color
        if mat.node_tree:
            shader=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
            shader.inputs['Base Color'].default_value=color
            shader.inputs['Roughness'].default_value=.52
world=bpy.data.worlds.new('Daylight')
world.use_nodes=True
world.node_tree.nodes['Background'].inputs['Color'].default_value=(.29,.40,.56,1)
world.node_tree.nodes['Background'].inputs['Strength'].default_value=.93
scene.world=world
def B(v):return Vector((v[0],v[2],v[1]))
def basis(x,y,z,p):
    m=Matrix((x,y,z)).transposed().to_4x4();m.translation=p
    return m
def angle(ob,pos,aim):
    ob.location=pos;ob.rotation_euler=(Vector(aim)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
def lamp(label,kind,intensity):
    data=bpy.data.lights.new(label,kind);data.energy=intensity
    ob=bpy.data.objects.new(label,data);scene.collection.objects.link(ob)
    return ob
key=lamp('Sun','SUN',3.0);key.data.angle=.2;key.data.color=(1,.8,.64)
rim=lamp('Sky','AREA',460);rim.data.shape='DISK';rim.data.size=5;rim.data.color=(.7,.85,1)
bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.96));floor=bpy.context.object
grass=bpy.data.materials.new('Neutral ground');grass.diffuse_color=(.18,.235,.16,1);floor.data.materials.append(grass)
cam=bpy.data.cameras.new('Rig');camera=bpy.data.objects.new('Camera',cam);scene.collection.objects.link(camera);scene.camera=camera
cam.sensor_fit='HORIZONTAL';cam.sensor_width=36
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=3;scene.cycles.max_bounces=2
scene.cycles.use_denoising=True
scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.threads_mode='FIXED';scene.render.threads=2
for keyframe in args[1:]:
    name,_,variant=keyframe.partition(':')
    frame=json.loads((folder/f'{name}.json').read_text())
    save=folder/(keyframe.replace(':','-')+'.png')
    if save.exists():raise RuntimeError(str(save)+' exists')
    for obj in objects:
        data=frame['instance'][obj.name]
        obj.hide_render=not data['visible']
        obj.matrix_world=basis(B(data['x']),B(data['z']),B(data['y']),B(data['p']))
    floor.hide_render=not frame['Landed']
    right,up,front=[B(frame[k]) for k in ['side','high','ahead']]
    camera.matrix_world=basis(right,up,-front,B(frame['eye']))
    aspect=frame['aspect']
    cam.lens=18/(aspect*math.tan(math.radians(frame['fov'])/2))
    scene.render.resolution_y=486;scene.render.resolution_x=round(486*aspect)
    if variant:
        hips=B(frame['instance']['Pelvis']['p'])
        flat=Vector((front[0],front[1],0)).normalized()
        axis=flat.cross(Vector((0,0,1)))
        if variant=='body':
            angle(camera,hips-flat*3+Vector((0,0,.42)),hips)
        if variant=='suit':
            angle(camera,hips-flat*2.5+Vector((0,0,1.75)),hips)
        if variant=='side':
            angle(camera,hips+axis*3.2-flat*.42+Vector((0,0,.24)),hips)
        if variant=='front':
            angle(camera,hips+flat*3.2-axis*.85+Vector((0,0,.23)),hips)
        cam.lens=38;scene.render.resolution_y=640;scene.render.resolution_x=740
    angle(key,4*right-6*front+Vector((0,0,5)),(0,0,0))
    angle(rim,-3*right+3*front+Vector((0,0,1.8)),(0,0,.45))
    scene.render.filepath=str(save);bpy.context.view_layer.update()
    bpy.ops.render.render(write_still=True)
