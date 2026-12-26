"""Render cards in a new neutral Blender studio. Uses the same alpha thresholds as Forest.shader."""
import sys,json,math
from pathlib import Path
from math import pi,cos,sin
from mathutils import Vector as V
import bpy
import random
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parents[2]
key,view,*names=sys.argv[sys.argv.index('--')+1:]
src=root/'.work'/'Understory'/key
output=src/(view+'.png')
assert not output.exists()
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
render=scene.render;render.engine='CYCLES';render.threads_mode='FIXED';render.threads=2
scene.cycles.samples=5;scene.cycles.device='CPU';scene.cycles.use_denoising=False
scene.cycles.max_bounces=0;scene.cycles.transparent_max_bounces=48
scene.cycles.filter_width=1.19;scene.view_settings.view_transform='Standard'
render.image_settings.file_format='PNG';render.image_settings.color_mode='RGB'
render.resolution_percentage=100
render.filepath=str(output)
bpy.ops.object.camera_add(location=(0,-6,0),rotation=(pi/2,0,0))
cam=scene.camera=bpy.context.object
cam.data.type='ORTHO'
world=scene.world=bpy.data.worlds.new('Paper')
world.color=(.11,.12,.14)
def shader(name,color=None):
    material=bpy.data.materials.new(name)
    material.use_nodes=True
    nodes=material.node_tree.nodes;links=material.node_tree.links
    nodes.clear()
    out=nodes.new('ShaderNodeOutputMaterial')
    emit=nodes.new('ShaderNodeEmission')
    if color:
        emit.inputs['Color'].default_value=(*color,1)
        links.new(emit.outputs[0],out.inputs[0])
        return material
    image=nodes.new('ShaderNodeTexImage')
    image.image=bpy.data.images.load(str(src/(name+'.png')))
    image.image.alpha_mode='STRAIGHT'
    image.extension='EXTEND'
    links.new(image.outputs[0],emit.inputs['Color'])
    alpha=nodes.new('ShaderNodeMath');alpha.operation='GREATER_THAN';alpha.inputs[1].default_value=.29
    links.new(image.outputs[1],alpha.inputs[0])
    mask=nodes.new('ShaderNodeMixShader');links.new(alpha.outputs[0],mask.inputs[0])
    transp=nodes.new('ShaderNodeBsdfTransparent')
    links.new(transp.outputs[0],mask.inputs[1]);links.new(emit.outputs[0],mask.inputs[2]);links.new(mask.outputs[0],out.inputs[0])
    return material

def quad(a,b,c,d,mat):
    geo=bpy.data.meshes.new('Plant card')
    geo.from_pydata([a,b,c,d],[],[(0,1,2,3)])
    uv=geo.uv_layers.new(name='UVMap')
    for i,p in enumerate(((0,0),(0,1),(1,1),(1,0))):uv.data[i].uv=p
    geo.materials.append(mat)
    plant=bpy.data.objects.new('Card',geo)
    bpy.context.collection.objects.link(plant)

materials={name:shader(name) for name in names}
sizes={name:json.loads((src/(name+'.json')).read_text())['aspect'] for name in names}
def post(name,x,y,z,h,angle=0,aspect=None):
    side=V((cos(angle),sin(angle),0))*h*.5*(aspect or sizes[name])
    base=V((x,y,z));tip=base+V((0,0,h))
    quad(base-side,tip-side,tip+side,base+side,materials[name])
if view.startswith('layout'):
    render.resolution_x=1260;render.resolution_y=round(1260/len(names)*1.12)
    cam.data.ortho_scale=len(names)
    for i,name in enumerate(names):
        x=(i-(len(names)-1)*.5)
        post(name,x,0,-.48,.96,0,1)
elif view.startswith('wide'):
    render.resolution_x=1080;render.resolution_y=540
    cam.data.ortho_scale=2
    for i,name in enumerate(names):
        x=(i-.5)
        post(name,x,0,-.475,.95,0,1)
elif view.startswith('field'):
    render.resolution_x=1248;render.resolution_y=576
    cam.data.ortho_scale=4.8
    cam.location=(0,-5.8,1.89)
    cam.rotation_euler=(V((0,0,.83))-cam.location).to_track_quat('-Z','Y').to_euler()
    ground=shader('earth',(.073,.046,.031))
    quad((-10,10,0),(-10,-8,0),(10,-8,0),(10,10,0),ground)
    rng=random.Random(671)
    for i,name in enumerate(names):
        x=(i-(len(names)-1)*.5)*1.42
        for j in range(5):
            a=rng.uniform(-.38,.38)+x
            b=rng.uniform(-.26,.31)
            h=rng.uniform(.45,.92)
            yaw=rng.random()*pi
            for ang in (yaw,yaw+pi/2):post(name,a,b,-.024,h,ang)
        post(name,x,1,0,1.14)
else:raise ValueError(view)
bpy.ops.render.render(write_still=True)
