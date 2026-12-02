"""Connected Ruby torso sculpt. Imported only by the staged Blender proof builder."""
import bpy, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

def build(S,material):
    for o in list(bpy.context.scene.objects):
        if any(key in o.name for key in ['Ruby fitted satin gown and sculpted upper bust','Ruby sweetheart satin edge','Ruby shaped princess seam']):
            bpy.data.objects.remove(o,do_unlink=True)
    skin=material('Ruby smoke velvet fur');satin=material('Ruby burgundy satin');trim=material('Ruby satin fold');S.INK=material('Ink warm charcoal')
    profile=[(.04,.42,.27),(.16,.45,.28),(.36,.45,.28),(.60,.36,.25),(.81,.285,.22),
             (.97,.34,.23),(1.10,.415,.24),(1.22,.445,.23),(1.32,.40,.21),
             (1.40,.31,.185),(1.49,.195,.17),(1.55,.175,.165)]
    def radius(z):
        i=next((i for i in range(len(profile)-1) if profile[i][0]<=z<=profile[i+1][0]),len(profile)-2)
        if z<profile[0][0]:i=0
        low,high=profile[i],profile[i+1]
        t=max(0,min(1,(z-low[0])/(high[0]-low[0])))
        before=profile[max(0,i-1)];after=profile[min(len(profile)-1,i+2)];span=high[0]-low[0]
        result=[]
        for d in [1,2]:
            m0=(high[d]-before[d])/(high[0]-before[0]);m1=(after[d]-low[d])/(after[0]-low[0])
            result.append((2*t**3-3*t*t+1)*low[d]+(t**3-2*t*t+t)*span*m0+(-2*t**3+3*t*t)*high[d]+(t**3-t*t)*span*m1)
        return tuple(result)
    vertices=[];faces=[];n=80;levels=90
    for row in range(levels):
        z=.04+(1.55-.04)*row/(levels-1);rx,ry=radius(z)
        vertices += [(rx*math.cos(math.tau*j/n),.04+ry*math.sin(math.tau*j/n),z) for j in range(n)]
    for row in range(levels-1):
        for j in range(n):
            a=row*n+j;b=row*n+(j+1)%n;faces.append((a,b,b+n,a+n))
    faces += [tuple(reversed(range(n))),tuple((levels-1)*n+j for j in range(n))]
    mesh=bpy.data.meshes.new('Ruby torso volume foundation');mesh.from_pydata(vertices,[],faces);mesh.update()
    body=bpy.data.objects.new('Ruby fitted satin gown and sculpted upper bust',mesh);bpy.context.collection.objects.link(body)
    volumes=[body]
    for side in [-1,1]:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=32,location=(side*.205,-.19,1.18))
        dome=bpy.context.object;dome.name='Temporary upper-bust sculpt volume';dome.scale=(.275,.32,.26)
        bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);volumes.append(dome)
    bpy.ops.object.select_all(action='DESELECT')
    for o in volumes:o.select_set(True)
    bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
    remesh=body.modifiers.new('Unify the sculpt into one closed continuous body','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.014
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    smooth=body.modifiers.new('Soften only the anatomical junctions','SMOOTH');smooth.factor=.85;smooth.iterations=5
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    sub=body.modifiers.new('Rounded continuous surface','SUBSURF');sub.levels=sub.render_levels=1;bpy.ops.object.modifier_apply(modifier=sub.name)
    # Project away voxel stair-stepping onto a smooth implicit union. This keeps
    # the approved volume while restoring a clean satin surface and rounded hem.
    def smooth_min(a,b,k):
        h=max(0,min(1,.5+.5*(b-a)/k));return b+(a-b)*h-k*h*(1-h)
    def field(p):
        rx,ry=radius(p.z)
        side=(math.sqrt((p.x/rx)**2+((p.y-.04)/ry)**2)-1)*min(rx,ry)
        distance=-smooth_min(-side,-(.04-p.z),.095)
        distance=-smooth_min(-distance,-(p.z-1.55),.025)
        for cx in [-.205,.205]:
            ellipsoid=(math.sqrt(((p.x-cx)/.275)**2+((p.y+.19)/.32)**2+((p.z-1.18)/.26)**2)-1)*.26
            distance=smooth_min(distance,ellipsoid,.040)
        return distance
    eps=.0015
    for vertex in body.data.vertices:
        p=vertex.co.copy()
        for _ in range(3):
            value=field(p)
            if abs(value)<.00005:break
            gradient=Vector([(field(p+Vector(axis)*eps)-field(p-Vector(axis)*eps))/(2*eps) for axis in [(1,0,0),(0,1,0),(0,0,1)]])
            if gradient.length_squared<.001:break
            step=gradient*(value/gradient.length_squared)
            if step.length>.025:step=step.normalized()*.025
            p-=step
        vertex.co=p
    body.data.update()
    for face in body.data.polygons:face.use_smooth=True
    # Cut the cloth/skin material boundary through the actual unified surface. The
    # dress is not a second shell, and its neckline cannot become a projecting shelf.
    def boundary(v):
        front=max(0,min(1,(.04-v.y)/.23));front=front*front*(3-2*front)
        edge=1.105+.285*(1-math.exp(-(v.x/.215)**2))
        return v.z-(1.36+(edge-1.36)*front)
    old=body.data;old.calc_loop_triangles();verts=[];polys=[];slots=[];lookup={};segments=[]
    def key(v):return tuple(round(c,6) for c in v)
    def index(v):
        k=key(v)
        if k not in lookup:lookup[k]=len(verts);verts.append(tuple(v))
        return lookup[k]
    def clip(points,values,positive):
        result=[]
        for i,p in enumerate(points):
            q=points[(i+1)%len(points)];a=values[i];b=values[(i+1)%len(values)]
            inside=a>=0 if positive else a<=0;next_inside=b>=0 if positive else b<=0
            if inside:result.append(p)
            if inside!=next_inside:result.append(p.lerp(q,a/(a-b)))
        return result
    for tri in old.loop_triangles:
        points=[old.vertices[i].co.copy() for i in tri.vertices];values=[boundary(v) for v in points]
        cuts=[]
        for i in range(3):
            a,b=values[i],values[(i+1)%3]
            if (a<0<b) or (b<0<a):cuts.append(points[i].lerp(points[(i+1)%3],a/(a-b)))
        if len(cuts)==2:segments.append(cuts)
        for slot in [0,1]:
            result=clip(points,values,slot==1)
            if len(result)<3:continue
            ids=[index(v) for v in result]
            for j in range(1,len(ids)-1):polys.append((ids[0],ids[j],ids[j+1]));slots.append(slot)
    mesh=bpy.data.meshes.new('Ruby final continuous body with exact fitted neckline');mesh.from_pydata(verts,[],polys)
    mesh.materials.append(satin);mesh.materials.append(skin);mesh.update();body.data=mesh
    for face,slot in zip(mesh.polygons,slots):face.material_index=slot;face.use_smooth=True
    bpy.data.meshes.remove(old)
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[list(f.vertices) for f in mesh.polygons],all_triangles=True)
    light=Vector((-.42,-.56,.72)).normalized()
    samples=[Vector((s*.72,-.40,.55)).normalized() for s in [-1,1]]
    base=skin.diffuse_color[:3];start=len(mesh.materials)
    for i in range(64):
        shade=skin.copy();shade.name='Ruby v4 actual curved-surface tone '+str(i);factor=.65+.53*i/63
        shade.diffuse_color=tuple(min(1,c*factor) for c in base)+(1,);mesh.materials.append(shade)
    for face in mesh.polygons:
        if face.material_index!=1:continue
        origin=face.center+face.normal*.003
        occlusion=sum(tree.ray_cast(origin,v,.45)[0] is not None for v in samples)/len(samples)
        value=.80+.34*max(0,face.normal.dot(light))-.13*occlusion
        face.material_index=start+max(0,min(63,round((value-.65)/.53*63)))
    S.outline(body,.011)
    # The unified torso is star-shaped around its vertical axis. Sort the exact
    # intersection vertices around that axis, avoiding broken graph-chain closures.
    points={}
    for a,b in segments:
        points[key(a)]=a;points[key(b)]=b
    path=sorted(points.values(),key=lambda p:math.atan2(p.y-.04,p.x))
    reduced=[path[0]]
    for p in path[1:]:
        if (p-reduced[-1]).length>.006:reduced.append(p)
    curve=bpy.data.curves.new('Continuous exact sweetheart piping','CURVE');curve.dimensions='3D';curve.bevel_depth=.0065;curve.bevel_resolution=3
    spline=curve.splines.new('POLY');spline.points.add(len(reduced)-1);spline.use_cyclic_u=True
    for point,p in zip(spline.points,reduced):point.co=(p.x,p.y-.001,p.z,1)
    curve.materials.append(trim);piping=bpy.data.objects.new('Ruby sweetheart satin edge',curve);bpy.context.collection.objects.link(piping)
    for side in [-1,1]:
        coords=[(side*.19,.86),(side*.22,.98),(side*.28,1.08),(side*.35,1.20)]
        seam=[]
        for x,z in coords:
            hit=tree.ray_cast(Vector((x,-2,z)),Vector((0,1,0)),4)[0]
            if hit:seam.append((hit.x,hit.y-.005,hit.z))
        S.curve('Ruby shaped princess seam',seam,trim,.0065)
    body['Adult design']='Original fully clothed adult lounge singer, twenties; head, waist and lower gown proportions retained'
    body['Construction']='Unified torso with two rounded local forms; smooth closed mesh; top of fullness below collar; flush shared cloth boundary'
    bpy.ops.object.select_all(action='DESELECT')
    print('BODY_VOLUME_READY vertices='+str(len(mesh.vertices))+' faces='+str(len(mesh.polygons)),flush=True)
