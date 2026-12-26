"""Height queries on captured render triangles. No game callbacks or water-height formula."""
from array import array
from collections import Counter,defaultdict
from math import floor,isfinite
from struct import Struct
import sys

HEADER=Struct('<iii')
CELL=24


def corridor(positions):
    """Include the current craft and a full neighbouring cell at tile boundaries."""
    cores={(floor(x/CELL),floor(z/CELL)) for x,_,z in positions}
    return {(i+dx,j+dz) for i,j in cores for dx in (-1,0,1) for dz in (-1,0,1)}


def read_array(stream,kind,n):
    a=array(kind)
    if a.itemsize!=4:
        raise ValueError('Expected float32 and int32')
    a.fromfile(stream,n)
    if sys.byteorder!='little':
        a.byteswap()
    return a


class RiverMesh:
    def __init__(self,path,cells,near=None,*,shore=False):
        self.shore=shore
        self.cells=defaultdict(list)
        self.near=near
        self.obstacles=near and near.obstacles
        self.summary=Counter()
        self.sources=Counter()
        self.queries=0
        self.holes=0
        self.first_hole=None
        self.minimum=float('inf')
        self.point=None
        self.support=None
        self.kinds=Counter()
        self.total_vertices=0
        self.total_indices=0
        if not cells:
            raise ValueError('Missing flight corridor')
        end=path.stat().st_size
        with path.open('rb') as f:
            if f.read(4)!=(b'ZHS1' if shore else b'ZHY1'):
                raise ValueError('Missing river mesh version')
            while f.tell()<end:
                header=f.read(HEADER.size)
                if len(header)!=HEADER.size:
                    raise ValueError('Truncated mesh header')
                kind,n,m=HEADER.unpack(header)
                self.total_vertices+=n
                self.total_indices+=m
                if (kind not in (range(1,8) if shore else range(1,5)) or n<3 or m<3 or m%3 or
                    self.total_vertices>4_000_000 or self.total_indices>24_000_000 or
                    f.tell()+4*(3*n+m)>end):
                    raise ValueError('Invalid mesh group')
                v=read_array(f,'f',3*n)
                ids=read_array(f,'i',m)
                if min(ids)<0 or max(ids)>=n or any(not isfinite(a) or abs(a)>50000 for a in v):
                    raise ValueError('Out-of-range vertex or index')
                self.kinds[kind]+=1
                self.summary[f'triangles_{kind}']+=m//3
                # ZHS1 gives the exact three LakeShore.Sheet meshes as kind 2.
                # Other near scenery goes through obstacles.bin in FlightSurface,
                # not the water overlay. Never treat the creek as the upper river.
                if not shore or kind==2:
                    self.index(v,ids,3 if shore else kind,cells)
        if shore:
            if not near or self.kinds[1]!=1 or self.kinds[2]!=3:
                raise ValueError('Expected near survey and three shoreline sheets')
        elif not {1,2,3}.issubset(self.kinds):
            raise ValueError('Expected the mountain, upper river, and lower water')

    def index(self,v,ids,kind,cells):
        lo_x=min(i for i,_ in cells)*CELL
        hi_x=(1+max(i for i,_ in cells))*CELL
        lo_z=min(j for _,j in cells)*CELL
        hi_z=(1+max(j for _,j in cells))*CELL
        for k in range(0,len(ids),3):
            i,j,l=3*ids[k],3*ids[k+1],3*ids[k+2]
            x,y,z=v[i],v[i+1],v[i+2]
            px,pz,qx,qz=v[j],v[j+2],v[l],v[l+2]
            if (max(x,px,qx)<lo_x or min(x,px,qx)>hi_x or
                    max(z,pz,qz)<lo_z or min(z,pz,qz)>hi_z):
                continue
            a,b,c,d=px-x,pz-z,qx-x,qz-z
            det=a*d-b*c
            if abs(det)<(.00005 if kind!=1 else 1e-10):
                self.summary[f'vertical_or_collapsed_in_bounds_{kind}']+=1
                continue
            if kind==4 and det>=0: # Cross(p1-p0,p2-p0).y must face the sky.
                self.summary['back_facing_rocks_in_bounds']+=1
                continue
            vals=(kind,x,z,y,d/det,-c/det,-b/det,a/det,v[j+1]-y,v[l+1]-y)
            left,right=floor(min(x,px,qx)/CELL),floor(max(x,px,qx)/CELL)
            low,high=floor(min(z,pz,qz)/CELL),floor(max(z,pz,qz)/CELL)
            if (right-left+1)*(high-low+1)>50000:
                raise ValueError('Unexpectedly large triangle')
            for u in range(left,right+1):
                for w in range(low,high+1):
                    tile=(u,w)
                    if tile in cells:
                        self.cells[tile].append(vals)

    def floor(self,p,reference=False):
        if reference:
            raise ValueError('River triangles apply only to captured gameplay')
        x,y,z=p
        self.queries+=1
        solid=self.near.land(p) if self.near else None
        source=0
        overlay=None
        for kind,u,v,h,a,b,c,d,dy,dz in self.cells.get((floor(x/CELL),floor(z/CELL)),()):
            tx,tz=x-u,z-v
            f=a*tx+b*tz
            if f< -1e-8 or f>1.00000001:
                continue
            g=c*tx+d*tz
            if g< -1e-8 or f+g>1.00000001:
                continue
            height=h+dy*f+dz*g
            if kind==1:
                if solid is None or height>solid:
                    solid,source=height,1
            elif overlay is None or height>overlay:
                overlay,overlay_kind=height,kind
        if solid is None:
            self.holes+=1
            if self.first_hole is None:
                self.first_hole=p
            return None
        if overlay is not None and overlay>solid:
            solid,source=overlay,overlay_kind
        if self.obstacles:
            top=self.obstacles.top(x,z)
            if top>solid:
                solid,source=top,5
        if y-solid<self.minimum:
            self.minimum=y-solid
            self.point=p
            self.support=source
        self.sources[source]+=1
        return solid
