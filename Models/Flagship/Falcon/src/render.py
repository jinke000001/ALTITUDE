"""ALTITUDE offline review. Opens only the saved asset in a new factory process.
Stage, lights, camera and environment live in memory, never in the delivery meshes.
"""
import sys,random
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from common import *
args=sys.argv[sys.argv.index('--')+1:];asset,rev,mode=args[:3];out=ROOT/asset/rev
car=asset=='R2';quick=mode in ('draft','scout')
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
    floor=bpy.context.object;floor.name='StudioGround';floor.data.materials.append(material('A_858B92'))
    bs=floor.data.materials[0].node_tree.nodes.get('Principled BSDF')
    for k,v in [('Metallic',.04),('Roughness',.49),('Coat Weight',.1)]:bs.inputs[k].default_value=v
    a=1 if car else 2.3
    if not car:sc.view_settings.exposure=-.54
    for pos,w,h,energy,col in [((-3.4,-2.7,5.2),4.8,2.5,490,(1,.933,.84)),((4,1.7,4),4.9,1.3,690,(.86,.92,1)),((.1,4.6,2.7),3.2,1.3,315,(1,.975,.93)),((2.9,-5,2.6),2.9,1.8,167,(.84,.912,1)),((-.6,.4,6),2.9,5.3,405,(1,1,1)),((-4.15,.9,1.8),3.2,.43,155,(.89,.957,1))]:
        area(V(pos)*a,(0,0,.53 if car else 0),energy*a*a,w*a,h*a,col)
def review(name):
    if car:
        return {'rear':((0,-8.4,1.20),(0,-.3,.68),74,3.04),'side':((45,0,3.1),(0,0,.672),65,5.16),'threequarter':((4.54,-6.26,2.57),(0,-.23,.665),58,None),'front':((-4.6,6.62,2.73),(0,.17,.66),59,None)}[name]
    return {'front':((0,81,7.54),(0,-.7,.154),59,12.66),'rear':((0,-90,4.96),(0,-.25,.16),50,12.45),'side':((69,-1.,4.261),(0,-1.024,.183),55,9.04),'threequarter':((9.68,13.06,5.71),(0,-.32,-.16),50,None),'belly':((-3.5,-7,-17),(0,-1.23,-.02),45,14.14)}[name]
def snap(name):
    sc.render.filepath=str(out/('draft' if quick else 'previews')/(name+'.png'))
    bpy.ops.render.render(write_still=True)
def main():
    if mode in ('draft','studio'):
        studio()
        for n in (args[3:] or (['threequarter','rear','side','front'] if car else ['threequarter','side','rear','front','belly'])):
            cam=camera(*review(n))
            bpy.data.objects['StudioGround'].hide_render=(n=='belly')
            if n=='belly':area((-2,-4,-9),(0,-.7,0),3480,7,6,(1,.925,.805))
            if not car and n=='threequarter':cam.data.shift_x=-.053;cam.data.shift_y=.034
            snap(n)
    else:
        sc.render.resolution_x,sc.render.resolution_y=(960,540) if quick else (1920,1080)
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
def alpine():
    # A continuous terrain mesh, carved river, finite-distance haze, and distant ranges.
    from mathutils import noise
    random.seed(11)
    from math import exp
    def ground_mat():
        m=setmat('A_2B4952',0,.91,0)
        nt=m.node_tree;nd=nt.nodes;wire=nt.links.new
        def node(name):return nd.new('ShaderNode'+name)
        def math2(op,a,b):
            v=node('Math');v.operation=op
            for i,o in enumerate((a,b)):
                if isinstance(o,(float,int)):v.inputs[i].default_value=o
                else:wire(o,v.inputs[i])
            return v.outputs[0]
        def ramp(v,colors):
            ra=node('ValToRGB');r=ra.color_ramp;r.interpolation='EASE'
            for i,(k,c) in enumerate(colors):
                el=r.elements[i] if i<2 else r.elements.new(k);el.position=k;el.color=linear(c)
            wire(v,ra.inputs[0]);return ra.outputs[0]
        geo=node('NewGeometry');split=node('SeparateXYZ');wire(geo.outputs['Position'],split.inputs[0])
        slo=node('SeparateXYZ');wire(geo.outputs['Normal'],slo.inputs[0])
        def terrain_noise(freq,detail):
            nn=node('TexNoise');wire(geo.outputs['Position'],nn.inputs[0]);nn.inputs['Scale'].default_value=freq;nn.inputs['Detail'].default_value=detail;nn.inputs['Roughness'].default_value=.655
            return nn.outputs['Fac']
        base=terrain_noise(.021,6)
        fine=terrain_noise(.591,4)
        z=math2('ADD',math2('MULTIPLY',split.outputs['Z'],.00445),.423)
        z=math2('ADD',z,math2('MULTIPLY',base,.401))
        z=math2('ADD',z,math2('MULTIPLY',fine,.101))
        z=math2('ADD',z,math2('MULTIPLY',math2('SUBTRACT',1.,slo.outputs['Z']),.25))
        col=ramp(z,[(0.,'192E31'),(.159,'1E3834'),(.27,'2E4335'),(.44,'435952'),(.603,'747270'),(.735,'959393'),(.856,'EAE6DC'),(.976,'FBFCFF')])
        p=nd.get('Principled BSDF');wire(col,p.inputs['Base Color']);p.inputs['Specular IOR Level'].default_value=.26
        bump=node('Bump');wire(fine,bump.inputs['Height']);bump.inputs['Distance'].default_value=.362;bump.inputs['Strength'].default_value=.59
        wire(bump.outputs['Normal'],p.inputs['Normal'])
        cam=node('CameraData')
        dist=math2('MULTIPLY',cam.outputs["View Distance"],.00051)
        fogcol=ramp(dist,[(0,'607F89'),(.42,'7D9DB0'),(.803,'E2B39D'),(1,'FDD4B8')])
        emission=node('Emission');wire(fogcol,emission.inputs[0]);emission.inputs[1].default_value=1.242
        mix=node('MixShader');wire(math2('MINIMUM',.948,math2('ADD',dist,.042)),mix.inputs[0]);wire(p.outputs[0],mix.inputs[1]);wire(emission.outputs[0],mix.inputs[2])
        wire(mix.outputs[0],nd.get('Material Output').inputs[0])
        return m
    def ground(x,y):
        center=.23*y+74*sin(.0111*y+.448)+24*sin(.0247*y-1.08)
        d=abs(x-center)
        rugged=noise.ridged_multi_fractal(V((x/161,y/157,3.71)),.935,2.15,6,1.041,2.08)
        b=noise.fractal(V((x/431,y/536,1.341)),.82,2.17,6)
        cut=ss((d-24)/207)
        z=-196+.133*d+min(20,.321*d)
        z+=cut*(69+rugged*43+57*b)+min(1,d/58)*rugged*5.76+noise.fractal(V((x/22,y/24,1.6)),.824,2.025,4)*1.82
        z+=ss((y-622)/396)*(59+21*b+28*rugged)
        z+=ss((y-1013)/720)*(25+12*rugged)
        return z
    nx=312 if quick else 483;ny=276 if quick else 446
    verts=[];faces=[]
    for j in range(ny):
        y=39+1750*(j/(ny-1))**1.574
        for i in range(nx):
            x=y*.192+(2*i/(nx-1)-1)*(116+y*.776)
            verts.append((x,y,ground(x,y)))
            if i and j:
                v=len(verts)-1;faces.append((v-nx-1,v-nx,v,v-1))
    def mountain(name,verts,faces,m,smooth=True):
        me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.materials.append(m);me.polygons.foreach_set("use_smooth",[smooth]*len(faces));me.update()
        ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob);return ob
    mountain('Alpine',verts,faces,ground_mat())
    lake=setmat('A_487A7C',.13,.265,.381,.148)
    p=lake.node_tree.nodes.get('Principled BSDF')
    p.inputs['Coat Roughness'].default_value=.184
    mountain('Water',[(-1000,1,-181),(1000,1,-181),(1000,1888,-181),(-1000,1888,-181)],[(0,1,2,3)],lake)
    v=[];f=[]
    for j in range(20800 if quick else 55800):
        y=random.uniform(263,722);x=random.uniform(-.475,.824)*y
        z=ground(x,y)
        if z< -180.85 or z>-74 or (z+128)/86+random.random()*.458+noise.fractal(V((x/30,y/38,.903)),.831,2.19,3)*.26>.958:continue
        height=random.uniform(1.226,3.591);radius=height*.262
        idx=len(v)
        v.extend([(x+radius*cos(t),y+radius*sin(t),z-.643) for t in ring(4)]+[(x,y,z+height)])
        f.extend([(idx+i,idx+(i+1)%4,idx+4) for i in range(4)])
    mountain('Larch',v,f,setmat('A_324844',0,.941,0,.486),False)
def flight():
    # One frozen turn. Transform all parts as a rigid assembly, then apply local controls.
    bank=Matrix.Rotation(radians(19),4,'Y')
    for o in list(sc.objects):
        act={'AileronL':(-8,'X'),'AileronR':(8,'X'),'Elevator':(4,'X'),'Rudder':(-4,'Z')}.get(o.name)
        trans=bank@o.matrix_world
        if act:trans=trans@Matrix.Rotation(radians(act[0]),4,act[1])
        o.matrix_world=trans
    prop=bpy.data.objects['Propeller'];prop.rotation_mode='XYZ'
    for frame,angle in [(0,-102),(1,19),(2,140)]:
        prop.rotation_euler[1]=radians(angle);prop.keyframe_insert(data_path='rotation_euler',index=1,frame=frame)
    sc.frame_set(1);sc.render.use_motion_blur=True;sc.render.motion_blur_shutter=.75
    cam=camera((-5.35,-16.02,3.76),(0,-.75,.822),42.85)
    cam.data.clip_end=6500;cam.data.dof.use_dof=True;cam.data.dof.focus_distance=16.71;cam.data.dof.aperture_fstop=1.485
    nt=sc.world.node_tree
    sky=nt.nodes.new('ShaderNodeTexSky');sky.sky_type='MULTIPLE_SCATTERING';sky.sun_elevation=radians(13.6);sky.sun_rotation=radians(-71);sky.sun_disc=False;sky.altitude=1173
    nt.links.new(sky.outputs[0],world.inputs[0]);world.inputs[1].default_value=.341
    sun=bpy.data.lights.new('Alpenglow','SUN');sun.energy=3.399;sun.color=(1.,.759,.553);sun.angle=.084
    o=bpy.data.objects.new('Alpenglow',sun);sc.collection.objects.link(o);o.location=(-69,-57,57);point(o,(0,0,0))
    area((4.2,-3.9,6.6),(0,0,0),489,6,4,(.731,.877,1))
    area((-6,4,3.7),(0,0,0),543,5,2,(1,.711,.371))
    sc.view_settings.exposure=-.322
    alpine()
if __name__=='__main__':main()
