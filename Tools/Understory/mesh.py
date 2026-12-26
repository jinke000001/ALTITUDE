"""Original procedural botany for ALTITUDE. X right, Z to branch tip, -Y toward the camera."""
import math,random
from math import sin,cos,pi,sqrt
from mathutils import Vector as V
import bpy
import numpy as np
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
tau=2*pi
rng=random.Random(11)
R,U,C=rng.random,rng.uniform,rng.choice

def hue(value):
    return V(tuple((((value>>s)&255)/255)**2.2 for s in (16,8,0)))
def mix(a,b,t):return a*(1-t)+b*t
def flat(v):return V((v.z,0,-v.x)).normalized()
def vector(v):return V(v).normalized()
def axis(t):
    side=flat(t)
    if side.length<.01:side=X
    return side,t.cross(side).normalized()
def bez(a,b,c,t):
    return (1-t)**2*a+2*t*(1-t)*b+t*t*c
def cubic(a,b,c,d,t):
    return bez(a,b,c,t)*(1-t)+bez(b,c,d,t)*t

class Botany:
    def __init__(self):
        self.pts=[];self.colors=[];self.faces=[]
    def add(self,p,c):
        self.pts.append(tuple(p))
        self.colors.append((c.x,c.y,c.z,1))
        return len(self.pts)-1
    def tube(self,path,r0,r1,color,n=5):
        k=len(path)-1
        for i,p in enumerate(path):
            t=i/k
            w=(path[min(i+1,k)]-path[max(0,i-1)]).normalized()
            u,v=axis(w)
            r=mix(r0,r1,t)
            start=len(self.pts)
            for j in range(n):
                a=j*tau/n
                self.add(p+r*(u*cos(a)+v*sin(a)),color*(1-.21*cos(a)+.3*t))
            if i:
                for j in range(n):
                    a=start+j;b=start+(j+1)%n
                    self.faces.append((a-n,b-n,b,a))
    def tip(self,p,d,w,col,k=1,bow=0):
        # Tapered two-bend needle backed by a slight colour change down its length.
        edge=(flat(d)+Y*U(-.59,.59)).normalized()*w
        a=self.add(p-edge*.43,col*.69)
        self.add(p+edge*.43,col*.84)
        here=p+d*.57+Z*bow
        self.add(here+edge*.40,col*(1.07*k))
        self.add(here-edge*.40,col*(1.15*k))
        self.add(p+d,col*(1.34*k))
        self.faces.extend(((a,a+1,a+2,a+3),(a+3,a+2,a+4)))
    def blade(self,fn,width,color,curl=0,steps=7,profile=None,twist=0,mid=.10,stem=.06):
        if profile==None:profile=lambda t:(.91+.09*sin(t*pi))*(1-t**2.4)
        for i in range(steps+1):
            t=i/steps
            p=fn(t)
            d=(fn(min(1,t+.02))-fn(max(0,t-.02))).normalized()
            a=flat(d)
            b=d.cross(a).normalized()
            phi=twist*t+curl
            side=cos(phi)*a+sin(phi)*b
            up=sin(phi)*a-cos(phi)*b
            w=width*profile(t)
            col=color*(.58+.55*t+.11*sin(pi*t))
            start=self.add(p-side*w,col*.88)
            self.add(p+up*w*mid,col*(1+stem))
            self.add(p+side*w,col*1.08)
            if i:
                self.faces.extend(((start-3,start-2,start+1,start),(start-2,start-1,start+2,start+1)))
    def cluster(self,pos,r,col):
        rings=5;count=8
        for j in range(rings+1):
            a=pi*j/rings
            for i in range(count):
                b=i*tau/count
                p=pos+r*V((cos(b)*sin(a),sin(b)*sin(a),cos(a)))
                k=self.add(p,col*(.75+.38*cos(a)))
                if j:
                    s=k+1 if i<count-1 else k+1-count
                    self.faces.append((k-count,k,s,s-count))
    def make(self,name,material):
        pts=np.asarray(self.pts,dtype=np.float32)
        colors=np.asarray(self.colors,dtype=np.float32)
        h=float(pts[:,2].max())/.973;w=float(np.abs(pts[:,0]).max())/.476
        pts[:,0]/=w;pts[:,1:]/=h
        # Preserve the exact central root. Clip just below the card rather than
        # artificially duplicating bottom pixels across the whole image.
        objmesh=bpy.data.meshes.new(name)
        objmesh.from_pydata(pts.tolist(),[],self.faces)
        data=objmesh.color_attributes.new(name='Pigment',type='FLOAT_COLOR',domain='POINT')
        data.data.foreach_set('color',colors.ravel())
        objmesh.update()
        obj=bpy.data.objects.new(name,objmesh)
        obj.data.materials.append(material)
        bpy.context.collection.objects.link(obj)
        return obj,w/h
