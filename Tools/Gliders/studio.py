"""Metre-scale gear for the ridge. Local authored geometry, no linked libraries."""
import sys, os, math
from pathlib import Path
sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'Tools'/'Actors'))
import kit
from kit import *
kit.STAGE = ROOT/'.work/Gliders/stage'
kit.PROOF = ROOT/'Evidence/Gliders'

PARKA, RUST, IVORY, FLARE = 'E84616','A62C17','F6EAD7','FF6021'
PANT, INK, RUBBER, GUN, SILVER = '343743','1B222D','10141B','454C58','AEAFAF'
GLASS, AMBER, VIOLET, EDGE = '325775','E69837','81443A','B6CEE0'
SHELL, PADS, NYLON, LINING = '292F3A','5D6364','242C3A','702616'

def lerp(a,b,t):
    return a+(b-a)*t

def gaussian(x,loc,width):
    return exp(-((x-loc)/width)**2)

def ccw(axis):
    return Matrix.Rotation(axis,3,'X')

def frame(i,j,k):
    return Matrix((V(i),V(j),V(k))).transposed()

def stripe(t,a,b):
    return a <= t < b

def quad_sheet(part, rows, col, flip=False, smooth=True):
    w=len(rows[0]); f=[]
    for j,(r,s) in enumerate(zip(rows,rows[1:])):
        for i in range(w-1):
            k=i+j*w
            f.append((k,k+1,k+w+1,k+w)[::(-1 if flip else 1)])
    part.add([v for row in rows for v in row],f,col,smooth)

def membrane(part,rows,color,edge=INK,flip=False):
    # Thin wings have nonplanar, scalloped trailing edges. Join opposing
    # samples locally so export triangulation cannot fill the curved cutout.
    base=len(part.points)
    width=len(rows[0])
    assert width%2==0
    part.rings(rows,color,caps=False,flip=flip)
    for k in [0,len(rows)-1]:
        start=base+k*width
        for j in range(width//2-1):
            face=(start+j,start+j+1,start+width-2-j,start+width-1-j)
            if (k==0)!=flip: face=face[::-1]
            part.faces.append(face)
            part.shades.append(False)
            part.colors.append(edge)

def arc(part,fun,a,b,r,color,n=18,m=6):
    part.line([fun(lerp(a,b,j/n)) for j in range(n+1)],r,color,n=m)

def shell_belt(part,fun,y,r,col,n=26):
    part.line([fun(y,TAU*i/n) for i in range(n)],r,col,n=6,closed=True)

def ellipse_tag(part,p,v,w,s,c):
    part.beam(V(p)-V(v)*.5,V(p)+V(v)*.5,w,s,c,bevel=min(s*.48,w*.34))

def lofted(part,a,b,rows,col, *, n=20, hint=X, power=.95, creases=(), warp=None, stops=(), phase=0):
    """Padded garments taper around a skeleton. Creases are narrow, raked rings
    following compression at the elbows, waist and knees, not texture noise."""
    i,j,k=basis(V(b)-V(a),hint)
    knots=sorted(set([r[0] for r in rows]+list(stops)+[
        f+width*h for f,width,amp,tilt in creases for h in (-1.4,-.45,.35,1.3)
        if rows[0][0]<f+width*h<rows[-1][0]]))
    def location(t,theta,pad=0):
        w=t+(warp(t,theta) if warp else 0)
        rx,ry,dx,dy=sample(rows,w)
        c=cos(theta);s=sin(theta)
        profile=0
        for f,width,amp,tilt in creases:
            d=(w-f+tilt*sin(theta+phase))/width
            profile+=amp*(.53*exp(-(d+1.2)**2)-exp(-d*d)+.39*exp(-(d-1.5)**2))*(.65+.34*cos(theta*2+f*13+phase))
        profile+=.00125*sin(4*theta+6*w+phase)*sin(pi*sat(w))**2
        return at(a,b,w)+i*(dx+(rx+profile+pad)*soft(c,power))+j*(dy+(ry+profile+pad)*soft(s,power))
    loops=[[location(t,TAU*m/n) for m in range(n)] for t in knots]
    def paint(idx,m):
        return col((knots[idx]+knots[idx+1])*.5,TAU*(m+.5)/n) if callable(col) else col
    part.rings(loops,paint)
    return location

def helmet(ob, center, *, kind='ski', angle=-.095):
    """Sealed shell, edge gaskets, pill-shaped vents and wraparound optics."""
    mat=ccw(angle)
    p=V(center)
    def local(x,y,z):return p+mat@V((x,y,z))
    def ring(z,rx,ry,offset=0):
        return [local(rx*cos(a*TAU/32),ry*sin(a*TAU/32)+offset,z) for a in range(32)]
    # Balaclava under the goggle frame, then the crown and the neck seal.
    ob.ball(local(0,.013,-.040),(.104,.117,.121),INK,n=24,m=12,rot=mat,power=.89)
    dome=[(-.042,.108,.127,-.011),(-.036,.12,.14,-.004),(-.023,.125,.145,0),(.019,.129,.147,0),
          (.052,.121,.137,-.002),(.084,.107,.118,-.005),(.111,.085,.091,-.008),
          (.131,.053,.057,-.012),(.14,.023,.026,-.014),(.142,.008,.009,-.014)]
    ob.rings([ring(*r) for r in dome],lambda t,m: RUBBER if t<1 else SHELL)
    # Stripe of woven webbing across the rear and twin adjustment tabs.
    band=[(-.046,.117,.138),(-.042,.124,.143),(-.016,.129,.1475),(-.012,.127,.146)]
    ob.rings([ring(*r) for r in band],lambda t,m: INK if t==1 else RUBBER)
    for sign in [-1,1]:
        ob.ball(local(.105*sign,-.011,-.067),(.019,.054,.047),RUBBER,n=14,m=7,rot=mat,power=.8)
        ob.block(local(.031*sign,-.143,-.029),(.015,.01,.027),GUN,rot=mat@Matrix.Rotation(.18*sign,3,'Z'),bevel=.003)
        # Raised edges around recessed helmet vents.
        for height,y,z in [(.041,-.012,.135),(.068,-.039,.117)]:
            a=local(sign*height,y,z)
            shade=mat@Matrix.Rotation(.31*sign,3,'Y')
            ob.ball(a,(.009,.027,.004),RUBBER,n=12,m=5,rot=shade,power=.8)
    ob.block(local(0,-.147,-.027),(.022,.01,.034),SHELL,rot=mat,bevel=.003)
    def lens(u,t,delta=0):
        a=u*1.22
        h=.051*(1-.23*abs(u)**2)
        z=-.031+(2*t-1)*h + .023*gaussian(u,0,.18)*(1-t)**2
        if kind=='air':z-=.009*(1-t)
        return local((.135+delta)*sin(a),(.154+delta)*cos(a)+.013,z)
    for t in range(7):
        color=([VIOLET,AMBER,AMBER,AMBER,VIOLET,GLASS,GLASS] if kind=='ski' else
               [SHELL,GLASS,GLASS,GLASS,GLASS,GLASS,INK])[t]
        quad_sheet(ob,[[lens(a/12,s) for a in range(-12,13)] for s in (t/7,(t+1)/7)],color,flip=True)
    for u in [-1,1]:
        arc(ob,lambda v:lens(u,v),0,1,.006,RUBBER,n=8)
    for v in [0,1]:
        arc(ob,lambda u:lens(u,v),-1,1,.0065,RUBBER,n=32)
    arc(ob,lambda u:lens(u,.765+.064*u,.001),-.83,-.33,.0018,EDGE,n=10)
    # Chin guard on the enclosed free-flight helmet.
    if kind=='air':
        ob.ball(local(0,.083,-.114),(.105,.077,.05),SHELL,n=22,m=8,rot=mat,power=.78)
        ob.block(local(0,.16,-.11),(.045,.009,.021),RUBBER,rot=mat,bevel=.004)

def hand(part,wrist,knuckles,side,mode='ski'):
    a,b=V(wrist),V(knuckles)
    i,j,k=basis(b-a, X if mode=='ski' else -side*Y)
    mat=frame(i,j,k)
    scale=1 if mode=='ski' else .89
    ob=lambda t,dx=0,dy=0: at(a,b,t)+i*dx+j*dy
    part.ball(ob(.45),(.058*scale,.046,.077),INK,n=18,m=9,rot=mat,power=.76)
    part.ball(ob(.64,0,-.017),(.052*scale,.036,.05),SHELL,n=14,m=7,rot=mat,power=.8)
    for m in range(4):
        x=(m-1.5)*.023*scale
        tail=1.02-.095*abs(m-1.5)
        tip=.44 if mode=='ski' else .59
        pts=bezier(ob(.53,x),ob(.92,x,-.006),ob(tail+tip,x,.017),ob(tail+.22,x,.048 if mode=='ski' else .025),n=5)
        part.line(pts,[.014,.014,.014,.013,.011,.007],INK,n=8,hint=i)
    sign=-side
    part.line(bezier(ob(.15,sign*.043),ob(.34,sign*.067,.009),ob(.65,sign*.059,.026),ob(.82,sign*.035,.054),n=6),[.023,.023,.021,.019,.018,.016,.009],RUBBER,n=10)
    part.rod(ob(-.07),ob(.105),.053,RUBBER,n=18,r2=.056)
    return ob(.78,0,.015)

class Athlete(Model):
    def __init__(self,name):
        super().__init__(name)
        self.finish_type([SHELL,GUN],.34,.16)
        self.finish_type([SILVER],.23,.63)
        self.finish_type([GLASS,AMBER,VIOLET,EDGE],.12,.36)
        self.finish_type([PARKA,RUST,FLARE,IVORY,NYLON],.61,.02)
        self.finish_type([RUBBER,PANT,INK,LINING],.69)
    def preview(self,scene,views,scale,ground,rev):
        # Local CPU-only proof. The saved blend and FBX do not contain this studio.
        world=bpy.data.worlds.new('Sky')
        scene.world=world
        world.use_nodes=True
        bg=world.node_tree.nodes.get('Background')
        bg.inputs[0].default_value=(.28,.39,.58,1)
        bg.inputs[1].default_value=.56
        snow=self.name=='Alpine'
        if snow:
            bpy.ops.mesh.primitive_plane_add(size=130,location=(0,0,ground))
            bpy.context.object.data.materials.append(self.material('C6D3E3'))
        else:
            bg.inputs[0].default_value=(.34,.50,.73,1)
        def aim(obj,p):
            obj.rotation_euler=(V(p)-obj.location).to_track_quat('-Z','Y').to_euler()
        center=(0,0,.75 if snow else 0)
        for pos,size,pwr,col in [((-3.7,-1.8,4),1.4,490,(1,.84,.63)),((3,-1,4),4.1,108,(.72,.86,1)),((-.8,2.8,3.2),2.2,470,(1,.86,.62))]:
            bpy.ops.object.light_add(type='AREA',location=V(pos)*scale)
            ob=bpy.context.object;ob.data.energy=pwr*scale*scale;ob.data.shape='DISK';ob.data.size=size*scale
            ob.data.color=col;aim(ob,center)
        bpy.ops.object.camera_add()
        cam=bpy.context.object;scene.camera=cam
        scene.render.engine='CYCLES'
        scene.cycles.device='CPU'
        scene.cycles.samples=int(os.getenv('SAMPLES','5'))
        scene.cycles.use_denoising=True;scene.cycles.max_bounces=3
        scene.render.threads_mode='FIXED';scene.render.threads=int(os.getenv('GLIDER_THREADS','2'))
        scene.render.resolution_percentage=100
        scene.view_settings.view_transform='AgX'
        scene.view_settings.exposure=-.76
        scene.view_settings.look='AgX - Medium High Contrast'
        for tag,pos,look,lens,w,h in views:
            if tag=='turn': self.bank()
            cam.location=pos;cam.data.lens=lens;cam.data.sensor_fit='HORIZONTAL';aim(cam,look)
            scene.render.resolution_x=w;scene.render.resolution_y=h
            scene.render.filepath=str(kit.PROOF/(self.name+'-'+rev+'-'+tag+'.png'))
            bpy.ops.render.render(write_still=True)
    def bank(self):
        pass
