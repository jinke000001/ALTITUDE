from studio import *

HIP = V((0,-.132,.874))
NECK= V((0,.107,1.437))

def runner(ski,s,foot):
    x=foot.x
    # Laminate and edges follow a sidecut with slightly flared tips and tails.
    table=[(-.804,.052,.036),(-.797,.062,.032),(-.770,.067,.024),(-.713,.066,.009),
           (-.66,.064,.002),(-.55,.061,0),(-.42,.057,0),(-.29,.054,0),(-.11,.051,0),
           (.13,.051,0),(.27,.053,0),(.48,.057,0),(.64,.063,0),(.736,.068,.001),(.80,.071,.005),
           (.875,.073,.019),(.939,.071,.048),(.982,.058,.08),(1.003,.028,.094),(1.006,.012,.096)]
    rows=[]
    for y,w,h in table:
        z=.001+h
        rows.append([V((x+u,y,z+t)) for u,t in [(-w+.002,0),(-w,.002),(-w,.012),(-w+.003,.016),
                      (w-.003,.016),(w,.012),(w,.002),(w-.002,0)]])
    def ski_paint(k,j):
        y=.5*(table[k][0]+table[k+1][0])
        if j==3:return PARKA if y<-.42 or y>.64 else IVORY
        if j<1 or j>=6:return RUBBER
        if j in (1,5):return INK
        return IVORY if y<-.42 else RUST
    ski.rings(rows,ski_paint,smooth=False)
    def mark(y0,x0,rw,length,c):
        v=[]
        for t,x1 in [(0,-1),(0,1),(1,1),(1,-1)]:
            y=y0+length*t
            w,z=sample(table,y)
            v.append((x+x0+rw*x1,y+.021*x1*s,z+.0185))
        ski.add(v,[(0,1,2,3)],c)
    for y in [-.579,.708]:
        mark(y,0,.049,.010,IVORY);mark(y+.02,0,.049,.004,IVORY)
    # Heel, toe, sliding plates, and a turned-up heel-release lever.
    ski.block((x,0,.025),(.083,.406,.016),INK,bevel=.005)
    for y in (-.139,.176):
        ski.block((x,y,.044),(.109,.081,.047),GUN,bevel=.011)
        ski.block((x,y,.062),(.089,.065,.035),INK,bevel=.011)
        for sign in (-1,1):
            ski.block((x+.044*sign,y,.074),(.02,.057,.048),RUBBER,bevel=.006)
    ski.beam((x,-.153,.06),(x,-.208,.116),.074,.026,INK,bevel=.009)
    ski.block((x,-.207,.114),(.081,.041,.022),GUN,rot=(-.33,0,0),bevel=.006)
    ski.rod((x-.048,-.169,.085),(x+.048,-.169,.085),.01,SILVER)
    # A rigid sculpted shell and separate instep and shin straps.
    ski.block((x,.016,.054),(.107,.30,.029),RUBBER,bevel=.013)
    ski.ball((x,.034,.106),(.061,.134,.057),IVORY,n=20,m=9,power=.70)
    ski.ball((x,.135,.098),(.054,.039,.031),GUN,n=16,m=6,power=.72)
    upper=at(foot,(x+s*.003,.142,.555),.324)
    ski.loft(foot,upper,[(-.57,(.053,.071)),(-.20,(.066,.079)),(.47,(.063,.079)),(.92,(.074,.084)),(1,(.067,.078))],IVORY,n=20,power=.79)
    for t in (.05,.46,.82):
        ski.loft(foot,upper,[(t-.045,(.068,.084)),(t+.045,(.068,.084))],GUN if t>.5 else INK,n=18,power=.77)
        p=at(foot,upper,t)+X*(s*.067)
        ski.block(p,(.013,.051,.017),SILVER,rot=(-.38,0,0),bevel=.004)
    ski.ball(foot+V((s*.061,-.01,.014)),(.009,.023,.023),RUBBER,n=10,m=5)
    ski.ball(foot+V((0,-.075,-.008)),(.031,.02,.049),INK,n=14,m=6,power=.66)

def lower(model,pelvis,s,tag):
    hip=HIP+V((s*.101,.006,-.021))
    knee=V((s*.168,.151,.554))
    foot=V((s*.166,-.024,.166))
    thigh=model.part('Thigh_'+tag,hip,pelvis,'hip flexion X, edge angulation Y')
    shin=model.part('Shin_'+tag,knee,thigh,'knee X')
    ski=model.part('Ski_'+tag,foot,shin,'ankle Y edging, Z steering')
    shape=lofted(thigh,hip,knee,[
        (-.165,.051,.045,0,0),(-.095,.073,.073,0,0),(.025,.089,.091,0,.003),
        (.184,.113,.117,0,0),(.53,.11,.118,0,0),(.80,.102,.11,0,.003),
        (.96,.102,.108,0,-.003),(1.08,.091,.073,0,-.004),(1.16,.063,.054,0,0)],
        PANT,n=22,power=.94,creases=[(.41,.024,.011,.043),(.72,.028,.015,.048),(.81,.026,.013,-.048)],phase=s*1.5)
    seam=0 if s>0 else pi
    arc(thigh,lambda t:shape(t,seam+.12*s,.0018),-.03,.99,.0024,INK,n=16)
    arc(thigh,lambda q:shape(.285+.084*q,seam+s*q,.003),-.65,.55,.0031,INK,n=10)
    # Baggy lower leg tapers over the upper cuff.
    cuff=lofted(shin,knee,foot,[
        (-.154,.057,.053,0,0),(-.095,.084,.088,0,0),(.01,.10,.104,0,0),
        (.23,.097,.11,0,0),(.39,.104,.111,0,0),(.60,.093,.1,0,0),(.737,.094,.105,0,0),
        (.763,.091,.105,0,0),(.783,.085,.095,0,0)],
        lambda t,u: INK if t>.737 else PANT,n=22,power=.92,
        creases=[(.092,.030,.016,-.04),(.24,.019,.012,.06),(.57,.032,.014,.04),(.67,.02,.011,-.025)],phase=s*.7)
    arc(shin,lambda t:cuff(t,seam+.12*s,.002),.035,.71,.002,INK,n=12)
    runner(ski,s,foot)

def pole(part,grip,s):
    p=V(grip)
    tip=V((s*.719,-.684,.056))
    u=(tip-p).normalized()
    top=p-u*.145
    part.loft(top,tip,[(0,.016),(.014,.021),(.037,.016),(.12,.014),(.13,.018),(.135,.016)],RUBBER,n=12)
    part.loft(top,tip,[(.133,.011),(.166,.0086),(.41,.0080),(.423,.0080),(.431,.0080),(.663,.0073),
                      (.88,.0067),(.94,.0065),(.985,.0045),(1,.002)],lambda k,i:INK if k<2 or k>6 else IVORY if k==2 else PARKA,n=10)
    # Basket with four spokes, dark carbide tip and hand strap.
    disc=at(top,tip,.943)
    part.torus(disc,u,.036,.0035,RUBBER,n=18,m=5)
    i,j,k=basis(u)
    for d in [i,j]:
        part.beam(disc-d*.037,disc+d*.037,.006,.004,INK)
    part.rod(disc-u*.011,disc+u*.012,.0125,RUBBER,n=10)
    cur=bezier(at(top,tip,.036),p+V((.084*s,.028,.074)),p+V((.064*s,.063,-.007)),p,8)
    part.line(cur,.005,INK,n=6)

def upper(model,body,s,tag):
    shoulder=V((s*.20,.067,1.327))
    elbow=V((s*.386,-.020,1.128))
    wrist=V((s*.49,.104,.944))
    fist=V((s*.516,.160,.862))
    arm=model.part('UpperArm_'+tag,shoulder,body,'shoulder X/Y/Z')
    fore=model.part('ForeArm_'+tag,elbow,arm,'elbow X')
    lofted(arm,shoulder,elbow,[
        (-.294,.019,.019,0,0),(-.25,.048,.047,0,0),(-.17,.075,.073,.006*s,0),(.058,.094,.096,0,0),
        (.40,.089,.095,0,0),(.78,.083,.084,0,0),(.97,.079,.08,0,0),
        (1.09,.067,.072,0,0),(1.18,.045,.049,0,0)],
        lambda t,u: IVORY if s>0 and t<.266 else PARKA,n=22,stops=[.266],power=.9,
        creases=[(.36,.03,.01,.055),(.72,.03,.011,.052),(.9,.04,.012,.046)],phase=s*.76,
        warp=lambda t,u:.085*cos(u+s)*max(0,1-abs(t-.2)*2))
    # Tapered glove cuff, gently bellied elbow and folded cloth along the inner arm.
    sleeve=lofted(fore,elbow,wrist,[
        (-.20,.043,.046,0,0),(-.085,.072,.074,0,0),(.055,.083,.084,0,0),
        (.28,.079,.081,0,0),(.51,.078,.079,0,0),(.82,.069,.072,0,0),
        (.89,.069,.072,0,0),(.966,.064,.068,0,0),(1.016,.054,.055,0,0)],
        lambda t,u: PARKA if t<.89 else RUST if t<.966 else INK,n=20,stops=[.89,.966],power=.90,
        creases=[(.124,.032,.011,-.049),(.35,.031,.01,.06),(.762,.043,.009,.057)],phase=.44*s)
    arc(fore,lambda t:sleeve(t,pi/2,.0015),.24,.868,.0016,RUST,n=8)
    grip=hand(fore,wrist,fist,s)
    # Hand grasp and the pole pivot coincide.
    stick=model.part('Pole_'+tag,grip,fore,'grip X/Z')
    pole(stick,grip,s)

def jacket(model,body):
    profile=[(-.085,.221,.164,0,0),(-.074,.235,.179,0,0),(-.041,.232,.179,0,0),(-.019,.23,.176,0,0),(.008,.226,.17,0,0),
             (.045,.214,.158,0,0),(.091,.206,.151,0,0),(.234,.192,.146,0,0),(.425,.187,.145,0,0),
             (.621,.218,.155,0,0),(.762,.233,.156,0,0),(.844,.251,.149,0,0),(.912,.217,.13,0,0),
             (.969,.147,.105,0,0),(1,.117,.092,0,0)]
    def paint(t,a):
        if t<-.073:return RUST
        if .526<t<.750:return IVORY
        return PARKA
    shell=lofted(body,HIP,NECK,profile,paint,n=40,power=.91,
                 creases=[(.079,.024,.01,.029),(.16,.034,.013,-.046),(.275,.038,.018,.057),(.355,.026,.015,-.048),(.436,.029,.013,.047)],
                 stops=(.526,.75),phase=-.36,warp=lambda t,a:.177*cos(a)*4*sat(t)*(1-sat(t))+.184*(max(0,sin(a))**.61)*sat((.278-t)/.36))
    shell_belt(body, shell,-.033,.0027,RUST,n=34)
    arc(body,lambda t:shell(t,pi/2,.003),-.066,.979,.0048,INK,n=22)
    for s in (-1,1):
        arc(body,lambda t:shell(.176+t*.191,pi/2+s*(.78-.22*t),.002),0,1,.004,RUST,n=9)
        body.ball(shell(.367,pi/2+s*.56,.004),(.005,.005,.013),SILVER,n=8,m=4)
    # A separately padded hood, cut down at the front and gathered in back.
    neck=V((0,.078,1.428))
    body.ball(neck+V((0,.013,.027)),(.118,.105,.104),INK,n=18,m=8)
    hood=[]
    for h,w,d,shift in [(-.104,.095,.046,-.135),(-.075,.145,.076,-.112),(-.021,.161,.108,-.084),
                        (.022,.164,.13,-.053),(.054,.146,.128,-.054),(.069,.124,.092,-.07),
                        (.046,.10,.072,-.09)]:
        hood.append([neck+V((w*cos(m*TAU/24),shift+d*sin(m*TAU/24),h+.009*cos(2*m*TAU/24))) for m in range(24)])
    body.rings(hood,lambda k,i: RUST if k in (0,5) else PARKA)
    for m in [15,18,21]:
        body.line([row[m] for row in hood],.0023,RUST,n=6)
    body.line(hood[3],.0027,RUST,n=6,closed=True)

class Skier(Athlete):
    def bank(self):
        # Pose preview only. In the exported file the athlete is symmetrical.
        ob={p.name:p.ob for p in self.parts}
        rest={p.name:p.origin for p in self.parts}
        ob['Pelvis'].rotation_euler[1]=radians(35)
        ob['Body'].rotation_euler[1]=radians(-14)
        ob['Helmet'].rotation_euler[1]=radians(-6)
        ob['UpperArm_L'].rotation_euler[1]=radians(8)
        ob['UpperArm_R'].rotation_euler[1]=radians(-13)
        bpy.context.view_layer.update()
        def pose(tag,at,rot):
            ob[tag].matrix_world=Matrix.Translation(at)@rot.to_4x4()
            bpy.context.view_layer.update()
        for tag,s in (('L',-1),('R',1)):
            tn,sn,fn=['%s_%s'%(s1,tag) for s1 in ['Thigh','Shin','Ski']]
            # Analytical two-link IK keeps both knees flexed with ski edges on snow.
            bank=radians(32)
            H=ob[tn].matrix_world.translation
            F=V((s*.166+sin(bank)*.166,-.028+s*.058,cos(bank)*.165+sin(bank)*.061))
            HF=F-H
            d=HF.length
            a=(rest[sn]-rest[tn]).length
            b=(rest[fn]-rest[sn]).length
            assert abs(a-b)<d<a+b
            t=(d*d+a*a-b*b)/(2*d)
            fwd=unit(Y-HF*Y.dot(HF)/(d*d))
            K=H+HF*(t/d)+fwd*sqrt(a*a-t*t)
            for n,v,w,start in [(tn,rest[sn]-rest[tn],K-H,H),(sn,rest[fn]-rest[sn],F-K,K)]:
                pose(n,start,v.rotation_difference(w).to_matrix())
            pose(fn,F,Matrix.Rotation(bank,3,'Y'))
            pn='Pole_'+tag
            grip=ob[pn].matrix_world.translation
            original=V((s*.719,-.684,.056))-rest[pn]
            z=(.158 if s<0 else .009)-grip.z
            x=-.556 if s<0 else -.276
            reach=V((x,-sqrt(max(0,original.length_squared-z*z-x*x)),z))
            pose(pn,grip,original.rotation_difference(reach).to_matrix())

def build(rev):
    model=Skier('Alpine')
    pelvis=model.part('Pelvis',(0,0,0),axis='ground pivot, Y carve')
    pelvis.ball(HIP+V((0,.004,-.046)),(.197,.126,.118),PANT,n=26,m=12,power=.84)
    for s in (-1,1):
        pelvis.ball(HIP+V((s*.095,0,-.047)),(.11,.128,.12),PANT,n=20,m=11,power=.86)
    body=model.part('Body',HIP,pelvis,'spine X tuck, Y counter-lean')
    jacket(model,body)
    head=model.part('Helmet',NECK,body,'neck X/Y/Z')
    helmet(head,(0,.173,1.558),angle=-.015)
    for s,tag in [(-1,'L'),(1,'R')]:
        lower(model,pelvis,s,tag)
        upper(model,body,s,tag)
    model.finish(rev,[
        ('chase',(-.38,-3.77,1.905),(0,.02,.815),57,760,780),
        ('profile',(3.49,-.98,1.05),(0,.008,.821),49,780,700),
        ('front',(1.86,3.45,1.53),(0,0,.844),53,740,720),
        ('turn',(1.25,-4.36,2.35),(.35,.04,.71),61,900,740)],
        1,0,{'origin':'Midpoint between the bases. Axis definitions use Blender coordinates.',
              'idle':'Crouched relaxed skier. Helmet and upper body tilt independently.',
              'preview':'The turn is a render-only articulated pose. FBX binds at neutral.'})
