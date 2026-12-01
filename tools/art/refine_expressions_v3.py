"""Anatomy v3: species-specific facial geometry poses for the original Racket cast.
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
 'LuckyLou':(.012,-.704,1.655,.18,'FUR','MUZZLE',.9),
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

MOUTH_MESH={
 'Rook':'Raccoon tapered muzzle','LuckyLou':'Long muzzle','MadameVex':'Vex graceful jaw',
 'BigTony':'Big Tony pig head','Fox':'Long cream muzzle','Frog':'Wide frog head',
 'Octopus':'Pear shaped octopus mantle','Ruby':'Ruby soft muzzle','Dorian':'Dorian long muzzle',
}
JAW_IDS={'Rook','LuckyLou','MadameVex','Fox','Ruby','Dorian'}

def face_warp(v,kind,cid):
 v=Vector(v);t=max(0,min(1,(1.99-v.z)/.47));front=max(.2,min(1,(-v.y+.02)/.30));strength=SPEC[cid][6]
 if kind=='shocked':v.z-=.095*t*t*strength;v.x=SPEC[cid][0]+(v.x-SPEC[cid][0])*(1-.035*t)
 elif kind=='worried':v.z+=.016*t*front;v.x=SPEC[cid][0]+(v.x-SPEC[cid][0])*(1-.025*t)
 elif kind=='smug':v.z+=(.027+.042*(v.x-SPEC[cid][0]))*t*front
 return v

def surface_point(cid,x,z,kind=None,pad=.004):
 source=bpy.data.objects[MOUTH_MESH[cid]]
 candidates=[source]
 if cid=='BigTony':candidates += [o for o in bpy.context.scene.objects if o.type=='MESH' and not isoutline(o) and o.name.startswith('Heavy jowl')]
 hits=[]
 for o in candidates:
  inv=o.matrix_world.inverted();origin=inv@Vector((x,-4,z));direction=(inv.to_3x3()@Vector((0,1,0))).normalized()
  hit,point,normal,index=o.ray_cast(origin,direction)
  if hit:hits.append(o.matrix_world@point)
 if not hits:raise RuntimeError('Mouth trace missed '+cid+' at '+str((x,z)))
 v=min(hits,key=lambda v:v.y);v.y-=pad
 return face_warp(v,kind,cid) if kind else v

def mouth_parts(cid,kind,material,white,pink):
 # Closed, surface-fitted creases carry restrained expressions. There is no universal tooth/cavity card.
 if kind=='shocked' and cid in JAW_IDS:return articulated_muzzle(cid,material)
 x,y,z,w,_,_,strength=SPEC[cid]
 if cid=='Octopus':w=.067
 elif cid=='MadameVex':w=.295
 elif cid=='Frog':w=.34
 elif cid=='BigTony':w=.245;z=1.705
 elif cid=='LuckyLou':w=.17;z=1.655
 points=[]
 for i in range(17):
  u=-1+2*i/16
  if kind=='smug':dz=.020*u+.018*u*u
  elif kind=='worried':dz=.020*(1-u*u)-.014
  else:dz=-.005+.010*u-.006*u*u
  if cid=='Octopus':dz*=.6
  points.append(tuple(surface_point(cid,x+w*u,z+dz,kind)))
 ink= findmat('Vex lipstick') if cid=='MadameVex' else findmat('Ruby garnet') if cid=='Ruby' else S.INK
 thickness=.010 if cid in ['MadameVex','Ruby'] else .0085 if cid=='Octopus' else .012
 line=S.curve(kind+' anatomical mouth crease',points,ink,thickness)
 result=[line]
 if cid=='Octopus':
  soft=material.copy();soft.name=kind+' soft pucker shade';soft.diffuse_color=tuple(c*.82 for c in material.diffuse_color[:3])+(1,)
  result.append(S.curve(kind+' soft mantle fold',[tuple(surface_point(cid,x+u*.045,z-.025+.008*u,kind)) for u in [-1,-.5,0,.5,1]],soft,.008))
 return result

def articulated_muzzle(cid,material):
 source=bpy.data.objects[MOUTH_MESH[cid]];cx,y,z,w,_,_,strength=SPEC[cid]
 if cid=='LuckyLou':z=1.655
 cut=face_warp(Vector((cx,source.location.y,z)),'shocked',cid).z
 hinge=Vector((cx,source.location.y+.105,cut))
 interior=S.mat(cid+' inset oral palate','49332f' if cid!='MadameVex' else '55343d')
 amount={'Rook':.095,'LuckyLou':.080,'MadameVex':.070,'Fox':.080,'Ruby':.085,'Dorian':.090}[cid]
 result=[]
 for upper in [True,False]:
  mesh=source.data.copy();mesh.materials.append(interior);bm=bmesh.new();bm.from_mesh(mesh)
  for v in bm.verts:v.co=face_warp(source.matrix_world@v.co,'shocked',cid)
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,
    plane_co=(0,0,cut),plane_no=(0,0,1),clear_inner=upper,clear_outer=not upper)
  boundary=[e for e in bm.edges if e.is_boundary]
  if boundary:
   cap=bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
   for f in cap.get('faces',[]):f.material_index=1
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  for v in bm.verts:v.co-=hinge
  bm.to_mesh(mesh);bm.free();
  o=bpy.data.objects.new('shocked '+('upper muzzle' if upper else 'hinged lower jaw'),mesh);bpy.context.collection.objects.link(o)
  o.location=hinge;o.rotation_euler.x=0 if upper else amount
  S.outline(o,.008);result.append(o)
 # Lipstick follows just the lower jaw's real leading edge, not a closed ring in front of the face.
 if cid in ['Ruby','MadameVex']:
  lip=findmat('Ruby garnet' if cid=='Ruby' else 'Vex lipstick');width=.14 if cid=='Ruby' else .29
  points=[]
  for i in range(21):
   v=surface_point(cid,cx+width*(-1+2*i/20),z,'shocked',.003)
   a=v-hinge;c=math.cos(amount);si=math.sin(amount)
   points.append(tuple(hinge+Vector((a.x,a.y*c-a.z*si,a.y*si+a.z*c))))
  result.append(S.curve('shocked lower lip on jaw edge',points,lip,.009))
 return result

def articulated_beak(cid,kind):
 source=bpy.data.objects.get('Golden rooster beak' if cid=='Rooster' else 'Downturned owl beak')
 height=1.94 if cid=='Rooster' else 1.91
 hinge=Vector((0,-.28 if cid=='Rooster' else -.34,height))
 result=[]
 interior=S.mat(cid+' recessed keratin palate','46302a' if cid=='Rooster' else '40302c')
 for upper in [True,False]:
  mesh=source.data.copy();mesh.materials.append(interior);bm=bmesh.new();bm.from_mesh(mesh)
  for v in bm.verts:v.co=source.matrix_world@v.co
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,
    plane_co=(0,0,height),plane_no=(0,0,1),clear_inner=upper,clear_outer=not upper)
  edges=[e for e in bm.edges if e.is_boundary]
  if edges:
   cap=bmesh.ops.holes_fill(bm,edges=edges,sides=0)
   for face in cap.get('faces',[]):face.material_index=1
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  for v in bm.verts:v.co-=hinge
  bm.to_mesh(mesh);bm.free()
  obj=bpy.data.objects.new(kind+(' articulated upper beak' if upper else ' articulated lower beak'),mesh)
  bpy.context.collection.objects.link(obj);obj.location=hinge

  amount=({'worried':.028,'smug':.018,'shocked':.23} if cid=='Rooster' else {'worried':.022,'smug':.015,'shocked':.18}).get(kind,0)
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
 glints=sorted([o for o in original if o.type=='MESH' and 'glint' in o.name.lower() and (cid not in ['Ruby','Dorian'] or 'nose' not in o.name.lower())],key=lambda o:o.location.x)
 brows=sorted([o for o in original if o.type=='CURVE' and ('brow' in o.name.lower())],key=lambda o:o.location.x)
 if len(eyes)!=2:raise ValueError(cid+' has '+str(len(eyes))+' eyes')
 legacy_mouth=[o for o in original if any(s in o.name.lower() for s in ['smile','smirk','grin','worry','worried mouth','smug mouth','shocked mouth','sly lips','painted lower lip','beak seam','lipstick','neutral sculpted lid'])]
 extras={k:[] for k in KINDS}
 for k in (list(KINDS) if cid in ['Owl','Rooster'] else ['worried','smug','shocked']):
  if cid in ['Owl','Rooster']:
   extras[k]+=articulated_beak(cid,k)
  else:
   extras[k]+=mouth_parts(cid,k,muzzle,white,pink)
 if cid in ['Owl','Rooster']:
  legacy_mouth += [o for o in original if 'beak' in o.name.lower()]
 for k in ['worried','smug']:
  for i,eye in enumerate(eyes):
   sign=-1 if i==0 else 1
   cut=(.68 if k=='worried' else (.08 if i==0 else .38))
   tilt=(-sign*.27 if k=='worried' else -.08)
   extras[k]+=new_lid(eye,cut,tilt,skin,k+' '+str(i)+' sculpted upper lid')
 native_offsets={}
 if cid=='LuckyLou':
  pick=bpy.data.objects.get('Toothpick');anchor=pick.matrix_world@pick.data.splines[0].bezier_points[0].co
  for kind in ['worried','smug','shocked']:
   u=.115/.17;dz=.020*u+.018*u*u if kind=='smug' else .020*(1-u*u)-.014 if kind=='worried' else 0
   native_offsets[kind]=surface_point(cid,SPEC[cid][0]+.115,1.655+dz,kind)-anchor
 # A common head controller preserves attachments when tilting; clothes and the framing stay fixed.
 control=bpy.data.objects.new('FACIAL POSE - head and attached features',None);bpy.context.collection.objects.link(control);control.location=(SPEC[cid][0],0,1.48);bpy.context.view_layer.update()
 for o in list(scene.objects):
  if o==control or o.parent or o.type not in ['MESH','CURVE']:continue
  bounds=[o.matrix_world@Vector(v) for v in o.bound_box]
  low=min(v.z for v in bounds);high=max(v.z for v in bounds)
  if low>1.43 or ('head' in o.name.lower() and high>2.2) or o.name=='Pear shaped octopus mantle':parent_preserve(o,control)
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
    p.co=inv@face_warp(world@p.co,kind,cid)
   shaped.append((o,kind,key))
 base={o:(o.location.copy(),o.rotation_euler.copy(),o.scale.copy(),o.hide_render) for o in scene.objects}
 brow_base={o:[p.co.copy() for p in o.data.splines[0].bezier_points] for o in brows}
 def pose(kind,keyframe=False):
  for o,(loc,rot,scale,hidden) in base.items():o.location=loc;o.rotation_euler=rot;o.scale=scale;o.hide_render=hidden
  if kind in ['worried','smug','shocked'] and cid in ['LuckyLou','Dorian']:
   lip_z=1.655 if cid=='LuckyLou' else SPEC[cid][2]
   dz=face_warp(Vector((SPEC[cid][0],SPEC[cid][1],lip_z)),kind,cid).z-lip_z
   for o in original:
    n=o.name.lower()
    if cid=='LuckyLou' and 'buck tooth' in n:o.location.z+=dz
    elif cid=='LuckyLou' and n=='toothpick':o.location+=native_offsets[kind]
    elif cid=='Dorian' and 'single canine' in n and (not o.parent or 'single canine' not in o.parent.name.lower()):o.location.z+=dz
  for o,k,key in shaped:key.value=1 if k==kind else 0
  for group in extras.values():
   for o in group:recursive_visible(o,False)
  for o in extras[kind]:recursive_visible(o,True)
  if cid in ['Owl','Rooster']:
   for o in legacy_mouth:recursive_visible(o,False)
  if kind=='shocked' and cid in JAW_IDS:
   source=bpy.data.objects[MOUTH_MESH[cid]];recursive_visible(source,False)
   old_hull=bpy.data.objects.get(source.name+' / ink outline')
   if old_hull:old_hull.hide_render=True
  if kind in ['worried','smug','shocked']:
   for o in legacy_mouth:
    if kind!='smug' or 'toothpick' not in o.name.lower():recursive_visible(o,False)
   control.rotation_euler.x=math.radians({'worried':-2.5,'smug':3.5,'shocked':-4.0}[kind])
   control.rotation_euler.y=math.radians({'worried':-3.0,'smug':4.0,'shocked':-1.0}[kind])
  if kind=='blink':
   for o in original:
    if 'neutral sculpted lid' in o.name.lower():recursive_visible(o,False)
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
 control['Original identity']='Preserved source identity; species-specific facial articulation; source scenes remain unchanged'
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
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(cid+'.blend')),compress=True)
 (dest/'manifest.json').write_text(json.dumps({'id':cid,'original':str(sources/(cid+'.blend')),'editable_pose_frames':KINDS,'rendered_expressions':args.expressions,'original_blend_preserved':True,'angles':args.angles,'size':[args.size,args.size],'neutral_face_preserved':cid not in ['Owl','Rooster'],'body_source':str(sources/(cid+'.blend')),'anatomy_revision':3,'neutral_fix':cid in ['Owl','Rooster'],'changes':['rigid articulated beaks with contained keratin palates; no external oral artwork for birds','modeled upper eyelids','lower face mesh shape keys','coherent attached lip contours and mouth interiors','posed brows','whole-head gesture and attached accessories']},indent=2),encoding='utf-8')
 print('CHARACTER_COMPLETE '+cid,flush=True)
for cid in args.ids:
 try:build(cid)
 except Exception:traceback.print_exc();raise
print('COMPLETE',flush=True)
