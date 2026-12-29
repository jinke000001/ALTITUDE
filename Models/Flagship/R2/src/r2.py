"""ALTITUDE | 岚脊 R2 • original mountain coupe, X right Y front Z up."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from common import *
P='A_126266'; B='Shadow'; G='Gasket'; C='Carbon'; A='Alu'; I='Ivory'; S='Steel'; T='Trim'; WL='Wheel'
F=1.12;R=-1.45
def make_wheel(s,ax):
    c=V((s*.814,ax,.349));axis=V((s,0,0))
    w=Mesh('Wheel'+('F' if ax==F else 'R')+('L' if s<0 else 'R'),c)
    def lathe(p,mat,n=44):w.lathe(c,axis,p,mat,n)
    def pt(x,r,t):return c+V((x*s,r*sin(t),r*cos(t)))
    tyre=[(-.104,.242),(-.125,.268),(-.129,.297),(-.119,.328),(-.101,.345),(-.086,.349)]
    for y in (-.058,0,.058):tyre.extend([(y-.006,.349),(y-.004,.342),(y+.004,.342),(y+.006,.349)])
    tyre += [(.086,.349),(.105,.343),(.12,.326),(.128,.302),(.128,.277),(.12,.253),(.114,.242)]
    lathe(tyre,'Tyre',48)
    lathe([(.1245,.313),(.128,.310),(.1275,.305)],'Tyre',44)
    lathe([(-.101,.245),(.116,.245),(.123,.24),(.122,.231),(.115,.226),(-.09,.226)],[WL,A,A,WL,WL])
    lathe([(.108,.224),(.115,.223),(.114,.219)],[S,WL],40)
    w.cyl(c+.053*axis,axis,.192,.022,S,36)
    w.cyl(c+.065*axis,axis,.108,.008,T,24)
    lathe([(.064,.188),(.065,.187),(.065,.184)],A,36)
    for t in ring(22):
        for r,k in ((.172,0),(.153,.049)):
            w.face([pt(.065,r,t+k)+V((0,.0051*sin(a),.0051*cos(a))) for a in ring(5)],B,axis)
    # Fixed caliper is part of the shell
    pos=V((s*.88,ax+(-.156 if ax==F else .156),.355))
    body.oval(pos,(.026,.047,.104),'Brake',12,6)
    body.box(pos+V((s*.02,0,.001)),(.014,.043,.13),'Brake')
    body.tube([pos+V((s*.028,0,z)) for z in (-.042,.042)],.004,I,5)
    for t in ring(5):
        for k in (-1,1):
            rows=[]
            for radius,depth,hw,offset in [(.047,.103,.201,.091),(.095,.088,.158,.105),(.144,.094,.105,.219),(.212,.118,.073,.355),(.231,.116,.071,.376)]:
                angle=t+k*offset+s*.16*(radius-.1)
                rows.append([pt(depth+dx,radius,angle+f*hw) for dx,f in [(-.029,-1),(-.004,-1),(0,-.76),(.0005,.72),(-.005,1),(-.028,1)]])
            w.grid(rows,lambda i,j:[WL,S,A,S,WL,T][i],lambda i,j:axis if 1<=i<=3 else (-axis if i==5 else (rows[j][i] - rows[j][5-i])),wrap=True,smooth=False)
    w.cyl(c+axis*.085,axis,.065,.038,WL,24,.006)
    w.cyl(c+axis*.108,axis,.032,.012,A,20,.002)
    w.cyl(c+axis*.114,axis,.027,.005,P,18)
    for t in ring(5):w.cyl(pt(.106,.047,t+pi/5),axis,.008,.009,S,6)
    for k in (-1,1):w.tube([pt(.117,.017,k*2.4),pt(.117,.015,0)],.0024,I,4)
    w.finish()
WIDTH=[(-2.1,.862),(-1.99,.916),(-1.75,.947),(-1.445,.955),(-1.12,.935),(-.67,.899),(-.2,.886),(.45,.892),(1.16,.938),(1.54,.928),(1.88,.894),(2.02,.844),(2.1,.764)]
DECK=[(-2.1,.883),(-1.99,.897),(-1.8,.89),(-1.46,.89),(-1.05,.896),(-.55,.888),(.2,.85),(.72,.818),(1.1,.786),(1.46,.734),(1.84,.656),(2.02,.615),(2.1,.566)]
RIDGE=[(-2.1,.833),(-1.92,.901),(-1.5,.93),(-.98,.91),(-.59,.874),(.11,.833),(.67,.82),(1.08,.851),(1.36,.826),(1.76,.741),(1.98,.653),(2.1,.564)]
def width(y):return curve(WIDTH,y)
def deck(y):return curve(DECK,y)
def ridge(y):return curve(RIDGE,y)
def end(x,y,z):
    a=ss((-y-1.86)/.24);b=ss((y-1.76)/.34)
    return (x,y+a*(.097*(x/.87)**4+.042*((z-.54)/.4)**2)-b*(.106*(x/.8)**4+.062*((z-.40)/.42)**2),z)
def crown(y,f):
    a=deck(y);b=ridge(y)
    return curve([(0,a),(.40,a-.009),(.56,a-.019),(.68,lerp(a,b,.35)-.014),(.79,lerp(a,b,.95)-.009),(.863,b),(.923,b-.013),(.96,b-.035),(.988,b-.063),(1,b-.096)],f)
def top(x,y,dz=0):return V(end(x,y,crown(y,abs(x)/width(y))+dz))
def bottom(y):return curve([(-2.1,.18),(-1.76,.146),(-.8,.139),(.74,.142),(1.6,.147),(2.1,.156)],y)
def arch_d(y):return min(abs(y-R),abs(y-F))
def side_x(y,z):
    d=arch_d(y);w=width(y);a=ss((.58-d)/.21)
    t=ramp((ridge(y)-.096-z)/(ridge(y)-.096-bottom(y)))
    return w-(.017*t+.029*t*t+.029*sin(t*pi)**2)*(1-.7*a)-.027*ss((t-.75)/.25)*(1-a)
def side(s,y,z,offset=0):return V(end(s*(side_x(y,z)+offset),y,z))
def shell():
    ys=seq(-2.1,R-.392,6)[:-1]+seq(R+.392,F-.392,27)[:-1]+seq(F+.392,2.1,12)
    for a in (R,F):ys.extend([a+.392*cos(t) for t in seq(pi,0,26)[:-1]])
    ys=sorted(ys)
    fs=[0,.19,.39,.53,.61,.68,.74,.79,.833,.863,.895,.923,.945,.96,.976,.988,.997,1.]
    for s in (-1,1):
        rows=[]
        for y in ys:
            d=arch_d(y);q=.349+sqrt(max(0,.392**2-d*d)) if d<=.39200001 else bottom(y)
            line=[top(s*width(y)*f,y) for f in fs]
            line.extend([side(s,y,z) for z in seq(ridge(y)-.096,q,6)[1:]])
            rows.append(line)
        body.grid(rows,P,lambda i,j:(s*max(0,fs[min(i,len(fs)-1)]-.70)*3,0,1 if i<16 else .12))
        for ax in (R,F):
            def arch(a):
                return [(ax-a,bottom(ax-a))]+[(ax-a*cos(t),.349+a*sin(t)) for t in seq(0,pi,32)]+[(ax+a,bottom(ax+a))]
            line=arch(.392)
            aa=[side(s,y,z) for y,z in line]
            bb=[V((s*.654,y,z)) for y,z in line]
            body.grid([aa,bb],G,lambda i,j:(0,ax-line[i][0],.349-line[i][1]))
            body.face(bb+[(s*.654,ax,bottom(ax))],B,(s,0,0))
            edges=[[side(s,y,z,k) for y,z in arch(r)] for r,k in [(.389,.001),(.395,.0017),(.404,.0017),(.408,.0012),(.41,.0007)]]
            body.grid(edges,lambda i,j:[G,P,P,G][j],(s,0,0))
        for j,(a,b) in enumerate(zip(ys,ys[1:])):
            if (arch_d(a)>.392001) != (arch_d(b)>.392001):
                k=a if arch_d(a)<arch_d(b) else b
                q=b if k==a else a
                body.face([side(s,k,.349),side(s,k,bottom(k)),side(s,q,bottom(q))],P,(s,0,0))
        sy=seq(-1.054,.721,19)
        body.grid([[side(s,y,bottom(y)+z+r*ss((-y-.48)/.58),dx) for y in sy] for z,dx,r in [(.099,.002,.078),(.073,.027,.056),(.061,.03,.048),(.023,.035,.025),(-.014,.040,0),(-.022,.034,0),(-.02,-.06,0)]],lambda i,j:[P,I,P,C,C,C][j],lambda i,j:(s,0,-1 if j>3 else .2))
        body.tube([side(s,y,.712+.057*ss(-y)-.031*ss(y),.001) for y in seq(-1.08,.77,23)],.0026,T,5)
        path=[(-.894,.786),(-.874,.674),(-.844,.562),(-.802,.309),(-.687,.254),(.471,.235),(.568,.26),(.609,.327),(.645,.62),(.634,.71),(.626,.724)]
        door=[]
        for (y,z),(yy,zz) in zip(path,path[1:]):
            for t in seq(0,1,max(2,int(abs(yy-y)*16)))[:-1]:door.append(side(s,lerp(y,yy,t),lerp(z,zz,t),.002))
        body.tube(door,.0028,G,5)
        for y,z,u in [(-.894,.786,-.877),(.634,.709,.592)]:
            endpt=sidewin(s,u,.862,.004)
            join=side(s,y,ridge(y)-.096,.002)
            body.tube([side(s,y,z-.002,.002),join]+[top(s*width(yy)*f,yy,.002) for f,yy in [(1,y),(.997,y),(.988,y),(.976,lerp(u,y,.74)),(.96,lerp(u,y,.55)),(.945,lerp(u,y,.4)),(.926,lerp(u,y,.16)),(.91,u)]]+[endpt],.0031,G,6)
        body.oval(side(s,-.613,.671,.002),(.007,.095,.016),T,12,6)
        body.oval(side(s,-.613,.676,.009),(.006,.076,.006),S,10,4)
        rows=[]
        for t in seq(0,1,12):
            y=-1.029+.168*t;z=.295+.041*t
            rows.append([side(s,y,lerp(z,.584-.137*t,k),.004+.017*sin(k*pi)) for k in [0,.11,.86,1]])
        body.grid(rows,lambda i,j:[T,B,P][i],(s,0,0))
        for k in (.29,.56):
            body.tube([side(s,-1.023+.15*t,lerp(.298+.038*t,.584-.126*t,k),.023) for t in seq(.01,.93,8)],.004,T,5)
        body.tube([top(s*width(y)*(.661-.061*ss((y-.9)/1.17)),y,.0015) for y in seq(.77,2.085,22)],.003,G,5)
        for y0 in (1.18,1.251,1.322):
            body.grid([[top(s*x,y0+dy+.072*(x-.45),.002+dz) for x in seq(.352,.529,8)] for dy,dz in [(0,0),(.029,.002),(.04,.006)]],lambda i,j:[B,T][j],Z)
    for s in (-1,1):
        y=2.1*s
        rows=[]
        for f in sorted(set([-x for x in fs[1:]]+fs+seq(-1,1,50 if s<0 else 20))):
            x=width(y)*f;h=crown(y,abs(f))
            rows.append([end(x*(1-.066*(1-t)**2),y,lerp(bottom(y),h,t)) for t in seq(0,1,21 if s<0 else 13)])
        body.grid(rows,P,(0,s,.11),group=40)
        for k in (-1,1):
            line=[side(k,y,z) for z in seq(bottom(y),ridge(y)-.096,8)]
            body.grid([line,[end(k*width(y)*(1-.066*(1-t)**2),y,lerp(bottom(y),ridge(y)-.096,t)) for t in seq(0,1,8)]],P,(k,s,0))
    body.box((0,0,.145),(1.33,3.89,.04),C)
    for a,b in [(-2.1,R-.392),(R+.392,F-.392),(F+.392,2.1)]:
        body.grid([[side(k,y,bottom(y)) for k in (-1,1)] for y in seq(a,b,14)],C,neg(Z))
    for a,b in [(-2.09,-1.61),(.77,2.091)]:
        for x,w in [(-.28,.071),(-.223,.011)]:
            body.grid([[top(x+k*w,y,.003) for k in (-.5,.5)] for y in seq(a,b,24)],I,Z)

# Swept rear glass and floating side aperture
H=[(-1.685,.886),(-1.51,.966),(-1.07,1.175),(-.796,1.288),(-.615,1.325),(-.348,1.34),(-.106,1.326),(.096,1.26),(.51,1.024),(.771,.878),(.904,.798)]
CW=[(-1.685,.656),(-1.32,.611),(-.69,.585),(-.22,.594),(.14,.608),(.611,.701),(.904,.752)]
def cap(y,u):
    z=curve(H,y);d=ramp((z-deck(y))/.30)
    return V((u*curve(CW,y),y,z-.024*u*u-(.015+.027*d)*abs(u)**6))
def shoulder(y):
    return top(width(y)*.894,y,-.014)
def sidewin(s,y,k,offset=0):
    a=cap(y,1);b=shoulder(y);d=max(0,a.z-b.z)
    q=a.lerp(b,k);q.x=s*(q.x+offset+.035*sin(k*pi)*ramp(d/.26));q.z+=.008*sin(pi*k)
    return q
def canopy():
    U=[-1.,-.961,-.926,-.899,-.852,-.781,-.67,-.55,-.416,-.294,-.146,0,.146,.294,.416,.55,.67,.781,.852,.899,.926,.961,1.]
    segs=[(-1.685,-1.57,P,3),(-1.57,-1.548,G,1),(-1.548,-.774,'Glass',16),(-.774,-.749,G,1),(-.749,-.046,P,15),(-.046,-.022,G,1),(-.022,.809,'Glass',18),(.809,.841,G,1),(.841,.904,P,3)]
    ys=[]
    for a,b,mat,n in segs:
        yy=seq(a,b,n);ys.extend(yy[:-1])
        def window(i,j):
            u=abs(U[i]+U[i+1])/2
            if u>.934:return P
            if u>.90 and mat=='Glass':return G
            return mat
        body.grid([[cap(y,u) for u in U] for y in yy],window,Z)
    ys.append(.904)
    for x,w in [(-.28,.071),(-.223,.011)]:
        body.grid([[cap(y,(x+w*k)/curve(CW,y))+V((0,0,.002)) for k in (-.5,.5)] for y in seq(-.747,-.049,17)],I,Z)
    for s in (-1,1):
        # Pillar boundaries recede into the deck. Window is cut as part of the surface.
        def bounds(y):
            t=ss((y+1.235)/.64)*ss((.778-y)/.422)
            a=.102+.664*(1-t);b=.851+.015*t
            return [0,.33*(a-.049),.66*(a-.049),a-.049,a,a+.01,.953*b,b,b+.044,1]
        def surf(y,k):return sidewin(s,y,k)
        yy=sorted(set(ys+[-1.263,-1.222,-.682,-.635,-.591,.687,.732]))
        def wmat(i,j):
            y=(yy[j]+yy[j+1])/2
            if y< -1.263 or y>.732 or i in [0,1,2,8]:return P
            if y< -1.222 or y>.687 or i in [3,4,6,7] or -.682<y<-.591:return G
            return 'Glass'
        body.grid([[surf(y,k) for k in bounds(y)] for y in yy],wmat,(s,0,.28))
        body.tube([sidewin(s,y,bounds(y)[7],.003) for y in yy if -1.263<=y<=.732],.0045,S,6)
        body.tube([sidewin(s,y,bounds(y)[3],.002) for y in yy if -1.263<=y<=.732],.0034,T,6)
        # Mirror stalk, deep teal shell, integrated amber blade
        body.tube([sidewin(s,.477,.755),(s*.925,.421,.941),(s*.979,.403,.96)],.024,T,8)
        body.oval((s*.994,.413,.968),(.101,.079,.049),P,16,8)
        body.oval((s*.995,.36,.968),(.084,.028,.043),G,14,6)
        body.oval((s*.995,.354,.969),(.076,.029,.033),'Lens',14,6)
        body.tube([(s*1.088,.392,.966),(s*1.084,.452,.97),(s*1.059,.477,.97)],.0045,'Indicator',5)
        # Side bucket, piping and headrest
        body.oval((s*.331,-.473,.899),(.23,.106,.25),'Seat',14,8,Matrix.Rotation(-.19,3,'X'))
        body.oval((s*.331,-.533,1.148),(.13,.075,.092),G,14,6)
        for k in (-1,1):
            body.tube([(s*.33+.174*k,-.421,.866),(s*.33+.155*k,-.487,1.05),(s*.33+.094*k,-.53,1.116)],.009,'Stripe',6)
    body.oval((0,.48,.868),(.695,.211,.071),G,20,8)
    body.tube([(-.34+.144*cos(t),.274,.935+.144*sin(t)) for t in ring(20)],.013,G,7,True)
    for s in (-1,1):body.tube([(.47*s,.736,.894),(.308*s,.72,.901),(.308*s-.284,.713,.924)],.008,G,5)
    # Deck-mounted ducktail, rolled leading edge & carbon trailing lip
    rows=[]
    for x in seq(-.868,.868,44):
        f=abs(x/.868);y0=-2.086+.112*f**4
        z0=.964-.032*f*f-.064*f**10
        rows.append([(x,y0+.246,.851-.01*f),(x,y0+.148,.899-.028*f),(x,y0+.04,z0-.014),(x,y0+.008,z0),(x,y0-.007,z0-.003),(x,y0-.014,z0-.019),(x,y0+.002,z0-.038),(x,y0+.046,.843-.021*f)])
    body.grid(rows,lambda i,j:C if i in [3,4] else P,lambda i,j: Z if i<3 else (0,-1,0) if i<5 else neg(Z))
    for idx,s in [(0,-1),(-1,1)]:body.face(rows[idx],P,(s,0,0))
    body.tube([(x,-2.093+.112*(x/.868)**4,.928-.032*(x/.868)**2) for x in seq(-.353,.353,14)],.007,'Stop',6)
def rear(x,z,d=0):
    return V(end(x,-2.1,z))+V((0,-d,0))
def front(x,z,d=0):
    return V(end(x,2.1,z))+V((0,d,0))
def strip(fn,xs,low,high,m,d,hint,rows=2):
    body.grid([[fn(x,lerp(low(x),high(x),t),d) for x in xs] for t in seq(0,1,rows)],m,hint)
def lamp_line(fn,pts,d,r,ma,n=6):
    body.tube([fn(x,z,d) for x,z in pts],r,ma,n,cap=True)
def mark(fn,s,d,x0,z0,scale=1):
    def line(pts,r=.006,m=I):
        lamp_line(fn,[(x0+x*scale,z0+z*scale) for x,z in pts],d,r*scale,m)
    line([(-.064,-.018),(-.018,.027),(.003,.006)],.006)
    line([(-.017,-.018),(.022,.023),(.063,-.018),(.009,-.018)],.006)
def tail():
    N=neg(Y)
    # Fascia shoulders and smoked central fillet
    xx=seq(-.839,.839,56)
    def lo(x):return curve([(0,.604),(.24,.596),(.60,.566),(.766,.552),(.839,.633)],abs(x))
    def hi(x):return .778-.036*(x/.84)**4
    strip(rear,xx,lo,hi,B,.008,N,5)
    for fn,m,d,r in [(hi,T,.011,.009),(lo,P,.012,.011)]:
        lamp_line(rear,[(x,fn(x)) for x in xx],d,r,m)
    for s in (-1,1):
        def light(t,k=0):
            x=.199+.603*t
            upper=.748-.029*t+.016*sin(pi*t)-.018*t**9
            lower=.721-.137*ss(t*1.18)+.048*t**11
            return s*x,lerp(lower,upper,k)
        # Shadowbox around a layered ruby optic
        def surface(a,b,m,d):
            body.grid([[rear(*light(t,k),d) for t in seq(0,1,24)] for k in (a,b)],m,N)
        surface(-.114,1.115,'Claret',.016)
        surface(.04,.933,'BrakeLens',.019)
        for k in (0,1):
            body.grid([[rear(*light(t,k),d) for t in seq(0,1,26)] for d in (.008,.036)],'Claret',(0,0,k-.5))
        body.grid([[rear(*light(1,k),d) for k in seq(0,1,7)] for d in (.008,.041)],'Claret',(s,0,0))
        surface(.21,.82,'Claret',.022)
        for i in range(8):
            a=.267+.086*i
            pts=[rear(*light(t,k),d) for t,k,d in [(a,.09,.025),(a+.035,.71,.025),(a+.088,.71,.025),(a+.041,.09,.025)]]
            body.plate(pts,(0,-.008,0),'BrakeLens','Claret')
            lamp_line(rear,[light(a+.022,.16),light(a+.057,.71)],.035,.0048,'Stop',5)
        for k,r in [(.97,.012),(.055,.008)]:
            lamp_line(rear,[light(t,k) for t in seq(0,1,26)],.037,r*.83,'Stop',8)
        lamp_line(rear,[light(1,0),light(1,.95)],.037,.011,'Stop')
        lamp_line(rear,[light(t,-.22) for t in seq(.656,.909,9)],.021,.005,'Indicator')
        lamp_line(rear,[(s*.21,.685),(s*.287,.668)],.016,.007,'Lens')
        # Cooling apertures and four integrated horizontal blades
        pts=[(.542,.463),(.568,.494),(.783,.51),(.801,.493),(.782,.373),(.723,.337),(.614,.34)]
        body.plate([rear(s*x,z,.006) for x,z in pts],(0,-.006,0),B,G)
        for j in range(4):
            z=.37+j*.032
            lamp_line(rear,[(s*(.608-.016*j),z),(s*.686,z+.006),(s*.772,z+.009)],.021,.008,T)
        # Rear bumper pressure line
        lamp_line(rear,[(s*x,z) for x,z in [(.037,.57),(.274,.564),(.456,.531),(.587,.517),(.794,.53)]],.004,.003,G)
        lamp_line(rear,[(s*.704,.302),(s*.79,.315)],.019,.008,'BrakeLens')
    mark(rear,-1,.036,0,.695)
    # Recessed registration / embossed short model glyph
    body.box((0,-2.102,.448),(.461,.031,.139),G)
    body.box((0,-2.122,.448),(.425,.012,.114),T)
    def glyph(points,x):body.tube([(x+dx,-2.132,.448+dz) for dx,dz in points],.006,I,6,cap=True)
    glyph([(-.042,-.033),(-.03,.033),(.024,.033),(.034,.023),(.03,.006),(.014,-.002),(-.033,-.002)],-.047)
    glyph([(.004,-.002),(.029,-.033)],-.047)
    glyph([(-.028,.023),(-.014,.033),(.033,.033),(.025,.007),(-.024,-.008),(-.034,-.033),(.025,-.033)],.057)
    for s in (-1,1):
        body.cyl((s*.185,-2.13,.448),Y,.007,.005,S,8)
    # Diffuser and polished flared exhausts
    xx=seq(-.82,.82,44)
    def edge(x):return curve([(0,.331),(.30,.329),(.42,.371),(.57,.363),(.678,.28),(.82,.253)],abs(x))
    rows=[]
    for x in xx:
        rows.append([rear(x,edge(x),.017),rear(x,edge(x)-.018,.023),rear(x,.218,.026),rear(x,.167,.022),rear(x,.126+.037*abs(x),.011),(x,-1.877,.105)])
    body.grid(rows,lambda i,j: T if i==0 else C,lambda i,j:N if i<3 else neg(Z))
    for x in [-.744,-.353,-.22,-.087,.087,.22,.353,.744]:
        y=rear(x,.204,.035).y
        body.plate([(x-.009,y,.222),(x-.009,y,.11),(x-.009,y+.31,.105),(x-.009,y+.32,.154)],(.018,0,0),T,C)
    for s in (-1,1):
        q=rear(s*.507,.261,.04)
        body.lathe(q,N,[(-.061,.083),(-.015,.083),(.002,.077),(.003,.071),(-.007,.067),(-.066,.062)],[T,S,A,S,B],28)
        body.cyl(q+V((0,.032,0)),Y,.068,.006,B,24)
        body.lathe(q,N,[(-.015,.067),(-.018,.059),(-.035,.055)],[WL,B],28)
        body.tube([rear(s*x,.21+.017*ss((x-.65)/.165),.037) for x in seq(.629,.806,10)],.0047,'Stripe',6)

def nose():
    strip(front,seq(-.454,.454,26),lambda x:.195+.061*(x/.454)**8,lambda x:.436-.174*(x/.454)**8,B,.012,Y,4)
    for j in range(7):
        a=.416-.019*j
        lamp_line(front,[(x,.218+j*.031+.009*(x/a)**2) for x in seq(-a,a,14)],.023,.0047,T,5)
    mark(front,1,.021,0,.506,.76)
    for s in (-1,1):
        xx=seq(.484*s,.712*s,15)
        strip(front,xx,lambda x:.236+.051*((abs(x)-.594)/.12)**4,lambda x:.44-.04*((abs(x)-.604)/.12)**4,G,.009,Y,3)
        for i in range(3):
            lamp_line(front,[(x,.279+i*.052+.026*(abs(x)-.49)) for x in xx],.02,.009,T)
        # Smoked headlight beds and paired LED projectors
        def h(t,k):
            y=2.065-.38*t-.046*k
            x=s*(.441+.247*t+k*(.172-.058*t)-.013*t*t)
            return top(x,y,.006+.005*sin(k*pi))
        body.grid([[h(t,k) for t in seq(0,1,25)] for k in seq(0,1,9)],lambda i,j:T if i in (0,8) else B,Z)
        for k in (.03,.97):body.tube([h(t,k) for t in seq(0,1,24)],.0055,'Filament' if k>.5 else S,7)
        for t in (.045,.3,.55,.802):
            body.grid([[h(t+dt,k)+V((0,0,dz)) for k in seq(.135,.876,9)] for dt,dz in [(0,.004),(.021,.008),(.136,.01),(.151,.002)]],lambda i,j:['Filament','Lens',T][j],Z)
        body.tube([h(.985,k)+V((0,0,.004)) for k in seq(.07,.83,8)],.006,'Indicator',5)
        strip(front,seq(.445*s,.715*s,15),lambda x:.474+.016*abs(x),lambda x:.518+.01*abs(x),T,.005,Y)
        lamp_line(front,[(x,.498+.012*abs(x)) for x in seq(.46*s,.704*s,12)],.009,.008,'Filament')
    body.grid([[front(x,z,d) for x in seq(-.795,.795,36)] for z,d in [(.19,.002),(.167,.04),(.14,.04),(.127,-.014)]],C,lambda i,j:Y if j==1 else Z if j==0 else neg(Z))
def build(rev):
    global body,REV
    reset();body=Mesh('Shell');REV=rev
    shell();canopy();tail();nose()
    for ax in (F,R):
        for s in (-1,1):make_wheel(s,ax)
    # Roll the rear haunch into the fascia and taper the overhangs away from the axles
    def finish_panel(pt):
        x,y,z=pt
        x*=1-.037*ss((-y-1.87)/.244)*ss((.574-z)/.465)
        x*=1-.034*ss((y-1.68)/.383)*ss((.494-z)/.36)
        y+=.021*ss((-y-1.883)/.255)-.032*ss((y-1.723)/.405)
        if y< -1.909:
            y+=ss((-y-1.909)/.169)*(.020*ss((.573-z)/.158)-.012*ss((.36-z)/.13))
            # The light bed sits inside a continuous rolled lip, not on the bumper skin.
            y+=.041*ss((-y-1.89)/.086)*ss((.861-abs(x))/.073)*ss((z-.512)/.094)*ss((.839-z)/.071)
        return x,y,z
    body.verts=[finish_panel(pt) for pt in body.verts]
    body.finish()
    save('R2',ROOT/'R2'/rev,['r2.py'])
if __name__=='__main__':build(sys.argv[-1])
