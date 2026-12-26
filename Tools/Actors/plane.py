"""Scout. Original two-seat mountain taildragger with articulated flight controls."""
from kit import *

CREAM='F2E5C9'; EDGE='BAAB93'; PAINT='E64D20'; BRICK='B63213'
GLASS='213348'; BLUE='38536A'; BLACK='101721'; GRAPHITE='272F39'; NIGHT='25344B'
TIRE='221F20'; CHROME='B9C3C6'; ALLOY='74828B'; NAV_R='23D786'; NAV_L='F63220'; LIGHT='FFF5CD'

# Longitudinal stations. Height, width, half-height and cross-section roundness.
STATIONS=[
    (-4.735,-.114,.021,.038,.93),(-4.696,-.110,.056,.098,.95),(-4.48,-.096,.078,.143,.87),
    (-4.22,-.078,.10,.174,.86),(-3.72,-.061,.13,.201,.81),(-3.3,-.05,.156,.226,.80),
    (-2.78,-.041,.208,.253,.79),(-2.33,-.029,.252,.286,.77),(-1.97,-.01,.303,.341,.74),
    (-1.63,.003,.366,.399,.73),(-1.49,.019,.397,.437,.73),(-1.43,.025,.414,.461,.71),
    (-1.29,.039,.444,.526,.7),(-1.145,.047,.474,.578,.69),(-1.02,.047,.491,.609,.66),
    (-.97,.046,.497,.613,.65),(-.82,.046,.514,.622,.63),(-.59,.045,.528,.628,.61),
    (-.24,.046,.541,.635,.60),(-.174,.046,.542,.636,.60),(.06,.049,.545,.64,.60),
    (.48,.044,.533,.628,.61),(.53,.042,.529,.623,.62),(.69,.028,.5,.541,.65),
    (.91,-.018,.462,.436,.70),(1.03,-.051,.439,.351,.74),(1.09,-.056,.435,.347,.75),
    (1.17,-.057,.43,.346,.76),(1.54,-.052,.425,.337,.78),(1.83,-.04,.414,.332,.8),
    (2.01,-.032,.394,.318,.82),(2.11,-.026,.365,.302,.83),(2.153,-.022,.319,.274,.86),
    (2.166,-.019,.26,.224,.91),(2.17,-.018,.19,.181,.95)]
DIV=48
def station(y,theta,gap=0):
    h,w,d,p=sample(STATIONS,y)
    return V(((w+gap)*soft(sin(theta),p),y,h+(d+gap)*soft(cos(theta),p)))
def wall(y,z,side,gap=.004):
    h,w,d,p=sample(STATIONS,y)
    return V((side*(w*max(0,1-abs((z-h)/d)**(2/p))**(.5*p)+gap),y,z))
def surface_col(k,j):
    y=.5*(STATIONS[k][0]+STATIONS[k+1][0])
    angle=min(j+.5,DIV-j-.5)*360/DIV
    rear=-1.43<y<-1.02 and angle<59
    side=((-1.43<y<-.24) or (-.174<y<.48)) and 42<angle<90
    front=.53<y<1.03 and angle<82
    if rear or side or front:
        if -1.02<y<-.97:return CREAM
        if front and angle<7:return NIGHT
        return BLUE if (angle<25 or 43<angle<51) else GLASS
    if 1.09<y<1.17 and angle>97:return NIGHT
    return CREAM if angle<137 else EDGE
def skin(body):
    body.rings([[station(y,k*TAU/DIV) for k in range(DIV)] for y,*_ in STATIONS],surface_col)
    for s in (-1,1):
        # Windshield borders stay on the actual loft.
        for a,b,angles in [(-1.43,-1.02,(0,8)),(-.97,-.24,(6,12)),(-.174,.48,(6,12)),(.53,1.03,(0,11))]:
            ys=[y for y,*_ in STATIONS if a<=y<=b]
            for y in [a,b]:
                body.line([station(y,s*k*TAU/DIV,.005) for k in range(angles[0],angles[1]+1)],.009,NIGHT,6)
            for ang in angles:
                if ang!=0:body.line([station(y,s*ang*TAU/DIV,.005) for y in ys],.010,NIGHT,6)
        body.line([station(y,s*12*TAU/DIV,.006) for y,*_ in STATIONS if -1.43<=y<=-1.02],.009,NIGHT,6)
        # Flush dark pinstripe and an increasingly broad orange wedge along the tail.
        ys=[y for y,*_ in STATIONS if -4.48<=y<=2.11]
        stripe1=[]; stripe2=[]
        for y in ys:
            t=sat((y+4.48)/6.59)
            top=-.060-.055*sin(t*pi)
            width=.011+.036*sin(t*pi)
            stripe1.extend([wall(y,top,s),wall(y,top-width,s)])
            bottom=top-width-.012
            stripe2.extend([wall(y,bottom,s),wall(y,bottom-.055*max(0,sin(t*pi))**.8-.004,s)])
        faces=[(a,a+2,a+3,a+1)[::(-s)] for a in range(0,len(stripe1)-2,2)]
        body.add(stripe1,faces,NIGHT,True);body.add(stripe2,faces,PAINT,True)
        points=[(-.84,.052),(-.83,-.322),(-.70,-.455),(-.24,-.466),(.09,-.457),(.505,-.426),(.54,-.31),(.50,.035)]
        body.line([wall(y,z,s,.008) for y,z in points],.0048,ALLOY,5)
        body.rod(wall(-.68,-.035,s,.02),wall(-.531,-.035,s,.02),.012,CHROME,10)
        for y in (.55,.78):
            body.ball(wall(y,-.075,s,.006),(.011,.02,.019),ALLOY,8,6)
        body.line([station(1.17,s*j*TAU/DIV,.004) for j in range(0,24)],.006,ALLOY,5)
        for j in range(4):
            p=wall(1.30+.068*j,-.062,s,.007)
            body.block(p,(.014,.038,.125),GRAPHITE,(.21,0,0),.005)
        # Nose cooling apertures and exhausts.
        body.ball((.231*s,2.147,.022),(.101,.023,.074),BLACK,16,7,power=.62)
        for h in (-.024,.011,.046):
            body.rod((.151*s,2.169,h),(.302*s,2.169,h),.0038,ALLOY,6)
        body.rod((.273*s,1.43,-.27),(.338*s,1.31,-.473),.036,GRAPHITE)
        body.rod((.338*s,1.31,-.473),(.342*s,1.302,-.485),.025,BLACK)
    body.ball((0,2.111,-.231),(.145,.04,.038),BLACK,14,7,power=.71)
    body.rod((0,-.093,.695),(0,-.109,1.018),.011,GRAPHITE,8,.0055)
    body.ball((0,-.09,.774),(.036,.062,.071),CREAM,12)

def wingpt(x,u,top,tail=False):
    """Symmetric span with a cambered chord and a narrow fixed hinge gap."""
    span=abs(x)
    if tail:
        scale,w=sample([(0,1.0,0),(1.28,.89,.025),(1.43,.85,.03),(1.5,.78,.035),(1.59,.68,.039),(1.65,.48,.042),(1.68,.20,.043),(1.685,.05,.044)],span)
        chord=.97*scale; y=-4.158+chord*(.5-u)-w
        z=.07+.007*span
        thick=.061*scale
    else:
        scale,rise=sample([(0,1.0,.0),(.49,1.,.0),(4.44,.955,.116),(4.9,.923,.139),(5.1,.888,.145),(5.24,.823,.155),(5.324,.682,.16),(5.38,.448,.162),(5.4,.084,.164)],span)
        chord=1.655*scale; y=.219+chord*(.5-u)-.026*span
        z=.673+rise
        thick=.111*scale
    h=4*u*(1-u)
    lift=thick*((.30 if not tail else 0)*h+(1 if top else -1)*(.028+.92*h**.64*(1.31-.76*u)))
    return V((x,y,z+lift))
def wingcolor(x,tail):
    u=abs(x)
    if tail:return PAINT if u>=1.37 else CREAM
    if u>4.82:return PAINT
    if 4.67<u<4.75:return NIGHT
    return CREAM
def wingpiece(part,locations,us,tail):
    xs=sorted(locations)
    rows=[[wingpt(x,u,t,tail) for t in (True,False) for u in (us if t else list(reversed(us)))] for x in xs]
    def tint(k,j):
        base=wingcolor(.5*(xs[k]+xs[k+1]),tail)
        if j==len(us)-1 and us[-1]<.95:return GRAPHITE
        if j==2*len(us)-1 and us[0]>.6:return GRAPHITE
        return base
    part.rings(rows,tint)
def wings(m,body):
    for tail in (False,True):
        hinge=.708 if tail else .755
        split=.18 if tail else .555
        total=1.685 if tail else 5.4
        span=1.49 if tail else 5.095
        center_us=[0,.014,.05,.105,.22,.365,.515,.66,hinge-.006,.83,.94,1.]
        wingpiece(body,[-split,0,split],center_us,tail)
        # One actuator drives the two separated halves of the elevator.
        if tail: elevator=m.part('Elevator',wingpt(0,hinge,True,tail)-Z*.039,body,'X')
        for s,tag in [(-1,'L'),(1,'R')]:
            if tail:
                stations=[.18,.49,.85,1.16,1.28,1.37,1.43,1.49]
                tips=[span,1.50,1.59,1.65,1.68,total]
                segments=[(split,span,elevator)]
            else:
                stations=[split,.74,1.22,1.65,2.06,2.45,2.86,3.26,3.69,4.1,4.44,4.67,4.75,4.82,4.9,span]
                tips=[span,5.10,5.24,5.324,5.38,total]
                segments=[(split,2.45,None),(2.45,span,None)]
            wingpiece(body,[s*x for x in stations],center_us[:9],tail)
            wingpiece(body,[s*x for x in tips],center_us,tail)
            for start,end,actor in segments:
                if actor is None:
                    label='Flap' if start==split else 'Aileron'
                    origin=(wingpt(s*(start+end)*.5,hinge,True)+wingpt(s*(start+end)*.5,hinge,False))*.5
                    actor=m.part(label+tag,origin,body,'X')
                locs=[start+.009]+[v for v in stations if start+.009<v<end-.009]+[end-.009]
                wingpiece(actor,[s*x for x in locs],[hinge+.006,.847,.93,.984,1.],tail)
                for i in range(1,5 if tail else 7):
                    x=s*(start+(end-start)*i/(5 if tail else 7))
                    actor.line([wingpt(x,u,True,tail)+Z*.001 for u in [hinge+.012,.847,.93,.984]],.0038,EDGE,5)
                for q in (.115,.86):
                    x=s*(start+(end-start)*q)
                    body.rod(wingpt(x,hinge-.028,False,tail),wingpt(x,hinge+.033,False,tail),.012,ALLOY,8)
            for x in stations[1:-1]:
                points=[wingpt(x*s,u,True,tail)+Z*.001 for u in center_us[2:9]]
                body.line(points,.0034,EDGE if x<4.82 and (not tail or x<1.37) else BRICK,5)
                if not tail:
                    for u in (.19,.36,.53,.69):
                        body.ball(wingpt(x*s,u,True,tail),(.006,.006,.005),ALLOY,6,4)
            if tail: continue
            # Access panel and flush filler cap sit above each wing root.
            x=.653*s
            p=wingpt(x,.45,True)
            body.rod(p-Z*.004,p+Z*.01,.056,NIGHT,18)
            body.rod(p+Z*.01,p+Z*.013,.037,ALLOY,16)
            body.block(p+Z*.014,(.041,.009,.004),GRAPHITE)
            panel=[wingpt(s*span,u,True)+Z*.002 for span,u in [(.604,.307),(.91,.307),(.91,.42),(.91,.55),(.604,.55),(.604,.42)]]
            body.line(panel,.0028,EDGE,5,True,hint=Z)
            # Streamlined wing struts and a short jury strut, a small pitot tube and nav lights.
            lower=wall(.016,-.346,s,.008)
            upper=wingpt(s*2.732,.463,False)
            body.rod(lower,upper,(.034,.047),ALLOY,10,hint=Z)
            body.band(lower,upper,0,.13,.046,NIGHT)
            body.rod(at(lower,upper,.59),wingpt(1.8*s,.53,False),.012,CHROME,8)
            body.rod(at(lower,upper,.59),wingpt(1.8*s,.23,False),.012,CHROME,8)
            body.ball(upper,(.087,.112,.046),CREAM,12)
            body.ball(lower,(.048,.076,.069),NIGHT,12)
            body.ball(wingpt(s*5.363,.28,True),(.047,.1,.046),NAV_L if s<0 else NAV_R,14)
            body.ball(wingpt(s*3.761,.003,True),(.164,.048,.075),GRAPHITE)
            body.ball(wingpt(s*3.761,.003,True)+Y*.02,(.148,.039,.057),LIGHT)
    body.rod(wingpt(-3.15,.231,False),(-3.15,.69,.462),.011,CHROME)
    body.rod((-3.15,.69,.462),(-3.15,1.15,.462),.011,CHROME)

def fin(m,body):
    rudder=m.part('Rudder',(0,-4.367,.087),body,'Z')
    for front,actor in [(True,body),(False,rudder)]:
        sections=[]
        # Banded paint follows the curved shell with no floating coplanar overlay.
        for j in range(14):
            row=[]
            for q in range(28):
                a=TAU*q/28
                u=.5-.5*cos(a)
                yc=-4.367
                slope=.76-.376*(1-u) if front else .76+.287*u
                z=[-.008,.10,.18,.24,slope-.122,slope-.109,slope+.090,slope+.098,1.215,1.29,1.354,1.394,1.414,1.423][j]
                lead,rear,radius=sample([(-.008,-3.16,-4.731,.086),(.18,-3.41,-4.778,.081),(.42,-3.706,-4.786,.067),
                    (1.08,-3.949,-4.766,.052),(1.29,-4.028,-4.711,.045),(1.354,-4.071,-4.658,.035),
                    (1.394,-4.142,-4.588,.028),(1.414,-4.228,-4.502,.019),(1.423,-4.315,-4.423,.011)],z)
                if front:
                    y=(1-u)*lead+u*(yc+.006)
                    x=-radius*1.09*soft(sin(a),.62)
                else:
                    y=(1-u)*(yc-.006)+u*rear
                    x=-radius*.82*soft(sin(a),.56)
                row.append((x,y,z))
            sections.append(row)
        actor.rings(sections,lambda k,j:CREAM if k==5 else BRICK if k in (4,6) else PAINT)
    for h in (.225,.69,1.151):
        body.rod((0,-4.367,h),(0,-4.367,h+.1),.016,BRICK,8)
    body.ball((0,-4.04,1.31),(.039,.034,.03),NAV_L)
    rudder.ball((0,-4.756,.272),(.043,.05,.034),LIGHT)

def gear(m,body):
    for side,tag in [(-1,'L'),(1,'R'),(0,'Tail')]:
        tail=side==0
        center=V((0,-4.292,-.497)) if tail else V((side*1.049,.431,-1.113))
        wheel=m.part('Wheel'+tag,center,body,'X')
        r=.133 if tail else .255
        wheel.revolve(center,X,[(r*y,r*z) for y,z in [(-.32,.39),(-.34,.65),(-.30,.85),(-.22,.98),(-.14,1),(-.068,.986),(-.061,.959),(-.05,1),(.05,1),(.061,.959),(.068,.986),(.14,1),(.22,.98),(.30,.85),(.34,.65),(.32,.39)]],TIRE,36)
        wheel.rod(center-X*r*.31,center+X*r*.31,r*.455,ALLOY,24)
        for s in (-1,1):
            wheel.rod(center+s*X*.31*r,center+s*X*.35*r,r*.325,CHROME,18)
            wheel.rod(center+s*X*.35*r,center+s*X*.362*r,r*.148,GRAPHITE,12)
        if not tail:
            ax=center-X*side*.122
            body.rod(center,ax,.044,GRAPHITE)
            body.rod(wall(.523,-.382,side),ax,.037,GRAPHITE,12)
            body.beam(wall(.06,-.369,side),ax,.037,.106,NIGHT,.009)
            body.rod(wall(-.438,-.425,side),ax,.019,ALLOY,8)
            body.rod((.126*side,.46,-.491),ax,.018,ALLOY,8)
            body.ball(ax,(.058,.077,.057),GRAPHITE)
            body.rod(wall(.584,-.406,side),wall(.754,-.37,side),.037,PAINT)
        else:
            for s in (-1,1):
                body.line([center+X*s*.056,(.055*s,-4.203,-.4),(.025*s,-4.106,-.289),(0,-3.839,-.195)],.019,GRAPHITE,8)
            body.rod((0,-4.281,-.19),(0,-4.202,-.347),.023,CHROME,10)

def prop(m,body):
    p=V((0,2.246,-.023))
    blade=m.part('Propeller',p,body,'Y')
    body.rod((0,2.14,-.023),p,.158,GRAPHITE,22)
    blade.loft(p-Y*.064,p+Y*.285,[(0,.2),(.13,.203),(.33,.19),(.59,.148),(.79,.101),(.96,.049),(1,.012)],lambda k,j:BRICK if k==0 else PAINT,28)
    for s in (-1,1):
        rows=[]
        for distance,chord,rake in [(.094,.047,.0),(.174,.056,.02),(.28,.086,.055),(.63,.075,.067),(.802,.067,.052),(.848,.063,.047),(.88,.059,.043),(.983,.046,.024),(1.025,.027,.018),(1.034,.008,.016)]:
            angle=.58-distance*.46
            axis=V((cos(angle),sin(angle),0))
            c=p+V((s*rake,0,s*distance))
            rows.append(circle(c,chord,.014,axis,s*Z.cross(axis),10,.75))
        blade.rings(rows,lambda k,j:CREAM if k==4 else PAINT if k>5 else GRAPHITE)

def build(rev):
    m=Model('Scout')
    m.finish_type([CREAM,PAINT,BRICK,EDGE,NIGHT],.32,.16)
    m.finish_type([ALLOY,CHROME],.25,.74)
    m.finish_type([GLASS,BLUE],.14,.33)
    m.finish_type([GRAPHITE,BLACK],.44,.23)
    m.finish_type([TIRE],.79,.02)
    body=m.part('Airframe')
    skin(body);wings(m,body);fin(m,body);gear(m,body);prop(m,body)
    views=[('chase',(-1.62,-20.4,5.78),(0,.13,2.64),37,1366,768),
           ('side',(15,-1.455,2.116),(0,-1.04,.07),52,1240,750),
           ('detail',(-7.39,-13.77,7.15),(0,-.6,.028),49,1470,895),
           ('front',(8.64,13.38,4.0),(0,-.46,.07),49,1320,830)]
    # Preview a slight bank and live controls without exporting any posing transforms.
    def pose(view):
        active=view=='chase'
        for label,axis,angle in [('Airframe',1,-2.75),('AileronL',0,-5),('AileronR',0,5),('Rudder',2,-3),('Propeller',1,72)]:
            bpy.data.objects[label].rotation_euler[axis]=radians(angle if active else 0.)
    m.pose=pose
    m.finish(rev,views,3.3,-2.8,{'wingspan':10.8,'mainWheelRadius':.255,'tailWheelRadius':.133,'propellerRadius':1.034})
