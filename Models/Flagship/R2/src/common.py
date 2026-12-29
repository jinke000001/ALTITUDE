"""ALTITUDE | dimensioned lofts and small machined components. Units in metres."""
import bpy, math, sys, os, json, hashlib, shutil
from math import pi, sin, cos, sqrt, atan2, radians
from mathutils import Vector, Matrix
from pathlib import Path
V=Vector
ROOT=Path(__file__).resolve().parent.parent
TAU=2*pi
X=(1,0,0); Y=(0,1,0); Z=(0,0,1)
def neg(v): return tuple(-q for q in v)
def ramp(x):return max(0.,min(1.,x))
def ss(x):
    x=ramp(x)
    return x*x*(3-2*x)
def lerp(a,b,t):return a+(b-a)*t
def seq(a,b,n):return [lerp(a,b,i/n) for i in range(n+1)]
def ring(n):return [TAU*i/n for i in range(n)]
def curve(p,x):
    """Cubic Hermite interpolation, non-overshooting."""
    if x<=p[0][0]:return p[0][1]
    if x>=p[-1][0]:return p[-1][1]
    def d(i):return (p[i+1][1]-p[i][1])/(p[i+1][0]-p[i][0])
    def m(i):
        if i==0:return d(i)
        if i==len(p)-1:return d(i-1)
        a,b=d(i-1),d(i)
        return 2*a*b/(a+b) if a*b>0 else 0.
    i=0
    while p[i+1][0]<x:i+=1
    h=p[i+1][0]-p[i][0]; t=(x-p[i][0])/h
    return lerp(p[i][1],p[i+1][1],ss(t))+h*t*(1-t)*((1-t)*m(i)-t*m(i+1))
def bez(points,n=12):
    def f(l,t):return l[0] if len(l)==1 else f([a.lerp(b,t) for a,b in zip(l,l[1:])],t)
    return [f(list(map(V,points)),t) for t in seq(0,1,n)]
def linear(rgb):
    c=[int(rgb[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)+(1.,)
palette={
# sRGB, metalness, roughness, clear coat, luminance
'Ivory':('F4EFD9',.19,.26,.5,0),'Stripe':('D7CDB1',.5,.22,.45,0),
'Glass':('182D36',.31,.105,.7,0),'Gasket':('10141B',.07,.47,.06,0),
'Trim':('25303A',.56,.27,.3,0),'Carbon':('181E23',.45,.34,.26,0),
'Alu':('CCD0CA',.85,.2,.32,0),'Shadow':('080C11',.07,.56,.0,0),
'Brake':('E25526',.52,.245,.3,0),'BrakeLens':('9C0B22',.32,.18,.95,.14),
'Stop':('FF1831',.06,.18,.65,3.7),'Filament':('FFF0D7',.1,.2,.36,3.8),
'Claret':('470D1E',.33,.19,.86,0),'Indicator':('FF8C1A',.09,.21,.4,.9),
'Lens':('8BA5AB',.57,.12,.78,0),'Steel':('717981',.78,.29,.12,0),
'Tyre':('242629',.02,.58,.03,0),'Mud':('332F2B',.08,.59,.02,0),
'Wheel':('464F56',.82,.235,.34,0),'Decal':('F8F2E1',.1,.31,.25,0),
'Seat':('2E3640',.12,.54,.04,0)}
def material(key):
    if key in bpy.data.materials:return bpy.data.materials[key]
    c,met,rough,coat,glow=palette.get(key,(key[2:],.61 if key=='A_126266' else .29,.235,.65,0))
    ma=bpy.data.materials.new(key);ma.use_nodes=True
    col=linear(c)
    ma.diffuse_color=col;ma.metallic=met;ma.roughness=rough
    p=ma.node_tree.nodes.get("Principled BSDF")
    for k,v in [('Base Color',col),('Metallic',met),('Roughness',rough),('Coat Weight',coat),('Coat Roughness',.15),('Emission Color',col),('Emission Strength',glow)]:p.inputs[k].default_value=v
    if key=='Glass':
        p.inputs['Transmission Weight'].default_value=.39
        p.inputs['IOR'].default_value=1.45
    return ma
class Mesh:
    def __init__(self,name,origin=(0,0,0)):
        self.name=name;self.origin=V(origin);self.index={};self.verts=[];self.faces=[];self.ms=[];self.mat=[];self.sm=[]
    def face(self,pts,mat,hint=None,smooth=False,group=0):
        if mat is None:return
        if mat not in self.mat:self.mat.append(mat)
        mi=self.mat.index(mat)
        ids=[]
        for p in pts:
            co=tuple(round(float(v),7) for v in V(p)-self.origin)
            key=(co,mi,group)
            if key not in self.index:
                self.index[key]=len(self.verts);self.verts.append(co)
            i=self.index[key]
            if i not in ids:ids.append(i)
        if len(ids)<3:return
        if hint is not None:
            pts=[V(self.verts[i]) for i in ids]
            n=(pts[1]-pts[0]).cross(pts[2]-pts[0])
            if len(pts)==4:n+=(pts[2]-pts[0]).cross(pts[3]-pts[0])
            if n.dot(V(hint))<0:ids.reverse()
        self.faces.append(ids);self.ms.append(mi);self.sm.append(smooth)
    def grid(self,rows,mat,hint=None,smooth=True,wrap=False,loop=False,group=0):
        for j in range(len(rows)-1+loop):
            a,b=rows[j],rows[(j+1)%len(rows)]
            for i in range(len(a)-1+wrap):
                k=(i+1)%len(a)
                self.face([a[i],a[k],b[k],b[i]],mat(i,j) if callable(mat) else mat,hint(i,j) if callable(hint) else hint,smooth,group)
    def tube(self,pts,r,mat,n=6,closed=False,cap=False,guide=None):
        pts=[V(p) for p in pts];rows=[];U=V(guide) if guide else None
        for j,p in enumerate(pts):
            a=pts[(j-1)%len(pts)] if j or closed else p
            b=pts[(j+1)%len(pts)] if j<len(pts)-1 or closed else p
            d=(b-a).normalized()
            if U is None or abs(d.dot(U))>.998:U=d.orthogonal().normalized()
            U=(U-U.dot(d)*d).normalized();W=d.cross(U)
            rad=r(j) if callable(r) else r
            rows.append([p+rad*(U*cos(t)+W*sin(t)) for t in ring(n)])
        self.grid(rows,mat,wrap=True,loop=closed)
        if cap and not closed:
            self.face(rows[0][::-1],mat);self.face(rows[-1],mat)
    def oval(self,center,r,mat,n=16,l=8,rot=None):
        C=V(center);rot=rot if rot is not None else Matrix.Identity(3)
        rows=[[C+rot@V((r[0]*cos(u)*cos(t),r[1]*cos(u)*sin(t),r[2]*sin(u))) for t in ring(n)] for u in seq(-pi/2,pi/2,l)]
        self.grid(rows,mat,wrap=True)
    def lathe(self,c,axis,profile,mat,n=32,flip=False,loop=False):
        """Profile follows positive axis, outer surface. Each station is (axial, radius)."""
        d=V(axis).normalized();a=d.orthogonal().normalized();b=d.cross(a)
        rows=[[V(c)+d*z+r*(a*cos(t)+b*sin(t)) for t in ring(n)] for z,r in profile]
        if flip: rows=[row[::-1] for row in rows]
        self.grid(rows,lambda i,j:mat[j] if type(mat)==list else mat,wrap=True,loop=loop)
    def cyl(self,c,axis,r,length,mat,n=24,bevel=0):
        h=length/2;b=min(h*.85,bevel)
        p=[(-h,r-b),(-h+b,r),(h-b,r),(h,r-b)] if b else [(-h,r),(h,r)]
        self.lathe(c,axis,p,mat,n)
        d=V(axis).normalized();u=d.orthogonal().normalized();w=d.cross(u)
        for s in (-1,1):
            self.face([V(c)+s*h*d+(r-b)*(cos(t)*u+sin(t)*w) for t in ring(n)],mat,s*d)
    def plate(self,pts,delta,mat,edge=None):
        a=list(map(V,pts));b=[p+V(delta) for p in a]
        self.face(a,mat,-V(delta));self.face(b,mat,V(delta))
        normal=sum(((p-a[0]).cross(q-a[0]) for p,q in zip(a,a[1:]+a[:1])),V((0,0,0)))
        if normal.dot(V(delta))<0:a.reverse();b.reverse()
        self.grid([a,b],edge or mat,wrap=True,smooth=False)
    def box(self,c,size,mat,rot=None):
        a,b,z=[v/2 for v in size];q=rot if rot is not None else Matrix.Identity(3)
        self.plate([V(c)+q@V((x,y,-z)) for x,y in [(-a,-b),(a,-b),(a,b),(-a,b)]],q@V((0,0,2*z)),mat)
    def finish(self):
        mesh=bpy.data.meshes.new(self.name);mesh.from_pydata(self.verts,[],self.faces)
        for m in self.mat:mesh.materials.append(material(m))
        mesh.polygons.foreach_set('material_index',self.ms);mesh.polygons.foreach_set('use_smooth',self.sm)
        mesh.update();fixed=mesh.validate(verbose=False,clean_customdata=False)
        obj=bpy.data.objects.new(self.name,mesh);bpy.context.collection.objects.link(obj);obj.location=self.origin
        mesh.calc_loop_triangles();print(self.name,len(mesh.loop_triangles),'tris',len(mesh.vertices),'vertices', 'validation corrections',fixed,flush=True)
        return obj
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene;sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1.
    bpy.context.preferences.filepaths.save_version=0
    sc.world=bpy.data.worlds.new('Studio');sc.world.color=(.28,.28,.28)
def save(asset,out,modules):
    out.mkdir(exist_ok=True,parents=True)
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=bpy.context.scene.objects[0]
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active;sp.shading.color_type='MATERIAL';sp.shading.light='STUDIO';sp.shading.show_cavity=True;sp.overlay.show_overlays=False
                sp.region_3d.view_location=(0,0,.61 if asset=='R2' else 0);sp.region_3d.view_distance=6.3 if asset=='R2' else 14
                sp.region_3d.view_rotation=V((-4,7,-2.8)).to_track_quat('-Z','Y')
    # Remove workstation-specific paths from factory file-browser state and FBX metadata.
    for screen in bpy.data.screens:
        for area in screen.areas:
            for sp in area.spaces:
                if sp.type=='FILE_BROWSER' and sp.params:
                    sp.params.directory=b'/'*128
                    sp.params.directory=b'//'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(asset+'.blend')),compress=True,copy=True)
    bpy.ops.export_scene.fbx(filepath=str(out/(asset+'.fbx')),check_existing=False,use_selection=True,object_types={'MESH'},global_scale=1.,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,use_triangles=True,mesh_smooth_type='OFF',use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
    for f in modules+['common.py']:
        dest=out/'source'/f;dest.parent.mkdir(exist_ok=True)
        if dest.resolve()!=Path(__file__).with_name(f).resolve():shutil.copyfile(Path(__file__).with_name(f),dest)
