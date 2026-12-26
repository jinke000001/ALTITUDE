"""Create original tree crowns and branch cutouts, modelled from whorls and leaf sprays."""
import bpy,math as m,random
from mathutils import Vector
from math import cos,sin,pi
from pathlib import Path
root=Path(__file__).resolve().parents[2]
out=root/'.work/next/Canopy';out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.world=bpy.data.worlds.new('Overcast');scene.world.color=(.48,.58,.74)
scene.render.engine='CYCLES';scene.cycles.samples=13;scene.cycles.use_denoising=False
scene.render.resolution_x=768;scene.render.resolution_y=1024
scene.render.resolution_percentage=100;scene.render.film_transparent=True
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
def aim(obj,p): obj.rotation_euler=(Vector(p)-obj.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.light_add(type='SUN',location=(-4,-3,8))
sun=bpy.context.object;sun.data.energy=3.7;sun.data.angle=.24;aim(sun,(0,0,0))
bpy.ops.object.camera_add(location=(0,-26,6));cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=13.14
aim(cam,(0,0,6))
def flush(name,leaves):
    global vs,fs,ix
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vs,[],fs);mesh.update()
    obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    for j,c in enumerate(leaves):
        mat=bpy.data.materials.new(name+str(j));mat.diffuse_color=(*c,1);mat.use_nodes=True;mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*c,1);mesh.materials.append(mat)
    mesh.polygons.foreach_set("material_index",ix)
    print(name,len(vs),len(fs),flush=True)
    scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
    obj.hide_render=True
def tube(a,b,r,R):
    d=(b-a).normalized();x=d.orthogonal().normalized();y=d.cross(x)
    n=len(vs)
    for i in range(5):
        v=x*cos(i*1.256637)+y*sin(i*1.256637);vs.extend([a+r*v,b+R*v])
        k=n+2*i;l=n+2*((i+1)%5);fs.append((k,l,l+1,k+1));ix.append(0)
def leaf(a,b,size,col):
    d=(b-a).normalized();s=d.orthogonal().normalized()
    angle=rr(0,pi);s=(s*cos(angle)+d.cross(s)*sin(angle))*size
    mid=a.lerp(b,.55);k=len(vs);vs.extend([a,mid+s,b,mid-s])
    fs.append((k,k+1,k+2,k+3));ix.append(col)
rr=random.uniform
def spray(base,end,radius,conifer):
    span=end-base
    u=span.cross(Vector((0,0,1))).normalized()
    tube(base,end,.013,.003)
    n=11 if conifer else 8
    for i in range(n):
        t=i/n+rr(0,.08)
        s=base+span*t
        sign=1 if i%2 else -1
        a=s+u*radius*rr(.34,1)*(1.1-t*.6)*sign+Vector((0,0,rr(-.19,.12)))+span*.18
        leaf(s,a,.048,random.randint(1,4))
        for j in range(7):
            b=s.lerp(a,j/7)
            d=b+(a-s)*.43+Vector((rr(-.06,.06),rr(-.06,.06),rr(-.126,.066)))
            leaf(b,d,rr(.018,.048),random.randint(1,4))
def conifer(larch):
    prev=Vector((0,0,0));wiggle=rr(0,6)
    for i in range(1,35):
        t=i/34; p=Vector((.094*sin(t*6+wiggle)*t,.04*cos(t*8+wiggle),t*11.88))
        tube(prev,p,.164*(1-t)+.015,.164*(1-t)+.011);prev=p
        if t<(.23 if larch else .12):continue
        for j in range(random.randint(5,8)):
            ang=j*2.4+i*1.6+rr(-.3,.3)
            reach=(1-t)**.73*(3.3 if larch else 2.95)*rr(.61,1.18)+.078
            arm=Vector((sin(ang),cos(ang),0))*reach
            tip=p+arm+Vector((0,0,rr(-.23,.26)+reach*(-.19 if not larch else .11)))
            mid=p.lerp(tip,.52)+Vector((0,0,-reach*.131))
            tube(p,mid,.036,.024);tube(mid,tip,.024,.009)
            tangent=arm.normalized().cross(Vector((0,0,1)))
            for k in range(int(reach*3+2)):
                t2=k/(reach*3+2)
                origin=p.lerp(mid,t2*2) if t2<.5 else mid.lerp(tip,t2*2-1)
                side=1 if k%2 else -1
                e=origin+arm*.23+tangent*side*rr(.19,.54)+Vector((0,0,rr(-.42,.25) if not larch else rr(-.31,.42)))
                spray(origin,e,.23,True)
def broadleaf():
    tube(Vector((0,0,0)),Vector((.14,0,5)),.22,.115)
    for i in range(13):
        az=i*2.4
        s=Vector((.13,0,rr(2.5,5)))
        e=Vector((cos(az)*rr(1.2,3.3),sin(az)*rr(1.2,3.3),rr(5,9.6)))
        mid=s.lerp(e,.61)+Vector((rr(-.32,.32),rr(-.32,.32),-.41))
        tube(s,mid,.104,.083);tube(mid,e,.083,.031)
        for j in range(11):
            a=mid.lerp(e,rr(.13,1));b=a+Vector((rr(-.87,.87),rr(-.9,.9),rr(.5,1.62)))
            tube(a,b,.031,.008)
            for k in range(16):
                h=b+Vector((rr(-.52,.52),rr(-.5,.5),rr(-.42,.65)))
                spray(b,h,.23,False)
for name,seed,col in [('Fir',912,(.073,.124,.084)),('Larch',421,(.89,.345,.018)),('Maple',611,(.58,.053,.013)),('Bough',338,(.12,.184,.117))]:
    vs=[];fs=[];ix=[];random.seed(seed)
    if name=='Bough':
        cam.data.ortho_scale=4.8; cam.location=(0,-8,2.35);aim(cam,(0,0,2.35))
        tube(Vector((0,0,.03)),Vector((0,0,4.56)),.041,.008)
        for i in range(47):
            t=i/47
            a=Vector((0,0,t*4.5+.04))
            e=a+Vector(((-1)**i*(1.38-t*1.17)*rr(.54,1.16),rr(-.45,.45),rr(.12,.44)))
            spray(a,e,.51,True)
            for t2 in (.21,.54,.77):
                c=a.lerp(e,t2);spray(c,c+Vector((e.x*.18,rr(-.19,.19),rr(.18,.51))),.134,True)
    elif name=='Maple':broadleaf()
    else:conifer(name=='Larch')
    flush(name,[(.105,.061,.032)]+[tuple(x*k for x in col) for k in (.43,.74,1.14,1.62)])
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Models/AlpineForest-002.blend'),compress=True,check_existing=False)
