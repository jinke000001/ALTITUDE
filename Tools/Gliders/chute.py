"""Ram-air canopy and two-stage suspension lines. Pack mount at the origin."""
from studio import *

CELLS=11
ARC=4.36
SPAN=.892

def normal(u):
    return V((sin(SPAN*u),0,cos(SPAN*u)))

def fabric(u,v,s):
    # Spanwise cell lobes are coupled to the chord thickness. Both sides
    # taper to the same reinforced trailing edge and roll around the wingtips.
    chord=2.52*(1-.286*u*u)
    scallop=sin(.5*pi*CELLS*(u+1))**2
    q=v+.17*u*sin(pi*v)
    pressure=(.69+.31*scallop)*(1-.2*abs(u)**4)
    depth=.013+(.121*(1-q)**1.9+.096*sin(pi*q)**.75)*pressure
    camb=.019+.077*sin(pi*q)+.067*(1-q)-.102*q*q+.015*scallop
    y=chord*(.472-q)-.288*u*u
    return normal(u)*(ARC+camb+s*depth)+Y*y+Z*.105

def scoop(p,l,r):
    # Each intake has a rolled orange lip, an inward return, and a dark recess.
    def point(a,h,d=0,pad=0):
        u=lerp(l,r,a)
        dv=.002-.0003*cos(pi*u)
        return at(fabric(u,dv,-1),fabric(u,dv,1),h)+Y*(.009+pad-d)
    rim=[]
    for pad,shrink in [(.008,0),(.016,.024),(.003,.047)]:
        row=[]
        for i in range(7):
            row.append(point(lerp(.031+shrink,.969-shrink,i/6),.039+shrink,pad=pad))
        for i in range(6,-1,-1):
            row.append(point(lerp(.031+shrink,.969-shrink,i/6),.961-shrink,pad=pad))
        rim.append(row)
    p.rings(rim,lambda a,b: RUST if a==0 else RUBBER,caps=False,flip=True)
    quad_sheet(p,[rim[-1][:7],rim[-1][7:][::-1]],INK,flip=True)

def canopy(part):
    span=CELLS*6
    chord=[0,.014,.032,.061,.108,.162,.234,.299,.343,.381,.417,.51,.576,.615,
           .659,.709,.765,.838,.901,.953,.982,1]
    rows=[]
    for v in chord:
        rows.append([fabric(2*k/span-1,v,1) for k in range(span,-1,-1)]+
                    [fabric(2*k/span-1,v,-1) for k in range(span+1)])
    def color(t,j):
        u=abs(j-span)
        v=(chord[t]+chord[t+1])*.5
        if j in [span,2*span+1] or t==len(chord)-2:return INK
        if min(u,span-u)<=5:return RUBBER if v>.838 else NYLON
        if .381<v<.576 or .615<v<.659:return IVORY
        if v>.838:return RUBBER
        if v>.765:return RUST
        return PARKA
    membrane(part,rows,color)
    for cell in range(CELLS):
        l=-1+2*cell/CELLS;r=-1+2*(cell+1)/CELLS
        scoop(part,l,r)
    for k in range(CELLS+1):
        u=2*k/CELLS-1
        for side in (1,-1):
            path=[fabric(u,t,side)+normal(u)*(.002*side) for t in chord]
            part.line(path,.0043,INK if k in (0,1,CELLS,CELLS-1) else RUST,n=5)
    arc(part,lambda u:fabric(u,1,0),-1,1,.013,INK,n=66)

def bridle(part,s):
    mount=V((s*.11,0,0))
    link=V((s*.193,.032,.407))
    part.beam(mount,link,.046,.021,INK,bevel=.004,hint=Y)
    part.beam(mount+V((-.012*s,.011,.001)),link+V((-.012*s,.011,-.026)),.019,.006,PARKA,hint=Y)
    part.torus(link,X,.048,.008,SILVER,n=16,m=6)
    part.block(at(mount,link,.35),(.036,.065,.046),GUN,rot=(0,s*.214,0),bevel=.008)
    # Two riser directions per side. Each trunk branches into up to three thin lines.
    for v,attach in ((.194,.03),(.734,-.027)):
        base=link+Y*attach+Z*.032
        for group in ((.091,.273,.455),(.636,.818,1.)):
            anchors=[fabric(s*u,v,-1) for u in group]
            mid=at(base,sum(anchors,ORIGIN)/len(anchors),.457)
            part.rod(base,mid,.0076,INK,n=7,r2=.0062)
            for u,p in zip(group,anchors):
                part.rod(mid,p,.00535,INK,n=6,r2=.0046)
                ring=fabric(s*u,v,-1)-.012*normal(s*u)
                part.torus(ring,Y,.0195,.0056,RUST,n=10,m=4)
    # Steering toggle and trailing-edge cascade.
    brake=mount+V((s*.042,-.052,.185))
    part.torus(brake,X,.044,.009,PARKA,n=13,m=6)
    part.rod(brake,link-Y*.042,.0059,RUST,n=6)
    edge=at(link-Y*.037,fabric(.765*s,.977,-1),.644)
    part.rod(link-Y*.042,edge,.0056,RUST,n=6)
    for u in (.49,.756,.96):
        part.rod(edge,fabric(s*u,.988,-1),.0048,INK,n=5)

def build(rev):
    chute=Athlete('Chute')
    lines=chute.part('Lines',ORIGIN,axis='root at pack. Deploy the entire rig from this pivot.')
    wing=chute.part('Canopy',(0,0,ARC+.105),lines,'center of canopy. Lines sized for deployed position.')
    canopy(wing)
    bridle(lines,1);bridle(lines,-1)
    chute.finish(rev,[
        ('chase',(0,-11.12,6.87),(0,0,2.395),50,990,720),
        ('inside',(.89,10.24,.012),(0,0,2.673),44,920,644),
        ('above',(-1.77,-8.73,10.122),(0,.045,3.797),47,980,655)],
        3.21,0,{'origin':'Center of shoulder webbing. Attach to pilot rig. +Z vertical, +Y pilot heading.',
              'cells':CELLS,'pose':'Fully inflated, static lines. Animate root as one unit.'})
