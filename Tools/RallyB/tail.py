from body import *

def lights():
    for s in (-1,1):
        # Tapered lamp, external return follows the pressed quarter panel.
        def skin_lamp(name,coords,layers):
            return skin(name,rear,[(s*x,z) for x,z in coords],layers)
        outline=[(.452,.901),(.457,.908),(.543,.921),(.697,.945),(.78,.959),(.808,.96),(.828,.944),(.855,.88),(.871,.803),(.866,.779),(.844,.769),(.775,.756),(.552,.737),(.521,.741),(.509,.762),(.487,.817)]
        skin_lamp('Smoked tail housing',outline,[(.99,-.008,'Shadow'),(1,.011,'Shadow'),((.98,.95),.022,'Gasket'),((.955,.905),.032,'A_3F1117'),((.81,.77),.042,'Claret'),((.48,.42),.047,'A_60141B')])
        # The secondary channel and the running light are separated by a dark step.
        inner=[(.489,.892),(.702,.92),(.763,.922),(.774,.87),(.756,.851),(.527,.844),(.510,.853)]
        skin_lamp('Upper reflector',inner,[(1,.046,'Shadow'),(.955,.054,'A_290F19'),(.85,.055,'BrakeLens')])
        # A separate row of slanted light guides behind the upper lens.
        for x in [.535,.573,.611,.649,.687,.725]:
            z=.860+.072*(x-.535)
            rod('Stop facets',rear(s*x,z,.061),rear(s*(x+.012),z+.023,.061),.0071,'Brake',6)
        top=[(.504,.892),(.583,.898),(.692,.911),(.753,.912)]
        tube('Upper contour',[rear(s*x,z,.059) for x,z in top],.006,'A_E65536',5)
        contour=[(.542,.790),(.599,.797),(.695,.805),(.776,.815),(.806,.823),(.809,.837),(.794,.89),(.78,.918)]
        for key,radius,off in [('A_A51F1A',.029,.047),('Stop',.022,.060),('Filament',.010,.076)]:
            pts=[rear(s*x,z,off) for x,z in contour]
            tube('Tail • two-stage LED',pts,radius,key,8)
        # Wrap reflector at the wing tip.
        q=flank(s)
        sidepts=[q(y,z,.009) for y,z in [(-1.764,.816),(-1.706,.827),(-1.65,.843)]]
        tube('Rear marker',sidepts,.009,'Claret',5)
    path=[rear(.249*(j/5-1),1.323,.035) for j in range(11)]
    tube('Third stop',path,.021,'Gasket',8)
    tube('Brake bar',[p-Y*.016 for p in path],.0145,'Brake',8)
    # Lower hatch seam follows the lamp cutout and tucks back in above the bumper.
    edge=[(.704,1.041),(.69,.998),(.675,.96),(.664,.939),(.538,.92),(.455,.905),(.456,.894),(.486,.821),(.517,.751),(.535,.736),(.549,.68),(.536,.646),(.514,.628),(.483,.62),(.29,.618),(0,.618)]
    tube('Hatch • panel gap',[rear(x,z,.005) for x,z in sample(edge+[(-x,z) for x,z in reversed(edge[:-1])],2)],.0037,'Gasket',6)
    skin('Licence • recess',rear,round_rect(0,.715,.434,.108,.024),[(1,.003,'Gasket'),((.99,.96),.017,'Trim'),(.92,.024,'Carbon')])
    for x in [-.171,.171]:rod('Plate • fixing',rear(x,.718,.024),rear(x,.718,.028),.0052,'Steel',7)
    for j,x in enumerate([-.054,0,.054]):
        block('Folded ridge • original red signature',rear(x,.715,.028),(.029,.006,.058),['Decal','Stripe','Decal'][j],.0015,(0,.42,0),1)
    block('Boot latch',rear(0,.801,.008),(.15,.021,.018),'Gasket',.007)

def rear_aero():
    # Rear valance is a layered diffuser, with a narrow shoulder below the bumper.
    # Avoid a concave fan by projecting sampled strips between upper and lower profiles.
    xs=[-.905,-.859,-.784,-.753,-.725,-.691,-.67,-.634,-.594,-.53,-.4,-.246,0,.246,.4,.53,.594,.634,.67,.691,.725,.753,.784,.859,.905]
    upper=[(0,.522),(.50,.517),(.598,.514),(.633,.51),(.672,.488),(.734,.415),(.76,.397),(.82,.394),(.907,.391)]
    lower=[(0,.334),(.539,.323),(.584,.315),(.623,.301),(.672,.245),(.716,.229),(.8,.237),(.865,.258),(.907,.314)]
    rows=[]
    for f,dep in ((0,.019),(.12,.032),(.19,.038),(.73,.035),(.85,.031),(.93,.022),(1,.008)):
        rows.append([rear(x,mix(lin(abs(x),lower),lin(abs(x),upper),f),dep) for x in xs])
    grid('Diffuser surround',rows,['Carbon','Trim','Gasket'],identify=lambda i,j:2 if i==0 else 1 if i>3 else 0)
    for f in [0,1]:
        tube('Valance lip',[rear(x,lin(abs(x),upper if f else lower),.019 if f else .026) for x in xs],.006,'Trim',5)
    # Taper the tunnels into the surrounding bumper. No flat black crossbar.
    rows=[]
    xs=[-.675,-.652,-.614,-.583,-.548,-.47,-.36,-.239,-.121,0,.121,.239,.36,.47,.548,.583,.614,.652,.675]
    for fraction,depth_ in ((0,-1.81),(.024,-2.002),(.072,-2.028),(.188,-2.058),(.748,-2.070),(.88,-2.069),(.964,-2.057),(1,-2.030)):
        row=[]
        for x in xs:
            rim=ease((abs(x)-.53)/.173)
            floor=.183+.022*rim
            ceiling=lin(abs(x),lower)+.005
            z=mix(floor,ceiling,fraction)
            y=depth_+.017*rim+.028*(x/.686)**4
            row.append(V((x,y,z)))
        rows.append(row)
    grid('Raked carbon • undertray',rows,['Shadow','Gasket','Trim'],identify=lambda i,j:0 if i<3 else 2 if i>4 else 1)
    tube('Undertray return',rows[-2],.008,'Trim',5)
    for x in [-.552,-.387,-.231,-.108,.106,.247]:
        points=[]
        for j in [-1,1]:
            points.extend((x+j*.006,y,z) for y,z in [(-2.096,.173),(-2.099,.215),(-2.086,.295),(-2.069,.315),(-1.92,.182),(-1.905,.174)])
        fs=[tuple(range(6)),tuple(reversed(range(6,12)))]
        for i in range(6):
            j=(i+1)%6
            fs.append((i,i+6,j+6,j))
        build('Raked diffuser fin',points,fs,'Carbon')
    # Genuine hollow stainless outlets, with darkened reversion walls.
    for x in (.367,.488):
        pts=[];fs=[];indices=[]
        for k,(r,y) in enumerate(((.051,-1.936),(.056,-2.105),(.056,-2.116),(.052,-2.119),(.043,-2.119),(.041,-2.115),(.04,-2.063))):
            for i in range(28):
                a=i*tau/28
                pts.append((x+r*cos(a),y,.241+r*sin(a)))
                if k:
                    u=28*k+i;v=28*k+(i+1)%28
                    fs.append((u-28,v-28,v,u));indices.append(0 if k==1 else 1 if k<5 else 2)
        build('Cat-back • rolled tips',pts,fs,['Steel','Alu','Shadow'],False,True,indices)
        rod('Exhaust • blind end',(x,-2.095,.241),(x,-2.091,.241),.041,'Shadow',24)
    for sign in (-1,1):
        tube('Valance reflector',[rear(sign*x,.379,.042) for x in [.739,.812,.868]],.008,'Claret',5)
    inner=[(-.074,.298),(.074,.298),(.048,.220),(-.048,.220)]
    skin('FIA-style rear rain lens',lambda x,z,d:V((x,-2.065-d,z)),inner,[(1,.0,'Trim'),(.94,.012,'Trim'),(.82,.015,'Gasket'),(.68,.017,'Stop'),(.44,.019,'Filament')])
    for s in (-1,1):
        # Spoiler has a cambered cross-section, rally uprights, and sculpted side endplates.
        foot=(s*.532,-1.474,1.398);cap=(s*.532,-1.632,1.504)
        beam('Gooseneck • wing',foot,cap,.034,.074,'Carbon',.007)
        beam('Gooseneck • load path',(s*.532,-1.558,1.356),cap,.026,.042,'Trim',.006)
        block('Wing • shoe',(s*.534,-1.494,1.395),(.086,.122,.038),'Carbon',.011,(-.21,0,0))
        # Swept rally endplates wrapping the wing tips for unmistakable WRC silhouette.
        ep_y=(-1.785,-1.742,-1.612,-1.492,-1.505,-1.665,-1.772)
        ep_z=(1.448,1.522,1.518,1.466,1.384,1.374,1.396)
        ep_pts=[]
        for dx in (-.009,.009):
            for y,z in zip(ep_y,ep_z):
                ep_pts.append((s*(.816+dx*s),y,z))
        n_ep=len(ep_y)
        ep_faces=[tuple(range(n_ep)),tuple(reversed(range(n_ep,2*n_ep)))]
        for i in range(n_ep):
            j=(i+1)%n_ep
            ep_faces.append((i,i+n_ep,j+n_ep,j))
        build('Wing • endplate',ep_pts,ep_faces,'Carbon',s<0)
        tube('Wing • endplate accent',[(s*.827,y,z) for y,z in zip(ep_y[:4],ep_z[:4])],.0045,'Trim',5)
    profile=[(.126,-.006),(.122,.005),(.092,.018),(.034,.024),(-.062,.025),(-.134,.030),(-.141,.015),(-.064,-.003),(.052,-.018),(.112,-.015),(.126,-.006)]
    rows=[]
    for x in [-.812,-.802,-.782,-.752,-.728,-.704,-.632,-.548,-.28,0,.28,.548,.632,.704,.728,.752,.782,.802,.812]:
        h=1.500+.010*(1-(x/.81)**2)-.048*clip((abs(x)-.725)/.088)**2
        rows.append([(x,-1.644+y+.068*(x/.815)**2,h+z) for y,z in profile])
    grid('Carbon foil • crowned rear blade',rows,['Carbon','Trim'],False,identify=lambda i,j:1 if j in (5,6) else 0)
    tube('Wing • gurney edge',[V(v[5])+Z*.001 for v in rows],.005,'Trim',5)
