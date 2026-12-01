"""Build an original casino rat and bake 8-direction transparent sprites.
Run with Blender --background --factory-startup --python this_file.py.
All geometry, materials and facial expressions are generated from this source.
"""
import bpy, math, os, sys, json, bmesh
from mathutils import Vector
import traceback
LOG = os.path.join(os.environ.get('TEMP', '.'), 'liarsden_lucky_lou_render.log')
sys.stdout = open(LOG, 'w', encoding='utf-8', buffering=1)
sys.stderr = sys.stdout
sys.excepthook = lambda et, ev, tb: traceback.print_exception(et, ev, tb)
print('START_BUILD '+bpy.app.version_string, flush=True)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'LiarsDen', 'Resources', 'Characters', 'LuckyLou')
SOURCE = os.path.join(ROOT, 'ArtSource')
os.makedirs(OUT, exist_ok=True)
os.makedirs(SOURCE, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
shading=scene.display.shading
shading.light='FLAT';shading.color_type='MATERIAL'
shading.show_shadows=True;shading.show_cavity=True;shading.cavity_type='BOTH'
shading.curvature_ridge_factor=1.15;shading.curvature_valley_factor=1.05
shading.show_object_outline=True;shading.object_outline_color=(.028,.019,.03)
shading.show_backface_culling=True;shading.show_specular_highlight=False
scene.display.render_aa='32'
scene.render.resolution_x = scene.render.resolution_y = 768
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.film_transparent = True
scene.render.image_settings.color_depth = '8'
scene.render.use_file_extension = True
scene.world.color = (.2,.2,.2)
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'Medium High Contrast' if 'Medium High Contrast' in [e.identifier for e in scene.view_settings.bl_rna.properties['look'].enum_items] else 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1

def rgb(h):
    v=tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
    return tuple((x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in v)

def material(name, color, toon=True):
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=(*rgb(color),1)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes; nodes.clear(); links=mat.node_tree.links
    out=nodes.new('ShaderNodeOutputMaterial')
    emit=nodes.new('ShaderNodeEmission')
    emit.inputs['Strength'].default_value=1
    if toon:
        diffuse=nodes.new('ShaderNodeBsdfDiffuse'); diffuse.inputs['Color'].default_value=(.8,.8,.8,1)
        shader=nodes.new('ShaderNodeShaderToRGB'); ramp=nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.interpolation='CONSTANT'
        base=rgb(color)
        ramp.color_ramp.elements[0].position=.1
        ramp.color_ramp.elements[0].color=(*(v*.47 for v in base),1)
        ramp.color_ramp.elements[1].position=.48
        ramp.color_ramp.elements[1].color=(*base,1)
        hi=ramp.color_ramp.elements.new(.82); hi.color=(*(min(1,v*1.13+.008) for v in base),1)
        links.new(diffuse.outputs[0],shader.inputs[0]); links.new(shader.outputs[0],ramp.inputs[0]); links.new(ramp.outputs[0],emit.inputs[0])
    else: emit.inputs['Color'].default_value=(*rgb(color),1)
    links.new(emit.outputs[0],out.inputs[0])
    return mat

ink=material('INK · warm charcoal','241e29',False); ink.use_backface_culling=True
fur=material('FUR · dusty lavender','aaa0ad')
furLight=material('MUZZLE · warm pearl','d7c6bc')
pink=material('EARS · antique rose','d28291')
coat=material('JACKET · petrol green','285951')
coatLight=material('LAPEL · worn teal','3c776a')
cream=material('SHIRT · buttercream','fff0c9')
red=material('TIE · raspberry','b33a57')
gold=material('BRASS · honey','dfa74b')
eyeWhite=material('EYE · ivory','fff8e6',False)
eyeBlack=material('PUPIL · ink','261d27',False)
eyeShine=material('EYE GLINT','ffffff',False)
noseMat=material('NOSE · plum','5b314e')
hat=material('HAT · cinnamon felt','9e6d45')
whiskerMat=material('WHISKERS · charcoal','302530',False)
toothpickMat=material('TOOTHPICK','e2bd7b')

def outline(obj, amount=.018):
    if obj.type!='MESH':return None
    dup=obj.copy();dup.data=obj.data.copy();bpy.context.collection.objects.link(dup)
    dup.name=obj.name+' / ink outline'
    bm=bmesh.new();bm.from_mesh(dup.data)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    for v in bm.verts:v.co+=v.normal*amount
    bmesh.ops.reverse_faces(bm,faces=bm.faces)
    bm.to_mesh(dup.data);bm.free()
    dup.data.materials.clear();dup.data.materials.append(ink)
    return dup

def sphere(name, location, scale, mat, line=.015, segments=40):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=24,location=location)
    obj=bpy.context.object;obj.name=name;obj.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:p.use_smooth=True
    hull=outline(obj,line) if line else None
    return obj,hull

def box(name,location,scale,mat,bevel=.07,line=.014):
    bpy.ops.mesh.primitive_cube_add(size=1,location=location)
    obj=bpy.context.object;obj.name=name;obj.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=obj.modifiers.new('Soft hand-shaped edges','BEVEL');mod.width=bevel;mod.segments=3
    bpy.context.view_layer.objects.active=obj;bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:p.use_smooth=True
    obj.data.materials.append(mat)
    hull=outline(obj,line) if line else None
    return obj,hull

def curve(name,points,mat,thickness=.018):
    data=bpy.data.curves.new(name,'CURVE');data.dimensions='3D';data.resolution_u=16
    data.bevel_depth=thickness;data.bevel_resolution=3
    sp=data.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
    for p,co in zip(sp.bezier_points,points):p.co=co;p.handle_left_type=p.handle_right_type='VECTOR' if 'lapel ink seam' in name else 'AUTO'
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj);data.materials.append(mat)
    return obj

def patch(name,verts,mat):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],[list(range(len(verts)))]);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);obj.data.materials.append(mat)
    mod=obj.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.025
    mod=obj.modifiers.new('Rounded fabric corners','BEVEL');mod.width=.018;mod.segments=3
    return obj

def tilt(pair,rotation):
    for o in pair:
        if o:o.rotation_euler=rotation

# A bottom-heavy, slightly lopsided jacket is a recognizable silhouette at table scale.
sphere('Oversized jacket torso',(0,.08,.68),(.66,.34,.69),coat,.024)
leftArm=sphere('Left bent sleeve',(-.59,-.04,.59),(.2,.25,.52),coat,.02)
rightArm=sphere('Right bent sleeve',(.59,-.015,.66),(.22,.25,.46),coat,.02)
tilt(leftArm,(0,-.12,-.11));tilt(rightArm,(0,.14,.12))
patch('Shirt front',[(-.23,-.31,1.29),(.23,-.31,1.29),(0,-.40,.76)],cream)
patch('Left broad lapel',[(-.41,-.27,1.23),(-.18,-.4,1.26),(.01,-.402,.7),(-.37,-.34,.96),(-.25,-.36,1.07)],coatLight)
patch('Right broad lapel',[(.39,-.28,1.23),(.18,-.4,1.26),(.01,-.412,.71),(.36,-.34,.97),(.23,-.37,1.08)],coatLight)
curve('Left lapel ink seam',[(-.18,-.425,1.26),(-.02,-.43,.74),(-.36,-.37,.96)],ink,.014)
curve('Right lapel ink seam',[(.18,-.425,1.26),(.015,-.44,.74),(.35,-.37,.97)],ink,.014)
tie=box('Loose tie knot',(.015,-.36,1.18),(.15,.12,.14),red,.035)
tilt(tie,(0,.12,.12))
patch('Loose crooked necktie',[(-.05,-.36,1.14),(.075,-.36,1.15),(.14,-.37,.69),(.055,-.4,.59),(-.035,-.37,.7)],red)
curve('Tie stripe',[(-.025,-.405,.91),(.095,-.405,.94)],gold,.022)
for z in [.49,.28]:sphere('Brass jacket button',(0,-.274,z),(.046,.028,.046),gold,.007)
for x in [-.44,.44]:
    sphere('Cream cuff',(x,-.25,.3),(.16,.1,.1),cream,.01)
    sphere('Resting paw',(x,-.34,.235),(.18,.12,.12),furLight,.014)
    for d in [-.055,.015,.085]:curve('Paw knuckle crease',[(x+d,-.44,.22),(x+d+.005,-.456,.26)],ink,.008)
patch('Pocket welt',[(.31,-.289,.71),(.53,-.243,.74),(.51,-.275,.66),(.32,-.316,.64)],coatLight)
patch('Pocket silk',[ (.35,-.297,.74),(.36,-.304,.9),(.42,-.304,.82),(.5,-.274,.92),(.49,-.29,.75)],red)
pin=box('Lucky dice lapel pin',(-.32,-.39,1.0),(.105,.055,.105),gold,.018,.007)
for x,z in [(-.345,.975),(-.295,1.025)]:sphere('Dice pin pip',(x,-.427,z),(.011,.008,.011),ink,0,16)
# Subtle decorative jacket seams, not dense stripes that would alias.
for x in [-.48,-.32,.32,.48]:curve('Jacket tailoring seam',[(x,-.24,.23),(x*.99,-.31,.55),(x*.9,-.27,.83)],coatLight,.008)
curve('Rat tail',[(.34,.25,.15),(.79,.23,.15),(.96,.18,.46),(.88,.11,.73),(.75,.08,.7)],pink,.045)

# Large asymmetrical ears and a pear-shaped head, distinct from generic circular emoji faces.
earL=sphere('Oversized left ear',(-.46,.045,2.38),(.365,.115,.40),fur,.021)
earR=sphere('Bent right ear',(.46,.08,2.35),(.32,.12,.36),fur,.021)
tilt(earL,(.05,-.12,-.18));tilt(earR,(.12,.17,.2))
innerL=sphere('Left rose ear',(-.46,-.07,2.39),(.27,.04,.30),pink,.009)
innerR=sphere('Right rose ear',(.46,-.035,2.36),(.23,.04,.26),pink,.009)
tilt(innerL,(.05,-.12,-.18));tilt(innerR,(.12,.17,.2))
curve('Left ear fold',[(-.58,-.12,2.49),(-.5,-.13,2.34),(-.38,-.12,2.37)],fur,.022)
curve('Right ear fold',[(.38,-.09,2.47),(.44,-.1,2.34),(.54,-.08,2.39)],fur,.019)
sphere('Neck',(0,.02,1.36),(.22,.22,.27),fur,.018)
sphere('Pear shaped rat head',(0,-.025,1.95),(.46,.335,.56),fur,.023)
sphere('Left cheek',(-.29,-.18,1.77),(.24,.20,.25),fur,.014)
sphere('Right cheek',(.29,-.17,1.78),(.23,.19,.24),fur,.014)
# Little swept locks break the head outline and add a handmade shape.
for loc,sc,rot in [((-.31,.01,2.37),(.13,.13,.25),(0,-.5,.2)),((.2,.06,2.42),(.14,.12,.23),(0,.5,-.1))]:
    pair=sphere('Swept fur tuft',loc,sc,fur,.014);tilt(pair,rot)

eyes=[];blinks=[];brows=[]
for sign in [-1,1]:
    x=sign*.205;z=2.10+(.025 if sign==1 else 0)
    pair=sphere(('Left' if sign<0 else 'Right')+' ivory eye',(x,-.315,z),(.155,.085,.164 if sign<0 else .142),eyeWhite,.013)
    eyes.extend(o for o in pair if o)
    pupil=sphere('Looking sideways pupil',(x+.027,-.395,z-.012),(.057,.027,.081),eyeBlack,0)
    eyes.append(pupil[0]);eyes.append(sphere('Tiny eye glint',(x+.044,-.42,z+.02),(.018,.009,.022),eyeShine,0,20)[0])
    blink=curve('Blink crease',[(x-.11,-.405,z),(x,-.415,z-.035),(x+.11,-.405,z+.003)],ink,.019)
    blink.hide_render=True;blinks.append(blink)
    brow=curve(('Left' if sign<0 else 'Right')+' crooked eyebrow',[(x-.14,-.34,z+.18),(x-.01,-.382,z+.19),(x+.12,-.34,z+.14 if sign<0 else z+.23)],ink,.032)
    center=Vector((x,-.35,z+.19))
    for p in brow.data.splines[0].bezier_points:p.co-=center
    brow.location=center
    brows.append(brow)

sphere('Long muzzle',(0,-.39,1.78),(.275,.335,.19),furLight,.018)
sphere('Plum nose',(.025,-.707,1.84),(.115,.10,.082),noseMat,.011)
sphere('Nose shine',(-.004,-.783,1.873),(.034,.012,.015),pink,0)
mouth=curve('Crooked knowing grin',[(-.2,-.565,1.69),(-.09,-.672,1.65),(.07,-.677,1.65),(.19,-.563,1.72)],ink,.019)
for x in [-.045,.04]:box('Buck tooth',(x,-.595,1.58),(.078,.085,.15),cream,.023,.006)
for sign in [-1,1]:
    for k in range(3):
        curve('Whisker',[(sign*.19,-.55,1.79-k*.043),(sign*.38,-.53,1.84-k*.073),(sign*(.65-k*.03),-.45,1.87-k*.102)],whiskerMat,.009)
    for k in range(3):sphere('Whisker freckle',(sign*(.17+k*.023),-.586,1.81-(k%2)*.04),(.012,.008,.012),ink,0,12)
curve('Toothpick',[(.12,-.661,1.65),(.37,-.77,1.71),(.59,-.83,1.76)],toothpickMat,.012)

# A small rakish hat with a red ribbon, kept between the ears.
hatBrim=sphere('Crushed fedora brim',(.025,.07,2.62),(.48,.34,.06),hat,.018)
hatCrown=box('Crushed fedora crown',(.035,.09,2.76),(.59,.46,.29),hat,.13,.018)
hatBand=box('Fedora ribbon',(.035,.09,2.68),(.604,.472,.09),red,.09,.008)
for pair in [hatBrim,hatCrown,hatBand]:tilt(pair,(.08,.10,-.09))
curve('Hat crease',[(-.14,-.06,2.91),(.03,-.08,2.89),(.22,-.04,2.88)],hat,.018)

# Optional EEVEE studio lights are preserved in the editable source scene.
# Production sprites use fast, flat Workbench materials with cavity and ink hulls.
def area(name,loc,power,size):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj);obj.location=loc
    obj.rotation_euler=(Vector((0,0,1.4))-obj.location).to_track_quat('-Z','Y').to_euler();return obj
key=area('Softbox key',(-3,-4,6),500,4)
fill=area('Softbox fill',(3,-1,3),180,4)
area('Rim light',(0,3,5),350,3)
camData=bpy.data.cameras.new('Sprite orthographic camera');cam=bpy.data.objects.new('Sprite orthographic camera',camData)
bpy.context.collection.objects.link(cam);scene.camera=cam
camData.type='ORTHO';camData.ortho_scale=3.25;camData.lens=50
target=Vector((0,0,1.48))
def camera_angle(index):
    a=math.radians(index*45)
    cam.location=(6*math.sin(a),-6*math.cos(a),2.15)
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()

baseEyeScales=[o.scale.copy() for o in eyes]
baseBrowLocations=[o.location.copy() for o in brows]
def expression(kind):
    for obj in eyes:obj.hide_render=kind=='blink'
    for obj in blinks:obj.hide_render=kind!='blink'
    for i,brow in enumerate(brows):
        brow.rotation_euler.y = (-.18 if i==0 else .18) if kind=='worried' else 0
        brow.location=baseBrowLocations[i]+Vector((0,0,.045 if kind=='worried' else 0))
        if kind=='smug':
            brow.rotation_euler.y=.12 if i==0 else -.12
            brow.location.z+=-.025 if i==0 else .04
        if kind=='shocked':brow.location.z+=.12
    for obj,sc in zip(eyes,baseEyeScales):
        obj.scale=sc
        if kind=='worried':obj.scale.z*=1.09
        if kind=='smug':obj.scale.z*=.72
        if kind=='shocked':
            if 'pupil' in obj.name or 'glint' in obj.name:obj.scale*=.75
            else:obj.scale.z*=1.14
    mouth.hide_render=kind in ['worried','smug','shocked']
    worriedMouth.hide_render=kind!='worried'
    smugMouth.hide_render=kind!='smug'
    shockedMouth.hide_render=kind!='shocked'

worriedMouth=curve('Worried mouth',[(-.17,-.59,1.64),(-.05,-.682,1.685),(.075,-.678,1.67),(.17,-.59,1.63)],ink,.02)
worriedMouth.hide_render=True
smugMouth=curve('Smug mouth',[(-.18,-.58,1.68),(-.02,-.69,1.64),(.12,-.66,1.69),(.20,-.57,1.76)],ink,.023)
smugMouth.hide_render=True
shockedMouth=sphere('Shocked mouth',(.015,-.675,1.65),(.085,.025,.105),ink,0)[0]
shockedMouth.hide_render=True
camera_angle(0)
expression('neutral')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE,'LuckyLou.blend'))
onlyPreview='--preview' in sys.argv
for kind in (['neutral'] if onlyPreview else (['smug','shocked'] if '--extra' in sys.argv else ['neutral','blink','worried','smug','shocked'])):
    expression(kind)
    for index in (range(1) if onlyPreview else range(8)):
        camera_angle(index)
        name=('angle' if kind=='neutral' else kind)+str(index)+'.png'
        scene.render.filepath=os.path.join(OUT,name)
        bpy.ops.render.render(write_still=True)
        print('SPRITE_DONE '+name,flush=True)
expression('neutral');camera_angle(0)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE,'LuckyLou.blend'))
manifest={'character':'Lucky Lou','source':'Original procedural Blender artwork created for LiarsDen with Codex',
 'size':[768,768],'transparent':True,'renderer':'Blender Workbench: flat material colors, cavity, ink hulls',
 'front':'model -Y','azimuth_degrees':[i*45 for i in range(8)],
 'camera_rotation':'angle0 faces front; angle1 camera on model +X/-Y; positive azimuth orbits toward model +X',
 'expressions':['angle','blink','worried','smug','shocked'],'orthographic_height':3.25,'model_bottom':0.0,
 'framing':'Fixed camera target z=1.48; full silhouette stays within common frame; bottom center sprite pivot recommended',
 'files':'<expression>0.png ... <expression>7.png'}
with open(os.path.join(OUT,'manifest.json'),'w',encoding='utf-8') as f:json.dump(manifest,f,indent=2)
print('LUCKY_LOU_COMPLETE',flush=True)
