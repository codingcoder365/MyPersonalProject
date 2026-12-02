"""Original reusable shot glass for The Racket. Blender 5.x, no third-party assets.

blender --background --factory-startup --python tools/art/build_shot_glass_v1.py -- \
    --project /path/to/LiarsDen --out /path/to/staging [--export] [--skip-render]

Default output is work/shot-glass-polish: never writes live Assets implicitly.
Save separate GlassShell / AmberVolume / AmberSurface objects, all bottom-centred,
at metre scale. Preview materials are illustrative; Unity owns the final shader.
"""
import argparse, hashlib, json, math, os, sys, traceback
from pathlib import Path
import bpy, bmesh
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
p = argparse.ArgumentParser()
p.add_argument('--project', type=Path, default=Path(__file__).resolve().parents[2])
p.add_argument('--out', type=Path)
p.add_argument('--export', action='store_true')
p.add_argument('--skip-render', action='store_true')
a = p.parse_args(args)
ROOT = a.project.resolve()
OUT = (a.out or ROOT/'work/shot-glass-polish').resolve()
SOURCE = OUT/'ArtSource/Props/v1'
ASSETS = OUT/'Assets/LiarsDen/Resources/Environment'
PROOFS = OUT/'proofs'
for directory in [SOURCE, ASSETS, PROOFS]: directory.mkdir(parents=True, exist_ok=True)
sys.stdout = open(OUT/'build.log', 'w', encoding='utf-8', buffering=1)
sys.stderr = sys.stdout
sys.excepthook = lambda et, ev, tb: traceback.print_exception(et, ev, tb)
sys.path.insert(0, str(ROOT/'tools/art'))
from export_casino_props import export_module_meshes, audit

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 40
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 8
scene.cycles.transmission_bounces = 6
scene.render.resolution_x = 1100
scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.view_settings.view_transform = 'AgX'
scene.world.color = (.2, .2, .2)
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs['Color'].default_value = (.13, .17, .18, 1)
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = .45

def linear(hex):
    rgb = [int(hex[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4 for v in rgb)

def material(name, hex, roughness, transmission=0, ior=1.45, metallic=0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*linear(hex), 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*linear(hex),1)
    bs.inputs['Roughness'].default_value = roughness
    bs.inputs['Transmission Weight'].default_value = transmission
    bs.inputs['IOR'].default_value = ior
    bs.inputs['Metallic'].default_value = metallic
    return m

glass = material('SG_Glass_C4DDD7','C4DDD7',.13,.94,1.45)
edge = material('SG_GlassEdge_EAF0D8','EAF0D8',.17,.86,1.45)
amber = material('SG_AmberVolume_A96420','A96420',.27,.16,1.33)
surface = material('SG_AmberSurface_DAA04A','DAA04A',.20,.12,1.33)
wood = material('Preview_WornWalnut_554039','554039',.79)
back = material('Preview_MutedTeal_253D3B','253D3B',.90)

def group(name):
    ob = bpy.data.objects.new(name,None)
    bpy.context.collection.objects.link(ob)
    return ob

groups = {name:group(name) for name in ['GlassShell','AmberVolume','AmberSurface']}

def lathe(name, profile, materials, choose=None, segments=64, fluted=False):
    # Profile is an unbroken outer-to-inner meridian. Poles use one vertex, not
    # degenerate stacks; each boundary is closed to make a watertight solid.
    verts=[]; rings=[]; faces=[]; face_sections=[]
    for radius,z in profile:
        if radius == 0:
            rings.append([len(verts)]); verts.append((0,0,z))
        else:
            ring=[]
            for i in range(segments):
                theta=2*math.pi*i/segments
                flute=.00025*(.5+.5*math.cos(theta*16))*max(0,1-abs(z-.05)/.037) if fluted and radius>.026 else 0
                r=radius+flute
                ring.append(len(verts));verts.append((r*math.cos(theta),r*math.sin(theta),z))
            rings.append(ring)
    for j in range(len(rings)-1):
        ra,rb = rings[j],rings[j+1]
        for i in range(segments):
            k=(i+1)%segments
            if len(ra)==1: f=(ra[0],rb[k],rb[i])
            elif len(rb)==1: f=(ra[i],ra[k],rb[0])
            else: f=(ra[i],ra[k],rb[k],rb[i])
            faces.append(f);face_sections.append(j)
    mesh=bpy.data.meshes.new(name+' mesh')
    mesh.from_pydata(verts,[],faces);mesh.update()
    ob=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(ob)
    for mat in materials:mesh.materials.append(mat)
    for face,section in zip(mesh.polygons,face_sections):
        face.use_smooth=True
        face.material_index = choose(section) if choose else 0
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(mesh);bm.free()
    uv=mesh.uv_layers.new(name='Cylindrical UV')
    low=min(z for r,z in profile); high=max(z for r,z in profile)
    for face in mesh.polygons:
        points=[mesh.vertices[mesh.loops[li].vertex_index].co for li in face.loop_indices]
        us=[(math.atan2(v.y,v.x)/(2*math.pi))%1 for v in points]
        if max(us)-min(us)>.5: us=[u+1 if u<.5 else u for u in us]
        nonpoles=[u for u,v in zip(us,points) if v.x*v.x+v.y*v.y>1e-12]
        for li,u,v in zip(face.loop_indices,us,points):
            if v.x*v.x+v.y*v.y<=1e-12: u=sum(nonpoles)/len(nonpoles) if nonpoles else .5
            uv.data[li].uv=(u,(v.z-low)/max(.000001,high-low))
    return ob

# Tapered heavy bar glass; rolled rim joins the inner wall, not a separate torus.
# Its 2.6 mm wall, 16 mm base and narrow lip remain readable at the table scale.
shell_profile=[
    (0,0),(.0235,0),(.0263,.0008),(.0277,.0025),(.0282,.0045),
    (.0285,.0100),(.0290,.018),(.0306,.043),(.0325,.074),
    (.0342,.101),(.0354,.120),(.0363,.1253),(.0372,.1272),
    (.0375,.1286),(.0370,.1296),(.0358,.1300),(.0345,.1297),
    (.0338,.1286),(.0337,.1270),(.0333,.1240),(.0326,.1130),
    (.0312,.0910),(.0297,.0670),(.0282,.0430),(.0266,.0210),
    (.0256,.0180),(.0235,.0160),(0,.0160)]
shell=lathe('Continuous hollow pressed glass',shell_profile,[glass,edge],
            lambda section: 1 if section<6 or 11<=section<=18 else 0, fluted=True)
shell.parent=groups['GlassShell']

# Same origin as shell: hide both liquid meshes for a genuinely empty cavity.
# Keep the top at the current theatre's public drop/ripple landing height.
liquid_profile=[(0,.0172),(.0233,.0172),(.0249,.0190),(.0258,.0220),
                (.0275,.0430),(.0290,.0670),(.0305,.0910),(.0314,.1054),(0,.1054)]
volume=lathe('Amber contained volume',liquid_profile,[amber]);volume.parent=groups['AmberVolume']
surface_profile=[(0,.10550),(.0305,.10550),(.03145,.10560),(.03175,.10610),
                 (.03185,.10650),(.0310,.10642),(.0301,.10603),(0,.10592)]
top=lathe('Soft amber meniscus',surface_profile,[surface]);top.parent=groups['AmberSurface']

def geometry_report(ob):
    bm=bmesh.new();bm.from_mesh(ob.data)
    report={'vertices':len(bm.verts),'faces':len(bm.faces),
      'triangles':sum(len(f.verts)-2 for f in bm.faces),
      'non_manifold_edges':sum(not e.is_manifold for e in bm.edges),
      'signed_volume_m3':bm.calc_volume(signed=True)}
    bm.free()
    coords=[v.co for v in ob.data.vertices]
    report['dimensions_blender_xyz']=[max(v[j] for v in coords)-min(v[j] for v in coords) for j in range(3)]
    return report

stats={name:geometry_report(root.children[0]) for name,root in groups.items()}
for name,report in stats.items():
    assert report['non_manifold_edges']==0,(name,report)
    assert report['signed_volume_m3']>0,(name,report)
assert abs(stats['GlassShell']['dimensions_blender_xyz'][2]-.13)<1e-6
print('GEOMETRY',json.dumps(stats),flush=True)

def box(name,loc,size,mat):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    ob=bpy.context.object;ob.name=name;ob.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    ob.data.materials.append(mat)
    mod=ob.modifiers.new('Worn edge','BEVEL');mod.width=.0025;mod.segments=3
    bpy.context.view_layer.objects.active=ob;bpy.ops.object.modifier_apply(modifier=mod.name)
    return ob

# Render-only context is stored in its own collection and never exported.
context=bpy.data.collections.new('Preview context — excluded from FBX')
scene.collection.children.link(context)
def move_context(ob):
    for coll in list(ob.users_collection):coll.objects.unlink(ob)
    context.objects.link(ob)
    return ob
move_context(box('Salvaged walnut sample',(0,0,-.008),(.36,.20,.016),wood))
move_context(box('Studio floor',(0,0,-.022),(200,200,.012),back))

def area(name,loc,energy,color,size,target):
    data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.color=color
    data.shape='DISK';data.size=size
    ob=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(ob)
    ob.location=loc;ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    move_context(ob);return ob
area('Large warm window',(-.30,-.27,.42),18,(1,.83,.64),.24,(0,0,.07))
area('Cool rim window',(.32,.20,.32),26,(.64,.85,1),.17,(0,0,.08))
area('Soft face bounce',(.10,-.44,.14),3,(1,.92,.80),.25,(0,0,.06))

def camera(name,loc,target,ortho):
    data=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(ob)
    data.type='ORTHO';data.ortho_scale=ortho;data.lens=50
    ob.location=loc;ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    move_context(ob);return ob
cams={
 'full-three-quarter':camera('Three quarter inspection',(.24,-.36,.27),(0,0,.064),.19),
 'full-front':camera('Front inspection',(0,-.42,.12),(0,0,.064),.18),
 'empty-three-quarter':camera('Empty cavity inspection',(.25,-.31,.32),(0,0,.064),.19)}
scene.camera=cams['full-three-quarter']
bpy.context.view_layer.update()

if not a.skip_render:
    for name,cam in cams.items():
        scene.camera=cam
        empty=name.startswith('empty')
        volume.hide_render=empty;top.hide_render=empty
        scene.render.filepath=str(PROOFS/(name+'.png'))
        bpy.ops.render.render(write_still=True)
        print('RENDERED',name,flush=True)
volume.hide_render=False;top.hide_render=False
scene.camera=cams['full-three-quarter']
bpy.ops.object.select_all(action='DESELECT')
shell.select_set(True);bpy.context.view_layer.objects.active=shell
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'ShotGlass-v1.blend'),compress=True)

manifest={
 'original':'Original Blender geometry authored in code for The Racket; no third-party assets or image-model output.',
 'builder':'tools/art/build_shot_glass_v1.py','source':'ArtSource/Props/v1/ShotGlass-v1.blend',
 'units':'metres','source_up':'+Z','source_front':'-Y','export_up':'+Y','export_front':'-Z',
 'mesh_names':list(groups),'origin':'Bottom centre for all three meshes; identity transforms.',
 'dimensions_unity_xyz':[.075,.130,.075],
 'liquid_surface_y':.1065,'inner_rim_diameter':.0674,'minimum_shell_wall_m':.0026,
 'materials':{
    glass.name:{'srgb':'#C4DDD7','purpose':'Transparent main glass wall'},
    edge.name:{'srgb':'#EAF0D8','purpose':'Thicker rolled rim/base; same glass shader, somewhat stronger edge'},
    amber.name:{'srgb':'#A96420','purpose':'Ordinary contained amber liquid; opaque or softly translucent'},
    surface.name:{'srgb':'#DAA04A','purpose':'Ordinary amber top/meniscus; receives public green ripple above y=.1065'}},
 'empty_state':'Disable AmberVolume and AmberSurface only; keep GlassShell enabled.',
 'privacy':'Every glass is identical. No poisoned variant, marks, random offsets or hidden-state fields.',
 'preview':'Cycles studio inspection illustrates form, not Unity shader appearance. Preview context/lights/cameras are excluded from FBX.',
 'statistics':stats,
 'exported':False}
if a.export:
    fbx=ASSETS/'HouseShotGlass.fbx'
    export_module_meshes(groups,str(fbx))
    result=audit(str(fbx))
    assert abs(result['UnitScaleFactor']-100)<1e-6,result
    for name in groups:
        trs=result['model_transforms'][name]
        assert all(abs(v)<1e-6 for v in trs.get('Lcl Translation',[0,0,0])),trs
        assert all(abs(v)<1e-5 for v in trs.get('Lcl Rotation',[0,0,0])),trs
        assert all(abs(v-1)<1e-6 for v in trs.get('Lcl Scaling',[1,1,1])),trs
    manifest['exported']=True;manifest['fbx_audit']=result
    manifest['fbx_sha256']=hashlib.sha256(fbx.read_bytes()).hexdigest()
    print('FBX_AUDIT',json.dumps(result),flush=True)
manifest['source_sha256']=hashlib.sha256((SOURCE/'ShotGlass-v1.blend').read_bytes()).hexdigest()
manifest['builder_sha256']=hashlib.sha256(Path(__file__).read_bytes()).hexdigest()
(OUT/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
(ASSETS/'HouseShotGlass.manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
print('SHOT_GLASS_COMPLETE exported='+str(a.export),flush=True)
