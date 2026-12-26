from body import *

def front_aero():
    for s in (-1,1):
        points=[(.319,.746),(.561,.799),(.741,.808),(.811,.789),(.844,.749),(.833,.684),(.778,.656),(.649,.642),(.409,.642)]
        skin('Headlights • swept',front,[(s*x,z) for x,z in points],[(.97,-.017,'Gasket'),(1,.008,'Gasket'),(.95,.019,'Carbon'),(.83,.03,'Glass')],True)
        tube('Running lights',[front(s*x,z,.053) for x,z in ((.402,.705),(.612,.754),(.722,.763),(.774,.751),(.791,.708))],.013,'Lens',7)
        for x in (.493,.596):
            rod('Projector',front(s*x,.697,.038),front(s*x,.697,.056),.034,'Steel',12)
            rod('Projector lens',front(s*x,.697,.055),front(s*x,.697,.057),.025,'Lens',12)
        shape=[(s*x,z) for x,z in [(.616,.532),(.776,.608),(.856,.58),(.872,.371),(.839,.314),(.67,.311)]]
        skin('Brake air inlet',front,shape,[(1,.009,'Ivory'),(.91,.018,'Trim'),(.84,.023,'Shadow')],True)
        for z in (.375,.443,.507):
            tube('Louver',[front(s*x,z,.031) for x in (.678,.756,.829)],.009,'Trim',5)
        # Crest line has flush vent slots running back along the bonnet.
        for i in range(4):
            z=.877+i*.0055
            tube('Bonnet gills',[front(s*x,z,.018)+Z*.003 for x in (.361,.453,.526)],.008,'Trim',5)
    shape=[(-.543,.596),(.543,.596),(.512,.34),(.451,.302),(-.451,.302),(-.512,.34)]
    skin('Grille surround',front,shape,[(1,.006,'Gasket'),(.96,.015,'Carbon'),(.88,.025,'Shadow')],True)
    for z in (.35,.395,.44,.485,.527,.568):
        tube('Airfoil',[front(x,z,.033) for x in (-.472,-.21,0,.21,.472)],.006,'Trim',5)
    rows=[]
    for z,cap in [(.17,-.056),(.179,.016),(.201,.016),(.218,.004),(.231,-.014),(.242,-.034)]:
        rows.append([V((x,2.06-.17*(abs(x)/.921)**5+cap,z)) for x in [-.921,-.88,-.81,-.65,-.48,-.27,0,.27,.48,.65,.81,.88,.921]])
    grid('Shaped splitter',rows,['Trim','Carbon'],True,identify=lambda i,j:0 if i>1 else 1)
    for j,x in enumerate([-.056,0,.056]):
        block('Crest',front(x,.682,.014),(.028,.017,.059),['Decal','Stripe','Decal'][j],.003,(0,.42,0),1)

def wheel(s,axle):
    name='Wheel'+('R' if axle<0 else 'F')+('R' if s>0 else 'L')
    group_to(name)
    center=V((.814*s,axle,.349));centers[name]=center
    def p(x,r=0,a=0):return center+V((x*s,r*cos(a),r*sin(a)))
    def lathe(name,profile,materials,N=40):
        vs=[];faces=[];indices=[]
        for k,(x,r,key) in enumerate(profile):
            for i in range(N):
                vs.append(p(x,r,tau*i/N))
                if k:
                    j=k*N+i;m=k*N+(i+1)%N
                    faces.append((j-N,m-N,m,j))
                    indices.append(key)
        build(name,vs,faces,materials,s<0,True,indices)
    lathe('Gravel tyre',[
      (-.086,.231,0),(-.102,.246,0),(-.117,.288,0),(-.118,.315,0),
      (-.106,.338,0),(-.095,.346,0),(-.069,.349,0),(.069,.349,0),
      (.094,.346,0),(.11,.336,0),(.117,.313,0),(.119,.278,0),(.114,.251,0),(.111,.228,0)],['Tyre'])
    lathe('Forged rim',[
      (-.104,.219,0),(-.104,.245,0),(.118,.245,0),(.126,.243,1),(.129,.229,1),
      (.127,.219,1),(.107,.212,2),(.01,.212,2)],['Steel','Wheel','Trim'])
    lathe('Rotor and barrel',[(.043,.01,0),(.043,.211,0),(.049,.205,0),(.054,.186,0),
      (.057,.167,1),(.061,.082,1),(.072,.072,0)],['Shadow','Steel'],28)
    for i in range(10):
        angle=tau*i/10
        rows=[]
        for radius,x,w,tilt in [(.041,.095,.257,-.09),(.093,.118,.156,-.05),(.166,.126,.079,.024),(.23,.115,.062,.058)]:
            rows.append([p(x+dx,radius,angle+w*side+tilt) for side,dx in ((-1,-.035),(-.96,-.004),(-.7,.002),(.7,.002),(.96,-.004),(1,-.035),(-1,-.035))])
        grid('Rim • spoke',rows,'Wheel',s>0)
    rod('Axle collar',p(.071),p(.121),.063,'Wheel',20)
    rod('Bore',p(.121),p(.134),.026,'Gasket',10)
    for i in range(5):
        a=tau*i/5+.15
        rod('Stud',p(.115,.044,a),p(.131,.044,a),.009,'Steel',6)
    # Grooves follow the tyre surface and stay within the radius used by physics.
    for i in range(32):
        a=tau*i/32
        for side in (-1,1):
            aa=a+.05*side
            build('Tread block', [p(.012*side,.3493,aa-.023),p(.100*side,.344,aa+.05),p(.099*side,.344,aa+.084),p(.016*side,.3493,aa+.008)],[(0,1,2,3)],'Gasket',s*side>0)
    group_to('Shell')

def splash():
    rng=random.Random(611)
    colors=['A_473D36','A_7D6550','A_5F493C','A_957A63']
    points=[];faces=[];indices=[]
    for i in range(420):
        s=rng.choice([-1,1])
        x=s*mix(.34,.92,rng.random()**.42)
        z=.385+rng.random()**1.85*.268
        if abs(x)<.686:z+=.108
        rad=mix(.0018,.0082,rng.random()**1.9)
        theta=rng.random()*tau
        key=rng.randrange(len(colors))
        points.extend(rear(x+rad*cos(theta+j*tau/4),z+rad*1.47*sin(theta+j*tau/4),.0042) for j in range(4))
        faces.append(tuple(range(i*4,i*4+4)));indices.append(key)
    build('Silt • speckled lower bumper',points,faces,colors,False,False,indices)
    for s in [-1,1]:
        pts=[];faces=[];indices=[]
        q=flank(s)
        for i in range(135):
            y=.68-rng.random()**1.45*1.12
            z=.275+rng.random()**1.85*.248
            rad=mix(.0022,.0078,rng.random()**1.38)
            pts.extend(q(y+rad*1.61*cos(j*tau/4),z+rad*sin(j*tau/4),.0042) for j in range(4))
            faces.append(tuple(range(i*4,i*4+4)));indices.append(rng.randrange(len(colors)))
        build('Sill • dried dirt',pts,faces,colors,s<0,False,indices)

def assemble():
    from glass import glazing
    from tail import lights,rear_aero
    chassis();glazing();lights();rear_aero();front_aero();splash()
    for s in (-1,1):
        for axle in (-1.45,1.12):wheel(s,axle)
