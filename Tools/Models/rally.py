"""Blender 5.3. Original ZY-4 short wheelbase hillclimb hatch. Local forward +Y."""
import bpy, math as m, os,sys
from pathlib import Path
from mathutils import Vector, Euler, Matrix
from math import sin,cos,pi,sqrt
root=Path(__file__).resolve().parents[2]
out=root/'Assets/Altitude/Resources/Models';out.mkdir(exist_ok=True)
evidence=root/'Evidence/Models'
rev=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else '001'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
def rgb(u):
    return tuple((int(u[i:i+2],16)/255)**2.2 for i in (0,2,4))
colors={'Ivory':'F2EEE1','Stripe':'E94717','Glass':'1B293B','Gasket':'111621','Trim':'23252B','Carbon':'181B22','Alu':'AAB2BD','Shadow':'070910','Stop':'FF1003','Filament':'FF5924','Claret':'64181C','Indicator':'FF7D14','Lens':'D7EDFF','Steel':'566270','Tyre':'202025','Mud':'98291D','Wheel':'D9DDE0','Decal':'DCD5BC','Seat':'42454C'}
mats={}
for key,hexcode in colors.items():
    col=rgb(hexcode)
    mat=bpy.data.materials.new(key);mat.diffuse_color=(*col,1)
    mat.use_nodes=True
    b=mat.node_tree.nodes.get("Principled BSDF");b.inputs['Base Color'].default_value=(*col,1)
    b.inputs['Roughness'].default_value=.25 if key in ['Ivory','Stripe','Glass'] else .51
    if key in ('Alu','Steel','Wheel'):b.inputs['Metallic'].default_value=.75
    if key in ('Stop','Filament','Lens'):
        b.inputs['Emission Color'].default_value=(*col,1)
        b.inputs['Emission Strength'].default_value=4 if key!='Filament' else 11
    mats[key]=mat
group='Shell'
parts={}
def geo(name,vs,fs,mat,bev=0,smooth=False,flip=False):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vs,[],[tuple(reversed(f)) for f in fs] if flip else fs);mesh.update()
    obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    for key in (mat if isinstance(mat,list) else [mat]):mesh.materials.append(mats[key])
    for face in mesh.polygons:face.use_smooth=smooth
    if bev:
        b=obj.modifiers.new('Edge radii','BEVEL'); b.width=bev;b.segments=3;b.harden_normals=True;b.limit_method='ANGLE';b.angle_limit=.34
        w=obj.modifiers.new('Weighted highlights','WEIGHTED_NORMAL');w.keep_sharp=True
    parts.setdefault(group,[]).append(obj)
    return obj
def box(name,loc,sz,mat,bevel=0,rot=(0,0,0)):
    q=rot if isinstance(rot,Matrix) else Euler(rot).to_matrix()
    pts=[Vector(loc)+q@Vector((u*sz[0]/2,v*sz[1]/2,w*sz[2]/2)) for w in [-1,1] for v in [-1,1] for u in [-1,1]]
    return geo(name,pts,[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(4,5,7,6),(0,2,3,1)],mat,bevel)
def rod(name,start,end,r,mat,steps=12,bevel=0):
    a=Vector(start);b=Vector(end);axis=(b-a).normalized();t=axis.orthogonal().normalized();u=axis.cross(t)
    pts=[p+r*(cos(i*2*pi/steps)*t+sin(i*2*pi/steps)*u) for p in (a,b) for i in range(steps)]
    faces=[(i,(i+1)%steps,(i+1)%steps+steps,i+steps)for i in range(steps)]
    faces+=[tuple(range(steps-1,-1,-1)),tuple(range(steps,steps*2))]
    return geo(name,pts,faces,mat,bevel)
def beam(name,p,q,w,d,mat,bevel=0):
    a=Vector(p);b=Vector(q);rot=(b-a).normalized().to_track_quat('Z','Y').to_matrix()
    return box(name,(b+a)*.5,(w,d,(b-a).length),mat,bevel,rot)
def loop(name,poly,w,mat,closed=True):
    for i in range(len(poly) if closed else len(poly)-1):
        rod(name,poly[i],poly[(i+1)%len(poly)],w,mat,9)
# Stations: centre height, fore-aft centreline, half-width, rearward edge offset, crown drop.
# A longitudinal strip from splitter to diffuser, with a deliberately asymmetric orange ribbon.
profile=[(.22,1.997,.84,.14,.0),(.34,2.045,.87,.13,.01),(.66,2.021,.866,.154,.025),(.754,1.982,.84,.15,.022),(.83,1.82,.843,.147,.043),(.913,1.01,.836,.054,.035),(.949,.766,.811,.027,.039),(1.344,.072,.699,.012,.051),(1.41,-.055,.683,.0,.048),(1.446,-.324,.687,-.02,.045),(1.455,-.978,.692,-.014,.047),(1.422,-1.41,.695,-.043,.039),(1.383,-1.511,.70,-.05,.03),(1.027,-1.877,.778,-.084,.043),(.975,-1.935,.79,-.093,.035),(.912,-1.971,.798,-.098,.027),(.694,-1.992,.82,-.102,.016),(.601,-2.004,.854,-.103,.013),(.549,-2.039,.872,-.103,.019),(.395,-2.027,.89,-.101,.012),(.297,-1.958,.876,-.087,.009)]
us=[-1,-.98,-.942,-.9,-.86,-.78,-.737,-.71,-.68,-.653,-.62,-.60,-.55,-.49,-.42,-.355,-.31,-.283,-.242,-.20,-.08,0,.16,.32,.46,.6,.75,.86,.92,.966,.99,1]
def pos(st,u):
    z,y,w,t,h=st
    return (u*w,y-t*abs(u)**4,z-h*(.68*u*u+.32*abs(u)**6))
pts=[];faces=[];indices=[]
for j,row in enumerate(profile):
    pts.extend(pos(row,u) for u in us)
    if j==0:continue
    for i in range(len(us)-1):
        k=(j-1)*len(us)+i
        faces.append((k,k+len(us),k+len(us)+1,k+1))
        v=(us[i]+us[i+1])/2
        indices.append(2 if j in (7,13) and abs(v)<.92 else 1 if -.737<v<-.31 and j<20 else 0)
hull=geo('Pressed shell',pts,faces,['Ivory','Stripe','Glass'],smooth=True)
for k,p in enumerate(hull.data.polygons):p.material_index=indices[k]
# Inner arches and flanks. Cut arches out of the side silhouette analytically.
axles=(-1.45,1.12)
for side in (-1,1):
    vals=[-1.911,-1.89,-1.87,-1.868,-1.03,-1.025,-.85,-.42,.65,.694,1.538,1.65,1.745,1.845,1.884]
    for c in axles:
        vals+= [c+.412*cos(pi*i/24) for i in range(25)]
    vals=sorted(set(vals))
    vs=[];fs=[]
    for j,y in enumerate(vals):
        nearest=min(abs(y-t) for t in axles)
        belt=.923-.22*max(0,y-1.1)+.012*cos(y*2)
        f=.102*max(0,1-(nearest/.635)**2)**2
        bottom=.34+sqrt(max(0,.412**2-nearest*nearest)) if nearest<=.412 else (.33 if y< -1.862 or y>1.52 else .245)
        x=.817+.05*max(0,abs(y)-1.58)
        for width,z in [(x+.037+f*.58,bottom),(x+.046+f*.59,bottom+.031),(x+.036+f*.42,max(.51,bottom+.042)),(x+.067+f*.4,max(belt-.103,bottom+.065)),(x+.048+f*.21,belt-.032),(x-.014,belt+.006)]:
            vs.append((side*width,y,z))
        if j:
            for i in range(5):
                a=(j-1)*6+i
                fs.append((a,a+6,a+7,a+1))
    geo("Flared side",vs,fs,'Ivory',smooth=True,flip=side<0)
    for c in axles:
        poly=[(side*(.883+.054*sin(a)),c+.418*cos(a),.335+.418*sin(a)) for a in [pi*j/24 for j in range(25)]]
        loop('Arch edge',poly,.029,'Trim',False)
        box('Fender extension',(side*.833,c-.376,.245),(.247,.036,.352),'Mud',.014,(.14,0,0))
    # Bright-paint cabin outer edge, black trim, tinted side windows and C-pillar
    def flank(y,z,dx=0):return (side*(.854-.289*(z-.879)+dx),y,z)
    sideouter=[flank(y,z) for y,z in [(-1.84,.907),(.908,.884),(.024,1.354),(-.2,1.396),(-1.384,1.392)]]
    geo('C pillar',sideouter,[tuple(range(5))],'Ivory',flip=side<0)
    sideglass=[flank(y,z,.015) for y,z in [(-1.545,.989),(-.18,.953),(.692,.95),(.022,1.31),(-.152,1.345),(-1.245,1.339)]]
    geo('Side glass',sideglass,[tuple(range(6))],'Glass',flip=side<0)
    loop('Door seal',sideglass,.023,'Gasket')
    rod('B pillar',flank(-.584,.96,.018),flank(-.665,1.35,.018),.036,'Carbon')
    box('Side sill',(side*.868,-.161,.237),(.138,1.66,.125),'Carbon',.019)
    box('Latch',(side*.898,-.503,.81),(.045,.194,.049),'Trim',.013)
    rod('Mirror stalk',flank(.384,1),(.967*side,.35,1.037),.032,'Carbon')
    box('Mirror',(.991*side,.325,1.065),(.24,.14,.124),'Trim',.043)
    box('Mirror glass',(.995*side,.25,1.063),(.165,.012,.085),'Steel',.006)
# Crown and pillars bridge the central shell to the creased shoulder
for side in [-1,1]:
    for sel in [list(range(6,15)),list(range(0,7)),list(range(14,len(profile)))]:
        vs=[];fs=[]
        for j in sel:
            x,y,z=pos(profile[j],side)
            extra=.016 if j in [7,8,9,10,11,12] else .069
            dz=.068 if 6<j<14 else .091
            vs.extend([(x-.016*side,y,z+.001),(x+extra*side,y,z-dz)])
            if len(vs)>2:
                n=len(vs)-4;fs.append((n,n+2,n+3,n+1))
        geo('Shoulder',vs,fs,'Ivory',smooth=True,flip=side<0)
    box('Corner bumper',(.783*side,-1.824,.61),(.266,.273,.628),'Ivory',.062)
    box('Front corner',(.756*side,1.776,.507),(.265,.318,.499),'Ivory',.059)
box('Underbody',(0,-.03,.341),(1.405,3.802,.343),'Shadow',.056)
box('Under glass',(0,-.735,1.02),(1.34,1.535,.44),'Gasket',.12)
for j in [6,7,12,13]:
    p=[pos(profile[j],u) for u in us if abs(u)<=.95]
    loop('Glazing seal',p,.019,'Gasket',False)
for side in (-1,1):
    a=pos(profile[12],.914*side);b=pos(profile[13],.917*side)
    rod('Pillar seam',a,b,.016,'Gasket')
# Diffuser with twin tailpipes, reflectors, louvres, parking sensors
box('Valance',(0,-1.94,.354),(1.79,.201,.24),'Trim',.053)
box('Diffuser',(0,-1.964,.277),(1.314,.188,.171),'Carbon',.046)
for j in [-3,-2,-1,0,1,2,3]:
    box('Channel',(j*.126,-1.929,.219),(.025,.281,.124),'Trim',.009,(-.25,0,0))
for x in (.439,.574):
    rod('Exhaust',(x,-2.127,.289),(x,-1.922,.289),.066,'Alu',32,.005)
    rod('Exhaust mouth',(x,-2.134,.289),(x,-2.119,.289),.054,'Shadow',32,.003)
box('Rain light',(0,-2.059,.345),(.148,.017,.061),'Claret',.008)
box('Hatch shut line',(0,-2.004,.69),(1.119,.012,.012),'Trim',.004)
box('Recess',(0,-2.001,.79),(.567,.022,.129),'Gasket',.01)
box('Plate',(0,-2.014,.79),(.535,.019,.112),'Trim',.007)
for i in range(3):box('Ridge mark',(-.055+i*.055,-2.026,.791),(.03,.005,.068),['Decal','Stripe','Decal'][i],.001,(0,.41,0))
for side in (-1,1):
    x=.674*side
    tilt=side*.168
    for nm,y,w,h,col in [('Gasket',-1.961,.372,.207,'Gasket'),('Tail cluster',-1.98,.34,.176,'Claret')]:
        box(nm,(x,y,.85),(w,.065,h),col,.031,(.116,0,tilt))
    for width,color,off in [(.026,'Stop',0),(.009,'Filament',-.018)]:
        a=(.555*side,-2.05+off,.809);b=(.794*side,-2.008+off,.811);c=(.787*side,-1.997+off,.912)
        rod('Light guide',a,b,width,color)
        rod('Vertical signature',b,c,width,color)
    box('Indicator',(side*.639,-2.017,.89),(.132,.02,.028),'Claret',.008,(0,0,tilt))
    box('Tow reflector',(.762*side,-2.008,.492),(.142,.087,.035),'Claret',.007)
    box('Rear blade stanchion',(.554*side,-1.556,1.411),(.039,.255,.168),'Trim',.013,(-.36,0,0))
    box('End plate',(.854*side,-1.639,1.485),(.038,.348,.163),'Carbon',.015,(-.125,0,0))
    box('Headlight',(.598*side,1.978,.688),(.431,.118,.149),'Gasket',.03,(0,0,-side*.19))
    box('Headlight LED',(.603*side,2.041,.7),(.382,.032,.059),'Lens',.012,(0,0,-side*.19))
box('Spoiler',(0,-1.637,1.514),(1.729,.288,.055),'Carbon',.026,(-.069,0,0))
box('Trailing edge',(0,-1.768,1.526),(1.706,.024,.037),'Steel',.008)
box('High stop',(0,-1.557,1.355),(.54,.064,.027),'Stop',.01)
box('Snorkel',(0,-.316,1.464),(.484,.423,.135),'Ivory',.061)
box('Intake',(0,-.112,1.49),(.386,.061,.065),'Shadow',.02)
for side in [-1,1]:
    box('Brake duct',(side*.741,1.965,.443),(.242,.073,.173),'Gasket',.022,(0,0,-side*.18))
    for j in range(2):
        box('Louvre',(side*.741,2.004,.412+j*.067),(.215,.03,.016),'Steel',.006,(0,0,-side*.18))
for j in range(6):
    box('Grille blade',(0,2.063,.389+j*.042),(1.034,.02,.011),'Trim',.004)
box('Radiator',(0,2.014,.493),(1.128,.101,.265),'Carbon',.031)
box('Splitter',(0,1.919,.208),(1.796,.288,.095),'Carbon',.029)
rod('Wiper mount',(0,-1.928,.99),(0,-1.962,1.024),.035,'Trim')
rod('Wiper',(0,-1.952,1.025),(.404,-1.885,1.08),.012,'Trim')
rod('Wiper blade',(.169,-1.919,1.062),(.59,-1.833,1.097),.015,'Gasket')
# Four independent wheel origins.
wheel_centers={}
for side in (-1,1):
    for c in axles:
        group='Wheel'+('F' if c>0 else 'R')+('L' if side<0 else 'R')
        center=Vector((side*.814,c,.349))
        wheel_centers[group]=center
        def hub(x):return center+Vector((x*side,0,0))
        for r,d,key,edge in [(.35,.121,'Tyre',.035),(.255,.125,'Alu',.006),(.225,.13,'Shadow',.006),(.181,.133,'Steel',.004),(.058,.153,'Wheel',.008)]:
            rod(key,hub(-d),hub(d),r,key,48,edge)
        for n in range(10):
            a=n*pi/5
            rod('Spoke',hub(.142),hub(.143)+Vector((0,.241*cos(a),.241*sin(a))),.017,'Wheel',7)
        for n in range(42):
            a=n*2*pi/42
            box('Tread',center+Vector((0,.346*cos(a),.346*sin(a))),(.184,.013,.026),'Tyre',0,(a,0,(-1)**n*.15))
# Apply and group by function. Preserve components in source as a separate, fully editable master.
def save(path):
    if path.exists():raise FileExistsError(path)
    bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True,check_existing=False)
save(root/'Models'/('ZY4-'+rev+'.blend'))
bpy.context.view_layer.update()
final=[]
for name,objects in parts.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join()
    o=bpy.context.object;o.name=name
    if name in wheel_centers:
        o.data.transform(Matrix.Translation(-wheel_centers[name]))
        o.location=wheel_centers[name]
    final.append(o)
print('RALLY',[(o.name,len(o.data.vertices),len(o.data.polygons)) for o in final])
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=str(out/'ZY4.fbx'),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE')
# Neutral studio proof for silhouette review, excluded from runtime.
def point(obj,pt):
    obj.rotation_euler=(Vector(pt)-obj.location).to_track_quat('-Z','Y').to_euler()
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.15,.184,.249)
bpy.ops.mesh.primitive_plane_add(size=100);bpy.context.object.data.materials.append(mats['Steel'])
for p,size,power,cl in [((-3,-4,6),4.5,600,(1,.85,.68)),((3,1,5),4,820,(.72,.83,1)),((-.3,4,3),2.8,330,(1,.8,.67))]:
    bpy.ops.object.light_add(type='AREA',location=p)
    l=bpy.context.object;l.data.energy=power;l.data.shape='DISK';l.data.size=size;l.data.color=cl;point(l,(0,0,.8))
bpy.ops.object.camera_add(location=(2.7,-8.4,2.95)); cam=bpy.context.object;scene.camera=cam;point(cam,(0,-.35,.795));cam.data.lens=63
scene.render.engine='CYCLES';scene.cycles.samples=6;scene.cycles.use_denoising=True
scene.render.resolution_x=1050;scene.render.resolution_y=740;scene.render.resolution_percentage=100
scene.render.filepath=str(evidence/('rear-'+rev+'.png'))
bpy.ops.render.render(write_still=True)
for tag,p in [('front',(-3.86,6.5,2.3)),('side',(6.8,-1.64,1.55)),('game',(.48,-6.18,2.32))]:
    cam.location=p;cam.data.lens=48 if tag!='game' else 55;point(cam,(0,-.09,.76))
    scene.render.filepath=str(evidence/(tag+'-'+rev+'.png'))
    bpy.ops.render.render(write_still=True)
