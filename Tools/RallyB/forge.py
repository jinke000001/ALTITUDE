"""ZY-4B fabrication tools. Metres. Vehicle +Y forward, +X right, +Z up."""
import bpy,bmesh,math,random,sys,json,os
from pathlib import Path
from mathutils import Vector as V,Matrix,Euler
from math import pi,cos,sin,sqrt,atan2,exp
root=Path(__file__).resolve().parents[2]
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
tau=2*pi
parts={};materials={};centers={}
labels={'Ivory':'F3EEDF','Stripe':'ED4711','Glass':'131D2E','Gasket':'131722','Trim':'282B30','Carbon':'191D25','Alu':'B6B9C1','Shadow':'050709','Stop':'FF1703','Brake':'FF370C','BrakeLens':'86201B','Filament':'FF6225','Claret':'541416','Indicator':'F87B14','Lens':'D8EAFF','Steel':'556270','Tyre':'17191D','Mud':'A43021','Wheel':'CFD4DD','Decal':'E6DDD0','Seat':'42454C'}
group='Shell'
def rgb(h):return tuple((int(h[j:j+2],16)/255)**2.2 for j in (0,2,4))
def material(key):
    if key in materials:return materials[key]
    if key not in labels:
        assert key.startswith('A_') and len(key)==8,key
    c=rgb(labels[key] if key in labels else key[2:])
    m=bpy.data.materials.new(key);m.diffuse_color=(*c,1)
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*c,1)
    p.inputs['Roughness'].default_value={'Ivory':.25,'Stripe':.25,'Alu':.21,'Steel':.34,'Wheel':.32,'Glass':.17,'Claret':.21,'Tyre':.78,'Mud':.60,'Shadow':.79}.get(key,.54)
    if key in ('Alu','Wheel','Steel'):p.inputs['Metallic'].default_value=.72
    if key in ('Glass','Ivory','Stripe','Claret','Brake','BrakeLens'):
        p.inputs['Coat Weight'].default_value=.38
        p.inputs['Coat Roughness'].default_value=.18
    if key in ('Stop','Filament','Lens'):
        p.inputs['Emission Color'].default_value=(*c,1)
        p.inputs['Emission Strength'].default_value={'Lens':3.6,'Stop':1.75,'Filament':3.1}[key]
    materials[key]=m;return m
def group_to(name):
    global group
    group=name

def clip(t,a=0,b=1):return max(a,min(b,t))
def mix(a,b,t):return a+(b-a)*t
def ease(t):
    t=clip(t);return t*t*(3-2*t)
def lin(x,table):
    if x<=table[0][0]:return table[0][1]
    for (a,b),(c,d) in zip(table,table[1:]):
        if x<=c:return mix(b,d,(x-a)/(c-a))
    return table[-1][1]
def curve(p,q,r,n=8):
    p=V(p);q=V(q);r=V(r)
    return [p.lerp(q,i/n).lerp(q.lerp(r,i/n),i/n) for i in range(n+1)]
def build(name,pts,faces,key,reverse=False,smooth=False,indices=None,bevel=0,bevel_steps=2):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(pts,[],[tuple(reversed(f)) for f in faces] if reverse else faces)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    for mat in key if type(key) in (list,tuple) else [key]:
        mesh.materials.append(material(mat))
    for k,f in enumerate(mesh.polygons):
        f.use_smooth=smooth
        if indices is not None:f.material_index=indices[k]
    if bevel:
        mod=obj.modifiers.new('Edge break','BEVEL')
        mod.width=bevel;mod.segments=bevel_steps;mod.limit_method='ANGLE';mod.angle_limit=.34;mod.harden_normals=True
        mod=obj.modifiers.new('Specular continuity','WEIGHTED_NORMAL');mod.keep_sharp=True
    parts.setdefault(group,[]).append(obj)
    return obj
def block(name,p,size,key,bevel=0,rot=(0,0,0),steps=2):
    R=rot if isinstance(rot,Matrix) else Euler(rot).to_matrix()
    pts=[V(p)+R@V((u*size[0]*.5,v*size[1]*.5,w*size[2]*.5)) for w in (-1,1) for v in (-1,1) for u in (-1,1)]
    return build(name,pts,[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(4,5,7,6),(0,2,3,1)],key,bevel=bevel,bevel_steps=steps)
def tube(name,pts,r,key,n=6,seal=False):
    path=[V(p) for p in pts]
    if seal:path.append(path[0])
    vs=[];fs=[];ref=None
    for i,p in enumerate(path):
        if not seal:d=path[min(i+1,len(path)-1)]-path[max(0,i-1)]
        elif i==0 or i==len(path)-1:d=path[1]-path[-2]
        else:d=path[i+1]-path[i-1]
        d.normalize()
        if ref is None:ref=d.orthogonal().normalized()
        ref=(ref-d*ref.dot(d)).normalized();side=d.cross(ref)
        radius=r if type(r) in (int,float) else r[i]
        start=len(vs)
        vs.extend(p+radius*(ref*cos(j*tau/n)+side*sin(j*tau/n)) for j in range(n))
        if i:
            for j in range(n):
                a=start+j;b=start+(j+1)%n
                fs.append((a-n,b-n,b,a))
    if not seal:fs.extend([tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))])
    return build(name,vs,fs,key,smooth=True)
def rod(name,p,q,r,key,n=8):return tube(name,[p,q],r,key,n)
def beam(name,p,q,w,h,key,bevel=0):
    p=V(p);q=V(q);d=q-p
    R=d.to_track_quat('Z','Y').to_matrix()
    return block(name,(q+p)/2,(w,h,d.length),key,bevel,R)
def grid(name,rows,key,reverse=False,smooth=True,identify=None):
    cols=len(rows[0]);vs=[];faces=[];mats=[]
    for index,row in enumerate(rows):
        assert cols==len(row)
        for col,p in enumerate(row):
            a=len(vs)-cols-1
            vs.append(p)
            if index and col:
                faces.append((a,a+1,a+1+cols,a+cols))
                mats.append(identify(index-1,col-1) if identify else 0)
    return build(name,vs,faces,key,reverse,smooth,mats)
def skin(name,plane,shape,layers,reverse=False,center=None,solid=True):
    # Each contour is offset from one continuous parent surface.
    # Positive area in local XZ faces -Y at the rear.
    if sum(u[0]*v[1]-v[0]*u[1] for u,v in zip(shape,shape[1:]+shape[:1]))<0:shape=shape[::-1]
    if center is None:center=(sum(x for x,z in shape)/len(shape),sum(z for x,z in shape)/len(shape))
    vs=[];fs=[];inds=[];keys=[];count=len(shape)
    for k,(scale,depth,key) in enumerate(layers):
        keys.append(key)
        if type(scale) in (float,int):scale=(scale,scale)
        for j,(x,z) in enumerate(shape):
            a=k*count+j;b=k*count+(j+1)%count
            vs.append(plane(mix(center[0],x,scale[0]),mix(center[1],z,scale[1]),depth))
            if k:fs.append((a-count,b-count,b,a));inds.append(k)
    if solid:
        k=len(layers)-1
        hub=len(vs)
        vs.append(plane(*center,layers[-1][1]))
        for j in range(count):
            fs.append((k*count+j,k*count+(j+1)%count,hub));inds.append(k)
    keys=list(dict.fromkeys(keys))
    ids=[keys.index(layers[i][2]) for i in inds]
    return build(name,vs,fs,keys,reverse,True,ids)
def round_rect(cx,cy,w,h,r,n=3):
    points=[]
    for k,(x,y) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for i in range(n+1):
            a=(k+i/n)*pi*.5
            points.append((cx+(w*.5-r)*x+r*cos(a),cy+(h*.5-r)*y+r*sin(a)))
    return points
def sample(poly,n=3,closed=False):
    p=list(map(V,poly))
    if closed:p.append(p[0])
    seq=[tuple(a.lerp(b,i/n)) for a,b in zip(p,p[1:]) for i in range(n)]
    if not closed:seq.append(tuple(p[-1]))
    return seq
