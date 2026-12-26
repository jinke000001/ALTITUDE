from mesh import *

def conifer(g,gold,variant=0):
    # An individual spray from the edge of a tree crown, seen approximately
    # along its dorsoventral normal. Side shoots alternate with occasional gaps.
    bark=hue(0x814021 if gold else 0x664232)
    base=V((0,0,-.023))
    trunk=lambda t:cubic(base,V((-.07,-.012,.31)),V((.075,.045,.63)),V((.046,0,1.01)),t)
    if variant:
        trunk=lambda t:cubic(base,V((.05,-.013,.32)),V((-.092,.042,.58)),V((.152,.013,.97)),t)
    g.tube([trunk(i/25) for i in range(26)],.011,.0015,bark,8)
    def needles(path,density,brightness,scale):
        if gold:
            # Deciduous larch, tufts of gold needles radiating from short shoots.
            for index in range(density):
                t=(index+U(.25,.84))/density
                pos=path(t);d=(path(t+.01)-path(t-.01)).normalized()
                side,depth=axis(d)
                tone=mix(hue(0xC65308),hue(0xFFBC29),U(.18,1.0))
                tone*=brightness*(.78+.26*t)
                rad=U(.80,1.2)*scale
                n=rng.randint(10,20)
                for j in range(n):
                    angle=j*tau/n+U(-.26,.26)
                    spread=U(.32,1.45)
                    v=(d*U(.49,1.05)+spread*(side*cos(angle)+depth*sin(angle))+Z*.18).normalized()
                    q=v*rad*U(.018,.038)
                    col=tone*U(.7,1.25)
                    if j%6==0:col=mix(col,hue(0xFFD460),U(.04,.35))
                    g.tip(pos+q*U(.01,.09),q,U(.0017,.0032),col,bow=U(-.001,.0015))
        else:
            # Evergreen, continuous spiral of needles. Younger growth is yellow-green.
            for index in range(density*6):
                t=(index+R())/(density*6)
                pos=path(t);d=(path(t+.01)-path(t-.01)).normalized()
                side,depth=axis(d)
                angle=2.399963*index+U(-.32,.32)
                v=(d*U(.43,1.29)+side*cos(angle)+depth*sin(angle)+Z*.11).normalized()
                q=v*scale*U(.027,.052)*(.8+.34*sin(pi*t))
                col=mix(hue(0x173829),hue(0x456438),U(.09,1))
                col=mix(col,hue(0xA2AD5B),max(0,t-.68)*1.38*R())
                g.tip(pos,q,U(.0029,.0049),col*brightness*U(.67,1.26),bow=U(-.002,.002))

    def shoot(start,tangent,reach,side,degree,tone):
        main=tangent.normalized()
        bend=V((side*U(-.1,.12),U(-.22,.22),U(-.24,.04)))
        path=lambda t:bez(start,start+reach*(main*.56+bend),start+reach*main,t)
        g.tube([path(j/7) for j in range(8)],.0040 if degree else .0023,.00075,bark*U(.76,1.16),5)
        if degree:
            total=max(4,int(reach*U(21,35)))
            for j in range(total):
                t=(j+U(.21,.8))/total*.84+.04
                d=(path(t+.01)-path(t-.01)).normalized()
                a,depth=axis(d)
                hand=(1 if j%2 else -1)
                u=(d*U(.48,1.08)+a*hand*U(.34,.88)+depth*U(-.52,.52)+Z*U(-.02,.21)).normalized()
                length=reach*U(.30,.56)*(1-.55*t)
                shoot(path(t),u,length,hand,0,tone*U(.87,1.22))
            if gold:needles(path,max(5,int(reach*44)),tone,.88)
            else:needles(path,max(5,int(reach*42)),tone,.85)
        else:
            needles(path,max(4,int(reach*(100 if gold else 122))),tone,1 if gold else .9)
    count=(15 if gold else 14) if variant else (20 if gold else 18)
    for j in range(count):
        sign=1 if j%2 else -1
        t=.074+(.846*(j+U(-.29,.26))/(count-1))
        distance=U(.176,.317)*(.62+.44*sin(t*pi))*(1 if t<.68 else 1-1.5*(t-.68))
        direction=V((sign*U(.47,.97),U(-.38,.45),U(.42,.93)+.48*t))
        if variant:
            distance*=U(.87,1.12)*(.86 if sign>0 else 1.12)
            direction.z+=.13
        shoot(trunk(t),direction,distance,sign,1,U(.72,1.18)*(.7+.42*t))
    needles(lambda t:trunk(.13+.87*t),58,.82,.92)
    for j in range(4):
        s=.87+.022*j
        shoot(trunk(s),V((U(-.29,.29),U(-.15,.15),.94)),U(.076,.135),1,0,1.23)
