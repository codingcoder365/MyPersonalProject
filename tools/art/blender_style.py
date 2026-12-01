"""Shared original Liars Den art kit for headless Blender 5.x.

Model faces toward -Y. Build silhouettes between z=0 and z=2.95.
Objects returned by geometry helpers can be transformed normally; ink hulls
are children. setup() resets only the current (headless) Blender document.
"""
import bpy, bmesh, math, os, json, sys, traceback
from mathutils import Vector

ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
EXPRESSIONS=['angle','blink','worried','smug','shocked']
_eyes=[];_brows=[];_mouths=[]
INK=CREAM=WHITE=BLACK=None

def rgb(h):
    h=h.lstrip('#');v=tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
    return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in v)

def mat(name,color):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb(color),1)
    return m

def setup(character_id):
    global INK,CREAM,WHITE,BLACK,_eyes,_brows,_mouths
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    _eyes=[];_brows=[];_mouths=[]
    s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH'
    s.render.resolution_x=s.render.resolution_y=768;s.render.resolution_percentage=100
    s.render.film_transparent=True;s.render.image_settings.file_format='PNG'
    s.render.image_settings.color_mode='RGBA';s.render.image_settings.color_depth='8'
    s.view_settings.view_transform='Standard';s.view_settings.look='None'
    sh=s.display.shading;sh.light='FLAT';sh.color_type='MATERIAL'
    sh.show_shadows=True;sh.show_cavity=True;sh.cavity_type='BOTH'
    sh.curvature_ridge_factor=1.15;sh.curvature_valley_factor=1.05
    sh.show_object_outline=True;sh.object_outline_color=(.028,.019,.03)
    sh.show_backface_culling=True;sh.show_specular_highlight=False;s.display.render_aa='32'
    INK=mat('Ink warm charcoal','241e29');INK.use_backface_culling=True
    CREAM=mat('Cream ivory','fff0c9');WHITE=mat('Eye white','fff8e6');BLACK=mat('Eye ink','261d27')
    return s

def outline(obj,amount=.016):
    if obj.type!='MESH' or amount<=0:return None
    du=obj.copy();du.data=obj.data.copy();bpy.context.collection.objects.link(du)
    du.name=obj.name+' ink hull';bm=bmesh.new();bm.from_mesh(du.data)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.normal_update()
    for v in bm.verts:v.co+=v.normal*amount
    bmesh.ops.reverse_faces(bm,faces=bm.faces);bm.to_mesh(du.data);bm.free()
    du.data.materials.clear();du.data.materials.append(INK)
    du.parent=obj;du.location=(0,0,0);du.rotation_euler=(0,0,0);du.scale=(1,1,1)
    return du

def sphere(name,loc,scale,material,line=.016,segments=32):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=20,location=loc)
    o=bpy.context.object;o.name=name;o.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(material)
    for p in o.data.polygons:p.use_smooth=True
    outline(o,line);return o

def box(name,loc,scale,material,bevel=.06,line=.014):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=o.modifiers.new('Hand rounded corners','BEVEL');mod.width=bevel;mod.segments=3
    bpy.ops.object.modifier_apply(modifier=mod.name);o.data.materials.append(material)
    for p in o.data.polygons:p.use_smooth=True
    outline(o,line);return o

def curve(name,points,material,thickness=.018,angular=False,cyclic=False):
    d=bpy.data.curves.new(name,'CURVE');d.dimensions='3D';d.resolution_u=12
    d.bevel_depth=thickness;d.bevel_resolution=3;d.use_fill_caps=True;sp=d.splines.new('BEZIER')
    sp.bezier_points.add(len(points)-1);sp.use_cyclic_u=cyclic
    for p,co in zip(sp.bezier_points,points):p.co=co;p.handle_left_type=p.handle_right_type='VECTOR' if angular else 'AUTO'
    o=bpy.data.objects.new(name,d);bpy.context.collection.objects.link(o);d.materials.append(material);return o

def patch(name,verts,material):
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],[list(range(len(verts)))]);m.update()
    o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);m.materials.append(material)
    mod=o.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.02
    mod=o.modifiers.new('Soft fabric edge','BEVEL');mod.width=.012;mod.segments=2
    return o

def torus(name,loc,major,minor,material,rotation=(0,0,0),line=.008):
    bpy.ops.mesh.primitive_torus_add(major_radius=major,minor_radius=minor,major_segments=40,minor_segments=10,location=loc)
    o=bpy.context.object;o.name=name;o.data.materials.append(material)
    for p in o.data.polygons:p.use_smooth=True
    outline(o,line);o.rotation_euler=rotation;return o

def visible(o,show):
    o.hide_render=not show
    for child in o.children:visible(child,show)

def eye(name,loc,size=(.14,.07,.17),pupil_offset=(.02,-.07,0),pupil_scale=(.05,.024,.075)):
    x,y,z=loc;o=sphere(name+' eye',loc,size,WHITE,.012)
    pupil=sphere(name+' pupil',(x+pupil_offset[0],y+pupil_offset[1],z+pupil_offset[2]),pupil_scale,BLACK,0)
    glint=sphere(name+' glint',(pupil.location.x+.012,pupil.location.y-.022,pupil.location.z+.024),(.015,.009,.019),WHITE,0,16)
    blink=curve(name+' closed eyelid',[(x-size[0]*.75,y-size[1]-.01,z),(x,y-size[1]-.025,z-.035),(x+size[0]*.75,y-size[1]-.01,z+.005)],INK,.019)
    visible(blink,False)
    _eyes.append({'eye':o,'pupil':pupil,'glint':glint,'blink':blink,'base':[a.scale.copy() for a in [o,pupil,glint]]})
    return o

def brow(name,points,material=None,thickness=.03):
    o=curve(name,points,material or INK,thickness)
    center=sum((p.co for p in o.data.splines[0].bezier_points),Vector())/len(points)
    for p in o.data.splines[0].bezier_points:p.co-=center
    o.location=center;_brows.append((o,center.copy(),len(_brows)));return o

def mouth(name,normal_points,worried_points=None,smug_points=None,shocked_center=None):
    center=sum((Vector(p) for p in normal_points),Vector())/len(normal_points)
    x,y,z=center
    neutral=curve(name+' smile',normal_points,INK,.018)
    worried=curve(name+' worry',worried_points or [(x-.13,y,z-.04),(x,y-.025,z+.025),(x+.13,y,z-.04)],INK,.021)
    smug=curve(name+' smirk',smug_points or [(x-.13,y,z+.01),(x,y-.025,z-.02),(x+.17,y,z+.075)],INK,.024)
    sx,sy,sz=shocked_center or center
    shocked=sphere(name+' shocked mouth',(sx,sy-.01,sz-.035),(.085,.028,.12),INK,0)
    group={'angle':neutral,'worried':worried,'smug':smug,'shocked':shocked}
    for key,o in group.items():visible(o,key=='angle')
    _mouths.append(group);return neutral

def expression(kind):
    for record in _eyes:
        for k in ['eye','pupil','glint']:visible(record[k],kind!='blink')
        visible(record['blink'],kind=='blink')
        for k,base in zip(['eye','pupil','glint'],record['base']):record[k].scale=base
        if kind=='smug':
            record['eye'].scale.z*=.72;record['pupil'].scale.z*=.72;record['glint'].scale.z*=.72
        if kind=='shocked':
            record['eye'].scale.z*=1.13;record['pupil'].scale*=.73;record['glint'].scale*=.75
        if kind=='worried':record['eye'].scale.z*=1.07
    for o,loc,index in _brows:
        o.location=loc;o.rotation_euler=(0,0,0)
        sign=-1 if index%2==0 else 1
        if kind=='worried':o.location.z+=.045;o.rotation_euler.y=sign*.25
        if kind=='smug':o.location.z+=.025 if index%2 else -.03;o.rotation_euler.y=-sign*.12
        if kind=='shocked':o.location.z+=.13;o.rotation_euler.y=sign*.11
    for group in _mouths:
        active='angle' if kind=='blink' else kind
        for key,o in group.items():visible(o,key==active)

def render(character_id,expressions=None,on_expression=None,angles=None):
    s=bpy.context.scene;out=os.path.join(ROOT,'Assets','LiarsDen','Resources','Characters',character_id)
    source=os.path.join(ROOT,'ArtSource');os.makedirs(out,exist_ok=True);os.makedirs(source,exist_ok=True)
    data=bpy.data.cameras.new('Sprite camera');cam=bpy.data.objects.new('Sprite camera',data)
    bpy.context.collection.objects.link(cam);s.camera=cam;data.type='ORTHO';data.ortho_scale=3.25
    def angle(i):
        a=math.radians(i*45);cam.location=(6*math.sin(a),-6*math.cos(a),2.15)
        cam.rotation_euler=(Vector((0,0,1.48))-cam.location).to_track_quat('-Z','Y').to_euler()
    angle(0);expression('angle');bpy.ops.wm.save_as_mainfile(filepath=os.path.join(source,character_id+'.blend'))
    chosen=expressions or (['angle'] if '--preview' in sys.argv else EXPRESSIONS)
    directions=list(angles) if angles is not None else (list(range(1)) if '--preview' in sys.argv else list(range(8)))
    for kind in chosen:
        expression(kind)
        if on_expression:on_expression(kind)
        for i in directions:
            angle(i);s.render.filepath=os.path.join(out,kind+str(i)+'.png');bpy.ops.render.render(write_still=True)
            print('SPRITE_DONE '+character_id+'/'+kind+str(i),flush=True)
    expression('angle')
    if on_expression:on_expression('angle')
    angle(0);bpy.ops.wm.save_as_mainfile(filepath=os.path.join(source,character_id+'.blend'))
    manifest={'character':character_id,'source':'Original procedural Blender art for Liars Den',
        'size':[s.render.resolution_x,s.render.resolution_y],'transparent':True,'renderer':'Blender Workbench flat material, cavity, ink hull',
        'front':'model -Y','azimuth_degrees':[i*45 for i in range(8)],'positive_azimuth':'toward model +X',
        'expressions':chosen,'orthographic_height':3.25,'camera_target':[0,0,1.48],
        'pivot':'bottom center','files':'<expression>0.png ... <expression>7.png'}
    with open(os.path.join(out,'manifest.json'),'w',encoding='utf8') as f:json.dump(manifest,f,indent=2)
    print('CHARACTER_COMPLETE '+character_id,flush=True)
