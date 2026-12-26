from mesh import *

def fern(g,autumn=False):
    # Arching alpine wood-fern rosette. Each pinnate frond is generated in
    # its own tilted plane, with alternate lobed pinnae around a central rib.
    stem=hue(0x6D5924 if autumn else 0x728234)
    dark=hue(0x87531F if autumn else 0x375127)
    bright=hue(0xCE8A24 if autumn else 0x7F8527)
    edge=hue(0xEBAD3A if autumn else 0xD4B64B)
    g.tube([Z*(-.038),Z*.058],.016,.009,stem)
    for j in range(13):
        upper=j<4
        s=(1 if j%2 else -1)
        turn=j*2.39996
        rad=U(.14,.44) if upper else U(.43,.88)
        high=U(.54,.83) if upper else U(.29,.57)
        pos=V((s*U(.0,.036),U(-.05,.05),-.03))
        knee=V((rad*.27*s,sin(turn)*.058,high*.48))
        arch=V((rad*.68*s,sin(turn)*.23,high*1.54))
        tip=V((rad*s,sin(turn)*.42,high*(U(.74,1.12) if upper else U(.43,.95))))
        curve=lambda t:cubic(pos,knee,arch,tip,t)
        g.tube([curve(i/28) for i in range(29)],.006 if upper else .005,.0009,stem*U(.7,1.25),4)
        tone=mix(dark,bright,U(.26,1))*U(.64,1.09)
        if j==12:tone=mix(tone,hue(0x9A5811),.64)
        spin=U(-.98,.98)
        n=rng.randint(13,21) if upper else rng.randint(12,17)
        for i in range(2*n):
            t=.146+.833*(i+R()*.36)/(2*n)
            side=1 if i%2 else -1
            p=curve(t)
            d=(curve(t+.01)-curve(t-.01)).normalized()
            tangent,depth=axis(d)
            angle=spin+.75*sin(t*pi+turn)
            along=tangent*cos(angle)+depth*sin(angle)
            scale=.128*(1.12 if upper else .96)
            reach=scale*(.1+.92*max(0,sin(pi*((t-.10)/.91)**.78))**.79)*U(.89,1.12)
            direction=(along*side*U(.68,1)+d*(.32+.50*t)+Z*.06).normalized()
            top=p+reach*direction
            ref=p+reach*(direction*.59+Z*U(-.13,.02)+depth*U(-.08,.11))
            taper=lambda k:(.063+max(0,sin(pi*k**.76))**.93)*(1 if int(k*12)%2==0 else .78)
            col=mix(tone,edge,((t*.65+.16*R())**2))*U(.79,1.15)
            h=min(.015,.169*reach)*U(.82,1.21)
            g.blade(lambda a:bez(p,ref,top,a),h,col,U(-.26,.23)+.42*spin,12,taper,U(-.45,.45),.24,.22)
        # A narrow terminal segment hides the last pair's petioles.
        g.tip(curve(.955),curve(1)-curve(.955),.011,mix(tone,edge,.41))

def bilberry(g):
    # Woody red bilberry growing in a patch, ripe dark berries along the undersides.
    bark=hue(0x77402A)
    g.tube([Z*(-.04),Z*.15],.012,.007,bark)
    def leaf(p,d,length,tone,twist):
        side,normal=axis(d)
        ref=p+(d*.47+Z*U(-.02,.24)+normal*U(-.12,.12))*length
        tip=p+d*length
        taper=lambda t:(.045+sin(pi*t**.93)**.85)*(.94 if int(t*12)%2 else 1)
        w=length*U(.20,.31)
        fn=lambda t:bez(p,ref,tip,t)
        g.blade(fn,w,tone,twist,10,taper,U(-.67,.54),U(.13,.31),.36)
        if R()<.57:g.tube([fn(t/5)-Y*.0018 for t in range(5)],.0012,.00022,mix(tone,hue(0xF8C168),.38),3)
    def spray(pos,tip,color):
        mid=mix(pos,tip,.48)+V((U(-.061,.061),U(-.066,.055),U(-.027,.04)))
        fn=lambda t:bez(pos,mid,tip,t)
        g.tube([fn(i/8) for i in range(9)],.005,.001,bark*U(.75,1.5),5)
        n=rng.randint(6,12)
        phase=U(0,tau)
        for j in range(n):
            t=.073+.927*(j+R()*.66)/n
            p=fn(t)
            scale=U(.043,.104)
            tangent=(fn(t+.01)-fn(t-.01)).normalized()
            angle=phase+2.39996*j
            d=V((cos(angle),sin(angle)*.76,U(-.37,.81)))+tangent*.33
            d.normalize()
            q=p+d*U(.011,.034)
            g.tube([p,q],.0014,.001,bark,4)
            pigment=mix(color,hue(0xF6A547),min(1,U(.0,.18)*t))*U(.59,1.25)
            if R()<.22:pigment=hue(C([0x63272B,0x803512,0x746329,0xAC450E]))
            leaf(q,d,scale,pigment,U(-1.06,.96))
            if j>2 and R()<.093:
                a=p+d*.024-Z*U(.017,.029)
                g.tube([p,a],.0016,.0009,bark,3)
                g.cluster(a,.013,hue(C([0x34304B,0x452234,0x48233F])))
                g.cluster(a-Z*.011,.005,hue(0x231E2B))
    for i in range(10):
        a=i*tau/10+.36
        high=U(.34,.69) if i<8 else U(.57,.76)
        reach=U(.32,.58) if i<8 else U(.15,.34)
        base=V((U(-.13,.13),U(-.04,.04),-.026))
        top=V((reach*cos(a),.31*sin(a),high))
        lower=mix(base,top,.48)+V((U(-.08,.08),0,-.064))
        fn=lambda t:bez(base,lower,top,t)
        g.tube([fn(j/9) for j in range(10)],.008,.002,bark,5)
        pigment=mix(hue(0x752226),hue(0xB73421),R())
        for j in range(6):
            t=U(.15,.86)
            q=a+j*2.39996
            p=fn(t)
            tip=p+V((U(.12,.31)*cos(q),.18*sin(q),U(.105,.32)*(1-.43*t)))
            spray(p,tip,pigment*(.61+.49*t))
        spray(fn(.66),top+Z*.072,pigment*1.08)

def turf(g,green=False):
    # A rim of dry blades, darker collapsed litter, and several open seed heads.
    high=hue(0xB8A440 if green else 0xD1A348)
    low=hue(0x566522 if green else 0x795126)
    g.tube([Z*(-.025),Z*.15],.012,.008,low)
    for j in range(228 if green else 188):
        turn=j*2.39996
        length=U(.17,.69)
        scale=U(.66,1.14)
        spread=U(.11,.52)*scale
        radius=V((cos(turn),sin(turn)*.58,0))
        start=radius*U(.014,.193)-Z*U(.021,.067)
        lift=U(.82,1.34)
        knot=start+Z*length*.46+radius*spread*U(.05,.15)
        bend=start+Z*length*lift+radius*spread*U(.18,.64)
        tip=start+Z*length*U(.35,1.17)+radius*spread
        if j%5==0:tip.z*=.56
        if j%7==0:bend.x+=U(-.18,.18)
        tone=mix(low,high,R())*U(.68,1.18)
        if j%6==0:tone*=.62
        fn=lambda t:cubic(start,knot,bend,tip,t)
        g.blade(fn,U(.002,.0096),tone,U(-.93,.96),9,None,U(-1.6,1.6),.24,.24)
    for j in range(22):
        sign=C([-1,1])
        stalk=V((U(-.12,.13),U(-.19,.16),-.029))
        top=V((sign*U(.08,.58),U(-.22,.22),U(.39,.94)))
        ref=mix(stalk,top,.49)+V((-sign*.097,.016,.12))
        fn=lambda t:bez(stalk,ref,top,t)
        pigment=mix(low,high,U(.63,1))
        g.tube([fn(i/10) for i in range(11)],.0027,.0012,pigment,4)
        for k in range(rng.randint(13,25)):
            t=U(.74,.99);p=fn(t);d=(fn(t+.01)-fn(t-.01)).normalized()
            s=flat(d)*(1 if k%2 else -1)
            q=d*U(.018,.052)+s*U(.002,.022)
            g.tip(p,q,U(.003,.007),pigment*U(.91,1.64))
            g.tip(p+q*.56,q*1.45,.00125,pigment*1.46)

def build(name,g):
    if name.startswith('Fern'):fern(g,name.endswith('Rust'))
    elif name.startswith('Bilberry'):bilberry(g)
    elif name in ('Tuft','Sedge'):turf(g,name=='Sedge')
    else:raise ValueError(name)
