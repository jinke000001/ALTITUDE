"""Lightweight local surface builders. Everything is authored in metres with +Y forward."""
import bpy, math, os, sys, json
from math import pi, sin, cos, tan, atan2, sqrt, exp, acos, asin, radians
from mathutils import Vector as V, Euler, Matrix
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
STAGE=ROOT/'.work/Actors/stage'
PROOF=ROOT/'Evidence/Actors'
X=V((1,0,0)); Y=V((0,1,0)); Z=V((0,0,1)); ORIGIN=V((0,0,0)); TAU=pi*2
def at(a,b,t): return V(a).lerp(V(b),t)
def sat(t): return max(0,min(1,t))
def ease(t): t=sat(t); return t*t*(3-2*t)
def unit(v): return V(v).normalized()
def basis(axis, hint=X):
    k=unit(axis); h=V(hint)
    if abs(k.dot(h))>.985: h=Y if abs(k.y)<.95 else Z
    i=(h-k*k.dot(h)).normalized()
    return i,k.cross(i),k
def linear(v):
    s=v/255
    return s/12.92 if s<.04045 else ((s+.055)/1.055)**2.4
def rgb(u): return tuple(linear(int(u[i:i+2],16)) for i in (0,2,4))
def soft(x,p=1): return math.copysign(abs(x)**p,x)
def pair(r): return (r,r) if isinstance(r,(float,int)) else r
def circle(origin,rx,ry,i,j,n=24,power=1):
    o=V(origin)
    return [o+i*(rx*soft(cos(TAU*a/n),power))+j*(ry*soft(sin(TAU*a/n),power)) for a in range(n)]
def bezier(a,b,c,d,n=10):
    a,b,c,d=map(V,(a,b,c,d))
    return [a*(1-t)**3 + 3*b*t*(1-t)**2+3*c*t*t*(1-t)+d*t**3 for t in (j/n for j in range(n+1))]
def sample(table,t):
    if t<=table[0][0]:return table[0][1:]
    for a,b in zip(table,table[1:]):
        if t<=b[0]:
            u=(t-a[0])/(b[0]-a[0])
            return tuple(x+(y-x)*u for x,y in zip(a[1:],b[1:]))
    return table[-1][1:]

class Part:
    def __init__(self,model,name,pivot,parent,axis):
        self.model=model; self.name=name; self.origin=V(pivot); self.parent=parent; self.axis=axis
        self.points=[]; self.faces=[]; self.shades=[]; self.colors=[]
    def add(self,verts,faces,col,smooth=False):
        a=len(self.points)
        self.points.extend(tuple(V(p)-self.origin) for p in verts)
        for f in faces:
            self.faces.append(tuple(i+a for i in f))
            self.shades.append(smooth)
            self.colors.append(col)
    def rings(self,rows,color,caps=True,smooth=True,loop=False,flip=False):
        n=len(rows[0]); a=len(self.points)
        assert all(len(r)==n for r in rows)
        self.points.extend(tuple(V(p)-self.origin) for row in rows for p in row)
        def face(f,c,soft):
            self.faces.append(tuple(a+x for x in (reversed(f) if flip else f)))
            self.colors.append(c);self.shades.append(soft)
        for k in range(len(rows) if loop else len(rows)-1):
            b=k*n;d=((k+1)%len(rows))*n
            for j in range(n):
                h=(j+1)%n
                face((b+j,b+h,d+h,d+j),color(k,j) if callable(color) else color,smooth)
        if caps and not loop:
            face(range(n-1,-1,-1),color(0,0) if callable(color) else color,False)
            face(range(n*(len(rows)-1),n*len(rows)),color(len(rows)-2,0) if callable(color) else color,False)
    def loft(self,a,b,profile,color,n=16,hint=X,power=1,smooth=True):
        i,j,k=basis(V(b)-V(a),hint)
        rows=[]
        for row in profile:
            t=row[0]; rx,ry=pair(row[1])
            offset=i*row[2] if len(row)>2 else ORIGIN
            if len(row)>3: offset=offset+j*row[3]
            rows.append(circle(at(a,b,t)+offset,rx,ry,i,j,n,power))
        self.rings(rows,color,smooth=smooth)
    def rod(self,a,b,r,color,n=10,r2=None,hint=X,smooth=True):
        self.loft(a,b,[(0,r),(1,r2 if r2 is not None else r)],color,n,hint,smooth=smooth)
    def band(self,a,b,t1,t2,r,color,n=12):
        self.rod(at(a,b,t1),at(a,b,t2),r,color,n)
    def line(self,points,r,color,n=7,closed=False,hint=X):
        pts=list(map(V,points))
        rows=[]; ref=V(hint)
        for i,p in enumerate(pts):
            axis=pts[(i+1)%len(pts) if closed else min(i+1,len(pts)-1)]-pts[i-1 if closed else max(0,i-1)]
            x,y,z=basis(axis,ref)
            ref=x
            radius=r[i] if isinstance(r,list) else r
            rows.append(circle(p,radius,radius,x,y,n))
        self.rings(rows,color,caps=not closed,loop=closed)
    def ball(self,p,radii,col,n=14,m=8,rot=None,power=1):
        matrix=rot if isinstance(rot,Matrix) else Euler(rot or (0,0,0)).to_matrix()
        i,j,k=[matrix@v for v in (X,Y,Z)]
        x,y,z=radii if isinstance(radii,(tuple,list,V)) else (radii,)*3
        rings=[]
        for h in range(m+1):
            a=.499*pi*(2*h/m-1)
            rings.append(circle(V(p)+z*soft(sin(a),power)*k,x*soft(cos(a),power),y*soft(cos(a),power),i,j,n,power))
        self.rings(rings,col)
    def revolve(self,center,axis,profile,color,n=48,hint=X,loop=True,smooth=True):
        i,j,k=basis(axis,hint)
        self.rings([circle(V(center)+k*h,r,r,i,j,n) for h,r in profile],color,caps=not loop,loop=loop,smooth=smooth)
    def torus(self,c,axis,r,minor,color,n=28,m=6):
        self.revolve(c,axis,[(minor*sin(TAU*a/m),r+minor*cos(TAU*a/m)) for a in range(m)],color,n)
    def block(self,p,size,col,rot=None,bevel=0):
        matrix=rot if isinstance(rot,Matrix) else Euler(rot or (0,0,0)).to_matrix()
        i,j,k=[matrix@v for v in (X,Y,Z)]
        a,b,c=[x*.5 for x in size]
        q=min(bevel,.8*a,.8*b,.8*c)
        def row(z,w):
            pts=[]
            for x,y in ((1,1),(-1,1),(-1,-1),(1,-1)):
                u=a-w;v=b-w;d=(q-w)*.82
                for x1,y1 in ([(u-d,v),(u,v-d)] if q else [(a,b)])[::(-1 if x*y>0 else 1)]:
                    pts.append(V(p)+i*x1*x+j*y1*y+k*z)
            return pts
        self.rings([row(-c,.72*q),row(-c+q,0),row(c-q,0),row(c,.72*q)] if q else [row(-c,0),row(c,0)],col,smooth=False)
    def beam(self,a,b,w,d,col,bevel=0,hint=X):
        x,y,z=basis(V(b)-V(a),hint)
        self.block(at(a,b,.5),(w,d,(V(a)-V(b)).length),col,Matrix((x,y,z)).transposed(),bevel)
    def finish(self):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.points,[],self.faces)
        if mesh.validate(verbose=True):raise RuntimeError('invalid mesh '+self.name)
        mesh.update()
        colors=sorted(set(self.colors))
        for c in colors:mesh.materials.append(self.model.material(c))
        for p,c,s in zip(mesh.polygons,self.colors,self.shades):
            p.use_smooth=s
            p.material_index=colors.index(c)
        ob=bpy.data.objects.new(self.name,mesh)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent=self.parent.ob if self.parent else None
        ob.location=self.origin-(self.parent.origin if self.parent else ORIGIN)
        self.ob=ob
        return {'name':self.name,'origin_m':[round(v,6) for v in self.origin],
                'parent':self.parent.name if self.parent else None,'axis':self.axis,
                'triangles':sum(max(0,len(p.vertices)-2) for p in mesh.polygons),
                'materials':['A_'+c for c in colors]}

class Model:
    def __init__(self,name):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.name=name; self.parts=[];self.mats={};self.props={}
    def finish(self,revision,views,scale,ground,extras=None):
        dest=STAGE/self.name/revision
        dest.mkdir(parents=True,exist_ok=False)
        scene=bpy.context.scene; scene.unit_settings.system='METRIC'
        report={'name':self.name,'revision':revision,'axes':'+X right, +Y forward, +Z up, metre','parts':[part.finish() for part in self.parts]}
        bpy.context.view_layer.update()
        report['triangles']=sum(p['triangles'] for p in report['parts'])
        report['slots']=sum(len(p['materials']) for p in report['parts'])
        report['materials']={m.name:[round(a,2) for a in self.props.get(key,(.52,.0))] for key,m in self.mats.items()}
        if extras: report['notes']=extras
        pts=[p.ob.matrix_world@v.co for p in self.parts for v in p.ob.data.vertices]
        report['bounds_m']=[[round(op(p[i] for p in pts),6) for i in range(3)] for op in (min,max)]
        (dest/(self.name+'.json')).write_text(json.dumps(report,indent=2,ensure_ascii=False))
        print('ACTOR',self.name,'revision',revision,'triangles',report['triangles'],'slots',report['slots'],'bounds',report['bounds_m'])
        bpy.ops.object.select_all(action='SELECT')
        bpy.context.view_layer.objects.active=self.parts[0].ob
        bpy.ops.wm.save_as_mainfile(filepath=str(dest/(self.name+'.blend')),compress=True,check_existing=False)
        bpy.ops.export_scene.fbx(filepath=str(dest/(self.name+'.fbx')),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE',path_mode='STRIP')
        self.preview(scene,views,scale,ground,revision)
    def part(self,name,pivot=(0,0,0),parent=None,axis='fixed'):
        a=Part(self,name,pivot,parent,axis);self.parts.append(a);return a
    def finish_type(self,colors,rough,metal=0):
        for c in colors: self.props[c]=(rough,metal)
    def material(self,c):
        if c not in self.mats:
            col=(*rgb(c),1)
            mat=bpy.data.materials.new('A_'+c);mat.diffuse_color=col;mat.use_nodes=True
            b=mat.node_tree.nodes.get('Principled BSDF')
            b.inputs['Base Color'].default_value=col
            rough,metal=self.props.get(c,(.52,0.))
            b.inputs['Roughness'].default_value=rough;b.inputs['Metallic'].default_value=metal
            self.mats[c]=mat
        return self.mats[c]
    def preview(self,scene,views,scale,ground,rev):
        def aim(obj,p): obj.rotation_euler=(V(p)-obj.location).to_track_quat('-Z','Y').to_euler()
        scene.world=bpy.data.worlds.new('Neutral softbox')
        scene.world.use_nodes=True
        bg=scene.world.node_tree.nodes.get('Background')
        bg.inputs[0].default_value=(.30,.35,.41,1)
        bg.inputs[1].default_value=.8
        bpy.ops.mesh.primitive_plane_add(size=350*scale,location=(0,0,ground))
        bpy.context.object.data.materials.append(self.material('92999E'))
        for pos,size,pwr,color in [((-3,-3.6,5),4.5,570,(1,.87,.73)),((3,-1,4),3.8,320,(.78,.86,1)),((.7,2.8,3.5),2.9,540,(1,.9,.72))]:
            bpy.ops.object.light_add(type='AREA',location=V(pos)*scale)
            ob=bpy.context.object;ob.data.energy=pwr*scale*scale;ob.data.shape='DISK';ob.data.size=size*scale;ob.data.color=color;aim(ob,(0,0,0))
        bpy.ops.object.camera_add()
        cam=bpy.context.object;scene.camera=cam;scene.render.engine='CYCLES'
        scene.cycles.samples=7;scene.cycles.use_denoising=True;scene.cycles.max_bounces=3
        scene.render.resolution_percentage=100
        scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=-.75
        for tag,cp,look,lens,w,h in views:
            if hasattr(self,"pose"):self.pose(tag)
            cam.location=cp;cam.data.lens=lens;aim(cam,look)
            scene.render.resolution_x=w;scene.render.resolution_y=h
            scene.render.filepath=str(PROOF/(self.name+'-'+rev+'-'+tag+'.png'))
            bpy.ops.render.render(write_still=True)
