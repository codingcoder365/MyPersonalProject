"""Editable facial geometry poses for the original Racket cast.
Run Blender headless: --background --factory-startup --python this.py -- --ids Rook LuckyLou MadameVex --angles 0 1
Outputs remain beside this script unless --out is provided. Existing source scenes are read only.
Each saved scene has actual eyelid meshes, jaw/cheek shape keys, mouth interiors and a head-pose controller.
Named timeline poses: 1 neutral, 10 worried, 20 smug, 30 shocked, 40 blink.
"""
import bpy, bmesh, math, os, sys, json, argparse, traceback
from pathlib import Path
from mathutils import Vector
parser=argparse.ArgumentParser()
parser.add_argument('--project',default=str(Path(__file__).resolve().parents[2]))
parser.add_argument('--source-root',default=None)
parser.add_argument('--out',default=str(Path(__file__).parent/'output'))
parser.add_argument('--ids',nargs='+',default=['Rook','LuckyLou','MadameVex'])
parser.add_argument('--angles',nargs='+',type=int,default=[0,1])
parser.add_argument('--size',type=int,default=768)
parser.add_argument('--expressions',nargs='+',default=['worried','smug','shocked'])
args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
project=Path(args.project);sources=Path(args.source_root) if args.source_root else project/'ArtSource';out=Path(args.out);out.mkdir(parents=True,exist_ok=True)
sys.stdout=open(out/'render.log','w',encoding='utf-8',buffering=1);sys.stderr=sys.stdout
sys.path.insert(0,str(project/'tools/art'));import blender_style as S
# mouth x/y/z, width, eye covering material, lower-face/head material, pose amount
SPEC={
 'Rook':(0,-.594,1.685,.17,'Rook charcoal mask','Rook warm pale fur',1.0),
 'LuckyLou':(.012,-.704,1.69,.18,'FUR','MUZZLE',.9),
 'MadameVex':(.06,-.474,1.785,.20,'Vex jade scales','Vex mint highlights',.72),
 'BigTony':(0,-.603,1.74,.22,'Tony rose skin','Tony rose skin',.85),
 'Fox':(0,-.655,1.73,.16,'Skin','Cream',.9),
 'Frog':(0,-.377,1.83,.32,'Skin','Skin',.8),
 'Owl':(0,-.514,1.90,.092,'Cream','Cream',.75),
 'Octopus':(0,-.410,1.80,.19,'Skin','Skin',1.1),
 'Rooster':(0,-.617,1.91,.135,'Skin','Beak',.7),
 'Ruby':(0,-.489,1.75,.145,'Ruby smoke','Ruby silver',.8),
 'Dorian':(0,-.646,1.76,.175,'Dorian slate','Dorian pale',.9),
}
KINDS={'angle':1,'worried':10,'smug':20,'shocked':30,'blink':40}
def findmat(prefix):
 for o in bpy.context.scene.objects:
  if o.active_material and o.active_material.name.lower().startswith(prefix.lower()):return o.active_material
 raise ValueError('Missing material '+prefix)
def isoutline(o):return 'ink hull' in o.name.lower() or '/ ink outline' in o.name.lower()
def recursive_visible(o,value):
 o.hide_render=not value
 for ch in o.children:recursive_visible(ch,value)
def parent_preserve(obj,parent):
 m=obj.matrix_world.copy();obj.parent=parent;obj.matrix_parent_inverse=parent.matrix_world.inverted();obj.matrix_basis=m

def new_lid(eye,cut,tilt,material,label):
 x,y,z=eye.matrix_world.translation;rx,ry,rz=eye.dimensions*.5
 verts=[];nu=24;nv=9;edge=[]
 for row in range(nv):
  v=row/(nv-1)
  for col in range(nu):
   u=-1+2*col/(nu-1);cap=math.sqrt(max(0,1-u*u))
   bound=max(-.99,min(.98,cut+tilt*u))*cap
   zz=bound+(cap-bound)*v
   yy=-math.sqrt(max(0,1-u*u-zz*zz))
   co=(x+rx*u,y+ry*yy-.046,z+rz*zz)
   verts.append(co)
   if row==0:edge.append(co)
 faces=[]
 for row in range(nv-1):
  for col in range(nu-1):
   a=row*nu+col;faces.append((a,a+1,a+nu+1,a+nu))
 mesh=bpy.data.meshes.new(label);mesh.from_pydata(verts,[],faces);mesh.update()
 obj=bpy.data.objects.new(label,mesh);bpy.context.collection.objects.link(obj);mesh.materials.append(material)
 for f in mesh.polygons:f.use_smooth=True
 rim=S.curve(label+' lash edge',[(a,b-.003,c) for a,b,c in edge[::3]],S.INK,.011)
 return [obj,rim]

def mouth_parts(cid,kind,material,white,pink):
 x,y,z,w,_,_,strength=SPEC[cid]
 # All mouth surfaces sit in the modeled lower muzzle; they never hang below it as a separate oval.
 if kind=='worried':h=.035;w*=.84;z+=.008
 elif kind=='smug':h=.036;w*=1.08
 else:
  h={'Rook':.048,'LuckyLou':.040,'MadameVex':.043,'BigTony':.046,'Fox':.044,'Frog':.035,'Owl':.045,'Octopus':.052,'Rooster':.060}.get(cid,.043)
  w*=.72 if cid=='MadameVex' else .94
  z-=.006
 if cid in ['Owl','Rooster'] and kind=='shocked':w*=.78
 points=[]
 for i in range(40):
  a=math.tau*i/40;u=math.cos(a);v=math.sin(a)
  if kind=='shocked':
   u=math.copysign(abs(u)**.68,u);v=math.copysign(abs(v)**.78,v)
  lift=(.048*u+.018*u*u) if kind=='smug' else (-.037*u*u if kind=='worried' else .020*u-.012*u*u)
  points.append((x+w*u,y+.075*u*u,z+h*v+lift))
 mesh=bpy.data.meshes.new(kind+' mouth cavity');mesh.from_pydata([(x,y-.007,z)]+points,[],[(0,i+1,(i+1)%40+1) for i in range(40)]);mesh.update()
 cavity=bpy.data.objects.new(kind+' mouth cavity',mesh);bpy.context.collection.objects.link(cavity);mesh.materials.append(S.INK)
 lip=material.copy();lip.name=kind+' soft lower lip';lip.diffuse_color=tuple(c*.60 for c in material.diffuse_color[:3])+(1,)
 lip=S.INK
 if cid=='MadameVex':lip=findmat('Vex lipstick')
 if cid=='Ruby':lip=findmat('Ruby garnet')
 result=[cavity]
 if cid not in ['Owl','Rooster']:result.append(S.curve(kind+' modeled lip contour',points,lip,.009,cyclic=True))
 if kind in ['worried','smug','shocked'] and cid not in ['MadameVex','Ruby','LuckyLou','Owl','Rooster']:
  # A single irregular tooth strip makes a clenched/grinning mouth read at table scale.
  verts=[]
  for row in [0,1]:
   for i in range(17):
    u=-.85+1.7*i/16;lift=(.048*u+.018*u*u) if kind=='smug' else -.037*u*u if kind=='worried' else .020*u-.012*u*u
    zz=z+lift+(h*.63 if row else -h*.20)*math.sqrt(1-u*u)
    verts.append((x+w*u,y+.075*u*u-.005,zz))
  m=bpy.data.meshes.new(kind+' teeth');m.from_pydata(verts,[],[(i,i+1,i+18,i+17) for i in range(16)]);m.update()
  o=bpy.data.objects.new(kind+' teeth',m);bpy.context.collection.objects.link(o);m.materials.append(white);result.append(o)
 elif kind=='shocked':
  tongue=S.sphere('shocked tongue',(x,y-.011,z-h*.48),(w*.58,.008,h*.25),pink,0);result.append(tongue)
 if cid=='LuckyLou':
  for xx in [-.035,.039]:result.append(S.box(kind+' original buck tooth',(x+xx,y-.010,z+h*.12),(.060,.018,.075 if kind=='shocked' else .050),white,.012,0))
 if cid in ['MadameVex','Ruby']:
  for sign in [-1,1]:
   xx=x+sign*w*.5
   result.append(S.patch(kind+' delicate fang',[(xx-.014,y-.012,z+h*.50),(xx+.014,y-.012,z+h*.50),(xx+sign*.006,y-.014,z-h*.08)],white))
 return result

def articulated_beak(cid,kind):
 source=bpy.data.objects.get('Golden rooster beak' if cid=='Rooster' else 'Downturned owl beak')
 height=1.94 if cid=='Rooster' else 1.91
 hinge=Vector((0,-.28 if cid=='Rooster' else -.34,height))
 result=[]
 for upper in [True,False]:
  mesh=source.data.copy();bm=bmesh.new();bm.from_mesh(mesh)
  for v in bm.verts:v.co=source.matrix_world@v.co
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,
    plane_co=(0,0,height),plane_no=(0,0,1),clear_inner=upper,clear_outer=not upper)
  edges=[e for e in bm.edges if e.is_boundary]
  if edges:bmesh.ops.holes_fill(bm,edges=edges,sides=0)
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  for v in bm.verts:v.co-=hinge
  bm.to_mesh(mesh);bm.free()
  obj=bpy.data.objects.new(kind+(' articulated upper beak' if upper else ' articulated lower beak'),mesh)
  bpy.context.collection.objects.link(obj);obj.location=hinge
  mesh.materials.clear();mesh.materials.append(source.active_material)
  amount={'worried':.045,'smug':.075,'shocked':.32}[kind]
  obj.rotation_euler.x=-amount*.18 if upper else amount
  S.outline(obj,.008);result.append(obj)
 return result


def build(cid):
 bpy.ops.wm.open_mainfile(filepath=str(sources/(cid+'.blend')))
 scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH'
 scene.render.resolution_x=scene.render.resolution_y=args.size;scene.render.resolution_percentage=100
 scene.render.film_transparent=True;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
 sh=scene.display.shading;sh.light='FLAT';sh.color_type='MATERIAL';sh.show_backface_culling=True
 sh.show_specular_highlight=False;sh.show_shadows=True;scene.display.render_aa='32'
 scene.view_settings.view_transform='Standard';scene.view_settings.look='None'
 S.INK=findmat('INK');skin=findmat(SPEC[cid][4]);muzzle=findmat(SPEC[cid][5]);white=findmat('EYE' if cid=='LuckyLou' else 'Eye white')
 pink=S.mat('Expression tongue dusty rose','b16675')
 original=list(scene.objects)
 eyes=sorted([o for o in original if o.type=='MESH' and not isoutline(o) and ('ivory eye' in o.name.lower() or o.name.lower().endswith(' eye') and o.active_material and o.active_material.name.startswith('Eye white'))],key=lambda o:o.location.x)
 pupils=sorted([o for o in original if o.type=='MESH' and not isoutline(o) and 'pupil' in o.name.lower()],key=lambda o:o.location.x)
 glints=sorted([o for o in original if o.type=='MESH' and 'glint' in o.name.lower() and 'ruby' not in o.name.lower()],key=lambda o:o.location.x)
 brows=sorted([o for o in original if o.type=='CURVE' and ('brow' in o.name.lower())],key=lambda o:o.location.x)
 if len(eyes)!=2:raise ValueError(cid+' has '+str(len(eyes))+' eyes')
 legacy_mouth=[o for o in original if any(s in o.name.lower() for s in ['smile','smirk','grin','worry','worried mouth','smug mouth','shocked mouth','sly lips','painted lower lip','buck tooth','toothpick','beak seam','lipstick','neutral sculpted lid','single canine'])]
 extras={k:[] for k in KINDS}
 for k in ['worried','smug','shocked']:
  extras[k]+=mouth_parts(cid,k,muzzle,white,pink)
  if cid in ['Owl','Rooster']:extras[k]+=articulated_beak(cid,k)
 if cid in ['Owl','Rooster']:
  legacy_mouth += [o for o in original if 'beak' in o.name.lower()]
 for k in ['worried','smug']:
  for i,eye in enumerate(eyes):
   sign=-1 if i==0 else 1
   cut=(.68 if k=='worried' else (.08 if i==0 else .38))
   tilt=(-sign*.27 if k=='worried' else -.08)
   extras[k]+=new_lid(eye,cut,tilt,skin,k+' '+str(i)+' sculpted upper lid')
 # A common head controller preserves attachments when tilting; clothes and the framing stay fixed.
 control=bpy.data.objects.new('FACIAL POSE - head and attached features',None);bpy.context.collection.objects.link(control);control.location=(SPEC[cid][0],0,1.48);bpy.context.view_layer.update()
 for o in list(scene.objects):
  if o==control or o.parent or o.type not in ['MESH','CURVE']:continue
  bounds=[o.matrix_world@Vector(v) for v in o.bound_box]
  low=min(v.z for v in bounds);high=max(v.z for v in bounds)
  if low>1.43 or ('head' in o.name.lower() and high>2.2):parent_preserve(o,control)
 bpy.context.view_layer.update()
 # Lower-face shape keys bend the actual mesh, together with its matching ink hull.
 shaped=[]
 for o in original:
  name=o.name.lower()
  if o.type!='MESH' or not any(t in name for t in ['head','skull','muzzle','cheek','jowl','jaw','mantle','throat']):continue
  if 'neck' in name:continue
  o.shape_key_add(name='Basis')
  world=o.matrix_world.copy();inv=world.inverted()
  for kind in ['worried','smug','shocked']:
   key=o.shape_key_add(name=kind+' - lower face sculpt')
   for p in key.data:
    v=world@p.co;t=max(0,min(1,(1.99-v.z)/.47));front=max(.2,min(1,(-v.y+.02)/.30))
    strength=SPEC[cid][6]
    if kind=='shocked':v.z-=.095*t*t*strength;v.x=SPEC[cid][0]+(v.x-SPEC[cid][0])*(1-.035*t)
    elif kind=='worried':v.z+=.016*t*front;v.x=SPEC[cid][0]+(v.x-SPEC[cid][0])*(1-.025*t)
    else:v.z+=(.027+.042*(v.x-SPEC[cid][0]))*t*front
    p.co=inv@v
   shaped.append((o,kind,key))
 base={o:(o.location.copy(),o.rotation_euler.copy(),o.scale.copy(),o.hide_render) for o in scene.objects}
 brow_base={o:[p.co.copy() for p in o.data.splines[0].bezier_points] for o in brows}
 def pose(kind,keyframe=False):
  for o,(loc,rot,scale,hidden) in base.items():o.location=loc;o.rotation_euler=rot;o.scale=scale;o.hide_render=hidden
  for o,k,key in shaped:key.value=1 if k==kind else 0
  for group in extras.values():
   for o in group:recursive_visible(o,False)
  for o in extras[kind]:recursive_visible(o,True)
  if kind in ['worried','smug','shocked']:
   for o in legacy_mouth:
    if kind!='smug' or 'toothpick' not in o.name.lower():recursive_visible(o,False)
   control.rotation_euler.x=math.radians({'worried':-2.5,'smug':3.5,'shocked':-4.0}[kind])
   control.rotation_euler.y=math.radians({'worried':-3.0,'smug':4.0,'shocked':-1.0}[kind])
  for i,o in enumerate(eyes):
   if kind=='blink':recursive_visible(o,False)
   if kind=='shocked':o.scale.z*=1.10
   if cid=='LuckyLou':
    hull=bpy.data.objects.get(o.name+' / ink outline')
    if hull:hull.scale=o.scale;hull.hide_render=o.hide_render
  for o in original:
   if 'closed eyelid' in o.name.lower() or 'blink crease' in o.name.lower():o.hide_render=kind!='blink'
  for i,o in enumerate(pupils):
   if kind=='blink':o.hide_render=True
   if kind=='shocked':o.scale*=.61;o.location.x-=.015
   if kind=='worried':o.scale.z*=.85;o.location.x-=.018;o.location.z-=.01
   if kind=='smug':o.location.z-=.028;o.location.x+=.008
  for i,o in enumerate(glints):
   if kind=='blink':o.hide_render=True
   if kind=='shocked':o.scale*=.55;o.location.x-=.015
   if kind=='worried':o.location.x-=.018;o.location.z-=.01
   if kind=='smug':o.location.z-=.048;o.location.x+=.008
  for i,o in enumerate(brows):
   sign=-1 if i==0 else 1
   pts=o.data.splines[0].bezier_points;original_pts=brow_base[o]
   width=max(p.x for p in original_pts)-min(p.x for p in original_pts)
   for p,b in zip(pts,original_pts):
    p.co=b;p.handle_left_type=p.handle_right_type='AUTO'
    u=b.x/max(width*.5,.01)
    if kind=='worried':p.co.z+=.032-sign*u*.085
    if kind=='smug':p.co.z+=(.07 if i else -.058)+u*.035
    if kind=='shocked':p.co.z+=.080+.040*(1-u*u)
  if keyframe:
   f=KINDS[kind];scene.timeline_markers.new(kind,frame=f)
   for o in scene.objects:
    if o.type not in ['MESH','CURVE','EMPTY']:continue
    for channel in ['location','rotation_euler','scale','hide_render']:o.keyframe_insert(data_path=channel,frame=f)
   for o,k,key in shaped:key.keyframe_insert(data_path='value',frame=f)
   for o in brows:
    for p in o.data.splines[0].bezier_points:p.keyframe_insert(data_path='co',frame=f)
 # Baking named poses into the blend makes the actual model edits inspectable and editable.
 for kind in KINDS:pose(kind,True)
 scene.frame_end=40;scene.frame_start=1
 control['Pose frames']='1 neutral / 10 worried / 20 smug / 30 shocked / 40 blink'
 control['Original identity']='Original source geometry and neutral kept; authored facial geometry expressions'
 cam=scene.camera;cam.data.type='ORTHO';cam.data.ortho_scale=3.25
 dest=out/cid;dest.mkdir(exist_ok=True)
 for kind in args.expressions:
  scene.frame_set(KINDS[kind]);pose(kind)
  for i in args.angles:
   a=math.radians(i*45);cam.location=(6*math.sin(a),-6*math.cos(a),2.15)
   cam.rotation_euler=(Vector((0,0,1.48))-cam.location).to_track_quat('-Z','Y').to_euler()
   scene.render.filepath=str(dest/(kind+str(i)+'.png'));bpy.ops.render.render(write_still=True)
   print('DONE '+cid+'/'+kind+str(i),flush=True)
 scene.frame_set(1);pose('angle');cam.location=(0,-6,2.15);cam.rotation_euler=(Vector((0,0,1.48))-cam.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(cid+'.blend')))
 (dest/'manifest.json').write_text(json.dumps({'id':cid,'original':str(sources/(cid+'.blend')),'editable_pose_frames':KINDS,'rendered_expressions':args.expressions,'original_blend_preserved':True,'angles':args.angles,'size':[args.size,args.size],'neutral_retained':True,'changes':['modeled upper eyelids','lower face mesh shape keys','coherent attached lip contours and mouth interiors','posed brows','whole-head gesture and attached accessories']},indent=2),encoding='utf-8')
 print('CHARACTER_COMPLETE '+cid,flush=True)
for cid in args.ids:
 try:build(cid)
 except Exception:traceback.print_exc();raise
print('COMPLETE',flush=True)
