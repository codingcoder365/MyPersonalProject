"""Original adult casino newcomers. Editable Blender geometry, no external assets.
Headless Blender: --background --factory-startup --python build_glamour_cast.py -- --preview
Use --project for the source project and --out for a staging tree. Never replaces existing character sources.
"""
import bpy,math,sys,argparse
from pathlib import Path
from mathutils import Vector
parser=argparse.ArgumentParser();parser.add_argument('--project',default=str(Path(__file__).resolve().parents[2]));parser.add_argument('--out',default=str(Path(__file__).parent/'base'));parser.add_argument('--preview',action='store_true');parser.add_argument('--ids',nargs='+',default=['Ruby','Dorian'],choices=['Ruby','Dorian'])
args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
p=Path(args.project);out=Path(args.out);out.mkdir(parents=True,exist_ok=True)
sys.stdout=open(out/'build.log','w',encoding='utf-8',buffering=1);sys.stderr=sys.stdout
sys.path.insert(0,str(p/'tools/art'));import blender_style as S
S.ROOT=str(out)
def cone(name,loc,rad,height,mat,rotation=(0,0,0)):
 bpy.ops.mesh.primitive_cone_add(vertices=40,radius1=rad,radius2=.014,depth=height,location=loc)
 o=bpy.context.object;o.name=name;o.data.materials.append(mat)
 bevel=o.modifiers.new('Soft sculpted tips','BEVEL');bevel.width=.014;bevel.segments=3;bpy.ops.object.modifier_apply(modifier=bevel.name)
 for f in o.data.polygons:f.use_smooth=True
 S.outline(o,.013);o.rotation_euler=rotation;return o

def satin_gown(mat,skin,sheen):
 # One continuous clothed torso and exposed upper bust. The surface itself forms
 # two rounded volumes with a central valley; there are no intersecting spheres
 # or drawn cleavage marks. Materials meet along the exact sweetheart edge.
 profile=[(.04,.42,.27),(.16,.45,.28),(.36,.45,.28),(.60,.36,.25),(.81,.285,.22),(.97,.34,.25),(1.08,.48,.30),(1.18,.54,.31),(1.28,.50,.27),(1.38,.35,.21),(1.48,.195,.17),(1.55,.175,.165)]
 def radius(z):
  low,high=next(((a,b) for a,b in zip(profile,profile[1:]) if a[0]<=z<=b[0]),(profile[-2],profile[-1]))
  t=max(0,min(1,(z-low[0])/(high[0]-low[0])))
  return low[1]+(high[1]-low[1])*t,low[2]+(high[2]-low[2])*t
 def point(a,z):
  rx,ry=radius(z);x=rx*math.cos(a);front=max(0,-math.sin(a))**3
  fullness=.40*max(math.exp(-((x-.19)/.225)**2),math.exp(-((x+.19)/.225)**2))*math.exp(-((z-1.215)/.21)**2)*front
  return (x,.04+ry*math.sin(a)-fullness,z)
 def edge_z(a):
  x=.50*math.cos(a);front=max(0,-math.sin(a))**2
  return 1.34+(1.075+.25*(1-math.exp(-(x/.235)**2))-1.34)*front
 n=96;verts=[];faces=[];mats=[];rows=[]
 for z in [.04,.16,.36,.60,.81,.97,1.035]:rows.append(('base',z))
 for j in range(1,8):rows.append(('edge',j/7))
 edge_row=len(rows)-1
 for j in range(1,17):rows.append(('chest',j/16))
 for typ,t in rows:
  for j in range(n):
   a=math.tau*j/n;edge=edge_z(a)
   z=t if typ=='base' else 1.035+(edge-1.035)*t if typ=='edge' else edge+(1.55-edge)*t
   verts.append(point(a,z))
 for row in range(len(rows)-1):
  for j in range(n):
   a=row*n+j;b=row*n+(j+1)%n;faces.append((a,b,b+n,a+n));mats.append(1 if row>=edge_row else 0)
 faces.append(tuple(reversed(range(n))));mats.append(0)
 mesh=bpy.data.meshes.new('Ruby continuous sculpted gown and upper bust');mesh.from_pydata(verts,[],faces);mesh.materials.append(mat);mesh.materials.append(skin);mesh.update()
 obj=bpy.data.objects.new('Ruby fitted satin gown and sculpted upper bust',mesh);bpy.context.collection.objects.link(obj)
 for f,mi in zip(mesh.polygons,mats):f.use_smooth=True;f.material_index=mi
 sub=obj.modifiers.new('Continuous smooth tailored body','SUBSURF');sub.levels=2;sub.render_levels=2
 bpy.context.view_layer.objects.active=obj;obj.select_set(True);bpy.ops.object.modifier_apply(modifier=sub.name);obj.select_set(False)
 # Restricted local toon shading is derived from the actual surface normals.
 # It makes this curved area legible in the cast's intentionally flat studio style.
 shades=[];base=skin.diffuse_color[:3]
 for i in range(48):
  shade=skin.copy();shade.name='Ruby sculpted chest tone '+str(i);factor=.65+.50*i/47
  shade.diffuse_color=tuple(min(1,c*factor) for c in base)+(1,);shades.append(shade)
 start=len(obj.data.materials)
 for shade in shades:obj.data.materials.append(shade)
 light=Vector((-.25,-.60,.76)).normalized()
 for face in obj.data.polygons:
  if face.material_index!=1:continue
  c=face.center;nrm=face.normal
  # Ambient occlusion follows the geometric recess between the two bulges.
  recess=math.exp(-(c.x/.038)**2)*math.exp(-((c.z-1.235)/.16)**2)
  value=.91+.23*max(0,nrm.dot(light))-.38*recess
  face.material_index=start+max(0,min(47,round((value-.65)/.50*47)))
 S.outline(obj,.017)
 edge=[verts[edge_row*n+j] for j in range(n//2,n)]
 S.curve('Ruby sweetheart satin edge',[(x,y-.009,z+.002) for x,y,z in edge],sheen,.013)
 def surface(x,z):
  rx,ry=radius(z);a=-math.acos(max(-1,min(1,x/rx)));return point(a,z)[1]-.008
 for sign in [-1,1]:
  coords=[(sign*.19,.86),(sign*.22,1.00),(sign*.31,1.10),(sign*.36,1.20)]
  S.curve('Ruby shaped princess seam',[(x,surface(x,z),z) for x,z in coords],sheen,.008)

def lids(eyes,skin):
 for i,eye in enumerate(eyes):
  x,y,z=eye.location;rx,ry,rz=eye.dimensions*.5;verts=[];faces=[];edge=[];nu=20;nv=8
  for row in range(nv):
   v=row/(nv-1)
   for col in range(nu):
    u=-1+2*col/(nu-1);top=math.sqrt(max(0,1-u*u));bound=(.35 if i==0 else .55)*top;zz=bound+(top-bound)*v
    co=(x+rx*u,y-ry*math.sqrt(max(0,1-u*u-zz*zz))-.028,z+rz*zz);verts.append(co)
    if row==0:edge.append(co)
  for row in range(nv-1):
   for col in range(nu-1):
    a=row*nu+col;faces.append((a,a+1,a+nu+1,a+nu))
  m=bpy.data.meshes.new('Neutral sculpted lid');m.from_pydata(verts,[],faces);m.update();o=bpy.data.objects.new('Neutral sculpted lid '+str(i),m);bpy.context.collection.objects.link(o);m.materials.append(skin)
  for f in m.polygons:f.use_smooth=True
  S.curve('Neutral sculpted lid edge '+str(i),edge[::2],S.INK,.013)

def ruby():
 S.setup('Ruby')
 fur=S.mat('Ruby smoke velvet fur','77717f');light=S.mat('Ruby silver muzzle','b8a8ad');inner=S.mat('Ruby dusty rose ears','a96e80')
 satin=S.mat('Ruby burgundy satin','81324c');sheen=S.mat('Ruby satin fold','b85e77');glove=S.mat('Ruby opera gloves','493040')
 gold=S.mat('Ruby warm gold','d4a45e');gem=S.mat('Ruby garnet','aa3156');hair=S.mat('Ruby swept dark fur','39303e')
 satin_gown(satin,fur,sheen)
 S.sphere('Ruby graceful neck',(0,.01,1.53),(.185,.18,.20),fur,0)
 for x in [-.28,-.13,.11,.28]:S.curve('Long satin fold',[(x*.8,-.20,.12),(x,-.225,.37),(x*.76,-.20,.63),(x*.65,-.20,.84)],sheen,.009)
 # A relaxed hand on the hip, the other carrying a small coupe.
 for side in [-1,1]:
  upper=S.sphere('Ruby bare shoulder',(side*.40,.01,1.17),(.145,.17,.27),fur,.015);upper.rotation_euler.y=side*.35
  arm=S.sphere('Ruby long opera glove',(side*.48,-.04,.78),(.125,.14,.35),glove,.016);arm.rotation_euler.y=-side*.18
  S.sphere('Ruby glove cuff',(side*.47,-.04,.96),(.136,.15,.055),satin,.009)
  hand=S.sphere('Ruby gloved hand',(side*.43,-.22,.58),(.12,.09,.13),glove,.011);hand.rotation_euler.y=side*.22
  for d in [-.045,0,.045]:S.curve('Ruby glove finger',[(side*.43+d,-.303,.56),(side*.43+d,-.303,.63)],sheen,.006)
 S.curve('Ruby tail',[(.23,.20,.24),(.60,.24,.21),(.77,.22,.49),(.75,.17,.90),(.59,.09,1.02)],fur,.067)
 S.sphere('Ruby feline head',(0,0,1.98),(.43,.31,.46),fur,.022)
 for side in [-1,1]:
  cone('Ruby tall cat ear',(side*.31,.015,2.43),.205,.52,fur,(0,side*.22,0))
  S.patch('Ruby rose ear lining',[(side*.31-.12,-.15,2.31),(side*.31+.12,-.15,2.31),(side*.34,-.10,2.64)],inner)
  cheek=S.sphere('Ruby cheek',(side*.24,-.16,1.82),(.20,.19,.20),fur,.014);cheek.rotation_euler.y=side*.25
  cone('Ruby cheek tuft',(side*.37,.01,1.83),.12,.29,fur,(0,side*1.1,0))
 eyes=[]
 for i,side in enumerate([-1,1]):
  x=side*.18;eyes.append(S.eye('Ruby '+str(side),(x,-.30,2.05),(.13,.065,.15),(.014,-.065,-.017),(.037,.021,.075)))
  S.brow('Ruby arched brow',[(x-.12,-.31,2.23),(x,-.355,2.25),(x+.12,-.31,2.25 if side>0 else 2.22)],hair,.025)
  for j in range(2):S.curve('Ruby eyeliner flick',[(x+side*.095,-.37,2.10-j*.018),(x+side*(.155+j*.014),-.35,2.16-j*.02)],S.INK,.009)
 lids(eyes,fur)
 S.sphere('Ruby soft muzzle',(0,-.32,1.80),(.21,.16,.125),light,.013)
 S.sphere('Ruby cat nose',(0,-.466,1.855),(.065,.038,.042),gem,.007)
 S.mouth('Ruby smile',[(-.14,-.415,1.75),(0,-.477,1.722),(.155,-.412,1.775)],shocked_center=(0,-.475,1.74))
 S.curve('Ruby lipstick',[(-.04,-.480,1.719),(.04,-.479,1.716),(.11,-.452,1.743)],gem,.018)
 for side in [-1,1]:
  for j in range(2):S.curve('Ruby whisker',[(side*.15,-.43,1.82-j*.04),(side*.38,-.35,1.85-j*.06)],hair,.006)
  S.torus('Ruby gold hoop',(side*.40,-.04,1.92),.085,.016,gold,(math.pi/2,0,0))
 S.sphere('Ruby side-swept lock',(-.17,.01,2.36),(.29,.29,.12),hair,.012).rotation_euler.y=-.20
 S.sphere('Ruby garnet barrette',(.25,-.15,2.38),(.075,.035,.047),gold,.006)
 S.sphere('Ruby barrette jewel',(.25,-.181,2.38),(.044,.014,.029),gem,0)
 S.curve('Ruby delicate necklace',[(-.16,-.14,1.56),(-.10,-.203,1.52),(0,-.25,1.49),(.10,-.203,1.52),(.16,-.14,1.56)],gold,.012)
 S.sphere('Ruby necklace drop',(0,-.287,1.455),(.032,.018,.041),gem,.006)
 S.curve('Ruby coupe stem',[(-.43,-.30,.62),(-.43,-.30,.86)],gold,.009)
 S.sphere('Ruby coupe bowl',(-.43,-.30,.89),(.105,.08,.044),gold,.009)
 S.sphere('Ruby coupe dark wine',(-.43,-.30,.915),(.085,.065,.014),gem,0)
 S.render('Ruby',expressions=['angle'] if args.preview else ['angle','blink'],angles=[0,1] if args.preview else range(8))

def dorian():
 S.setup('Dorian')
 fur=S.mat('Dorian slate wolf fur','7f8b92');light=S.mat('Dorian pale muzzle','c3c3b8');ear=S.mat('Dorian ear lining','a27d89')
 navy=S.mat('Dorian midnight tailoring','293c4c');lapel=S.mat('Dorian teal silk lapels','466574');shirt=S.mat('Dorian open ivory shirt','e9d8bb')
 gold=S.mat('Dorian old gold','c99c57');hair=S.mat('Dorian charcoal mane','454853');wine=S.mat('Dorian wine pocket silk','963f59')
 S.sphere('Dorian broad tailored jacket',(0,.05,.70),(.61,.32,.68),navy,.023)
 for side in [-1,1]:
  arm=S.sphere('Dorian suit sleeve',(side*.56,.015,.69),(.18,.24,.45),navy,.018);arm.rotation_euler.y=side*.12
  S.sphere('Dorian folded shirt cuff',(side*.52,-.20,.38),(.15,.12,.09),shirt,.010)
  S.sphere('Dorian wolf hand',(side*.50,-.28,.26),(.16,.13,.14),fur,.014)
  for d in [-.06,0,.06]:S.curve('Dorian finger crease',[(side*.50+d,-.405,.22),(side*.50+d,-.413,.29)],hair,.008)
 S.patch('Dorian open shirt',[(-.25,-.30,1.31),(.25,-.30,1.31),(.18,-.36,.72),(-.18,-.36,.72)],shirt)
 S.patch('Dorian open collar',[(-.15,-.335,1.33),(.15,-.335,1.33),(0,-.385,1.00)],fur)
 for side in [-1,1]:
  S.patch('Dorian sharp collar',[(side*.15,-.37,1.35),(side*.30,-.33,1.21),(side*.14,-.395,1.03),(side*.05,-.405,1.13)],shirt)
  S.patch('Dorian silk lapel',[(side*.40,-.27,1.25),(side*.29,-.37,1.31),(side*.035,-.405,.65),(side*.40,-.33,1.02),(side*.30,-.35,1.06)],lapel)
  S.curve('Dorian lapel seam',[(side*.29,-.39,1.31),(side*.035,-.425,.65),(side*.40,-.35,1.02)],S.INK,.012,True)
 S.sphere('Dorian neck',(0,.015,1.41),(.23,.21,.28),fur,.015)
 for z in [.48,.28]:S.sphere('Dorian jacket button',(0,-.30,z),(.038,.025,.038),gold,.005)
 S.patch('Dorian silk pocket square',[(.29,-.31,.83),(.30,-.31,1.01),(.38,-.28,.92),(.44,-.27,1.02),(.47,-.27,.86)],wine)
 S.curve('Dorian fine neck chain',[(-.13,-.35,1.29),(0,-.399,1.10),(.13,-.35,1.29)],gold,.010)
 S.box('Dorian gold watch',(-.53,-.33,.38),(.14,.06,.10),gold,.025,.005)
 S.box('Dorian watch face',(-.53,-.365,.38),(.09,.015,.065),navy,.015,0)
 S.sphere('Dorian long wolf head',(0,0,2.02),(.45,.32,.49),fur,.022)
 for side in [-1,1]:
  cone('Dorian wolf ear',(side*.33,.02,2.47),.20,.52,fur,(0,side*.19,0))
  S.patch('Dorian ear interior',[(side*.33-.11,-.14,2.34),(side*.33+.11,-.14,2.34),(side*.36,-.07,2.68)],ear)
  S.sphere('Dorian cheek',(side*.26,-.17,1.83),(.23,.20,.21),light,.013)
  for j in range(2):cone('Dorian cheek mane',(side*(.36+j*.035),.0,1.83-j*.10),.13,.32,hair,(0,side*1.04,0))
 eyes=[]
 for side in [-1,1]:
  x=side*.195;eyes.append(S.eye('Dorian '+str(side),(x,-.31,2.12),(.13,.070,.145),(.016,-.070,-.012),(.038,.022,.067)))
  S.brow('Dorian confident brow',[(x-.13,-.33,2.29),(x,-.37,2.30),(x+.13,-.33,2.32 if side>0 else 2.27)],hair,.034)
 lids(eyes,fur)
 S.sphere('Dorian long muzzle',(0,-.38,1.84),(.245,.285,.17),light,.016)
 S.sphere('Dorian black wolf nose',(0,-.652,1.89),(.10,.075,.067),hair,.009)
 S.sphere('Dorian nose glint',(-.023,-.719,1.914),(.027,.009,.014),light,0)
 S.mouth('Dorian grin',[(-.17,-.51,1.75),(0,-.63,1.72),(.18,-.50,1.78)],shocked_center=(0,-.63,1.74))
 S.box('Dorian single canine',(.14,-.536,1.73),(.048,.040,.080),S.CREAM,.015,.004)
 for j in range(3):
  lock=S.sphere('Dorian swept forelock',(-.14+j*.13,.03,2.44),(.15,.25,.16),hair,.013);lock.rotation_euler.y=-.35
 S.curve('Dorian wolf tail',[(.30,.24,.19),(.66,.27,.22),(.80,.22,.50),(.70,.14,.83)],fur,.12)
 S.sphere('Dorian dark tail tip',(.69,.14,.84),(.125,.12,.17),hair,.013)
 for i in range(3):
  card=S.box('Dorian held card',(.43+i*.04,-.41,.35+i*.02),(.12,.028,.19),S.CREAM,.016,.004);card.rotation_euler.y=(i-1)*.16
  S.sphere('Dorian card red pip',(.43+i*.04,-.428,.39+i*.02),(.019,.006,.025),wine,0)
 S.render('Dorian',expressions=['angle'] if args.preview else ['angle','blink'],angles=[0,1] if args.preview else range(8))
for cid,fn in [('Ruby',ruby),('Dorian',dorian)]:
 if cid in args.ids:fn()
print('NEW_CAST_COMPLETE',flush=True)
