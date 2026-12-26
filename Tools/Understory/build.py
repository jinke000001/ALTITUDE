"""Bake original procedural geometry into alpha-tested foliage cards, with two CPU threads."""
from pathlib import Path
import sys,os,struct,zlib,json,math,gc
sys.dont_write_bytecode=True
source=Path(__file__).resolve().parent
sys.path.insert(0,str(source))
from mesh import *
from conifer import conifer

def pack(path,rgba):
    # A straight-alpha PNG with pigment extending beyond the silhouette.
    # Crucial when Unity downsamples the blades and generates mip levels.
    def chunk(kind,payload):
        return struct.pack('>I',len(payload))+kind+payload+struct.pack('>I',zlib.crc32(kind+payload)&0xffffffff)
    h,w=rgba.shape[:2]
    body=b''.join(b'\0'+scan.tobytes() for scan in rgba)
    blob=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))
    blob+=chunk(b'sRGB',b'\0')+chunk(b'IDAT',zlib.compress(body,7))+chunk(b'IEND',b'')
    with path.open('xb') as f:f.write(blob)

def write_bake(scene,name,res,out):
    target=out/(name+'.exr')
    scene.render.filepath=str(target)
    bpy.ops.render.render(write_still=True)
    bake=bpy.data.images.load(str(target),check_existing=False)
    rgba=np.empty(res*res*4,dtype=np.float32)
    bake.pixels.foreach_get(rgba)
    rgba=rgba.reshape(res,res,4)[::-1].copy()
    alpha=np.clip(rgba[:,:,3],0,1)
    payload=np.maximum(0,rgba[:,:,:3]/np.maximum(alpha[:,:,None],.00001))
    # Preserve sub-pixel clusters without filling spaces between twigs.
    rgba[:,:,3]=np.sqrt(alpha)*.48+alpha*.52
    rgba[:,:,:3]=np.where(payload>.0031308,np.power(payload,1/2.4)*1.055-.055,12.92*payload)
    pixels=np.clip(rgba*255+.5,0,255).astype(np.uint8)
    col=pixels[:,:,:3].copy()
    good=alpha>.015
    for j in [1,1,1,1,2,4,8,16,32,64,128]:
        # Edge extension only into completely transparent texels.
        if good.all():break
        for axis in [0,1]:
            for step in [j,-j]:
                aa=slice(step,None) if step>0 else slice(None,step)
                bb=slice(None,-step) if step>0 else slice(-step,None)
                a=(aa,slice(None)) if axis==0 else (slice(None),aa)
                b=(bb,slice(None)) if axis==0 else (slice(None),bb)
                fill=good[b]&~good[a]
                col[a][fill]=col[b][fill]
                good[a]|=fill
    pixels[:,:,:3]=col
    pack(out/(name+'.png'),pixels)
    bpy.data.images.remove(bake)
    y,x=np.where(pixels[:,:,3]>74)
    info=dict(width=res,height=res,bounds=[int(x.min()),int(y.min()),int(x.max()),int(y.max())],
              bottom_center=int(pixels[-1,res//2,3]),coverage=round(len(x)/(res*res),4),
              mean_rgb=[round(float(w),2) for w in col[y,x].mean(axis=0)],
              dark_edges=int((pixels[:,:,:3].max(axis=2)==0).sum()))
    return info

def setup(res,samples):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    render=scene.render
    render.engine='CYCLES'
    render.threads_mode='FIXED';render.threads=2
    scene.cycles.device='CPU';scene.cycles.samples=samples
    scene.cycles.use_denoising=False
    scene.cycles.use_adaptive_sampling=False
    scene.cycles.max_bounces=1;scene.cycles.diffuse_bounces=1
    scene.cycles.filter_width=1.16
    render.film_transparent=True
    render.image_settings.file_format='OPEN_EXR'
    render.image_settings.color_mode='RGBA';render.image_settings.color_depth='16'
    render.resolution_x=res;render.resolution_y=res;render.resolution_percentage=100
    scene.view_settings.view_transform='Standard'
    world=scene.world=bpy.data.worlds.new('Blue skylight')
    world.use_nodes=True
    sky=world.node_tree.nodes.get('Background')
    sky.inputs[0].default_value=(.83,.91,1,1)
    sky.inputs[1].default_value=.83
    bpy.ops.object.camera_add(location=(0,-4,.5),rotation=(pi/2,0,0))
    cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO';cam.data.ortho_scale=1
    for idx,(direction,color,strength) in enumerate([
            ((-.42,-.7,.76),(1,.895,.72),2.65),((.97,.56,.78),(1,.86,.52),1.8)]):
        bpy.ops.object.light_add(type='SUN',location=direction)
        sun=bpy.context.object
        sun.rotation_euler=(-V(direction)).to_track_quat('-Z','Y').to_euler()
        sun.data.color=color;sun.data.energy=strength;sun.data.angle=math.radians(14 if idx else 9)
    m=bpy.data.materials.new('Leaf pigment')
    m.use_nodes=True
    nodes=m.node_tree.nodes;links=m.node_tree.links
    nodes.clear()
    def node(typ,xy):
        n=nodes.new(typ);n.location=xy;return n
    output=node('ShaderNodeOutputMaterial',(600,0))
    attr=node('ShaderNodeAttribute',(-260,0));attr.attribute_name='Pigment'
    surface=node('ShaderNodeBsdfDiffuse',(0,140))
    emit=node('ShaderNodeEmission',(0,-140))
    blend=node('ShaderNodeMixShader',(320,0))
    blend.inputs[0].default_value=.24
    links.new(attr.outputs['Color'],surface.inputs['Color'])
    links.new(attr.outputs['Color'],emit.inputs['Color'])
    links.new(surface.outputs[0],blend.inputs[1]);links.new(emit.outputs[0],blend.inputs[2]);links.new(blend.outputs[0],output.inputs[0])
    return scene,m

def one(name,out,preview=False):
    branch=name.startswith(('Pine','Larch'))
    res=(512 if preview else 1024) if branch else (256 if preview else 512)
    scene,m=setup(res,4 if preview else 12)
    seed=716058+sum(ord(c)*(i+11) for i,c in enumerate(name))
    rng.seed(seed)
    g=Botany()
    if branch:conifer(g,name.startswith('Larch'),int(name.endswith('B')))
    else:
        import floorplants
        floorplants.build(name,g)
    plant,aspect=g.make(name,m)
    props=dict(name=name,seed=seed,vertices=len(g.pts),faces=len(g.faces),aspect=round(aspect,4))
    del g;gc.collect()
    plant['Width per height']=aspect
    plant['Seed']=seed
    for obj in bpy.context.view_layer.objects:obj.select_set(False)
    plant.select_set(True);bpy.context.view_layer.objects.active=plant
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True,check_existing=False)
    props.update(write_bake(scene,name,res,out))
    print('PLANT',json.dumps(props),flush=True)
    (out/(name+'.json')).write_text(json.dumps(props,indent=2)+'\n')

if __name__=='__main__':
    label,*names=sys.argv[sys.argv.index('--')+1:]
    out=(source.parents[1]/'.work'/'Understory'/label).resolve()
    for name in names:one(name,out,label.startswith('draft'))
