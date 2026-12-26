"""The gorge pilot. A double-surface suit, paired curved wings and integrated rig."""
from studio import *

BASALT='36383B'
TOE='DEA747'
HIP=V((0,0,0))
NECK=V((0,.554,.118))
MOUNT=V((0,.387,.225))

def web(part,pts,width,thick,col,hint):
    # Woven straps bend around the body without cutting a rigid chord across it.
    rows=[]
    for u,p in enumerate(pts):
        prev=pts[max(0,u-1)]
        next=pts[min(len(pts)-1,u+1)]
        x,y,z=basis(next-prev,hint)
        rows.append([p+x*(i*width*.5)+y*(j*thick*.5)
                     for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))])
        hint=x
    part.rings(rows,col,smooth=False)

def pack(model,parent):
    p=model.part('Pack',MOUNT,parent,'packed chute. Attach risers above this point.')
    a,b=V((0,.199,.178)),V((0,.480,.228))
    panel=lofted(p,a,b,[(-.038,.10,.042,0,0),(.003,.138,.062,0,0),
              (.063,.160,.071,0,0),(.128,.165,.077,0,0),(.46,.163,.081,0,0),
              (.81,.156,.076,0,0),(.918,.149,.068,0,0),(.986,.136,.053,0,0),(1,.119,.037,0,0)],
              lambda t,ang: NYLON if .127<t<.917 and sin(ang)<-.28 else RUBBER,
              power=.48,n=32,phase=-1)
    for k in [.055,.81]:
        shell_belt(p,panel,k,.0035,INK,n=32)
    for s in [-1,1]:
        mid=[panel(t,-pi/2,.0023)+X*(s*.0088) for t in [.08,.128,.28,.46,.62,.81,.925]]
        web(p,mid,.013,.0025,IVORY,X)
        edge=0 if s>0 else pi
        arc(p,lambda u:panel(u,edge-.49*s,.003),.13,.849,.004,GUN,n=13)
        strap=bezier((s*.119,.346,.236),(s*.185,.501,.240),(s*.205,.585,.122),(s*.177,.517,-.022),n=12)
        web(p,strap,.041,.012,RUBBER,X)
        chest=bezier(strap[-1],(s*.124,.454,-.107),(s*.126,.253,-.121),(s*.082,.075,-.109),n=10)
        web(p,chest,.038,.012,INK,X)
        p.block(chest[4],(.055,.033,.014),GUN,rot=(.155,0,-.13*s),bevel=.006)
        loop=bezier((s*.096,.210,.219),(s*.224,.188,.116),(s*.202,.168,-.085),chest[-3],n=10)
        web(p,loop,.043,.008,INK,Y)
        p.block(loop[4],(.015,.055,.031),GUN,rot=(0,.19,0),bevel=.004)
        p.rod(panel(.143,edge-.9*s,.003),panel(.21,edge-.9*s,.003),.005,SILVER,n=8)
    p.beam((-.104,.209,-.108),(.104,.209,-.108),.035,.012,INK,hint=Y)
    p.block((0,.209,-.115),(.057,.041,.014),GUN,bevel=.004)
    return p

def head_and_body(model,pelvis):
    body=model.part('Body',HIP,pelvis,'spine X')
    def coat(t,u):
        if .312<t<.497:return IVORY
        if .84<t<.911:return RUST
        return PARKA
    torso=lofted(body,HIP,NECK,[
        (-.161,.148,.102,0,0),(.0,.176,.122,0,0),(.10,.174,.123,0,0),(.25,.163,.122,0,0),
        (.48,.18,.131,0,0),(.66,.207,.14,0,0),(.774,.226,.142,0,0),
        (.826,.227,.132,0,0),(.9,.19,.114,0,0),(.964,.113,.093,0,0),(1,.096,.086,0,0)],
        coat,n=36,power=.92,
        stops=[.312,.497,.84,.911],phase=.2,
        creases=[(.083,.02,.013,.05),(.163,.023,.013,-.038),(.22,.015,.012,.029)],
        warp=lambda t,u:.198*cos(u)*4*sat(t)*(1-sat(t)))
    arc(body,lambda t:torso(t,-pi*.5,.0011),-.145,.34,.0019,RUST,n=40)
    arc(body,lambda t:torso(t,pi*.5,.002),-.03,.94,.0031,RUST,n=20)
    pack(model,body)
    body.ball(NECK,(.1,.095,.10),INK,n=18,m=9)
    head=model.part('Helmet',NECK,body,'neck X pitch, Z scan')
    helmet(head,(0,.667,.177),kind='air',angle=.107)
    return body

def boot(part,ankle,s):
    # Heel-to-toe profile, with a thick border and stepped mud lugs on the sole.
    n=unit((s*.115,-.965,.185))
    i,j,_=basis(n,X)
    mat=Matrix.Rotation(.307*s,3,n)
    i,j=mat@i,mat@j
    center=V((.361*s,-.964,.027))
    def q(x,y,z):
        return center+x*i+y*j+z*n
    outline=[(-.156,.018),(-.146,.043),(-.127,.056),(-.095,.064),(-.055,.065),(-.012,.059),
             (.017,.053),(.041,.052),(.091,.055),(.131,.05),(.149,.037),(.157,.016)]
    loop=[(h,y) for y,h in outline]+[(-h,y) for y,h in reversed(outline)]
    def cross(z,dx,dy,ys=0):
        return [q(x*dx,y*dy+ys,z) for x,y in loop]
    part.rings([cross(-.149,.65,.38,.058),cross(-.117,.902,.57,.047),
                cross(-.097,1,.74,.027),cross(-.078,1.05,.87,.014),
                cross(-.061,1.035,.965,.004),cross(-.039,1.014,1),cross(-.035,.993,1)],
               lambda k,m:INK if k>=4 else RUBBER)
    part.rings([cross(-.041,1.028,1),cross(-.03,1.07,1.006),cross(-.018,1.052,1.004),
                cross(-.003,.966,.985),cross(.001,.92,.965)],
               lambda k,m:BASALT if k in (1,3) else RUBBER,smooth=False)
    def lug(x,y,w,h,angle,color,raised=.009):
        mat=frame(i,j,n)@Matrix.Rotation(angle,3,'Z')
        part.block(q(x,y,raised*.5+.001),(w,h,raised),color,rot=mat,bevel=.0038)
    for k,y in enumerate([-.123,-.091,-.059,-.027,.016,.052,.085,.118]):
        width=sample(outline,y)[0]
        lateral=width-.018
        for sign in [-1,1]:
            tilt=(-.35 if k<4 else .29)*sign
            lug(lateral*sign,y,.024,.021 if k!=4 else .033,tilt,BASALT)
        if k not in (3,4):
            lug(0,y-.006 if k<4 else y+.004,.029,.015,-.34*s if k%2==0 else .33*s,TOE if k==6 else BASALT)
    lug(0,.14,.066,.015,0,BASALT)
    lug(.005*s,-.003,.013,.063,.31*s,TOE,.007)
    for sign in [-1,1]: lug(sign*.014,-.022,.029,.012,-.7*sign,TOE,.007)
    part.rod(ankle+Y*.053,ankle-Y*.018,.072,RUBBER,r2=.077,n=16)
    part.band(ankle+Y*.051,ankle-Y*.018,.11,.37,.075,GUN,n=18)

def leg(model,pelvis,s,tag):
    hip=V((s*.093,0,.0))
    knee=V((s*.234,-.427,-.014))
    ankle=V((s*.342,-.852,.070))
    thigh=model.part('Thigh_'+tag,hip,pelvis,'hip X/Z')
    shin=model.part('Shin_'+tag,knee,thigh,'knee X. Includes boot.')
    outer=0 if s>0 else pi
    pants=lofted(thigh,hip,knee,[(-.206,.057,.068,0,0),(-.080,.094,.095,0,0),
        (.055,.119,.122,0,0),(.264,.116,.114,0,0),(.58,.106,.11,0,0),
        (.884,.1,.099,0,0),(1.04,.091,.091,0,0),(1.14,.062,.069,0,0)],PARKA,n=22,power=.89,
        creases=[(.187,.042,.009,.063),(.35,.035,.016,.046),(.612,.031,.016,.064),
                 (.713,.028,.010,-.038),(.884,.048,.014,-.049)],phase=.845*s)
    arc(thigh,lambda t:pants(t,outer+.35*s,.0012),.09,.985,.0021,RUST,n=14)
    pants=lofted(shin,knee,ankle,[(-.132,.049,.056,0,0),(-.038,.087,.089,0,0),
        (.114,.091,.098,0,0),(.32,.094,.101,0,0),(.62,.084,.089,0,0),(.77,.078,.08,0,0),
        (.866,.08,.081,0,0),(.923,.076,.077,0,0),(1,.068,.071,0,0)],
        lambda t,u: PARKA if t<.866 else RUST if t<.923 else RUBBER,
        n=20,power=.89,creases=[(.112,.025,.012,-.049),(.3,.028,.011,.042),(.65,.024,.009,.046),
                               (.752,.03,.012,-.035)],phase=-.613*s)
    arc(shin,lambda t:pants(t,outer+.38*s,.002),.025,.88,.0021,RUST,n=16)
    boot(shin,ankle,s)

def arm(model,body,s,tag):
    shoulder=V((s*.19,.449,.078))
    elbow=V((s*.474,.358,.085))
    wrist=V((s*.729,.152,.041))
    fist=V((s*.815,.077,.002))
    arm=model.part('UpperArm_'+tag,shoulder,body,'shoulder Y/Z')
    fore=model.part('ForeArm_'+tag,elbow,arm,'elbow Z')
    def paint(t,u):
        if cos(u)<-.823:return RUBBER
        if s>0 and t<.66 and -.823<cos(u)<-.11 and sin(u)>.1:return IVORY
        return PARKA
    lofted(arm,shoulder,elbow,[(-.33,.046,.05,0,0),(-.199,.079,.077,0,0),
        (0,.099,.094,0,0),(.23,.087,.091,0,0),(.57,.088,.086,0,0),(.87,.077,.078,0,0),
        (1.08,.072,.073,0,0),(1.17,.046,.048,0,0)],
        paint,n=20,power=.928,hint=Y,stops=[.66],
        creases=[(.21,.028,.007,.043),(.44,.026,.009,-.031),(.66,.026,.01,.024),(.84,.04,.009,.035)],phase=.355*s,
        warp=lambda t,u:.096*cos(u)*max(0,1-abs(t-.34)*1.49))
    lofted(fore,elbow,wrist,[(-.125,.049,.05,0,0),(-.03,.071,.071,0,0),(.114,.078,.077,0,0),
        (.319,.074,.076,0,0),(.631,.066,.065,0,0),(.852,.057,.062,0,0),
        (.91,.061,.062,0,0),(.974,.053,.057,0,0),(1.017,.051,.053,0,0)],
        lambda t,u: RUBBER if t>.974 or cos(u)<-.83 else RUST if t>.91 else PARKA,
        hint=Y,power=.918,n=18,creases=[(.083,.022,.009,-.039),(.238,.035,.008,.038),(.73,.038,.009,-.04)],phase=.07*s)
    hand(fore,wrist,fist,s,'air')

def gliding_surfaces(model,body,pelvis):
    # Chord-wise rings close the thin underside and edge, so both sides can be seen
    # in banked profile with ordinary back-face culling enabled.
    for s,tag in ((-1,'L'),(1,'R')):
        part=model.part('Wing_'+tag,(s*.168,.425,.07),body,'armpit Y. Flex no more than 2 degrees.')
        def skin(u,v,side):
            leadX=.158+.584*u
            leadY=.45-.306*u**1.60
            trailX=.296+.469*u
            trailY=-.658+.762*(1-(1-u)**2.65)
            x=lerp(leadX,trailX,v)-.097*sin(pi*v)*(1-u)**2
            y=lerp(leadY,trailY,v)
            z=lerp(.076-.048*u**2,.051-.041*sin(pi*u),v)
            bow=sin(pi*v)**.8
            taper=(1-.79*u)
            z+=bow*taper*(-.049+.044*u)
            z+=side*(.003+taper*bow*(.052-.037*u+.004*sin(13*pi*u-.8*v)))
            return V((s*x,y,z))
        m=28;n=13
        rows=[]
        for k in range(n+1):
            rows.append([skin(i/m,k/n,1) for i in range(m,-1,-1)]+[skin(i/m,k/n,-1) for i in range(m+1)])
        membrane(part,rows,lambda a,b: RUBBER if a in (0,n-1) or b in (0,m,2*m+1) else NYLON,flip=s<0)
        arc(part,lambda u:skin(u,.997,0),0,1,.005,RUBBER,n=32)
        arc(part,lambda u:skin(u,.052,1),0,.967,.004,RUBBER,n=20)
    tail=model.part('Tail',(0,-.041,0),pelvis,'crotch X. Limit flex to 3 degrees.')
    def center(u,v,side):
        half=.082+.263*v
        y=-.023-.83*v+.175*(1-u*u)*v*v
        z=-.009*sin(pi*v)+.058*v*v
        z+=side*(.004+.086*sin(pi*v)**.83*(.823-.48*abs(u)**1.42))
        z+=(.0030*sin(5*u*pi-.9*v)+.0045*cos(3*u*pi-4*v))*sin(pi*v)
        return V((half*u,y,z))
    m=16;n=12
    rows=[]
    for k in range(n+1):
        rows.append([center(i/m,k/n,1) for i in range(m,-m-1,-1)]+[center(i/m,k/n,-1) for i in range(-m,m+1)])
    membrane(tail,rows,lambda a,b:RUST if a==n-1 else PARKA,edge=RUST)
    arc(tail,lambda u:center(u,1,0),-1,1,.0048,RUST,n=24)
    arc(tail,lambda v:center(0,v,1),0,.989,.0021,RUST,n=24)

class Pilot(Athlete):
    def bank(self):
        ob={p.name:p.ob for p in self.parts}
        ob['Pelvis'].rotation_euler[1]=radians(18)
        ob['Body'].rotation_euler[0]=radians(4)
        ob['Helmet'].rotation_euler[2]=radians(-14)
        for s,tag in ((-1,'L'),(1,'R')):
            ob['UpperArm_'+tag].rotation_euler[1]=radians(-2*s)
            ob['Wing_'+tag].rotation_euler[1]=radians(-2*s)
            ob['ForeArm_'+tag].rotation_euler[2]=radians(-3*s)
            ob['Shin_'+tag].rotation_euler[0]=radians(2*s)
        bpy.context.view_layer.update()

def build(rev):
    pilot=Pilot('Swift')
    pelvis=pilot.part('Pelvis',HIP,axis='hip Y bank, X dive')
    pelvis.ball((0,-.027,.001),(.172,.11,.108),PARKA,n=22,m=10,power=.87)
    body=head_and_body(pilot,pelvis)
    for s,tag in ((-1,'L'),(1,'R')):
        leg(pilot,pelvis,s,tag)
        arm(pilot,body,s,tag)
    gliding_surfaces(pilot,body,pelvis)
    pilot.finish(rev,[
        ('chase',(0,-2.62,1.66),(0,-.17,.015),47,930,730),
        ('profile',(3.29,-1.09,.65),(0,-.114,.04),50,950,500),
        ('front',(-1.91,3.39,1.81),(0,-.17,.05),56,900,585),
        ('turn',(.181,-2.64,1.67),(0,-.17,.011),44,960,785)],
        1,0,{'origin':'Pilot hip centered on flight path. Blender coordinates.',
             'wings':'Pair arm roll with the adjoining Wing. Avoid large yaw movements that would open the suit.',
             'chute':'Attach the independent Chute at Pack pivot plus 0.07 m toward +Z.',
             'preview':'Banking shot is an articulated pose. Export is level.'})
