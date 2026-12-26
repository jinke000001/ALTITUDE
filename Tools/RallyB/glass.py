from body import *

def glazing():
    # Each screen follows a double-curved parent body. Contours are sampled
    # at both rails to keep the perimeter recessed under the rubber seal.
    for function,z0,z1,w0,w1,reverse in [(rear,1.005,1.348,.712,.616,False),(front,.966,1.351,.717,.62,True)]:
        rows=[]
        for t in (0,.028,.075,.134,.232,.379,.528,.681,.824,.908,.959,.985,1):
            row=[]
            for u in (-1,-.986,-.956,-.913,-.813,-.70,-.57,-.43,-.29,-.145,0,.145,.29,.43,.57,.70,.813,.913,.956,.986,1):
                x=u*(mix(w0,w1,t)-.031*max(0,1-t*16)**2-.027*max(0,t*14-13)**2)
                z=mix(z0,z1,t)+u*u*(.022-.046*t)
                row.append(function(x,z,.009+.014*(1-u*u)*sin(t*pi)))
            rows.append(row)
        def frame(j,i):
            if i in (0,19) or j in (0,11):return 1
            if i in (1,18) or j in (1,10):return 2
            return 0
        grid('Rear • wraparound' if not reverse else 'Front • panoramic',rows,['Glass','Gasket','Shadow'],reverse,identify=frame)
        rail=rows[0]+[v[-1] for v in rows[1:]]+list(reversed(rows[-1][:-1]))+[v[0] for v in reversed(rows[1:-1])]
        tube('Glass edge',rail,.005,'Trim',5,True)
    # Hatch wiper, spindle, hinged carrier and flexible blade.
    rod('Wiper socket',rear(.008,1.029,.007),rear(.008,1.029,.049),.026,'Shadow',12)
    rod('Wiper cap',rear(.008,1.029,.042),rear(.008,1.029,.056),.021,'Trim',12)
    arm=[rear(.003,1.028,.051),rear(.054,1.041,.055),rear(.123,1.055,.065),rear(.319,1.079,.073),rear(.351,1.076,.067)]
    tube('Rear wiper • sprung arm',arm,[.017,.015,.013,.009,.011],'Carbon',7)
    points=[rear(.117+i*.051,1.068+.009*sin(pi*i/9),.045) for i in range(10)]
    tube('Rear wiper • blade',points,.009,'Gasket',6)
    beam('Wiper joint',rear(.333,1.075,.045),rear(.357,1.078,.069),.027,.018,'Trim',.003)
    for s in (-1,1):
        q=flank(s)
        outline=[(-1.512,1.01),(-1.479,.993),(-1.369,.983),(-.656,.967),(.49,.962),(.586,.968),(.6,.984),(.576,1.009),(.46,1.085),(.263,1.216),(.145,1.287),(.083,1.317),(-.002,1.338),(-.197,1.345),(-1.135,1.342),(-1.216,1.332),(-1.283,1.307),(-1.49,1.062)]
        # Sampled columns keep the glazing clear of the belt's convexity.
        levels=[(.968,-1.355,.489),(.977,-1.429,.578),(.992,-1.498,.604),(1.01,-1.517,.58),(1.035,-1.506,.552),(1.108,-1.445,.441),(1.245,-1.322,.226),(1.304,-1.264,.138),(1.328,-1.221,.084),(1.34,-1.161,-.002),(1.345,-1.089,-.129)]
        rows=[[q(mix(a,b,t),z,.012) for t in (0,.023,.080,.23,.46,.68,.86,.97,1)] for z,a,b in levels]
        grid('Door glass',rows,['Glass','Gasket'],s<0,identify=lambda j,i:1 if i in (0,7) or j in (0,9) else 0)
        tube('Side seal',[q(y,z,.014) for y,z in sample(outline,2,True)],.015,'Gasket',7,True)
        strip=[[q(-.72+.12*t+u,z,.025) for u in (-.042,.042)] for t,z in [(0,.963),(.5,1.159),(1,1.358)]]
        grid('Satin B post',strip,'Carbon',s<0)
        tube('Roof gutter',[q(y,1.393,.005) for y in (-1.403,-1.244,-.87,-.39,-.107)],.006,'Gasket',5)
        tube('A pillar line',[q(y,z,.008) for y,z in [(.629,.97),(.544,1.033),(.334,1.177),(.167,1.278),(.011,1.354)]],.006,'Trim',5)
        rod('Mirror stem',q(.339,.976,.006),(.968*s,.302,1.058),.025,'Carbon')
        block('Mirror • shell',(s*.983,.282,1.066),(.245,.131,.131),'Gasket',.05,(.038,-s*.079,s*.174),3)
        block('Mirror • blue glass',(s*.999,.219,1.071),(.163,.019,.086),'Steel',.009,(0,-s*.09,s*.176))
        block('Mirror • cap',(s*.986,.307,1.125),(.172,.092,.021),'Ivory',.01,(0,-s*.079,s*.174))
    for s in (-1,1):
        beam('Front wiper',front(.58*s,.99,.017),front(.09*s,1.01,.045),.016,.022,'Gasket')
    # Low rally scoop with visible intake and a sharply rolled lip.
    block('Roof inlet',(0,-.286,1.462),(.386,.38,.108),'Ivory',.048,(-.092,0,0),3)
    block('Scoop mouth',(0,-.098,1.465),(.318,.027,.064),'Gasket',.012)
    for i in [-1,0,1]:block('Inlet guide',(.073*i,-.078,1.462),(.009,.022,.049),'Trim')
    tube('Antenna',[(.16,-1.064,1.454),(.166,-1.143,1.545),(.184,-1.226,1.638)],[.007,.005,.002],'Gasket')
    block('Antenna base',(.162,-1.076,1.456),(.048,.082,.018),'Carbon',.008)
