import sys
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from forge import *

def render(out,views):
    scene=bpy.context.scene
    R=scene.render
    R.engine='CYCLES';R.threads_mode='FIXED';R.threads=2
    scene.cycles.device='CPU';scene.cycles.samples=5;scene.cycles.use_denoising=True
    scene.cycles.max_bounces=2;scene.cycles.diffuse_bounces=1
    R.image_settings.file_format='PNG';R.resolution_percentage=100
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    world=scene.world=bpy.data.worlds.new('Neutral cove')
    world.use_nodes=True;sky=world.node_tree.nodes.get('Background')
    def point(cam,pt):cam.rotation_euler=(V(pt)-cam.location).to_track_quat('-Z','Y').to_euler()
    def area(p,dim,color,power):
        bpy.ops.object.light_add(type='AREA',location=p)
        lamp=bpy.context.object;lamp.data.shape='RECTANGLE';lamp.data.size=dim[0];lamp.data.size_y=dim[1]
        lamp.data.color=color;lamp.data.energy=power;point(lamp,(0,-.45,.76));return lamp
    lamps=[area((-3,-4,5),(4,.97),(1,.87,.71),460),
           area((3.8,.6,4.6),(4.9,1.9),(.58,.72,1),820),
           area((-1,4,4.3),(3,.78),(.96,.93,1),540),
           area((2.65,-4.1,1.3),(.8,1.2),(.89,.82,.76),130)]
    bpy.ops.mesh.primitive_plane_add(size=140,location=(0,0,-.001))
    floor=bpy.context.object
    slate=material('A_3E464F')
    finish=slate.node_tree.nodes.get('Principled BSDF')
    floor.data.materials.append(slate)
    bpy.ops.object.camera_add()
    camera=scene.camera=bpy.context.object
    fixed={'back':((0,-6,.84),2.37),'front':((0,6,.84),2.37),'side':((6,0,.84),4.65),'top':((0,0,7),4.59)}
    dynamic={'rear':((2.99,-7.8,2.42),(0,-.35,.79),62),
      'nose':((-3.92,6.63,2.07),(0,.06,.75),51),
      'chase':((.993,-7.435,2.36),(.016,-.425,.647),57),
      'game':((.993,-7.435,2.36),(-.58,4.36,1.31),22.36),
      'neutral':((-.46,-6.175,2.34),(0,-.09,.76),55),
      'detail':((-1.15,-5.37,1.57),(0,-1.87,.826),57)}
    # Match the game's backface culling when checking an imported FBX.
    if 'cull' in views or 'urpcull' in views:
        shadow_both='urpcull' in views
        views=[v for v in views if v not in ('cull','urpcull')]
        for m in bpy.data.materials:
            if not m.use_nodes or m==slate:continue
            nodes=m.node_tree.nodes;links=m.node_tree.links
            output_node=next((n for n in nodes if n.type=='OUTPUT_MATERIAL'),None)
            if output_node is None or not output_node.inputs[0].links:continue
            shader=output_node.inputs[0].links[0].from_socket
            back=nodes.new('ShaderNodeNewGeometry');trans=nodes.new('ShaderNodeBsdfTransparent');mixer=nodes.new('ShaderNodeMixShader')
            if shadow_both:
                camera_ray=nodes.new('ShaderNodeLightPath')
                gate=nodes.new('ShaderNodeMath');gate.operation='MULTIPLY'
                links.new(back.outputs['Backfacing'],gate.inputs[0])
                links.new(camera_ray.outputs['Is Camera Ray'],gate.inputs[1])
                links.new(gate.outputs[0],mixer.inputs[0])
            else:links.new(back.outputs['Backfacing'],mixer.inputs[0])
            links.new(shader,mixer.inputs[1]);links.new(trans.outputs[0],mixer.inputs[2])
            links.new(mixer.outputs[0],output_node.inputs[0])
    for tag in views:
        mode=tag.split('-')[0];night='night' in tag
        R.resolution_x,R.resolution_y=920,600
        if mode in fixed:
            camera.data.type='ORTHO'
            camera.location,scale=fixed[mode];camera.data.ortho_scale=scale
            if mode=='top':
                camera.rotation_euler=(0,0,0)
                R.resolution_x,R.resolution_y=430,820
            else:
                point(camera,(0,0,.84))
                R.resolution_x,R.resolution_y=(830,368) if mode=='side' else (600,458)
        else:
            pos,aim,lens=dynamic[mode]
            camera.data.type='PERSP';camera.data.lens=lens;camera.location=pos;point(camera,aim)
            if mode=='game':R.resolution_x,R.resolution_y=1280,720
        sky.inputs[0].default_value=(.035,.065,.162,1) if night else (.30,.35,.425,1)
        sky.inputs[1].default_value=.93
        for i,lamp in enumerate(lamps):
            lamp.data.energy=([96,280,465,29] if night else [460,820,540,130])[i]
            lamp.data.color=([(.42,.61,1),(.34,.52,1),(1,.49,.21),(.35,.59,1)] if night else [(1,.87,.71),(.58,.72,1),(.96,.93,1),(.89,.82,.76)])[i]
        finish.inputs['Roughness'].default_value=.23 if night else .56
        scene.view_layers[0].material_override=material('A_858585') if 'clay' in tag else None
        path=out/(tag+'.png')
        if path.exists():raise FileExistsError(path)
        R.filepath=str(path)
        bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    label,model,*views=sys.argv[sys.argv.index('--')+1:]
    out=root/'.work'/'RallyB'/label
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(root/model))
    render(out,views)
