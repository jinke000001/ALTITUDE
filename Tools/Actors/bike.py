"""Original downhill frame and standing rider. No third-party geometry or textures."""
from kit import *

CARBON='1A2028'; RUBBER='201E1B'; SOIL='3B342C'; STEEL='75818A'; ALU='B7BEC1'
TEAL='145567'; LIGHTTEAL='368999'; GOLD='D49535'; IVORY='F1E9D9'
BLACK='0D1116'; ORANGE='E85008'; SADDLE='292931'; SHADOW='AD340E'
INK='212029'; TRIM='39343A'; LEATHER='414148'; SKIN='AC7156'; GOGGLES='273B52'

REAR=V((0,-.62,.37)); FRONT=V((0,.62,.37))
BB=V((0,-.176,.358)); LINK=V((0,-.177,.442))
STEM=V((0,.324,.91)); BAR=V((0,.35,.976)); SADDLEPOST=V((0,-.312,.803))
PELVIS=V((0,-.273,1.126)); SHOULDER=V((0,.115,1.433)); NECK=V((0,.199,1.495))
def grip(s): return V((s*.333,.275,.986))
def hub(o,x): return o + x*X

def wheels(m,parent,front):
    p=FRONT if front else REAR
    w=m.part('WheelFront' if front else 'WheelRear',p,parent,'X')
    # Lathed casing, bead, alloy rim. Staggered tall lugs run all the way around both shoulders.
    w.revolve(p,X,[(-.028,.322),(-.035,.338),(-.034,.352),(-.027,.359),(-.014,.363),(.014,.363),(.027,.359),(.034,.352),(.035,.338),(.028,.322),(.018,.309),(-.018,.309)],RUBBER,64)
    w.revolve(p,X,[(-.019,.301),(-.021,.319),(.021,.319),(.019,.301),(.008,.293),(-.008,.293)],CARBON,56)
    for s in (-1,1):
        w.torus(p+s*.0328*X,X,.333,.0018,SOIL,52,4)
        w.torus(p+s*.019*X,X,.317,.0017,STEEL,48,4)
    for j in range(50):
        for col in (-1,0,1):
            a=(j+(.44 if col else 0))*TAU/50
            side=col if col else (-1)**j
            tilt=col*.42; skew=.19*side
            rot=Matrix.Rotation(a,3,'X')@Matrix.Rotation(-tilt,3,'Z')@Matrix.Rotation(skew,3,'Y')
            w.block(p+V((.030*col,(.358 if col else .366)*cos(a),(.358 if col else .366)*sin(a))),
                    (.013 if col else .029,.008,.020 if col else .015),SOIL if (j*3+col)%7!=2 else RUBBER,rot)
    w.rod(hub(p,-.057),hub(p,.057),.017,CARBON,14)
    for s in (-1,1):
        w.rod(hub(p,.026*s),hub(p,.033*s),.036,STEEL,18)
        w.rod(hub(p,.048*s),hub(p,.072*s),.013,ALU,10)
        for l in range(14):
            a=(2*l+(s==1))*TAU/28
            b=a+(-1)**l*TAU*2.65/28
            w.rod(p+V((s*.031,.032*cos(b),.032*sin(b))),p+V((s*.005,.297*cos(a),.297*sin(a))),.00135,STEEL,5)
    # Six-arm vented rotor and independent fixed hydraulic caliper.
    rp=hub(p,-.047)
    w.revolve(rp,X,[(-.0015,.086),(-.0015,.1),(.0015,.1),(.0015,.086)],ALU,36)
    for i in range(6):
        t=i*TAU/6
        w.beam(rp+V((0,.021*cos(t),.021*sin(t))),rp+V((0,.093*cos(t+.34),.093*sin(t+.34))),.004,.011,STEEL)
    parent.block(rp+V((-.005,-.084,.041)),(.036,.031,.06),CARBON,(-.37,0,0),.005)
    if not front:
        for i in range(8):
            r=.098-i*.010
            w.revolve(hub(p,.035+.004*i),X,[(-.0015,r*.62),(-.0015,r),(.0015,r),(.0015,r*.62)],STEEL if i%2 else CARBON,20)
        w.rod(hub(p,.045),hub(p,.074),.021,CARBON,12)

def cycle(m):
    f=m.part('Frame')
    f.loft(BB,(0,.379,.801),[(0,(.032,.041)),(.13,(.043,.054)),(.38,(.035,.050)),(.83,(.033,.047)),(1,(.045,.049))],
           lambda a,b:LIGHTTEAL if b in (3,4,5) else TEAL,16,X,.75)
    junction=V((0,-.245,.611))
    f.loft(junction,(0,.343,.854),[(0,(.029,.027)),(.42,(.028,.022)),(.8,(.03,.028)),(1,(.042,.037))],TEAL,12)
    f.rod(BB,SADDLEPOST,.03,TEAL,14,.021)
    f.band(BB,SADDLEPOST,.77,1,.016,STEEL)
    f.band(BB,SADDLEPOST,.719,.792,.025,CARBON)
    f.rod((0,.394,.767),STEM,.039,TEAL,16,.032)
    f.band((0,.394,.767),STEM,.87,.97,.036,CARBON)
    f.rod(BB-X*.065,BB+X*.065,.043,TEAL,18)
    # Shaped saddle and rails.
    f.loft((0,-.427,.828),(0,-.171,.809),[(0,(.038,.009)),(.08,(.068,.016)),(.24,(.074,.018)),(.45,(.055,.015)),(.7,(.026,.011)),(.96,(.023,.009)),(1,(.015,.006))],SADDLE)
    for side in (-1,1):
        f.rod((.026*side,-.393,.814),(.026*side,-.308,.785),.004,STEEL,6)
        f.rod((.026*side,-.308,.785),(.026*side,-.202,.8),.004,STEEL,6)
    link=m.part('Swingarm',LINK,f,'X')
    for side in (-1,1):
        a=REAR+X*side*.071; b=LINK+X*side*.046
        link.loft(a,b,[(0,.017),(.25,(.014,.022)),(.80,(.017,.034)),(1,(.015,.026))],TEAL,10)
        link.rod(a,(.037*side,-.273,.632),.012,TEAL,10,.016)
        link.rod((.036*side,-.273,.632),b,.015,TEAL,8)
        link.beam((.034*side,-.278,.629),(.034*side,-.113,.571),.012,.036,CARBON,.003)
        for h in [a,b,V((.034*side,-.273,.632)),V((.034*side,-.113,.571))]:
            link.rod(h-X*.016,h+X*.016,.012,STEEL,10)
    wheels(m,link,False)
    # Coil-over spring, linkage bearings, and rebound adjuster.
    a=V((0,-.134,.47));b=V((0,-.047,.67))
    f.rod(a,b,.016,CARBON);f.band(a,b,.08,.26,.021,ALU);f.band(a,b,.82,.93,.026,ORANGE)
    i,j,k=basis(b-a)
    f.line([at(a,b,.18+.63*t)+.026*(i*cos(13*TAU*t)+j*sin(13*TAU*t)) for t in (i/126 for i in range(127))],.0048,ORANGE,6)
    f.rod(b-X*.041,b+X*.041,.012,STEEL)
    # Steering assembly. Local steering axis follows the head tube.
    fork=m.part('Fork',STEM,f,'(0,-0.44,+0.90)')
    for s in (-1,1):
        a=FRONT+X*.073*s;b=V((.073*s,.382,.788))
        fork.loft(a,b,[(0,.022),(.10,.027),(.62,.026),(.66,.027),(.68,.019),(1,.019)],lambda k,j:GOLD if k>=4 else CARBON,12)
        fork.band(a,b,.64,.69,.029,BLACK)
        fork.band(a,b,.33,.41,.027,ORANGE)
        fork.rod(b,V((0,.38,.788)),.024,CARBON)
        fork.rod(STEM,(0,.38,.788),.023,STEEL)
        fork.line([BAR,(.142*s,.33,.989),(.25*s,.294,.99),(.394*s,.263,.984)],.0125,CARBON,10)
        fork.rod((.27*s,.292,.99),(.392*s,.263,.984),.018,BLACK,10)
        fork.rod((.263*s,.294,.99),(.275*s,.292,.99),.022,STEEL,10)
        fork.rod((.265*s,.292,.982),(.284*s,.334,.949),.006,CARBON,8)
        fork.rod((.284*s,.334,.949),(.36*s,.321,.943),.005,STEEL,8)
        hose=bezier((.26*s,.316,.988),(.26*s,.56,.944),(-.14*s,.53,.846),(-.04*s,.402,.684))
        if s<0: hose+=bezier(hose[-1],(.10,.38,.625),(-.088,.384,.53),(-.059,.541,.40))[1:]
        else: hose+=bezier(hose[-1],(-.083,.18,.58),(-.065,-.155,.41),(-.066,-.389,.418))[1:]
        fork.line(hose,.0033,BLACK,5)
    fork.rod(STEM,BAR,.023,CARBON,12)
    fork.rod((-.062,.35,.976),(.062,.35,.976),.019,STEEL,12)
    wheels(m,fork,True)
    # Rear mech, chain tension run and toothed crankset.
    idler=V((.067,-.568,.275))
    f.beam(hub(REAR,.066),idler,.016,.024,CARBON,.004)
    f.rod(idler-X*.009,idler+X*.009,.023,STEEL)
    crank=m.part('Crank',BB,f,'X')
    crank.revolve(hub(BB,.067),X,[(-.004,.047),(-.004,.073),(.004,.073),(.004,.047)],STEEL,28)
    crank.rod(hub(BB,-.085),hub(BB,.085),.021,CARBON)
    for j in range(5):
        theta=TAU*j/5
        crank.beam(hub(BB,.067),hub(BB,.067)+V((0,.066*cos(theta),.066*sin(theta))),.007,.018,CARBON)
    f.line([(.067,-.62,.421),(.067,-.176,.434),(.067,-.117,.408),(.067,-.102,.35),(.067,-.17,.283),(.067,-.565,.253),(.067,-.59,.277),(.067,-.676,.366),(.067,-.645,.413)],.0047,ALU,6,True)
    pedals={}
    for s,tag in [(-1,'L'),(1,'R')]:
        p=BB+X*s*.135+Y*s*.170
        crank.beam(BB+X*s*.077,p-X*s*.049,.015,.031,CARBON,.005)
        crank.rod(p-X*s*.06,p+X*s*.055,.009,STEEL,8)
        pedal=m.part('Pedal'+tag,p,crank,'X')
        pedal.block(p,(.107,.108,.018),CARBON,None,.004)
        pedals[s]=pedal
    return f,fork,pedals

def knee(a,b,s):
    d=b-a
    axial=unit(d)
    outward=unit(V((s*.24,1,0))-axial*axial.dot(V((s*.24,1,0))))
    h=(d.length_squared+.441**2-.448**2)/(2*d.length)
    return a+axial*h+outward*sqrt(max(0,.441**2-h*h))
def shoe(m,p,s,tag):
    anchor=p.origin
    ankle=anchor+V((0,-.085,.105))
    foot=m.part('Boot'+tag,ankle,p,'X')
    a=anchor+V((0,-.155,.024)); b=anchor+V((0,.123,.024))
    foot.loft(a,b,[(0,(.029,.011)),(.05,(.043,.017)),(.42,(.05,.014)),(.76,(.057,.019)),(.9,(.051,.014),0,-.006),(1,(.035,.009),0,-.017)],RUBBER,14,X,.65)
    a.z+=.036;b.z+=.036
    foot.loft(a,b,[(0,(.034,.028)),(.12,(.048,.048)),(.3,(.052,.054)),(.56,(.053,.037)),(.8,(.055,.027)),(1,(.038,.018))],TRIM,14,X,.74)
    for k in range(3):
        foot.rod((anchor.x-.046,anchor.y-.038+k*.025,anchor.z+.105-.011*k),(anchor.x+.046,anchor.y-.038+k*.025,anchor.z+.105-.011*k),.004,LEATHER,6)
    foot.block(anchor+V((0,-.152,.073)),(.05,.006,.012),STEEL)
    foot.line([anchor+V((.049*s,-.109,.065)),anchor+V((.055*s,-.055,.079)),anchor+V((.055*s,.071,.05))],.004,LEATHER,5)
    foot.block(anchor+V((0,-.148,.069)),(.046,.017,.026),LEATHER,None,.004)
    foot.block(anchor+V((0,-.157,.067)),(.028,.006,.009),STEEL)
    foot.rod(anchor+V((s*.044,-.118,.038)),anchor+V((s*.050,.083,.039)),.0032,STEEL,5)
    return ankle

def legs(m,pelvis,pedals):
    pelvis.loft((0,-.294,1.013),(0,-.248,1.188),[(0,(.088,.057)),(.16,(.145,.091)),(.42,(.167,.115)),(.7,(.165,.125)),(1,(.148,.12))],INK,24)
    for s,tag in [(-1,'L'),(1,'R')]:
        ankle=shoe(m,pedals[s],s,tag); hip=PELVIS+V((.087*s,0,0))
        bend=knee(hip,ankle,s)
        thigh=m.part('Thigh'+tag,hip,pelvis,'X')
        shin=m.part('Shin'+tag,bend,thigh,'X')
        # Lower shorts are slightly loose with folds above the kneepads.
        thigh.loft(hip,bend,[(-.07,(.064,.077)),(.09,(.089,.106)),(.27,(.086,.104)),(.42,(.082,.097)),(.54,(.086,.095)),(.58,(.080,.088)),(.63,(.085,.094)),(.82,(.081,.087)),(.855,(.074,.080)),(.88,(.08,.087)),(.93,(.075,.082))],lambda k,j:TRIM if k==9 or j==(0 if s>0 else 10) else INK,20,X,.86)
        thigh.band(hip,bend,.80,1.08,.066,CARBON)
        shin.loft(bend,ankle,[(-.045,.057),(.05,.061),(.19,.058),(.29,.055),(.35,.055),(.39,.052),(.54,.046),(.7,.038),(.89,.034),(1,.038)],SKIN,16)
        shin.loft(bend,ankle,[(-.088,.046),(-.01,.066),(.076,.068),(.203,.059),(.254,.059)],CARBON,16)
        shin.ball(bend+V((0,.034,.006)),(.064,.040,.082),TRIM,16,8,power=.75)
        shin.line([bend+V((.053*s,.037,z)) for z in (-.04,.023,.057)],.006,CARBON,5)
        thigh.rod(at(hip,bend,.28)+X*.083*s,at(hip,bend,.52)+X*.083*s,.003,LEATHER,5)
        shin.band(bend,ankle,.173,.245,.061,INK)
        shin.band(bend,ankle,.175,.190,.062,LEATHER)
        thigh.band(hip,bend,.915,.936,.082,TRIM)
        thigh.beam(at(hip,bend,.23)+X*s*.085,at(hip,bend,.47)+X*s*.086,.008,.065,TRIM,.003)
        shin.loft(bend,ankle,[(.515,.05),(.57,.049),(.76,.041),(.91,.04),(1.03,.039)],lambda k,j:TRIM if k==0 else CARBON,16)
        print('LEG',tag,'hip',hip,'knee',bend,'ankle',ankle)

def jacket(m,pelvis):
    torso=m.part('Torso',PELVIS+V((0,0,.015)),pelvis,'X')
    a=PELVIS+V((0,-.006,-.003));b=SHOULDER+V((0,.043,.033))
    xaxis,yaxis,zaxis=basis(b-a)
    shape=[(0,.159,.128),(.05,.166,.137),(.17,.16,.128),(.32,.157,.127),(.53,.174,.14),(.75,.199,.141),(.84,.215,.132),(.91,.194,.11),(.96,.14,.083),(1,.096,.061)]
    folds=[(.09,.108,.011),(.195,-.096,.014),(.285,.114,.013),(.379,-.133,.015),(.497,.101,.009),(.579,-.078,.006)]
    def cloth(t,theta):
        r,d=sample(shape,t);cx=cos(theta);sn=sin(theta)
        ridge=0
        for k,(ctr,slant,amp) in enumerate(folds):
            g=t-(ctr+slant*cx+.027*sin(3*theta+k*2.9))
            ridge+=amp*(exp(-(g/.029)**2)-.67*exp(-((g+.034)/.032)**2))
        ridge+=.0026*sin(theta*8+3*t)
        return at(a,b,t)+xaxis*((r+ridge*.7)*cx)+yaxis*((d+ridge)*sn-.026*sin(t*pi))
    n=36;rows=[]
    for j in range(37):
        row=[]
        for k in range(n):
            theta=k*TAU/n
            split=.784-.235*cos(theta)
            t=min(.985,split)*j/28 if j<=28 else min(.985,split)+(1-min(.985,split))*(j-28)/8
            row.append(cloth(t,theta))
        rows.append(row)
    torso.rings(rows,lambda k,j:IVORY if k>=28 else SHADOW if k==0 else ORANGE)
    torso.line(rows[1],.0025,SHADOW,5,True,Z)
    for j in (18,35):
        torso.line([row[j] for row in rows[1:21]],.0027,SHADOW,5)
    # The folded ridgeline sits on the flatter panel above the lumbar folds.
    # Both edges follow the cloth. Each patch is part of the torso mesh.
    def applique(points,width):
        verts=[]
        for j,(left,right) in enumerate(zip(points,points[1:])):
            for k in range(0 if j==0 else 1,7):
                a0=left[0]+(right[0]-left[0])*k/6
                h=left[1]+(right[1]-left[1])*k/6
                v=(xaxis*cos(a0)+yaxis*sin(a0))*.0022
                verts.extend([cloth(h-width*.5,a0)+v,cloth(h+width*.5,a0)+v])
        faces=[(j,j+2,j+3,j+1) for j in range(0,len(verts)-2,2)]
        torso.add(verts,faces,IVORY,True)
    applique([(4.454,.584),(4.648,.673),(4.865,.579)],.021)
    applique([(4.784,.663),(4.967,.585)],.021)
    torso.rod((0,.115,1.433),(0,.243,1.567),.07,SKIN,14)
    torso.loft((0,.110,1.433),(0,.205,1.513),[(0,.102),(.72,.091),(.79,.095),(1,.078)],lambda k,j:CARBON if k>0 else ORANGE,18)
    for s,tag in [(-1,'L'),(1,'R')]:
        shoulder=SHOULDER+V((s*.165,-.003,-.019))
        elbow=V((s*.376,.012,1.201))
        wrist=grip(s)+V((s*.004,-.022,.052))
        arm=m.part('UpperArm'+tag,shoulder,torso,'X')
        forearm=m.part('Forearm'+tag,elbow,arm,'X')
        arm.loft(shoulder,elbow,[(-.27,.034),(-.21,.069),(-.11,.084),(.04,.085),(.17,.081),(.35,.075),(.43,.074),(.6,.066),(.72,.059),(.775,.061),(.87,.059),(.99,.052),(1.05,.036)],lambda k,j:IVORY if s>0 and k<6 else ORANGE,18)
        forearm.ball(elbow,(.057,.059,.058),ORANGE,16,8)
        forearm.loft(elbow,wrist,[(-.16,.021),(-.089,.048),(.02,.058),(.18,.062),(.36,.059),(.56,.051),(.625,.057),(.733,.046),(.766,.048),(.84,.045),(.9,.041),(1,.037)],lambda k,j:SHADOW if k==10 else ORANGE,18)
        forearm.band(elbow,wrist,.937,1.04,.041,CARBON)
        forearm.band(elbow,wrist,.842,.874,.046,SHADOW)
        print('ARM',tag,'shoulder',shoulder,'elbow',elbow,'wrist',wrist)
    return torso
def gloves(m,fork):
    for s,tag in [(-1,'L'),(1,'R')]:
        p=grip(s)
        hand=m.part('Glove'+tag,p,fork,'X')
        hand.ball(p+V((0,-.013,.014)),(.05,.039,.041),CARBON,14,8)
        for k in range(4):
            tip=p+V(((.033-.021*k)*s,.019,.008))
            hand.line([tip+V((0,-.024,.021)),tip+V((0,0,.014)),tip+V((0,.009,-.016)),tip+V((0,-.011,-.029))],.0112,BLACK,7)
        hand.ball(p+V((-.04*s,-.009,-.009)),(.015,.036,.016),BLACK,10,6)
def helmet(m,torso):
    head=m.part('Head',NECK,torso,'XZ')
    c=V((0,.272,1.606))
    head.ball(c,(.104,.119,.125),BLACK,20,10)
    shell=[(-.102,.093,.098),(-.089,.117,.126),(-.065,.127,.143),(-.046,.128,.149),(-.011,.134,.151),(.022,.137,.15),(.064,.125,.142),(.094,.108,.119),(.116,.084,.091),(.130,.052,.054),(.135,.019,.018)]
    rows=[]
    for z,rx,ry in shell:
        row=[]
        for j in range(36):
            a=TAU*j/36
            shape=(1-ease((z-.043)/.08))
            row.append(c+V((rx*cos(a),ry*sin(a)-.014,z+shape*(-.014*max(0,-sin(a))+.014*abs(cos(a))**3))))
        rows.append(row)
    head.rings(rows,lambda k,j:ORANGE if k==1 or k>=7 and j in (23,30) else BLACK if k==0 else CARBON if k<=5 else TRIM)
    head.line(rows[3],.0026,ORANGE,5,True,Z)
    # Vented crown and visor, one-piece angular jaw guard, recessed mouth vents.
    for s in (-1,1):
        head.ball(c+V((.065*s,-.142,.032)),(.021,.009,.014),BLACK,12,6,(0,0,s*.35),.67)
        head.ball(c+V((.042*s,-.048,.124)),(.012,.054,.006),BLACK,12,6,(.22,.39*s,0),.65)
        head.ball(c+V((.100*s,-.068,.084)),(.012,.04,.007),BLACK,12,6,(.30,.7*s,0),.62)
        head.rod(c+V((.124*s,.012,-.021)),c+V((.140*s,.012,-.021)),.036,TRIM,16)
        head.rod(c+V((.134*s,.012,-.021)),c+V((.144*s,.012,-.021)),.014,BLACK,12)
        head.line([c+V((.117*s,-.068,-.037)),c+V((.130*s,.025,-.040)),c+V((.125*s,.079,-.067)),c+V((.099*s,.135,-.088))],.004,ORANGE,5)
        head.beam(c+V((.115*s,.003,.061)),c+V((.101*s,.197,.062)),.027,.015,TRIM,.005)
    head.loft(c+V((0,.008,-.045)),c+V((0,.185,-.087)),[(0,(.122,.064)),(.41,(.129,.042)),(.74,(.107,.046)),(.96,(.074,.04)),(1,(.061,.034))],CARBON,20,X,.56)
    head.block(c+V((0,.187,-.084)),(.11,.014,.051),BLACK,(.33,0,0),.005)
    for j in range(-3,4):
        head.rod(c+V((.012*j,.198,-.103)),c+V((.012*j,.188,-.068)),.0025,TRIM,5)
    for rad,y,z,key in [((.122,.064,.062),.099,.009,BLACK),((.111,.058,.047),.111,.009,GOGGLES)]:
        head.ball(c+V((0,y,z)),rad,key,18,10,power=.54)
    head.ball(c+V((0,.135,.070)),(.137,.110,.012),CARBON,20,6,(-.106,0,0),.73)
    head.block(c+V((0,-.166,-.007)),(.043,.006,.012),STEEL,None,.002)
    head.block(c+V((0,-.156,.047)),(.069,.006,.012),BLACK,None,.002)

def build(rev):
    m=Model('Enduro')
    m.finish_type([ALU,STEEL,GOLD],.27,.72)
    m.finish_type([TEAL,LIGHTTEAL],.30,.28)
    m.finish_type([GOGGLES],.15,.32)
    m.finish_type([ORANGE,IVORY,INK,SKIN,TRIM,LEATHER,SHADOW],.78)
    m.finish_type([BLACK,CARBON,RUBBER,SOIL,SADDLE],.62)
    frame,fork,pedals=cycle(m)
    pelvis=m.part('Pelvis',PELVIS,frame,'XYZ')
    legs(m,pelvis,pedals)
    torso=jacket(m,pelvis)
    gloves(m,fork)
    helmet(m,torso)
    views=[('chase',(1.31,-5.21,2.57),(0,.22,1.365),30.5,1366,768),
           ('side',(4.65,-.12,1.25),(0,0,.902),52,1220,960),
           ('detail',(1.65,-3.83,1.72),(0,-.06,.905),56,1180,1100),
           ('front',(-2.3,4.2,1.75),(0,0,.942),55,1080,900)]
    m.finish(rev,views,.84,-.001,{'wheelRadius':.37,'wheelbase':1.24,'crankRadius':.17,
        'frontSteering':'Fork axis +Z leaning toward -Y. Pivot at crown top.',
        'stance':'Level pedals. Rotate each pedal against its crank to keep soles level. Boots follow each pedal. For sustained pedalling, solve the shin and thigh to the ankle anchors.'})
