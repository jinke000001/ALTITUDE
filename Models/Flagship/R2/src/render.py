"""ALTITUDE offline review. Opens only the saved asset in a new factory process.
Stage, lights, camera and environment live in memory, never in the delivery meshes.
"""
import sys,random
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from common import *
args=sys.argv[sys.argv.index('--')+1:];asset,rev,mode=args[:3];out=ROOT/asset/rev
car=asset=='R2';quick=mode=='draft'
bpy.ops.wm.open_mainfile(filepath=str(out/(asset+'.blend')),use_scripts=False)
sc=bpy.context.scene
sc.render.engine='CYCLES'
try:
    cp=bpy.context.preferences.addons['cycles'].preferences
    cp.compute_device_type='OPTIX';cp.refresh_devices()
    for d in cp.devices:d.use=d.type=='OPTIX'
    if any(d.use for d in cp.devices):sc.cycles.device='GPU'
except Exception:pass
sc.cycles.samples=8 if quick else 36
sc.cycles.use_denoising=True;sc.cycles.use_adaptive_sampling=True
sc.cycles.adaptive_threshold=.052 if quick else .019
sc.cycles.max_bounces=6;sc.cycles.glossy_bounces=3
sc.cycles.sample_clamp_indirect=6
sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGB'
sc.render.resolution_x,sc.render.resolution_y=(960,600) if quick else (1920,1200)
sc.render.use_persistent_data=True
sc.render.use_stamp_filename=False
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
sc.world.use_nodes=True;world=sc.world.node_tree.nodes.get('Background')
world.inputs[0].default_value=(.42,.496,.61,1);world.inputs[1].default_value=.56
def point(o,target):o.rotation_euler=(V(target)-o.location).to_track_quat('-Z','Y').to_euler()
def area(loc,target,power,w,h,color=(1,1,1),kind='AREA'):
    l=bpy.data.lights.new('Studio',kind);l.energy=power;l.color=color
    if kind=='AREA':l.shape='RECTANGLE';l.size=w;l.size_y=h
    else:l.shadow_soft_size=w
    o=bpy.data.objects.new('Light',l);sc.collection.objects.link(o);o.location=loc;point(o,target)
    return o
def camera(loc,aim,lens=52,scale=None):
    d=bpy.data.cameras.new('Review');o=bpy.data.objects.new('Review',d);sc.collection.objects.link(o)
    o.location=loc;point(o,aim);sc.camera=o;d.lens=lens;d.clip_end=1200
    if scale:d.type='ORTHO';d.ortho_scale=scale
    return o
def studio():
    h=0 if car else min((o.matrix_world@v.co).z for o in sc.objects if o.type=='MESH' for v in o.data.vertices)
    bpy.ops.mesh.primitive_plane_add(size=850,location=(0,0,h-.001))
    floor=bpy.context.object;floor.data.materials.append(material('A_858B92'))
    bs=floor.data.materials[0].node_tree.nodes.get('Principled BSDF')
    for k,v in [('Metallic',.04),('Roughness',.49),('Coat Weight',.1)]:bs.inputs[k].default_value=v
    a=1 if car else 2.3
    for pos,w,h,energy,col in [((-3.4,-2.7,5.2),4.8,2.5,490,(1,.933,.84)),((4,1.7,4),4.9,1.3,690,(.86,.92,1)),((.1,4.6,2.7),3.2,1.3,315,(1,.975,.93)),((2.9,-5,2.6),2.9,1.8,167,(.84,.912,1)),((-.6,.4,6),2.9,5.3,405,(1,1,1)),((-4.15,.9,1.8),3.2,.43,155,(.89,.957,1))]:
        area(V(pos)*a,(0,0,.53 if car else 0),energy*a*a,w*a,h*a,col)
def review(name):
    if car:
        return {'rear':((0,-8.4,1.20),(0,-.3,.68),74,3.04),'side':((45,0,3.1),(0,0,.672),65,5.16),'threequarter':((4.54,-6.26,2.57),(0,-.23,.665),58,None),'front':((-4.6,6.62,2.73),(0,.17,.66),59,None)}[name]
    return {'rear':((0,-20,1.14),(0,-.25,-.14),50,12.45),'side':((18,-.2,1.51),(0,-1.35,-.06),55,9.04),'threequarter':((9.68,13.06,5.71),(0,-.32,-.16),49,None),'belly':((-5,-9,-13),(0,-.82,-.12),45,13.0)}[name]
def snap(name):
    sc.render.filepath=str(out/('draft' if quick else 'previews')/(name+'.png'))
    bpy.ops.render.render(write_still=True)
def main():
    if mode in ('draft','studio'):
        studio()
        for n in (args[3:] or (['threequarter','rear','side','front'] if car else ['threequarter','side','rear','belly'])):
            camera(*review(n));snap(n)
    else:
        sc.render.resolution_x,sc.render.resolution_y=1920,1080
        if car:rain()
        else:flight()
        snap('chase')

def glow():
    nt=bpy.data.node_groups.new('Lens','CompositorNodeTree')
    sc.compositing_node_group=nt
    nt.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
    src=nt.nodes.new('CompositorNodeRLayers');node=nt.nodes.new('CompositorNodeGlare');out=nt.nodes.new('NodeGroupOutput')
    for k,v in [('Type','Fog Glow'),('Quality','High'),('Threshold',1.18),('Strength',.46),('Size',.456)]:node.inputs[k].default_value=v
    nt.links.new(src.outputs['Image'],node.inputs['Image']);nt.links.new(node.outputs[0],out.inputs[0])
def setmat(name,metal,rough,coat,emit=0):
    m=material(name);p=m.node_tree.nodes.get('Principled BSDF')
    for k,v in [('Metallic',metal),('Roughness',rough),('Coat Weight',coat),('Emission Strength',emit)]:p.inputs[k].default_value=v
    return m
def rain():
    random.seed(27)
    cam=camera((.032,-7.67,2.31),(0,0,.81),39.5)
    cam.data.dof.use_dof=True;cam.data.dof.focus_distance=6.13;cam.data.dof.aperture_fstop=1.84
    world.inputs[0].default_value=(.065,.138,.265,1);world.inputs[1].default_value=.42
    mat=setmat('A_282F39',.11,.205,.56)
    nt=mat.node_tree;pr=nt.nodes.get('Principled BSDF');co=nt.nodes.new('ShaderNodeTexCoord')
    mapping=nt.nodes.new('ShaderNodeVectorMath');mapping.operation='MULTIPLY'
    mapping.inputs[1].default_value=(1,1.83,1)
    nt.links.new(co.outputs['Object'],mapping.inputs[0])
    def noise(scale,detail):
        n=nt.nodes.new('ShaderNodeTexNoise')
        nt.links.new(mapping.outputs[0],n.inputs['Vector'])
        n.inputs['Scale'].default_value=scale;n.inputs['Detail'].default_value=detail
        return n.outputs['Fac']
    def gradient(value,lo,hi,a,b):
        nd=nt.nodes.new('ShaderNodeValToRGB');r=nd.color_ramp.elements
        for pt,pos,k in [(r[0],lo,a),(r[1],hi,b)]:pt.position=pos;pt.color=(k,k,k,1)
        nt.links.new(value,nd.inputs[0]);return nd.outputs[0]
    var=noise(.85,6)
    nt.links.new(gradient(var,.35,.69,.127,.58),pr.inputs['Roughness'])
    nt.links.new(gradient(var,.31,.64,.064,.358),pr.inputs['Coat Roughness'])
    bump=nt.nodes.new('ShaderNodeBump');nt.links.new(noise(62,3),bump.inputs['Height'])
    bump.inputs['Distance'].default_value=.014;bump.inputs['Strength'].default_value=.26
    nt.links.new(bump.outputs[0],pr.inputs['Normal']);nt.links.new(bump.outputs[0],pr.inputs['Coat Normal'])
    stage=Mesh('Road')
    road='A_282F39';edge='A_C8D6DC';rail='A_394854';reflect='A_FF872C'
    setmat(edge,.02,.275,.3,.08);setmat(rail,.62,.29,.42);setmat(reflect,.09,.195,.2,3.7)
    def shift(y):return .009*max(y-1,0)**2
    def pos(x,y,z):return (x+shift(y),y,z)
    yy=seq(-16,98,152)
    stage.grid([[pos(x,y,-.002) for x in (-12,12)] for y in yy],road,Z)
    for s in (-1,1):
        stage.grid([[pos(s*x,y,.0002) for x in [2.83,2.95]] for y in yy],edge,Z)
        stage.grid([[pos(s*x,y,h) for x,h in [(3.44,.32),(3.416,.371),(3.477,.435),(3.416,.511),(3.44,.55)]] for y in yy],rail,(-s,0,.26),smooth=False)
        for y in range(-8,54,2):
            stage.box(pos(s*3.52,y,.33),(.082,.066,.665),rail)
            stage.box(pos(s*3.43,y,.623),(.088,.044,.124),rail)
            stage.box(pos(s*3.424,y-.029,.628),(.063,.012,.078),reflect if s<0 else edge)
            if y%6==0:
                stage.box(pos(s*2.754,y,.008),(.062,.112,.012),reflect)
        for y in range(4,70,12):
            stage.tube([pos(s*3.86,y,0),pos(s*3.86,y,4.25),pos(s*3.76,y,4.44),pos(s*2.52,y,4.52)],.048,rail,8)
            stage.box(pos(s*2.397,y,4.49),(.624,.196,.063),'Filament')
            area(pos(s*2.39,y,4.35),pos(0,y+1,0),315,1.6,.28,(1,.584,.27) if s<0 else (.38,.729,1))
        for j in range(115):
            y=random.uniform(-8,72);x=random.uniform(6.1,16)
            h=random.uniform(4,13)
            stage.box(pos(s*x,y,0),(.19,.23,h),'Shadow')
            for i in range(8):
                rad=1.98-.166*i
                at=V(pos(s*x,y,h*(.026+i*.117)))
                stage.grid([[at+V((r*cos(t),r*sin(t),z))+V((random.uniform(-1,1),random.uniform(-1,1),random.uniform(-1,1)))*.19 for t in ring(13)] for r,z in [(rad*.8,-.26),(rad,0),(.45*rad,1.71),(.08,2.83)]],'A_101E25',wrap=True)
        stage.grid([[pos(s*x,y,z) for x,z in [(3.77,-.02),(6.46,1.41),(18.8,random.uniform(2,10))]] for y in yy],'A_101E25',Z)
    tm=setmat('A_101E25',0,.92,0)
    tm.node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=.028
    stage.finish()
    area((2.74,1.6,5.6),(0,0,.2),394,4.35,.54,(.53,.758,1))
    area((-3.18,-1.88,2.82),(0,0,.44),247,1.72,3.9,(.388,.704,1))
    area((3.7,-1.05,2.31),(0,-1,.45),197,1.25,2.71,(1,.635,.31))
    area((0,-5,3.78),(0,-2,.55),117,3.5,1.6,(.6,.786,1))
    for s in (-1,1):
        area((.553*s,-2.189,.643),(.61*s,-3.28,.03),19,.43,.055,(1,.014,.026))
        area((.59*s,2.124,.48),(.79*s,8.04,0),364,.485,.166,(.57,.852,1))
    setmat('Stop',.12,.17,.52,6.8)
    shimmer=Mesh('Drizzle')
    setmat('A_A2BDCE',.34,.22,.5,.39)
    for j in range(2600):
        x=random.uniform(-4.5,4.5);y=random.uniform(-6.,10);z=random.uniform(.01,4.4)
        if abs(x)<1.11 and -2.2<y<2.2 and z<1.42:continue
        k=random.uniform(.026,.124)
        shimmer.tube([(x,y,z),(x-.18*k,y+.29*k,z+k)],.00039,'A_A2BDCE',3)
    shimmer.finish()
    glow()
if __name__=='__main__':main()
