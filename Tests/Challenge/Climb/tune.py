"""Generate variants only in private study folders."""
import re

def plan(src,name):
    if name=='base':return src
    kind,pedal=name.split('-')
    if kind!='original':
        line='World/WestRide';before=src[line]
        a=before.index('new Vector3(-958,221,397)'); b=before.index('new Vector3(-595,240,569)')
        if kind not in paths:raise ValueError(kind)
        nodes=['new Vector3(%d,%d,%d)'%p for p in paths[kind]]
        src[line]=before[:a]+''.join(('\n                ' if i and i%3==0 else '')+p+',' for i,p in enumerate(nodes))+'\n                '+before[b:]
    if pedal!='56':
        power=int(pedal.removesuffix('c'))/10
        assert 5.6<power<=12
        key='Motion/BikeMotion'
        raw=src[key]
        line=next(l for l in raw.splitlines() if '5.6f/Max(1.60f,v)' in l)
        repl="""                if(trail.OnLoop(S)){
                    // Stand on sustained climbs. Filter out the short ramps, so
                    // compressing and releasing still sets the speed over a lip.
                    float climb=Mix(trail.Grade(S,11f),.009f,.095f);
                    float power=Lerp(5.6f,%.1ff,climb);
                    pedal=Max(pedal,Min(3.45f,power/Max(1.60f,v))*(1-Mix(v,9,12))*(1-brake)*(1-.29f*locked*Mix(v,2,5)));
                }"""%power
        if pedal.endswith('c'):
            repl=repl.replace('1-.29f*locked','1-(.29f-.17f*climb)*locked')
        src[key]=raw.replace(line,repl)
    return src
paths={}
contour=[
    (-958,221,397),(-1011,218,430),(-1050,213,411),(-1062,207,358),
    (-1042,204,332),(-988,207,347),(-948,212,332),(-922,217,280),
    (-877,219,260),(-860,213,209),(-825,210,187),(-766,215,200),
    (-716,221,239),(-733,226,282),(-796,228,302),(-817,226,351),
    (-782,221,384),(-707,224,385),(-672,230,350),(-623,233,368),
    (-615,236,437),(-642,234,487),(-631,235,538)]
def lift(points,heights):
    assert len(points)==len(heights)
    return [(x,h,z) for (x,y,z),h in zip(points,heights)]
paths.update(arc=contour,
  ridge=lift(contour,[221,218,213,207,204,207,213,219,224,221,215,209,214,222,230,233,229,221,224,230,236,240,238]),
  swell=lift(contour,[221,218,213,207,204,207,213,217,216,210,208,215,222,221,215,217,225,233,235,230,229,236,241]))
reel=[
    (-958,221,397),(-1011,218,430),(-1050,213,411),(-1062,207,358),
    (-1042,204,332),(-988,207,347),(-948,213,332),(-922,217,280),
    (-877,216,260),(-860,211,225),(-825,208,206),(-766,215,219),
    (-736,220,251),(-749,219,281),(-782,215,305),(-802,217,345),
    (-773,224,368),(-712,231,379),(-658,234,366),(-625,230,396),
    (-624,229,439),(-642,235,487),(-631,240,538)]
paths.update(reel=reel)
serpentine=list(reel)
serpentine[3]=(-1060,207,358)
serpentine[4]=(-1042,204,336)
serpentine[14:18]=[(-782,215,305),(-802,217,345),(-773,222,368),(-712,230,379)]
paths.update(silk=serpentine,brook=lift(serpentine,[221,218,213,207,205,207,212,218,216,212,208,214,218,217,214,217,222,229,233,229,226,232,238]))
