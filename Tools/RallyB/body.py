from forge import *

# Heights, half breadth, rear centreline, front centreline, corner radius in plan,
# side scallop. The crown, hatch, sill and fender swages are all sections of the
# same closed belt. Rear wheels are 1.45 m aft of the dynamics reference point.
stations=[
(.204,.866,-1.982,1.965,.100,.023),
(.235,.890,-2.005,2.016,.108,.024),
(.279,.906,-2.023,2.048,.121,.032),
(.333,.921,-2.037,2.059,.142,.052),
(.385,.932,-2.050,2.063,.164,.070),
(.426,.941,-2.059,2.062,.175,.080),
(.463,.946,-2.063,2.059,.177,.086),
(.510,.951,-2.062,2.055,.181,.090),
(.543,.955,-2.057,2.052,.186,.091),
(.566,.957,-2.051,2.048,.188,.091),
(.58,.959,-2.034,2.045,.183,.090),
(.598,.960,-1.994,2.041,.154,.087),
(.612,.961,-1.982,2.038,.148,.084),
(.644,.962,-1.973,2.031,.146,.078),
(.683,.962,-1.961,2.024,.145,.075),
(.718,.960,-1.957,2.016,.147,.074),
(.738,.958,-1.956,2.010,.149,.073),
(.751,.956,-1.960,2.004,.151,.074),
(.760,.953,-1.967,1.997,.154,.075),
(.763,.951,-1.970,1.994,.155,.076),
(.765,.950,-1.972,1.992,.155,.076),
(.770,.947,-1.978,1.984,.158,.075),
(.785,.939,-1.987,1.971,.170,.068),
(.809,.923,-1.992,1.935,.166,.053),
(.834,.903,-1.994,1.883,.151,.032),
(.848,.892,-1.994,1.830,.145,.022),
(.860,.886,-1.993,1.746,.138,.016),
(.881,.881,-1.991,1.513,.136,.013),
(.901,.875,-1.985,1.198,.133,.010),
(.922,.864,-1.979,.929,.127,.009),
(.937,.858,-1.972,.815,.124,.009),
(.958,.852,-1.960,.759,.121,.010),
(.981,.844,-1.940,.719,.117,.010),
(1.006,.833,-1.915,.675,.110,.009),
(1.034,.821,-1.887,.627,.102,.008),
(1.112,.794,-1.808,.500,.090,.008),
(1.228,.755,-1.688,.305,.081,.005),
(1.316,.723,-1.591,.144,.072,.003),
(1.352,.707,-1.552,.078,.071,.002),
(1.374,.694,-1.524,.033,.068,.002),
(1.390,.677,-1.498,-.004,.061,.001),
(1.403,.654,-1.469,-.043,.054,.001),
(1.412,.619,-1.431,-.091,.043,.000)]
tables=[[(row[0],row[i]) for row in stations] for i in range(1,6)]
def dims(z):return tuple(lin(z,q) for q in tables)
def crown(u):return .30*u*u+.7*(1-sqrt(max(0,1-u**6)))
def depth(x,z,front=False):
    w,a,b,d,_=dims(z);u=clip(abs(x)/w)
    # Broad light-catching ledge above the plate, and a shallow recess below it.
    inset=0 if front else .016*ease((.42-abs(x))/.17)*ease((z-.604)/.075)*ease((.812-z)/.076)
    return b-d*crown(u) if front else a+d*crown(u)+inset
def height(x,z):return z+.035*ease((z-1.328)/.084)*(1-(x/dims(z)[0])**2)
def rear(x,z,off=0):return V((x,depth(x,z,False)-off,height(x,z)))
def front(x,z,off=0):return V((x,depth(x,z,True)+off,height(x,z)))
def limits(z):
    w,a,b,d,_=dims(z);return a+d,b-d
def width(y,z):
    w,r,f,d,cut=dims(z)
    a,b=r+d,f-d
    a1=clip((y-a)/max(.01,b-a))
    rear_bowl=1-ease((abs(y+1.45)-.22)/.65)
    front_bowl=1-ease((abs(y-1.12)-.19)/.62)
    depression=min(1-rear_bowl,1-front_bowl)*ease(a1*14)*ease((1-a1)*12)
    # Subtle WRC box-arch flare directly over the wheel arches, tapering cleanly to 0
    # before the front and rear corner seams so the continuous belt stays watertight.
    seam_safe=ease((y-a)/.22)*ease((b-y)/.22)
    arch_z=ease((z-.24)/.18)*(1-ease((z-.78)/.16))
    flare=(.018*rear_bowl+.014*front_bowl)*arch_z*seam_safe
    return w-cut*depression+flare
def flank(side):
    return lambda y,z,d=0:V(((width(y,z)+d)*side,y,z))
def livery(z):
    a=ease((z-.235)/1.219)
    return -.751+.112*a,-.467+.203*a
def span(z):
    a,b=livery(z)
    return [-1,-.998,-.989,-.97,-.94,-.9,-.86,-.8,a,(a+b)*.5,b,
            b*.74,b*.46,b*.23,0,.12,.24,.36,.48,.60,.71,.8,.86,.90,.94,.97,.989,.998,1]
def chassis():
    for fn in (rear,front):
        rows=[]
        for z,*_ in stations:
            w=dims(z)[0]
            rows.append([fn(u*w,z) for u in span(z)])
        grid('Pressing • '+('tailgate' if fn==rear else 'nose'),rows,['Ivory','Stripe','Carbon'],fn==front,
             identify=lambda j,i:2 if j<3 else 1 if i in (8,9) else 0)
    for side in (-1,1):
        rows=[]
        for z,*_ in stations:
            a,b=limits(z)
            rad=sqrt(max(0,.416**2-max(0,z-.349)**2))
            if z<.770:
                ends=[a,-1.45-rad,-1.45+rad,1.12-rad,1.12+rad,b]
            else:
                aa,bb=limits(.765)
                ends=[a]+[mix(a,b,(v-aa)/(bb-aa)) for v in (-1.45,-1.45,1.12,1.12)]+[b]
            points=[]
            for j,n in enumerate([4,15,6]):
                y0,y1=ends[j*2:j*2+2]
                points.extend(flank(side)(mix(y0,y1,v/n),z) for v in range(n+1))
            rows.append(points)
        for a,b in [(0,5),(5,21),(21,28)]:
            grid('Quarter • continuous press',[r[a:b] for r in rows],['Ivory','Carbon'],side<0,identify=lambda j,i:1 if j<2 else 0)
    z=stations[-1][0];w=dims(z)[0];roof=[]
    for j in range(10):
        t=j/9
        roof.append([rear(u*w,z).lerp(front(u*w,z),t)+Z*.014*sin(pi*t)*(1-u*u) for u in span(z)])
    grid('Roof • crowned',roof,['Ivory','Stripe'],identify=lambda j,i:1 if i in (8,9) else 0)
    block('Transmission tray',(0,-.032,.235),(1.02,3.836,.172),'Shadow',.038)
    block('Centre floor',(0,-.165,.235),(1.59,1.732,.158),'Shadow',.035)
    block('Front sill base',(0,1.739,.241),(1.49,.371,.147),'Carbon',.036)
    for side in [-1,1]:
        block('Rocker shadow',(side*.861,-.165,.216),(.139,1.69,.106),'Carbon',.021)
        block('Rocker blade',(side*.885,-.165,.18),(.128,1.68,.033),'Trim',.008)
        q=flank(side)
        for axle in (-1.45,1.12):
            # A pressed shoulder, narrow shadow seam and deep wheel liner.
            rows=[]
            for rad,xoff in ((.425,.002),(.417,.009),(.403,.010),(.4,-.021),(.4,-.278)):
                row=[]
                for j in range(-1,30):
                    a=pi*clip(j/28)
                    y=axle+rad*cos(a)
                    z=.349+rad*sin(a) if 0<=j<=28 else .198
                    row.append(q(y,z,xoff))
                rows.append(row)
            grid('Wheel lip and return',rows,['Ivory','Trim','Gasket','Shadow'],side<0,identify=lambda i,j:i)
            # Prominent WRC rally mudflap: genuine double-sided 3D slab fixed to the shell,
            # sitting slightly wider and lower at the rear for unmistakable silhouette.
            is_rear=axle<0
            y=axle-(.440 if is_rear else .446)
            xs=(.645,.745,.855,.942) if is_rear else (.665,.752,.846,.918)
            zs=((.082,-.042),(.118,-.031),(.232,-.004),(.392,.024)) if is_rear else ((.106,-.034),(.138,-.024),(.238,-.002),(.386,.022))
            front_rows=[[V((side*x,y+dy,z+.006*abs(.8-x))) for x in xs] for z,dy in zs]
            back_rows=[[V((side*x,y+dy+.011,z+.006*abs(.8-x))) for x in xs] for z,dy in zs]
            grid('Anti-spray apron • rear face',front_rows,['Mud','A_7B2318'],side<0,identify=lambda i,j:1 if i==0 else 0)
            grid('Anti-spray apron • inner face',back_rows,['Mud','A_7B2318'],side>0,identify=lambda i,j:1 if i==0 else 0)
            # Close outer, lower, and inner edges so the flap has crisp thickness from every angle.
            grid('Anti-spray apron • outer edge',[list(pair) for pair in zip([r[-1] for r in front_rows],[r[-1] for r in back_rows])],'A_8E281B',side>0)
            grid('Anti-spray apron • bottom lip',[front_rows[0],back_rows[0]],'A_7B2318',side>0)
            for xx in (.706,.825,.902):rod('Flap fixing',(side*xx,y-.012,.242),(side*xx,y+.017,.242),.009,'Steel',6)
            if is_rear:
                # Fixed performance red brake caliper visible cleanly behind the 10-spoke rear wheel.
                # Sits inside the annular clearance between rotor (x<=0.061) and spokes (x>=0.088).
                cx=side*(.814+.072)
                cal_pts=[]
                for ang in (.42,.66,.92,1.18):
                    for rad in (.138,.192):
                        cal_pts.append((cx,axle-rad*cos(ang),.349+rad*sin(ang)))
                for k in range(3):
                    p0=V(cal_pts[k*2]);p1=V(cal_pts[k*2+1]);p2=V(cal_pts[(k+1)*2+1]);p3=V(cal_pts[(k+1)*2])
                    mid=(p0+p1+p2+p3)*.25
                    block('Rear brake caliper',mid,(.018,.046,.046),'Mud',.004,(0,0,0),1)
        # Lower door seam and handle. YZ signed shape is projected onto the side.
        lower=[(.667,.933),(.65,.845),(.618,.734),(.6,.539),(.573,.355),(.533,.285),(.482,.266),(-.643,.266),(-.714,.28),(-.771,.343),(-.811,.572),(-.777,.79),(-.735,.948)]
        tube('Door • shut line',[q(y,z,.005) for y,z in sample(lower,3)],.0034,'Gasket',5)
        tube('Character line',[q(y,.807-.028*t,.006) for t,y in enumerate((-.922,-.356,.34,.766))],.003,'Decal',5)
        skin('Handle cup',q,round_rect(-.56,.842,.197,.053,.026),[(1,.004,'Trim'),(.86,.008,'Gasket')],side<0)
        block('Door handle',q(-.562,.851,.018),(.024,.177,.028),'Ivory',.009)
        # The outer shoulder seam continues around the rear lamp.
        tube('Rear clip seam',[q(y,z,.003) for y,z in sample([(-1.791,.665),(-1.758,.672),(-1.705,.684)],2)],.004,'Gasket',5)
