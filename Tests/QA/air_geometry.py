"""Independent flight geometry in metres (+Y up), degrees and completed 120 Hz steps."""
from dataclasses import dataclass
from math import hypot, isfinite, sin, cos, radians
from array import array
import struct
import sys

from course_gates import delta, dot

DT=1/120
MEADOW=(-270,65,-165)
LAUNCH=(542,690,1170)
WING_SPEED=86
DEPLOY_HOLD=22
INFLATE=233
_F32=struct.Struct('<f')


def f32(x):
    """Round once like a C# float at an explicit grid conversion."""
    return _F32.unpack(_F32.pack(x))[0]


def mix(a,b,t):
    return tuple(x+(y-x)*t for x,y in zip(a,b))


@dataclass(frozen=True)
class Portal:
    name:str
    center:tuple
    normal:tuple
    width:float
    low:float
    high:float
    strict_x:bool=True

    def __post_init__(self):
        if (len(self.center)!=3 or len(self.normal)!=2 or not all(map(isfinite,(*self.center,*self.normal,
                self.width,self.low,self.high))) or hypot(*self.normal)<1e-8 or self.width<=0 or self.low>=self.high):
            raise ValueError('Invalid air gate')

    def cross(self,a,b):
        nx,nz=self.normal
        d0=(a[0]-self.center[0])*nx+(a[2]-self.center[2])*nz
        d1=(b[0]-self.center[0])*nx+(b[2]-self.center[2])*nz
        if not (d0<0<=d1 or d0>0>=d1):
            return None
        t=d0/(d0-d1)
        p=mix(a,b,t)
        x,y,z=delta(p,self.center)
        side=(x*nz-z*nx)/hypot(nx,nz)
        lateral=self.width-abs(side)
        # Reject the exact side jamb for the suit. Height bounds are inclusive.
        inside=(lateral>1e-9 if self.strict_x else lateral>=-1e-9) and self.low-1e-9<=y<=self.high+1e-9
        return dict(gate=self.name,fraction=t,point=p,forward=d1>d0,inside=inside,
                    side_m=side,relative_y_m=y,edge_m=min(lateral,y-self.low,self.high-y))


def wing_portals(second=97):
    destination={-4:(-4,320,381),41:(41,320,381),97:(97,329,388)}[second]
    return (Portal('stone1',(212,450,704),(-.44,-.898),39,-50,48),
            Portal('stone2',destination,(-.267,-.964),39,-50,48),
            Portal('redbow',(0,0,0),(0,-1),118,74,10000))


def stone_line():
    """The playable centre gates differ from the original field experiment."""
    return (Portal('stone1',(212,450,704),(-.44,-.898),39,-50,48,False),
            Portal('stone2',(97,329,388),(-.267,-.964),39,-50,48,False),
            Portal('redbow',(-20,185,0),(0,-1),70,-62,63,False))


def bridge_at(p):
    """Identify the channel at the centre plane. The underpass roof is curved."""
    x,y,_=p
    radius=abs(x)
    if radius>151.5:
        return 'outside'
    if y>72.15:
        return 'over'
    if y>0 and radius<115.6 and y<56.23-36*(x/119)**2:
        return 'under'
    return 'conflict'


def basis(v,bank):
    horizontal=hypot(v[0],v[2])
    if horizontal<1e-5:
        return None
    f=tuple(x/hypot(*v) for x in v)
    r=(v[2]/horizontal,0,-v[0]/horizontal)
    u=(f[1]*r[2],hypot(f[0],f[2]),-f[1]*r[0])
    co,si=cos(radians(-bank)),sin(radians(-bank))
    right=tuple(c*co+d*si for c,d in zip(r,u))
    top=tuple(-c*si+d*co for c,d in zip(r,u))
    return right,top,f


def bridge_envelope(p,v,bank,sport):
    """Conservative rotated body box against a slab. Near misses require a mesh check."""
    if abs(p[2])>18:
        return None
    if sport==3:
        # QA/FixedArch dimensions. Body lengths differ at the nose and tail.
        half,down,up,back,front=5.5,1.7,1.8,5.2,2.7
    else:
        # Body orientation in a glide is estimated from velocity and bank.
        half,down,up,back,front=1.1,.7,.7,1.2,1.2
    axes=basis(v,bank)
    if not axes:
        return None
    right,top,f=axes
    # Project the box onto world x/y/z without enumerating all eight corners.
    radii=(half,(up+down)/2,(front+back)/2)
    mid=[p[i]+(up-down)*top[i]/2+(front-back)*f[i]/2 for i in range(3)]
    extent=[dot(radii,(abs(right[i]),abs(top[i]),abs(f[i]))) for i in range(3)]
    if abs(mid[2])>8.5+extent[2]:
        return None
    span=abs(mid[0])+extent[0]
    bottom=mid[1]-extent[1]
    roof=55.8-36*(span/119)**2-mid[1]-extent[1]
    side=115.6-span
    over=bottom-72.15
    return dict(under_m=min(bottom,roof,side),over_m=over,water_m=bottom,
                arch_m=roof,pier_m=side,safe_box_m=max(min(bottom,roof,side),over))


def smooth(x,lo,hi):
    u=max(0,min(1,(x-lo)/(hi-lo)))
    return u*u*(3-2*u)


def cascade(z):
    return (14*smooth(z,198,216)+21*smooth(z,275,300)+30*smooth(z,394,415)+max(0,z-415)*.128)


class Grid:
    """Read the measured height field. No trees, cables, props, or stone pillars."""
    def __init__(self,path,obstacle=False):
        with path.open('rb') as f:
            self.x0,self.z0,self.n,self.d,self.spacing=struct.unpack('<4if' if obstacle else '<5i',f.read(20))
            if (not 2<=self.n<=4096 or not 2<=self.d<=4096 or not 1<=self.spacing<=100 or
                    path.stat().st_size!=20+self.n*self.d*4):
                raise ValueError('Unexpected terrain grid')
            self.h=array('f')
            self.h.fromfile(f,self.n*self.d)
            if sys.byteorder!='little':
                self.h.byteswap()
            if not all(map(isfinite,self.h)):
                raise ValueError('Invalid terrain elevation')
        self.obstacles=None

    def top(self,x,z):
        # The nearest-cell mask is discontinuous. A float64 calculation puts
        # stone-a tick 619 just below 1305.5 while the measured cell is 1306.
        a=round(f32(f32(f32(x)-self.x0)/self.spacing))
        b=round(f32(f32(f32(z)-self.z0)/self.spacing))
        if not (0<=a<self.n and 0<=b<self.d):
            return 0
        return self.h[a+self.n*b]

    def land(self,p):
        x,y,z=p
        a=(x-self.x0)/self.spacing
        b=(z-self.z0)/self.spacing
        if not (0<=a<=self.n-1 and 0<=b<=self.d-1):
            return None
        i,j=min(int(a),self.n-2),min(int(b),self.d-2)
        a,b=a-i,b-j
        k=j*self.n+i
        return (1-max(a,b))*self.h[k]+abs(a-b)*self.h[k+(1 if a>=b else self.n)]+min(a,b)*self.h[k+self.n+1]

    def floor(self,p,reference=False):
        x,_,z=p
        h=self.land(p)
        if h is None:
            return None
        if reference:
            # Only the offline field experiment levels a 47 m radius at the landing pad.
            r=hypot(x-MEADOW[0],z-MEADOW[2])
            h=MEADOW[1]+(h-MEADOW[1])*smooth(r,47,81)
        elif 161<=z<=477:
            z+=(6.7*sin(x*.13+z*.018)+2.1*sin(x*.49-z*.026)+1.2*sin(x*.95))*smooth(478-z,0,40)
        return max(h,cascade(z),self.obstacles.top(x,p[2]) if self.obstacles else 0)


# Locations in metres in Scout's span / up / forward order. Pin both
# generations so recorded checks from before the wing revision can be rerun.
SCOUT_SECTIONS=(
    (5.4,0.84,0.097,0.009),
    (5.38,0.845,0.287,0.042),
    (5.38,0.836,0.44,0.011),
    (5.324,0.838,-0.416,0.018),
    (5.324,0.838,0.589,0.033),
    (5.24,0.833,0.745,0.024),
    (5.095,0.846,0.285,0.093),
    (4.44,0.791,0.872,0.023),
    (4.44,0.8,-0.55,0.032),
    (3.29,0.786,0.345,0.111),
    (1.92,0.756,0.765,0.072),
)
FUSELAGE=((0,-1.11,0,.34),(0,.97,0,.27),(0,0,2.28,.38),(0,1.08,-3.88,.44))
SCOUT_1=FUSELAGE+((-5.48,.55,0,.21),(5.48,.55,0,.21),(-2.89,.55,0,.26),(2.89,.55,0,.26))
SCOUT_2=FUSELAGE+tuple((side*x,y,z,r) for x,y,z,r in SCOUT_SECTIONS for side in (-1,1))

def plane_probe(p,v,bank,grid,foil=False):
    """Recreate measured clearances for the selected airframe."""
    axes=basis(v,bank)
    if not axes:
        return None
    r,u,f=axes
    nearest=float('inf')
    for dx,dy,dz,rad in (SCOUT_2 if foil else SCOUT_1):
        q=tuple(c+a*dx+b*dy+d*dz for c,a,b,d in zip(p,r,u,f))
        x,y,z=q
        floor=grid.floor(q)
        if floor is None:
            return None
        nearest=min(nearest,y-floor-rad)
        if abs(z)<=8.45+rad and abs(x)<=154+rad:
            arch=y-72.15-rad if y>66 else -1 if abs(x)>115.6 else 56.23-36*(x/119)**2-y-rad
            nearest=min(nearest,arch)
    return nearest


def wing_probe(a,p,v,ticks_after_pull,grid):
    """Test the two half-steps, shoulder offsets, growing harness and arch independently."""
    d=hypot(v[0],v[2])
    if d<1e-6:
        return None
    fraction=smooth(ticks_after_pull,0,1.94*120)
    radius=.39+.57*fraction
    span=.78-.47*fraction
    nearest=float('inf')
    for t in (.5,1):
        x,y,z=mix(a,p,t)
        for side,r in ((-1,.26),(0,radius),(1,.26)):
            q=(x+side*span*v[2]/d,y,z-side*span*v[0]/d)
            floor=grid.floor(q)
            if floor is None:
                return None
            nearest=min(nearest,y-floor-r)
        if abs(z)<=8.45+radius and abs(x)<=154+radius:
            arch=y-72.15-radius if y>66 else -1 if abs(x)>115.6 else 56.23-36*(x/119)**2-y-radius
            nearest=min(nearest,arch)
    return nearest


def plane_portals():
    # Absolute floor and ceiling in the 70ecef52 AirTrack. The game includes both edges.
    return tuple(Portal(name,(x,y,z),(0,1),width,lo-y,hi-y,False) for name,x,y,z,width,lo,hi in (
        ('rise',18,22,-356,151,2,185),('redbow',0,23,0,104,2,195),('falls',19,49,207,82,21,260),
        ('gorge',-23,108,416,87,71,294),('crown',23,142,721,100,111,340),
        ('headwater',-24,194,1034,114,153,383),('saddle',26,222,1349,112,194,413),
        ('finish',-18,259,1620,111,231,451)))
