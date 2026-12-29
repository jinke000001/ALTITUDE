"""ALTITUDE • 岚隼 / Lansun · two-place low-wing sport plane. Blender metres."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from common import *
W='A_F3F5F3';O='A_F17A29';D='A_142E4C';E='A_EA531D';K='Shadow';G='Gasket';C='Carbon';M='Alu';T='Trim';S='Steel'
RED='Stop'; GREEN='A_00E79B';WHITE='Filament'
AH=-.827;AZ=-.092;EH=-4.320;EZ=.392;RH=-4.398
NOSE=2.646;END=-4.694
def air_finish():
    for m in (W,D,O,E):
        p=material(m).node_tree.nodes.get("Principled BSDF")
        p.inputs['Metallic'].default_value=.19 if m!=D else .35
        p.inputs['Coat Weight'].default_value=.51
        p.inputs['Roughness'].default_value=.278
    g=material('Glass');p=g.node_tree.nodes.get('Principled BSDF')
    g.diffuse_color=linear('345771')
    for k,v in [('Base Color',linear('94BECE')),('Metallic',.075),('Transmission Weight',.896),('Roughness',.083),('IOR',1.32),('Coat Weight',.37),('Coat Roughness',.1)]:p.inputs[k].default_value=v
    material(GREEN).node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value=3.1
def badge(mesh,fn,x,y,scale,m,second=None,direction=Z):
    for pts,ma in [([(-1,-.286),(-.32,.366),(.04,.02),(-.106,-.124),(-.32,.069),(-.719,-.286)],m),([(-.34,-.286),(.353,.375),(1.03,-.286),(.126,-.286),(.319,-.09),(.556,-.09),(.353,.101),(-.074,-.286)],second or m)]:
        points=[fn(x+i*scale,y+j*scale) for i,j in pts]
        mesh.face(points,ma,direction)
# Outer skin cross-sections: station, beam radius, crown, keel depth and waterline
DATA=[(-4.558,.015,.02,.023,.192),(-4.496,.078,.077,.069,.19),(-4.32,.106,.124,.107,.178),(-3.954,.139,.16,.147,.157),(-3.5,.179,.192,.17,.122),(-2.86,.245,.239,.215,.08),(-2.19,.337,.281,.264,.034),(-1.5,.478,.335,.342,-.008),(-.836,.594,.39,.432,-.042),(-.34,.637,.414,.474,-.046),(.27,.64,.425,.468,-.043),(.729,.601,.431,.448,-.033),(1.16,.538,.415,.391,-.014),(1.596,.487,.377,.362,-.014),(1.873,.458,.341,.352,-.013),(2.055,.409,.287,.295,-.013),(2.149,.298,.233,.235,-.005),(2.181,.214,.21,.21,0)]
def dim(y,i):return curve([(a[0],a[i]) for a in DATA],y)
def skin(s,y,angle,offset=0):
    u=sin(angle);v=cos(angle);r=dim(y,1);h=dim(y,2 if v>=0 else 3)
    e=1.-.089*ss((2.1-y)/.572)*ss((y+3.03)/1.248)
    return V((s*(r+offset)*u**e,y,dim(y,4)+(h+offset)*math.copysign(abs(v)**e,v)))
def along(s,y,z,d=0):
    h=dim(y,4);a=dim(y,2 if z>=h else 3);t=(z-h)/a
    e=1.-.089*ss((2.1-y)/.572)*ss((y+3.03)/1.248)
    return skin(s,y,math.acos(math.copysign(min(1,abs(t)**(1/e)),t)),d)
def fuselage():
    ys=sorted(set([-4.558,-4.54,-4.517,-4.496,-4.42,-4.31]+seq(-4.2,-1.5,16)[:-1]+seq(-1.5,1.87,34)+[1.932,1.995,2.055,2.103,2.149,2.173,2.181]))
    for s in (-1,1):
        rows=[]
        for y in ys:
            mid=curve([(-4.558,.95),(-3.84,.981),(-2.09,1.29),(-1.25,1.48),(-.16,1.91),(.681,1.716),(1.62,1.32),(2.181,1.19)],y)
            ow=curve([(-4.55,.316),(-3.2,.291),(-1.76,.33),(-.67,.16),(.76,.044),(1.62,.243),(2.18,.27)],y)
            b=mid+ow+.065
            c=b+curve([(-4.56,.562),(-2.71,.447),(-1.133,.194),(.64,.155),(1.92,.445),(2.181,.437)],y)
            angles=seq(0,mid,10)+[mid+.53*ow,mid+ow,mid+ow+.031,b,(b+c)/2,c]+seq(c+.088,pi,6)
            row=[skin(s,y,t) for t in angles]
            recess=ss((y+1.23)/.549)*ss((.876-y)/.442)
            for k in range(6):
                row[k].z-=recess*(1-ss((k-2.5)/3.4))*.249
            rows.append(row)
        def colors(i,j):
            if i<6 and -1.086<(ys[j]+ys[j+1])/2<.796:return 'Seat' if i<4 else G
            if i<10:return W
            if i<12:return O
            if i<14:return W
            if i<16:return D
            if i==16:return O
            return D
        # A single midnight-blue keel sweeps below the orange ribbon.
        air.grid(rows,colors,lambda i,j:(s*abs(sin(i*pi/22)),0,cos(i*pi/22)),group=3)
        for y,m,r in [(1.211,G,.0058),(1.237,W,.008),(1.878,T,.0031),(-2.244,S,.0032),(-3.587,T,.0034)]:
            air.tube([skin(s,y,t,.002) for t in seq(.002,pi-.002,26)],r,m,5)
        # Three raked cooling exits with turned metal lips
        for j in range(3):
            y=1.308+j*.126
            pts=[along(s,y+dy,z,.004) for dy,z in [(-.032,-.133),(.052,.107),(.145,.109),(.101,-.116)]]
            air.plate(pts,(s*.011,0,0),K,T)
            air.tube([along(s,y+dy,z,.017) for dy,z in [(-.023,-.126),(.024,.009),(.06,.113),(.137,.117)]],.0085,M,5)
        # Air intakes alongside spinner
        c=V((s*.306,2.085,.036));rot=Matrix.Rotation(-s*.555,3,'Z')
        air.oval(c,(.132,.059,.086),D,20,8,rot)
        air.oval(c+rot@V((0,.016,0)),(.113,.056,.068),K,18,8,rot)
        for j in (-1,1):
            air.tube([c+rot@V((x,.073-.019*(x/.079)**2,j*.018)) for x in seq(-.084,.084,8)],.0051,T,5)
        # Landing light below the intake, boarding steps and nose-panel fasteners
        air.oval((s*.303,2.041,-.151),(.078,.047,.059),T,14,6,rot)
        air.oval((s*.31,2.063,-.151),(.059,.037,.041),WHITE,14,6,rot)
        for t in (.56,.92,1.27,1.58,1.91,2.37):
            air.cyl(skin(s,1.175,t,.004),(s*sin(t),0,cos(t)),.009,.005,S,7)
        air.cyl((s*.307,1.483,-.338),(s*.24,-.43,-.82),.045,.198,S,16)
        air.cyl((s*.334,1.437,-.423),(s*.24,-.43,-.82),.039,.015,K,16)
        air.tube([along(s,-1.337,-.243), (s*.564,-1.426,-.454),(s*.788,-1.426,-.452)],.018,S,8,cap=True)
        air.box((s*.721,-1.452,-.438),(.163,.127,.02),C)
    for y,s in [(2.181,1),(-4.558,-1)]:
        air.face([skin(1 if t<pi else -1,y,t if t<pi else TAU-t) for t in ring(32)],D,(0,s,0))
    air.cyl((0,2.187,0),Y,.177,.016,T,32)
    air.oval((0,1.932,-.279),(.197,.209,.086),D,18,8)
    air.oval((0,2.108,-.268),(.155,.035,.052),K,16,6)
    # Dorsal radio antenna
    air.plate([(-.01,-2.245,.264),(-.01,-2.273,.488),(-.01,-2.331,.491),(-.01,-2.39,.274)],(.02,0,0),W)
    air.oval((0,-1.967,.327),(.081,.142,.044),W,12,6)
def roof(y,u,d=0):
    width=curve([(-1.92,.104),(-1.667,.316),(-1.17,.484),(-.75,.56),(-.23,.613),(.211,.608),(.627,.546),(.937,.411),(1.116,.222)],y)
    base=curve([(-1.92,.275),(-1.54,.22),(-1.25,.185),(-.53,.149),(.34,.161),(.663,.214),(.929,.309),(1.116,.344)],y)
    high=curve([(-1.92,.297),(-1.645,.419),(-1.181,.737),(-.821,.944),(-.527,1.029),(-.092,1.059),(.293,1.008),(.598,.859),(.886,.615),(1.116,.379)],y)
    return V(((width+d)*sin(u),y,base+(high-base+d)*max(0,cos(u))**.892))
def cockpit():
    sections=[(-1.92,-1.41,W,9),(-1.41,-1.362,D,1),(-1.362,-1.021,'Glass',5),(-1.021,-.977,D,1),(-.977,-.887,W,2),(-.887,-.856,G,1),(-.856,.439,'Glass',18),(.439,.469,G,1),(.469,.527,W,2),(.527,.554,G,1),(.554,1.064,'Glass',9),(1.064,1.116,D,2)]
    for s in (-1,1):
        for a,b,m,n in sections:
            us=seq(0,1.44,12)+[1.484,1.551,pi/2]
            rows=[[roof(y,u*s) for u in us] for y in seq(a,b,n)]
            air.grid(rows,lambda i,j:m if i<12 else (G if i==12 else W if i==13 else D),lambda i,j:(s*sin(us[i]),0,cos(us[i])))
        edge=seq(-1.913,1.111,44)
        air.grid([[roof(y,s*pi/2),along(s,y,roof(y,s*pi/2).z-.017),along(s,y,roof(y,s*pi/2).z-.048)] for y in edge],W,(s,0,.2))
        air.tube([roof(y,s*1.49,.002) for y in seq(-1.41,1.057,33)],.0127,D,6)
        air.tube([roof(y,s*1.33,.008) for y in seq(-.674,-.485,5)],.013,M,7,cap=True)
        # Individual seats with contrasting shoulder pads and harnesses
        x=.30*s;rot=Matrix.Rotation(.185,3,'X')
        air.oval((x,-.468,.549),(.237,.103,.295),'Seat',18,9,rot)
        air.oval((x,-.451,.556),(.202,.115,.249),D,16,8,rot)
        air.oval((x,-.504,.831),(.134,.078,.094),'Seat',14,7)
        air.oval((x,-.504,.832),(.143,.069,.053),O,12,6)
        air.oval((x,-.128,.392),(.21,.269,.057),G,14,6)
        for k in (-1,1):
            rows=[[(x+k*dx+j,y,z) for j in [-.017,.017]] for dx,y,z in [(.123,-.534,.687),(.136,-.475,.762),(.141,-.408,.754),(.117,-.356,.642),(.064,-.316,.438)]]
            air.grid(rows,'Stripe',(0,1,.18))
        air.tube([(x,.106,.345),(x,.135,.461),(x,.107,.56)],.017,T,7,cap=True)
        air.oval((x,.106,.563),(.032,.029,.059),G,10,5)
    air.tube([roof(-.918,t,-.028) for t in seq(-1.53,1.53,24)],.046,T,8)
    # A recessed floor, side bolsters, seat runners and a central throttle quadrant
    air.oval((0,-.093,.231),(.536,.866,.068),G,20,8)
    air.oval((0,.46,.461),(.529,.245,.166),G,22,10)
    air.box((0,.398,.339),(.842,.165,.193),T)
    air.oval((0,-.045,.309),(.096,.421,.074),T,16,7)
    air.box((0,.021,.372),(.089,.248,.019),'Seat')
    for s in (-1,1):
        air.box((s*.283,-.253,.294),(.328,.487,.144),C)
        air.tube([(s*.521,y,.365+.034*cos(3*y)) for y in seq(-.718,.401,12)],.049,G,7)
        air.tube([(s*.026,.083,.378),(s*.026,.051,.434)],.009,M,6)
        air.oval((s*.026,.051,.439),(.022,.032,.016),O if s<0 else 'Brake',10,5)
        for k in (-1,1):
            air.tube([(s*.291+k*.182,y,.409-.017*sin(y*5)) for y in seq(-.381,.071,7)],.04,'Seat',7,cap=True)
            air.tube([(s*.291+k*.178,-.342,.394),(s*.291+k*.19,-.357,.557),(s*.291+k*.153,-.427,.743)],.022,G,7,cap=True)
        air.tube([(s*.296+k,.164,.6+.039*(1-abs(k/.184))) for k in seq(-.184,.184,12)],.013,T,7)
        for j in range(5):air.cyl((s*.223+.048*(j-2),.276,.39),Y,.007,.021,O if j==3 else M,7)
    for s in (-1,1):
        air.box((s*.225,.31,.489),(.32,.037,.178),T)
        air.box((s*.225,.289,.49),(.291,.006,.15),'Lens')
        for k in (-1,0,1):
            air.cyl((s*.225+.094*k,.273,.485),Y,.036,.029,S,14)
            air.cyl((s*.225+.094*k,.256,.485),Y,.031,.008,K,14)
            air.tube([(s*.225+.094*k,.251,.485),(s*.225+.094*k-.013,.25,.502)],.003,WHITE,4)
    air.tube([roof(y,0,.001) for y in seq(-.863,.461,18)],.012,D,7)

# Station, leading and trailing edge, datum, thickness ratio.
MAIN=[(.28,.896,-1.325,-.30,.155),(.759,.779,-1.216,-.257,.145),(1.21,.687,-1.174,-.216,.137),(2.34,.577,-1.142,-.121,.125),(2.646,.568,-1.132,AZ,.124),(3.21,.508,-1.122,AZ,.123),(4.26,.341,-1.114,AZ,.116),(5.118,.173,-1.078,AZ,.107),(5.243,.111,-1.032,-.074,.097),(5.33,-.042,-.928,-.028,.092),(5.38,-.222,-.853,.047,.071)]
TAIL=[(0,-3.338,-4.665,EZ,.118),(.468,-3.433,-4.658,EZ,.114),(1.296,-3.686,-4.62,EZ,.102),(1.642,-3.78,-4.58,EZ,.094),(1.735,-3.925,-4.495,EZ,.089),(1.765,-4.054,-4.405,EZ,.078)]
def foil(tab,x,y,q=1,dy=0):
    leading,trailing,z0,ratio=[curve([(a[0],a[k]) for a in tab],x) for k in range(1,5)]
    ch=leading-trailing
    u=ramp((leading-y)/ch)
    thick=ch*5*ratio*(.2969*sqrt(u)-.126*u-.3516*u*u+.2843*u**3-.1036*u**4)
    thick=max(0,thick)+.0022*ss(u)
    u0=(leading-(AH if tab is MAIN else EH))/ch
    def camber(v):return .024*(1-v)+.0195*sin(pi*v)
    z=z0+(ch*(camber(u)-camber(u0)) if tab is MAIN else 0.)
    return V((x,y,z+q*(thick+dy)))
def edges(tab,x):return tuple(curve([(a[0],a[k]) for a in tab],x) for k in (1,2))
def point_wing(s,x,y,q=1,d=0,tab=MAIN):
    p=foil(tab,x,y,q,d);p.x*=s;return p
def wing_skin(x,s,q,k,tail,back):
    if tail:
        if x>1.626:return D
        if 1.38<x<1.55:return O
        if back:return W if x<1.16 else D
        if k<2:return O if x<1.375 else D
        if k in (3,4):return D
        return W
    if x>5.176:return D
    if q<0:
        if s<0:
            if x>4.791:return D
            if 2.94<x<4.51:return O
            if 2.54<x<2.794 or 4.615<x<4.72:return D
        else:
            if x>2.944:return D
            if 2.485<x<2.713:return O
        if k<=2 and not back:return D
    else:
        if 4.71<x<5.066:return O
        if 4.585<x<4.66:return D
        if 4.341<x<4.443:return O
        if not back:
            if k in (0,1):return D
            if k==2:return W
            if k in (3,4):return O
            if k==5:return W
    if back and 2.71<x<5.11 and k==0:return T
    return W
def wing_sections(s,tail=False):
    tab=TAIL if tail else MAIN;h=EH if tail else AH;z=EZ if tail else AZ
    moving=elevator if tail else ailerons[s]
    if tail:
        Xs=[.024,.186,.235,.438,.67,.884,1.06,1.16,1.38,1.55,1.613,1.626,1.642,1.691,1.735,1.752,1.765]
        inner=.235;outer=1.613
    else:
        Xs=[.28,.498,.612,.731,.84,.984,1.093,1.24,1.42,1.61,1.83,2.097,2.23,2.34,2.485,2.54,2.646,2.71,2.713,2.794,2.94,2.944,3.267,3.719,3.916,4.174,4.341,4.443,4.51,4.585,4.615,4.66,4.71,4.72,4.791,4.944,5.066,5.11,5.176,5.243,5.294,5.33,5.356,5.38]
        inner=2.71;outer=5.11
    # Split at the straight hinge so the surfaces can rotate about a true local X axis.
    def rear_span(x):return inner<=x<=outer
    for q in (1,-1):
        def sample(x):
            le,te=edges(tab,x)
            return [point_wing(s,x,lerp(le,h+.014,v),q,0,tab) for v in [0,.008,.025,.057,.091,.14,.217,.302,.391,.494,.603,.71,.824,.915,1.]]
        rows=[sample(x) for x in Xs]
        air.grid(rows,lambda i,j:wing_skin((Xs[j]+Xs[j+1])/2,s,q,i,tail,False),lambda i,j:(0,.82 if i<2 else 0,q))
        # Internal wall and black hinge gap
        if q==1:
            wall=[[point_wing(s,x,h+.014,k,0,tab) for k in (-1,1)] for x in Xs if rear_span(x)]
            air.grid(wall,T,neg(Y))
        for xs,active in [([x for x in Xs if x<=inner],False),([x for x in Xs if rear_span(x)],True),([x for x in Xs if x>=outer],False)]:
            m=moving if active else air
            xx=xs[:]
            if active:xx[0]+=.013;xx[-1]-=.013
            start=h-.012 if active else h+.014
            taps=[0,.085,.251,.54,.815,1]
            def rear_row(x,q):return [point_wing(s,x,lerp(start,edges(tab,x)[1],v),q,0,tab) for v in taps]
            rows=[rear_row(x,q) for x in xx]
            m.grid(rows,lambda i,j:wing_skin((xx[j]+xx[j+1])*.5,s,q,i,tail,True),(0,0,q))
            if q==1:
                for x,k in [(xx[0],-1),(xx[-1],1)]:
                    m.grid([rear_row(x,-1),rear_row(x,1)],T if active else W,(s*k,0,0))
                m.grid([[rear_row(x,1)[-1],rear_row(x,-1)[-1]] for x in xx],D,neg(Y))
                if active:
                    # Rounded leading edge of the moving surface
                    roll=[]
                    for x in xx:
                        p=rear_row(x,1)[0];b=rear_row(x,-1)[0];radius=(p.z-b.z)*.5
                        roll.append([(x*s,start+.012*sin(t),.5*(p.z+b.z)+radius*cos(t)) for t in seq(0,pi,6)])
                    m.grid(roll,lambda i,j:T if i in (2,3) else D,lambda i,j:(0,1,cos((i+.5)*pi/6)))
    x=Xs[-1]
    a,b=edges(tab,x)
    air.grid([[point_wing(s,x,y,q,0,tab) for q in (-1,1)] for y in seq(a,b,16)],D,(s,0,0))
    for x in ([.349,1.039,1.485] if tail else [2.902,3.957,4.946]):
        moving.cyl((x*s,h,z),X,.011,.078,S,12)
        for k in [-1,1]:air.cyl((x*s+.056*k,h+.014,z),X,.010,.032,T,12)
    if tail:
        moving.cyl((s*.256,EH,EZ),X,.011,.026,S,14)
        return
    # Curved upper cheatline, black non-slip walk and maintenance seals
    def track(x):return .452*ss((x-.77)/3.84)+.013
    def xy(x,v):return lerp(edges(tab,x)[0],AH,v)
    xx=seq(.746,4.56,32)
    air.grid([[point_wing(s,x,xy(x,k+track(x)),1,.0033) for k in [.247,.27,.315,.339,.378]] for x in xx],lambda i,j:[D,O,O,D][i],Z)
    air.grid([[point_wing(s,x,y,1,.0043) for y in seq(-1.132,.206,22)] for x in seq(.681,.952,6)],C,Z)
    for y in seq(-1.025,-.59,5):
        air.tube([point_wing(s,x,y,1,.008) for x in (.73,.90)],.005,S,5)
    for x in [1.257,2.706,4.577]:
        air.tube([point_wing(s,x,y,1,.002) for y in seq(edges(tab,x)[0]-.033,AH+.048,21)],.0025,S,4)
    for x in (1.361,2.15):
        q=point_wing(s,x,-.094,1,.002)
        air.cyl(q,Z,.067,.009,M,18)
        air.cyl(q+V((0,0,.006)),Z,.051,.007,S,18)
        air.box(q+V((0,0,.012)),(.067,.012,.006),W)
    # Upswept endplates and paired position/strobe lights
    rows=[]
    for x,y,z,c in [(5.326,-.468,-.012,.75),(5.365,-.511,.057,.609),(5.387,-.592,.162,.434),(5.39,-.653,.253,.313),(5.39,-.69,.294,.236),(5.39,-.751,.411,.116),(5.39,-.811,.481,.051)]:
        rows.append([(s*(x+.01*cos(t)),y+c*.5*sin(t),z) for t in ring(14)])
    air.grid(rows,lambda i,j:[D,D,O,W,D,D][j],lambda i,j:(s*cos((i+.5)*TAU/14),sin((i+.5)*TAU/14),.08),wrap=True)
    air.face(rows[-1],W,Z)
    air.oval((s*5.349,-.194,.032),(.048,.156,.049),D,14,6)
    air.oval((s*5.361,-.139,.039),(.039,.116,.035),RED if s<0 else GREEN,16,7)
    air.oval((s*5.373,-.748,.077),(.023,.056,.026),WHITE,12,6)
def tailfin():
    tab=[(.181,-2.989,-4.566),(.302,-2.881,-4.597),(.405,-3.122,-4.613),(.572,-3.356,-4.635),(.884,-3.563,-4.652),(1.283,-3.831,-4.673),(1.581,-4.014,-4.694),(1.649,-4.081,-4.694),(1.715,-4.169,-4.658),(1.75,-4.261,-4.526)]
    def fin(s,z,u,d=0):
        a,b=[curve([(row[0],row[k]) for row in tab],z) for k in (1,2)]
        y=lerp(a,b,u)
        w=.006+(.088-.045*ss(z/1.713))*sin(pi*u**.583)**.82
        return V((s*(w+d),y,z))
    def local(s,y,z,d=0):
        a,b=[curve([(row[0],row[k]) for row in tab],z) for k in (1,2)]
        return fin(s,z,ramp((y-a)/(b-a)),d)
    zs=sorted(set([a[0] for a in tab]+[.261,.353,.391,.411,.53,.637,.711,.765,.916,.994,1.071,1.163,1.37,1.47,1.524,1.608,1.684,1.737]))
    for s in (-1,1):
        # Solid fixed fairing below the movable fin, above the stabilizer.
        fair=[[local(s,y,z) for y in seq(RH+.012,b,8)] for z,a,b in tab if z<=.405]
        air.grid(fair,W,(s,0,.13))
        air.grid([fair[-1],[(p.x,p.y,.438) for p in fair[-1]]],W,(s,0,.15))
        if s>0:air.grid([[(k*p.x,p.y,.438) for k in (-1,1)] for p in fair[-1]],D,Z)
        for moving in (False,True):
            rows=[];m=rudder if moving else air
            zlist=[.468]+[z for z in zs if z>.468] if moving else zs
            for z in zlist:
                a,b=[curve([(row[0],row[k]) for row in tab],z) for k in (1,2)]
                yy=seq(RH-.014,b,6) if moving else [lerp(a,RH+.012,v) for v in [0,.009,.025,.065,.112,.204,.312,.448,.56,.672,.806,.937,1.]]
                rows.append([local(s,y,z) for y in yy])
            def fincolor(i,j):
                z=(zlist[j]+zlist[j+1])/2
                return D if z>1.605 else W if z>1.523 else O if z>1.372 else D if z>.765 else O if z>.71 else W
            m.grid(rows,fincolor,(s,0,0))
            if s>0:
                for i,dir in [(0,1),(-1,-1)]:
                    m.grid([[(-r[i].x,r[i].y,r[i].z),r[i]] for r in rows],T if (i==0)==moving else D,(0,dir,0))
                for j,k in [(0,-1),(-1,1)]:
                    m.grid([[(-p.x,p.y,p.z),p] for p in rows[j]],D,(0,0,k))
        # Fin emblem clear of the rudder break
        def logo(y,z):return local(s,y,z,.004)
        badge(air,logo,-4.091,1.072,.227,W,O,(s,0,0))
    for z in (.579,.893,1.528):
        rudder.cyl((0,RH,z),Z,.011,.053,S,12)
        for k in (-1,1):air.cyl((0,RH+.014,z+k*.048),Z,.009,.037,T,12)
    air.oval((0,-4.321,1.759),(.035,.066,.032),RED,14,7)
    rudder.oval((0,-4.628,.588),(.027,.035,.025),WHITE,12,6)

def propeller():
    pivot=V((0,2.246,0));p=Mesh('Propeller',pivot)
    # Machined spinner, backplate and three twisted composite blades
    p.lathe(pivot,Y,[(-.048,.067),(-.048,.213),(-.024,.218),(-.013,.215),(.064,.208),(.108,.201),(.144,.191),(.178,.177),(.221,.159),(.265,.139),(.301,.119),(.335,.097),(.374,.068),(.391,.041),(.4,.014),(.4,0)],[G,M,D,W,W,O,O,O,W,W,W,W,M,M,M],40)
    p.cyl(pivot+V((0,.010,0)),Y,.151,.116,T,25)
    for i,t in enumerate(ring(3)):
        d=V((cos(t+1.48),0,sin(t+1.48)));b=d.cross(V(Y));axis=V(Y)
        p.cyl(pivot+d*.232,d,.051,.105,M,20)
        p.cyl(pivot+d*.273,d,.047,.032,D,16)
        rows=[]
        for r,w,chord,off,twist in [(.233,.039,.105,.0,54),(.30,.032,.128,.002,48),(.419,.022,.155,.011,38),(.561,.017,.164,.023,30),(.738,.014,.136,.031,25),(.80,.012,.128,.038,22),(.833,.011,.121,.047,20),(.91,.008,.109,.062,19),(.947,.007,.091,.076,18),(.971,.005,.063,.082,17),(.978,.004,.019,.094,16)]:
            u=radians(twist);ctr=pivot+r*d+off*b
            a=cos(u)*b+sin(u)*axis;c=sin(u)*b-cos(u)*axis
            rows.append([ctr+(.5*chord*cos(v))*a+(w*sin(v)*(.78+.21*cos(v))+.008*cos(v)**2)*c for v in ring(16)])
        p.grid(rows,lambda i,j:W if j in [5,7] else O if j>=6 else M if i==0 else C,lambda i,j:rows[j][i]-sum(rows[j],V((0,0,0)))/16,wrap=True)
        p.face(rows[-1],O,d)
        p.face(rows[0],C,-d)
    return p
def gear():
    for x,y,z,r,half in [(0,1.368,-1.119,.171,.067),(-1.079,-.412,-1.069,.221,.081),(1.079,-.412,-1.069,.221,.081)]:
        c=V((x,y,z));s=1 if x>=0 else -1
        # Faired spring main gear, oleo-strut nose gear
        if x:
            rows=[]
            for dx,dy,dz,r0,r1 in [(.434,-.122,-.256,.084,.162),(.577,-.177,-.386,.053,.145),(.864,-.296,-.655,.042,.102),(1.004,-.381,-.858,.038,.094),(1.039,-.4,-.999,.034,.091)]:
                rows.append([(s*(dx+r0*cos(t)),dy+r1*sin(t),dz+.014*sin(t)) for t in ring(14)])
            air.grid(rows,lambda i,j:W if j<2 else O if j==2 else D,lambda i,j:(s*cos((i+.5)*TAU/14),sin((i+.5)*TAU/14),.3),wrap=True)
            air.oval((s*.578,-.185,-.342),(.162,.245,.096),W,14,6)
        else:
            for a,b,r0,m in [((0,1.301,-.334),(0,1.342,-.714),.059,D),((0,1.342,-.678),(0,1.37,-1.02),.038,M),((0,1.16,-.386),(0,1.342,-.716),.026,S)]:
                air.cyl((V(a)+V(b))*.5,V(b)-V(a),r0,(V(b)-V(a)).length,m,14)
            air.oval((0,1.302,-.346),(.162,.184,.083),W,14,6)
            air.cyl((0,1.345,-.718),Z,.064,.071,O,14)
            for k in [-1,1]:air.tube([(0,1.358,-.835),(k*.089,1.388,-.922),(k*.093,1.368,-1.111)],.023,T,8)
        air.lathe(c,X,[(-half*.79,r*.494),(-half,r*.707),(-half*.964,r*.873),(-half*.811,r*.958),(-half*.544,r),(.544*half,r),(.811*half,r*.958),(.964*half,r*.873),(half,r*.707),(.79*half,r*.494)],'Tyre',32)
        air.cyl(c,X,.521*r,1.76*half,S,22,.007)
        for k in (-1,1):
            air.cyl(c+V((k*.9*half,0,0)),X,.413*r,.011,M,20)
            air.cyl(c+V((k*.985*half,0,0)),X,.236*r,.012,D,16)
        # Streamlined wheel pants, open below the axle
        for k in (-1,1):
            ys=seq(-1.984,1.273,18)
            rows=[]
            for u in ys:
                f=max(0.,1-((u+.355)/1.6285)**2)**.554
                rows.append([c+V((k*1.509*half*f*sin(v),r*u,r*(.383+.868*f*cos(v)))) for v in [0,.51,.95,1.125,1.407,1.661,1.894,2.123,2.344]])
            air.grid(rows,lambda i,j:[W,W,W,O,W,D,D,D][i],lambda i,j:(k*sin(.31*i),ys[j]+.355,cos(.31*i)))
            # A separate rubber-lined lower return keeps the inside of the spats closed.
            air.grid([[pt[-1],V((x,pt[-1].y,pt[-1].z+.014*ss(abs(x-pt[-1].x)/.032)))] for pt in rows],G,neg(Z))
# Stencilled geometric call sign. All markings conform to the wing or fuselage.
GLYPHS={
    'A':[[(-.36,-.50),(0,.50),(.36,-.50)],[(-.22,-.125),(.22,-.125)]],
    'L':[[(-.31,.50),(-.31,-.50),(.3,-.50)]],
    'T':[[(-.37,.5),(.37,.5)],[(0,.5),(0,-.50)]],
    'I':[[(0,.5),(0,-.5)]],
    'U':[[(-.34,.5),(-.34,-.31),(-.16,-.5),(.16,-.5),(.34,-.31),(.34,.5)]],
    'D':[[(-.31,-.5),(-.31,.5),(.108,.5),(.345,.238),(.345,-.238),(.108,-.5),(-.31,-.5)]],
    'E':[[(-.32,-.5),(-.32,.5),(.32,.5)],[(-.32,.006),(.18,.006)],[(-.32,-.50),(.32,-.50)]],
    'S':[[(.33,.5),(-.182,.5),(-.33,.356),(-.33,.129),(-.2,0),(.21,0),(.33,-.13),(.33,-.355),(.19,-.5),(-.33,-.5)]],
    '0':[[(-.21,-.5),(-.336,-.34),(-.336,.336),(-.201,.5),(.199,.5),(.343,.336),(.343,-.34),(.21,-.5),(-.21,-.5)]],
    '7':[[(-.33,.5),(.33,.5),(-.16,-.5)]],
    '-':[[(-.26,0),(.26,0)]]}
def stencil(mesh,label,fn,origin,z,h,mat):
    widths=[.564 if ch=='I' else 1.027 for ch in label]
    start=-sum(widths)/2.
    for letter,step in zip(label,widths):
        for part in GLYPHS[letter]:
            def point(x,y):return fn(origin+h*(start+step/2.+x+.093*y),z+h*y)
            pts=[]
            for a,b in zip(part,part[1:]):
                for t in seq(0,1,3)[:-1]:pts.append(point(lerp(a[0],b[0],t),lerp(a[1],b[1],t)))
            pts.append(point(*part[-1]))
            # Thin circular cross-section, independent of UV sampling in engine.
            mesh.tube(pts,.057*h,mat,5,cap=True)
        start+=step
def markings():
    for s in (-1,1):
        def reg(u,v):return along(s,s*u,v-.05*(s*u+1.945),.0082)
        stencil(air,'LS-07',reg,-s*1.940,.167,.104,D)
        # Spanwise seams and warning strips on inner flaps
        for x in [.997,1.801,2.517]:
            for q in [-1,1]:
                air.tube([point_wing(s,x,y,q,.0015) for y in seq(-1.102,-.835,8)],.0022,S,4)
        for x in [1.044,2.594]:
            air.grid([[point_wing(s,x+k,y,1,.003) for k in [-.024,.024]] for y in seq(-1.074,-.887,5)],O,Z)
        for y in [-.878,-.889]:
            air.tube([point_wing(s,x,y,1,.001) for x in seq(1.043,2.592,14)],.0017,S,4)
        # Overlapping cowl locks and canopy rail details
        for y in [-1.336,-1.017,-.84,-.536,-.156,.169,.371,.526,.719,.908]:
            k=roof(y,1.486*s,.004)
            air.cyl(k,(s,0,.12),.009,.029,M,8)
        for y in [1.267,1.847]:
            air.oval(along(s,y,.202,.004),(.008,.049,.018),S,10,4)
            air.oval(along(s,y,.203,.01),(.006,.023,.014),T,8,4)
    stencil(air,'ALTITUDE',lambda x,y:point_wing(1,x,y,1,.0065),2.075,-.478,.177,D)
    badge(air,lambda x,y:point_wing(-1,-x,y,1,.006),-2.034,-.442,.412,D,O)
    # Different high-contrast under-wing panels for reading roll angle at a distance
    for s in (-1,1):
        badge(air,lambda x,y:point_wing(s,abs(x),y,-1,.009),s*3.675,-.331,.488,W,W if s>0 else D,neg(Z))
    # Streamlined fairings on the underside of the aileron hinges
    for s in (-1,1):
        for x in [2.902,3.957,4.946]:
            q=point_wing(s,x,AH+.108,-1,.009)
            air.oval(q,(.038,.100,.034),D,10,5)
    # Pitot mast clear of the right aileron
    air.tube([point_wing(-1,3.335,.23,-1),( -3.335,.291,-.312),(-3.335,.647,-.312)],.012,S,6,cap=True)
    air.tube([(-3.335,.635,-.312),(-3.335,.716,-.312)],.008,T,6,cap=True)
def build(rev):
    global air,ailerons,elevator,rudder
    reset()
    air=Mesh('Fuselage');elevator=Mesh('Elevator',(0,EH,EZ));rudder=Mesh('Rudder',(0,RH,.886))
    ailerons={s:Mesh('Aileron'+('L' if s<0 else 'R'),(s*3.91,AH,AZ)) for s in (-1,1)}
    fuselage();cockpit();gear()
    for s in (-1,1):wing_sections(s);wing_sections(s,True)
    tailfin();markings();spin=propeller()
    for ob in (air,spin,ailerons[-1],ailerons[1],elevator,rudder):ob.finish()
    air_finish()
    save('Lansun',ROOT/'Lansun'/rev,['lansun.py'])
if __name__=='__main__':build(sys.argv[-1])
