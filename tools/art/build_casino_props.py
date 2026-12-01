"""Original modular casino props for Liars Den. Blender 5.x, no external assets.
Exports one FBX with five named modular roots at origin; saves an editable
Blender contact layout and one PNG preview. All dimensions are metres.
"""
import bpy, math, os, sys, json, traceback
from mathutils import Vector
sys.path.insert(0,os.path.dirname(__file__))
from export_casino_props import export_module_meshes
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
OUT=os.path.join(ROOT,'Assets','LiarsDen','Resources','Environment')
SOURCE=os.path.join(ROOT,'ArtSource')
WORK=os.environ.get('LIARSDEN_ART_WORK',r'C:\Users\ghosh\Documents\Codex\2026-11-30\c\work\blender-lou')
os.makedirs(OUT,exist_ok=True);os.makedirs(SOURCE,exist_ok=True);os.makedirs(WORK,exist_ok=True)
sys.stdout=open(os.path.join(WORK,'casino_props_render.log'),'w',encoding='utf8',buffering=1);sys.stderr=sys.stdout
sys.excepthook=lambda et,ev,tb:traceback.print_exception(et,ev,tb)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1.0
sh=scene.display.shading;sh.light='FLAT';sh.color_type='MATERIAL';sh.show_shadows=True
sh.show_cavity=True;sh.cavity_type='BOTH';sh.curvature_ridge_factor=1.1;sh.curvature_valley_factor=1.05
sh.show_object_outline=True;sh.object_outline_color=(.035,.023,.03);sh.show_specular_highlight=False
scene.display.render_aa='32';scene.view_settings.view_transform='Standard';scene.view_settings.look='None'

PALETTE={
 'Wood':'593936','WoodLight':'875347','WoodDark':'35272E','Brass':'D6AA60',
 'BrassDark':'9D753E','Cream':'F2DFB9','Ink':'242530','Jade':'39796E',
 'JadeLight':'71A492','BottleAmber':'B78148','BottlePlum':'8B536F',
 'BottleBlue':'527D91','Mirror':'6D8790','Ruby':'B94A61','GlowAmber':'FFD48B',
 'WoodFaded':'7F6B58','WoodTan':'A38A67','Rust':'915941'}
MATS={}
def rgb(h):
    v=tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
    return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in v)
for name,h in PALETTE.items():
    m=bpy.data.materials.new('CP_'+name+'_'+h);m.diffuse_color=(*rgb(h),1);m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*rgb(h),1)
    bs.inputs['Roughness'].default_value=.86
    if name in ['Brass','BrassDark']:bs.inputs['Metallic'].default_value=.25
    if name=='GlowAmber':bs.inputs['Emission Color'].default_value=(*rgb(h),1);bs.inputs['Emission Strength'].default_value=.8
    MATS[name]=m

def empty(name):
    o=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(o);return o
kit=empty('CasinoProps');group=None;groups={}
def begin(name):
    global group
    group=empty(name);group.parent=kit;groups[name]=group;return group
def finish(o,name,material):
    o.name=name;o.parent=group;o.data.materials.append(MATS[material]);return o
def cube(name,loc,size,material,bevel=.015):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Soft bevel','BEVEL');mod.width=bevel;mod.segments=2
        bpy.ops.object.modifier_apply(modifier=mod.name)
        mod=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
        try:bpy.ops.object.modifier_apply(modifier=mod.name)
        except:pass
    return finish(o,name,material)
def sphere(name,loc,scale,material):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=12,location=loc);o=bpy.context.object;o.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for p in o.data.polygons:p.use_smooth=True
    return finish(o,name,material)
def cyl(name,loc,radius,depth,material,rotation=(0,0,0),vertices=20):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc)
    o=bpy.context.object;o.rotation_euler=rotation
    mod=o.modifiers.new('Small rim bevel','BEVEL');mod.width=min(.008,depth*.2);mod.segments=2
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(o,name,material)
def line(name,pts,material,width=.012):
    d=bpy.data.curves.new(name,'CURVE');d.dimensions='3D';d.resolution_u=4;d.bevel_depth=width;d.bevel_resolution=1;d.use_fill_caps=True
    sp=d.splines.new('BEZIER');sp.bezier_points.add(len(pts)-1)
    for p,co in zip(sp.bezier_points,pts):p.co=co;p.handle_left_type=p.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,d);bpy.context.collection.objects.link(o);o.parent=group;d.materials.append(MATS[material])
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');return bpy.context.object
def lathe(name,loc,profile,material,segments=24):
    verts=[]
    for z,r in profile:
        for i in range(segments):a=i*2*math.pi/segments;verts.append((r*math.cos(a),r*math.sin(a),z))
    faces=[]
    for ring in range(len(profile)-1):
        for i in range(segments):j=(i+1)%segments;faces.append((ring*segments+i,ring*segments+j,(ring+1)*segments+j,(ring+1)*segments+i))
    faces.append(tuple(reversed(range(segments))));faces.append(tuple((len(profile)-1)*segments+i for i in range(segments)))
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);o.location=loc
    for p in m.polygons:p.use_smooth=len(p.vertices)==4
    return finish(o,name,material)
def extrusion(name,points,front,back,material):
    n=len(points);verts=[(x,y,z) for y in [front,back] for x,z in points]
    faces=[tuple(reversed(range(n))),tuple(range(n,n*2))]
    for i in range(n):j=(i+1)%n;faces.append((i,j,n+j,n+i))
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o)
    return finish(o,name,material)
def text(name,body,loc,size,material):
    d=bpy.data.curves.new(name,'FONT');d.body=body;d.align_x='CENTER';d.align_y='CENTER';d.size=size;d.extrude=.0015;d.bevel_depth=.0005
    d.resolution_u=2;d.bevel_resolution=0
    o=bpy.data.objects.new(name,d);bpy.context.collection.objects.link(o);o.location=loc;o.rotation_euler=(math.pi/2,0,0);o.parent=group;d.materials.append(MATS[material])
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');return bpy.context.object

begin('BackBarCabinet')
cube('Cabinet back',(0,.19,1.10),(2.00,.08,2.08),'WoodDark')
cube('Bottom plinth',(0,-.01,.08),(2.08,.44,.16),'Wood')
cube('Lower cupboard',(0,.01,.36),(1.94,.39,.50),'Wood')
for sign in [-1,1]:
    door=cube('Warped lower door',(sign*.47,-.201,.37),(.88,.028,.40),'WoodLight',.012)
    door.rotation_euler.y=.055 if sign>0 else -.018
    inset=cube('Door inset',(sign*.47,-.22,.37),(.75,.014,.28),'Wood',.006);inset.rotation_euler.y=door.rotation_euler.y
    sphere('Brass door pull',(sign*.14,-.246,.39),(.025,.018,.026),'Brass')
    cube('Tall pilaster',(sign*.94,-.06,1.35),(.13,.34,1.50),'WoodLight')
    cube('Pilaster gold strip',(sign*.94,-.242,1.34),(.026,.018,1.28),'Brass',.004)
    cube('Capital',(sign*.94,-.06,2.04),(.21,.39,.12),'Wood')
cube('Blue grey mirror',(0,.132,1.38),(1.72,.018,1.31),'Mirror',.008)
for x in [-.43,.43]:cube('Mirror divider',(x,.111,1.38),(.018,.018,1.30),'BrassDark',.003)
line('Mirror Deco diamond',[(-.25,.102,1.78),(0,.102,1.96),(.25,.102,1.78),(0,.102,1.60),(-.25,.102,1.78)],'BrassDark',.008)
for z in [.66,1.23,1.76]:
    cube('Deep display shelf',(0,-.025,z),(1.81,.39,.055),'WoodLight',.01)
    cube('Shelf brass lip',(0,-.229,z-.01),(1.81,.022,.035),'Brass',.003)
cube('Crown cornice',(0,-.01,2.12),(2.10,.43,.10),'Wood',.015)
cube('Crown gold edge',(0,-.233,2.105),(2.04,.018,.022),'Brass',.003)
for x,z,length in [(-.71,.29,.22),(-.36,.48,.17),(.36,.23,.31),(.65,.38,.18),(-.94,1.11,.22),(.94,1.77,.17)]:
    scratch=cube('Scuffed bare timber',(x,-.247,z),(length,.006,.009),'WoodTan',.001);scratch.rotation_euler.y=.12
line('Cracked mirror',[(-.81,.098,1.91),(-.52,.098,1.69),(-.56,.098,1.43),(-.30,.098,1.24)],'WoodDark',.004)
line('Cracked mirror branch',[(-.52,.098,1.69),(-.25,.098,1.70),(-.10,.098,1.60)],'WoodDark',.003)
crest=[(-.55,2.16),(.55,2.16),(.43,2.23),(.22,2.23),(0,2.31),(-.22,2.23),(-.43,2.23)]
extrusion('Stepped Deco crest',crest,-.14,.08,'WoodLight')
cyl('Crest gold medallion',(0,-.153,2.21),.045,.015,'Brass',(math.pi/2,0,0))
def bottle(x,z,height,color,shape=0):
    base=.065 if shape==0 else .078
    p=[(0,base*.8),(.02,base),(.58*height,base),(.70*height,base*.46),(.94*height,base*.42),(height,base*.44)]
    lathe('Vintage '+color+' bottle',(x,-.04,z),p,color,20)
    cyl('Bottle stopper',(x,-.04,z+height+.015),base*.49,.035,'BrassDark',vertices=16)
    cube('Bottle cream label',(x,-.04-base-.002,z+height*.33),(base*1.35,.012,height*.25),'Cream',.006)
    cyl('Bottle label seal',(x,-.054-base,z+height*.33),.014,.008,'Ruby',(math.pi/2,0,0),12)
for x,z,h,c in [(-.66,.69,.38,'Jade'),(-.37,.69,.31,'BottleAmber'),(-.06,.69,.41,'BottlePlum'),(.32,.69,.33,'Jade'),(.66,.69,.37,'BottleBlue'),(-.60,1.26,.32,'BottlePlum'),(-.25,1.26,.41,'BottleAmber'),(.22,1.26,.35,'Jade'),(.62,1.26,.30,'BottleBlue')]:bottle(x,z,h,c)
for x in [-.60,-.27,.27,.60]:
    lathe('Small display tumbler',(x,-.03,1.79),[(0,.038),(.11,.047),(.12,.047)],'Cream',16)
    cyl('Tumbler brass rim',(x,-.03,1.91),.049,.012,'Brass',vertices=16)

begin('Jukebox')
profile=[(-.36,.05),(.36,.05),(.36,.95)]+[(.36*math.cos(a),.95+.36*math.sin(a)) for a in [i*math.pi/20 for i in range(1,21)]]
extrusion('Rounded walnut case',profile,-.19,.20,'Wood')
cube('Jukebox brass foot',(0,0,.06),(.75,.44,.12),'BrassDark',.03)
cube('Front grille recess',(0,-.205,.46),(.53,.028,.61),'Ink',.035)
for x in [-.24,.24]:cube('Enamel side column',(x,-.226,.58),(.075,.035,.82),'Jade',.02)
for radius,color,width in [(.31,'Cream',.037),(.255,'Brass',.018)]:
    pts=[(radius*math.cos(a),-.222,.95+radius*math.sin(a)) for a in [i*math.pi/20 for i in range(21)]]
    line('Glowing arched trim',pts,color,width)
for x in [-.30,.30]:cube('Mismatched light column',(x,-.222,.58),(.045,.04,.75),'Cream' if x<0 else 'WoodFaded',.016)
cyl('Black vinyl record',(0,-.224,.98),.18,.025,'Ink',(math.pi/2,0,0),32)
for r in [.13,.16]:
    pts=[(r*math.cos(a),-.242,.98+r*math.sin(a)) for a in [i*2*math.pi/32 for i in range(33)]]
    line('Etched vinyl groove',pts,'WoodDark',.003)
cyl('Ruby record label',(0,-.249,.98),.065,.016,'Ruby',(math.pi/2,0,0),24)
cyl('Record gold centre',(0,-.262,.98),.012,.012,'Brass',(math.pi/2,0,0),16)
cube('Song selector window',(0,-.244,.75),(.42,.038,.10),'Cream',.012)
for x in [-.15,-.075,0,.075,.15]:cube('Selector key',(x,-.271,.75),(.045,.02,.05),'BrassDark',.006)
for x in [-.18,-.12,0,.12,.18]:
    bar=cube('Bent speaker grille bar',(x,-.239,.43),(.012,.022,.42),'Brass',.003);bar.rotation_euler.y=.06 if x==.12 else 0
for z in [.27,.43,.59]:cube('Speaker horizontal accent',(0,-.25,z),(.43,.018,.012),'BrassDark',.002)
cube('Jukebox nameplate',(0,-.24,.145),(.41,.028,.075),'WoodDark',.007)
text('Night Owl lettering','NIGHT OWL',(0,-.26,.145),.045,'Brass')
patch=cube('Old repair tape',(-.25,-.251,.64),(.15,.008,.055),'WoodTan',.002);patch.rotation_euler.y=.36
patch=cube('Faded inspection label',(.29,-.252,.27),(.066,.009,.10),'Cream',.002);patch.rotation_euler.y=-.17
for x,z in [(-.34,.30),(.34,.74),(-.31,1.05)]:
    chip=cube('Chipped jukebox veneer',(x,-.197,z),(.047,.012,.065),'WoodFaded',.003);chip.rotation_euler.y=.22

begin('FramedPortrait')
cube('Portrait wood backing',(0,.015,.46),(.74,.07,.94),'WoodDark',.015)
cube('Portrait burgundy canvas',(0,-.029,.46),(.61,.018,.81),'BottlePlum',.004)
for x in [-.335,.335]:cube('Worn wooden vertical frame',(x,-.05,.46),(.07,.07,.94),'WoodFaded',.012)
for z in [.035,.885]:cube('Worn wooden horizontal frame',(0,-.05,z),(.67,.07,.07),'WoodFaded',.012)
for x in [-.298,.298]:cube('Inner frame line',(x,-.087,.46),(.012,.012,.80),'BrassDark',.002)
for z in [.07,.85]:cube('Inner frame line',(0,-.087,z),(.60,.012,.012),'BrassDark',.002)
for x in [-.335,.335]:
    for z in [.045,.875]:cyl('Frame corner rosette',(x,-.092,z),.029,.012,'Cream',(math.pi/2,0,0),8)
sphere('Devil silhouette shoulders',(0,-.061,.29),(.22,.019,.16),'Ink')
sphere('Devil silhouette head',(0,-.07,.55),(.16,.025,.19),'Ink')
for sign in [-1,1]:
    horn=[(sign*.09,.66),(sign*.13,.81),(sign*.18,.69),(sign*.16,.62)]
    extrusion('Devil silhouette horn',horn,-.093,-.063,'Ink')
    eye=[(sign*.035,.575),(sign*.105,.59),(sign*.085,.55)]
    extrusion('Glinting golden eye',eye,-.101,-.095,'Brass')
cube('Devil portrait bowtie knot',(0,-.092,.35),(.05,.015,.05),'Ruby',.007)
for sign in [-1,1]:extrusion('Devil portrait bowtie',[(0,.35),(sign*.10,.40),(sign*.10,.30)],-.09,-.07,'Ruby')
cube('Portrait dedication plate',(0,-.10,.095),(.23,.01,.045),'WoodDark',.005)
text('Portrait dedication','THE HOUSE',(0,-.109,.095),.026,'Brass')
line('Old portrait glass crack',[(-.27,-.11,.82),(-.11,-.112,.71),(-.15,-.112,.47),(.02,-.112,.35)],'Mirror',.0025)

begin('PendantLamp')
lathe('Emerald enamel shade',(0,0,0),[(.035,.34),(.065,.35),(.12,.31),(.25,.21),(.31,.09),(.34,.075)],'Jade',32)
cyl('Wide brass shade rim',(0,0,.045),.353,.028,'Brass',vertices=32)
cyl('Warm opaque diffuser',(0,0,.027),.31,.012,'GlowAmber',vertices=32)
sphere('Pearl lamp bulb',(0,0,.055),(.075,.075,.055),'GlowAmber')
lathe('Lamp brass cap',(0,0,.33),[(0,.08),(.045,.065),(.08,.035)],'Brass',24)
cyl('Pendant hanging stem',(0,0,.54),.016,.32,'WoodDark',vertices=12)
cyl('Ceiling rose',(0,0,.715),.10,.045,'BrassDark',vertices=24)
for x,y,z in [(.26,-.12,.13),(-.19,-.22,.16),(.16,.24,.12)]:sphere('Chipped industrial enamel',(x,y,z),(.045,.025,.018),'Rust')

begin('CuriosityTray')
cube('Antique brass tray',(0,0,.025),(.56,.37,.05),'BrassDark',.04)
cube('Tray green felt',(0,-.005,.055),(.50,.30,.018),'Jade',.025)
for x in [-.26,.26]:cube('Tray raised rim',(x,0,.065),(.025,.31,.04),'Brass',.01)
for y in [-.16,.16]:cube('Tray raised rim',(0,y,.065),(.50,.025,.04),'Brass',.01)
for x,y,angle in [(-.11,-.035,.18),(.04,.04,-.20)]:
    die=cube('Hand worn ivory die',(x,y,.12),(.12,.12,.12),'Cream',.012);die.rotation_euler.z=angle
    for dx,dy in [(-.029,-.029),(0,0),(.029,.029)]:cyl('Die black top pip',(x+dx,y+dy,.183),.008,.003,'Ink',vertices=12)
    for dx,dz in [(-.025,-.025),(.025,.025)]:cyl('Die front pip',(x+dx,y-.062,.12+dz),.008,.003,'Ink',(math.pi/2,0,0),12)
for i in range(4):cyl('Stacked lucky brass token',(.17,-.06,.07+i*.017),.055,.016,'Brass',vertices=20)
cyl('Token ruby centre',(.17,-.06,.134),.023,.004,'Ruby',vertices=16)
cube('Cream tucked note',(-.13,.085,.079),(.15,.08,.008),'Cream',.003)

begin('BarnBeam')
extrusion('Uneven salvaged timber',[(-.12,0),(.12,0),(.12,2.78),(.055,2.82),(-.015,2.77),(-.12,2.80)],-.13,.13,'WoodFaded')
cube('Dark worn beam edge',(-.103,-.133,1.39),(.026,.012,2.75),'WoodDark',.004)
for x,z,length in [(-.04,.52,.44),(.05,1.16,.61),(-.03,2.18,.47),(.055,2.55,.31)]:
    extrusion('Long timber split',[(x,z-length*.5),(x+.009,z+length*.14),(x-.008,z+length*.5),(x-.015,z-length*.1)],-.141,-.135,'WoodDark')
for z in [.22,2.55]:
    cube('Rusty retaining strap',(0,-.145,z),(.235,.025,.075),'Rust',.004)
    for x in [-.07,.07]:cyl('Old square bolt',(x,-.166,z),.016,.014,'WoodDark',(math.pi/2,0,0),6)

begin('WoodCrate')
cube('Crate dark inside',(0,0,.32),(.73,.54,.59),'WoodDark',.004)
for side in [-1,1]:
    for i in range(5):
        z=.09+i*.115
        board=cube('Rough horizontal crate plank',(0,side*.286,z),(.80,.035,.095),'WoodTan' if i%3==0 else 'WoodFaded',.006)
        board.rotation_euler.y=(.006 if i%2 else -.008)
        for x in [-.34,.34]:cyl('Rusty nail head',(x,side*.308,z),.008,.004,'Rust',(math.pi/2,0,0),8)
    for x in [-.37,.37]:cube('Crate corner reinforcement',(x,0,.32),(.065,.60,.62),'WoodFaded',.008)
for i in range(5):cube('Crate top plank',(-.32+i*.16,0,.64),(.145,.60,.045),'WoodTan' if i%2 else 'WoodFaded',.006)
brace=cube('Diagonal patched crate brace',(0,-.326,.32),(.70,.035,.062),'WoodTan',.006);brace.rotation_euler.y=-.55
cube('Crate stamped sign',(0,-.35,.43),(.39,.018,.13),'WoodDark',.003)
text('No credit crate stencil','NO CREDIT',(0,-.363,.43),.050,'Cream')
for x,z in [(-.26,.17),(.17,.54),(.02,.07)]:cube('Crate worn grain',(x,-.309,z),(.17,.006,.006),'WoodDark',.001)

begin('Barrel')
levels=[(0,.275),(.10,.30),(.27,.328),(.45,.34),(.66,.328),(.81,.30),(.89,.275)]
for stave in range(16):
    a=stave*2*math.pi/16+.007;b=(stave+1)*2*math.pi/16-.007
    verts=[(r*math.cos(t),r*math.sin(t),z) for z,r in levels for t in [a,b]]
    faces=[(j*2,j*2+1,j*2+3,j*2+2) for j in range(len(levels)-1)]
    mesh=bpy.data.meshes.new('Bent barrel stave');mesh.from_pydata(verts,[],faces);mesh.update()
    ob=bpy.data.objects.new('Bent barrel stave',mesh);bpy.context.collection.objects.link(ob)
    finish(ob,'Distinct weathered barrel stave','WoodTan' if stave%4==0 else ('Wood' if stave%3==0 else 'WoodFaded'))
for z,r in [(.12,.309),(.46,.349),(.78,.316)]:
    lathe('Rusty barrel hoop',(0,0,z-.035),[(0,r),(.07,r)],'Rust',32)
    for a in [-math.pi/2,-math.pi/2+.7]:sphere('Barrel rivet',(r*math.cos(a),r*math.sin(a),z),(.011,.011,.011),'WoodDark')
cyl('Barrel lid dark seam',(0,0,.884),.275,.022,'WoodDark',vertices=32)
for i in range(5):
    y=-.215+i*.1075;width=2*math.sqrt(max(.001,.271**2-y**2))
    cube('Worn barrel lid plank',(0,y,.901),(width,.098,.018),'WoodTan' if i%2 else 'WoodFaded',.004)
cyl('Off centre barrel bung',(.09,.055,.916),.032,.012,'WoodDark',vertices=16)

# Combine by material within each module for predictable names and modest draw calls.
stats={}
for name,root in groups.items():
    bymat={}
    for ob in list(root.children):
        if ob.type=='MESH':bymat.setdefault(ob.data.materials[0].name,[]).append(ob)
    for material,objects in bymat.items():
        bpy.ops.object.select_all(action='DESELECT')
        for ob in objects:ob.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        if len(objects)>1:bpy.ops.object.join()
        ob=bpy.context.object;ob.name=name+'__'+material;ob.parent=root
    stats[name]={'mesh_count':len(root.children),'polygons':sum(len(o.data.polygons) for o in root.children if o.type=='MESH')}

bpy.ops.object.select_all(action='DESELECT');kit.select_set(True)
for root in groups.values():
    root.select_set(True)
    for child in root.children:child.select_set(True)
export_type='FBX'
try:
    export_module_meshes(groups,os.path.join(OUT,'CasinoProps.fbx'))
except Exception as e:
    print('FBX_FALLBACK '+repr(e),flush=True);export_type='OBJ'
    bpy.ops.wm.obj_export(filepath=os.path.join(OUT,'CasinoProps.obj'),export_selected_objects=True,
        forward_axis='NEGATIVE_Z',up_axis='Y',export_materials=True)

manifest={'original':'Original Blender geometry authored for Liars Den; no third-party assets',
 'export':export_type,'roots':list(groups.keys()),'units':'meters','source_up':'Blender +Z',
 'export_structure':'Eight top-level identity-transform multi-material meshes',
 'fbx_unit_scale_factor_cm':100,
 'source_front':'Blender -Y','fbx_axes':{'forward':'-Z','up':'Y'},
 'pivot':'Eight top-level multi-material meshes with identity transforms and metre geometry; bottom-centre origins',
 'materials':{'CP_'+n+'_'+h:'#'+h for n,h in PALETTE.items()},
 'emission':{'CP_GlowAmber_FFD48B':{'color':'#FFD48B','strength':.8}},
 'nominal_dimensions_xyz_unity':{'BackBarCabinet':[2.10,2.31,.44],'Jukebox':[.75,1.31,.44],
   'FramedPortrait':[.74,.94,.13],'PendantLamp':[.706,.74,.706],'CuriosityTray':[.56,.183,.37],
   'BarnBeam':[.24,2.82,.30],'WoodCrate':[.80,.665,.69],'Barrel':[.698,.922,.698]},
 'statistics':stats}
with open(os.path.join(OUT,'CasinoProps.manifest.json'),'w',encoding='utf8') as f:json.dump(manifest,f,indent=2)
print('EXPORT_COMPLETE '+export_type+' '+json.dumps(stats),flush=True)

# Editable, separated contact layout; exported module transforms above remain origin-zero.
for name,loc in {'BackBarCabinet':(-2.30,.70,0),'Jukebox':(-.45,.50,0),
 'FramedPortrait':(.65,.70,.20),'PendantLamp':(1.65,.70,.63),'CuriosityTray':(1.8,-.80,.08),
 'BarnBeam':(-3.80,.70,0),'WoodCrate':(-1.8,-.80,0),'Barrel':(.1,-.8,0)}.items():groups[name].location=loc
camera_data=bpy.data.cameras.new('Prop kit preview camera');camera=bpy.data.objects.new('Prop kit preview camera',camera_data)
bpy.context.collection.objects.link(camera);scene.camera=camera;camera_data.type='ORTHO';camera_data.ortho_scale=8.0
camera.location=(3.2,-12,6.5);camera.rotation_euler=(Vector((-.85,0,1.35))-camera.location).to_track_quat('-Z','Y').to_euler()
scene.render.resolution_x=1536;scene.render.resolution_y=1056;scene.render.resolution_percentage=100
scene.render.film_transparent=True;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE,'CasinoProps.blend'))
scene.render.filepath=os.path.join(WORK,'CasinoProps-preview.png');bpy.ops.render.render(write_still=True)
print('CASINO_PROPS_COMPLETE',flush=True)
