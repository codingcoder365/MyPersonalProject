"""Original wardrobe/body sculpt pass. Reads preserved originals, writes staging only.

Head/face geometry and all world transforms above the neck are fingerprinted unchanged.
Run Blender headless --python this.py [-- Rook Fox ...]. No Unity assets are written.
"""
import bpy, math, sys, json, hashlib, argparse, os, re
from pathlib import Path
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

parser=argparse.ArgumentParser()
parser.add_argument('--project',default=str(Path(__file__).resolve().parents[2]))
parser.add_argument('--out',default=None)
parser.add_argument('ids',nargs='*')
ARGS=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
ROOT=Path(ARGS.project).resolve()
OUT=Path(ARGS.out).resolve() if ARGS.out else ROOT/'work/cast-bodies-v3'
sys.path.insert(0, str(ROOT / 'tools/art'))
import blender_style as S

IDS = ['Rook','LuckyLou','MadameVex','BigTony','Fox','Frog','Owl','Octopus','Rooster','Dorian']
DESIGNS = {
 'Rook':'Compact barrel torso, rolled workshirt, battered oxblood vest, patch pocket and worn cuffs.',
 'LuckyLou':'Slender slouch in an oversized asymmetric petrol coat, patched elbow, loose striped tie and uneven cuffs.',
 'MadameVex':'Preserved serpentine coils with asymmetric plum silk drape, scalloped gold fringe and layered coil jewelry.',
 'BigTony':'Heavy low belly stretching a tight midnight suit, wide power lapels, strained button and substantial fists.',
 'Fox':'Narrow tailored emerald frock coat, long split tails, high waistcoat, watch fob and neat narrow sleeves.',
 'Frog':'Broad low bookkeeper waistcoat, squat webbed feet, sleeve garters, tucked ledger and pocket pencil.',
 'Owl':'Long narrow professor coat with hanging feather sleeves, small bow, book pocket and old watch.',
 'Octopus':'Soft rounded cropped jacket and eight distinct curling arms, four flared cuffs and visible suction cups.',
 'Rooster':'Top-heavy showman silhouette, blue cutaway coat, cream feather shoulders, gold braid and red waistcoat.',
 'Dorian':'Broad structured shoulders above a trim waist, peak lapels, open collar, folded silk and tailored cuff details.'
}
PALS = {
 'Rook':('824356','bc6b73','e1ceb0','8e929d','d8a553','485f72'),
 'LuckyLou':('285951','3c776a','fff0c9','d7c6bc','dfa74b','b33a57'),
 'MadameVex':('8f426e','bb6991','d7c78f','427d6a','e0b85c','b62f58'),
 'BigTony':('37445e','51617d','fff0c9','d6949b','dfac56','a23845'),
 'Fox':('294e4a','3e7969','f6ddac','c96d42','d9a950','a53450'),
 'Frog':('7d6441','b6964f','f1e1bc','81ab65','d9ac58','71476c'),
 'Owl':('4c415d','71617f','f4dbad','8f6d5b','d7aa55','ae6655'),
 'Octopus':('4f6670','708d95','f7dbbc','96729c','d7a653','bb5466'),
 'Rooster':('304960','4d6b83','fff0cf','e4cfaa','d7a042','b9474f'),
 'Dorian':('293c4c','466574','e9d8bb','7f8b92','c99c57','963f59')
}

def top(o):
 return max((o.matrix_world @ Vector(p)).z for p in o.bound_box)

def fingerprint(o):
 payload=[o.name, list(v for row in o.matrix_world for v in row)]
 if o.type=='MESH':payload += [[list(v.co) for v in o.data.vertices], [list(p.vertices) for p in o.data.polygons]]
 elif o.type=='CURVE':payload += [[[list(p.co) for p in sp.bezier_points] if sp.type=='BEZIER' else [list(p.co) for p in sp.points] for sp in o.data.splines]]
 return hashlib.sha256(json.dumps(payload,separators=(',',':')).encode()).hexdigest()

def palette(cid):
 S.INK=S.mat('Body v3 warm ink','241e29');S.INK.use_backface_culling=True
 return {k:S.mat('Body v3 '+k,h) for k,h in zip(['coat','trim','cream','skin','gold','accent'],PALS[cid])}

def loft(name,rows,mat,center_y=.05,ink=.017):
 # z, half-width, half-depth, optional lateral offset: a true tailored volume.
 verts=[];faces=[];n=32
 for row in rows:
  z,w,d=row[:3];cx=row[3] if len(row)>3 else 0
  for i in range(n):
   a=i*math.tau/n;verts.append((cx+w*math.cos(a),center_y+d*math.sin(a),z))
 for j in range(len(rows)-1):
  for i in range(n):faces.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
 faces.append(tuple(reversed(range(n))));faces.append(tuple((len(rows)-1)*n+i for i in range(n)))
 m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
 o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);m.materials.append(mat)
 for p in m.polygons:p.use_smooth=True
 sub=o.modifiers.new('Tailored cloth rounding','SUBSURF');sub.levels=1;sub.render_levels=1
 bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.modifier_apply(modifier=sub.name);o.select_set(False)
 S.outline(o,ink);return o

PROFILE=[]
def front(x,z,extra=.026):
 lo=PROFILE[0];hi=PROFILE[-1]
 for a,b in zip(PROFILE,PROFILE[1:]):
  if a[0]<=z<=b[0]:lo=a;hi=b;break
 t=max(0,min(1,(z-lo[0])/max(.0001,hi[0]-lo[0])))
 w=lo[1]+(hi[1]-lo[1])*t;d=lo[2]+(hi[2]-lo[2])*t
 cx=(lo[3] if len(lo)>3 else 0)*(1-t)+(hi[3] if len(hi)>3 else 0)*t
 return .05-d*math.sqrt(max(.08,1-((x-cx)/max(.01,w))**2))-extra

def cloth(name,xz,mat,extra=.028):
 # Tessellate in the cloth pattern's plane, then fit every vertex to the torso.
 # A single nonplanar ngon would bridge through the belly and expose triangular holes.
 verts=[];faces=[];lookup={};steps=7
 def vertex(x,z):
  key=(round(x,7),round(z,7))
  if key not in lookup:lookup[key]=len(verts);verts.append((x,front(x,z,extra),z))
  return lookup[key]
 pattern=[Vector((x,z,0)) for x,z in xz]
 for raw in tessellate_polygon([pattern]):
  tri=[pattern[v] if isinstance(v,int) else v for v in raw]
  ids={}
  for i in range(steps+1):
   for j in range(steps+1-i):
    p=tri[0]+(tri[1]-tri[0])*(i/steps)+(tri[2]-tri[0])*(j/steps);ids[(i,j)]=vertex(p.x,p.y)
  for i in range(steps):
   for j in range(steps-i):
    faces.append((ids[i,j],ids[i+1,j],ids[i,j+1]))
    if j<steps-i-1:faces.append((ids[i+1,j],ids[i+1,j+1],ids[i,j+1]))
 for i,f in enumerate(faces):
  a,b,c=(Vector(verts[k]) for k in f)
  if (b-a).cross(c-a).y>0:faces[i]=(f[0],f[2],f[1])
 m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
 o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);m.materials.append(mat)
 for f in m.polygons:f.use_smooth=True
 mod=o.modifiers.new('Real garment thickness','SOLIDIFY');mod.thickness=.013
 return o
def seam(name,xz,mat,width=.009,extra=.047):return S.curve(name,[(x,front(x,z,extra),z) for x,z in xz],mat,width)
def button(x,z,p,r=.033):return S.sphere('Body v3 tailored button',(x,front(x,z,.052),z),(r,.022,r),p['gold'],.005,20)
def body(rows,p,name):
 global PROFILE;PROFILE=rows;return loft('Body v3 '+name,rows,p['coat'])

def tube(name,points,radii,mat,ink=.014):
 d=bpy.data.curves.new(name,'CURVE');d.dimensions='3D';d.resolution_u=12;d.bevel_depth=1;d.bevel_resolution=4;d.use_fill_caps=True
 sp=d.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
 for pt,co,r in zip(sp.bezier_points,points,radii):pt.co=co;pt.radius=r;pt.handle_left_type=pt.handle_right_type='AUTO'
 o=bpy.data.objects.new(name,d);bpy.context.collection.objects.link(o);d.materials.append(mat)
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');o=bpy.context.object
 for f in o.data.polygons:f.use_smooth=True
 S.outline(o,ink);o.select_set(False);return o

def sleeve(side,p,shoulder=.53,hand=.49,z=.29,width=.17,shirt=False,slouch=0):
 points=[(side*(shoulder-.16),.06,1.25-slouch),(side*shoulder,.045,1.14-slouch),(side*(shoulder+.075),.015,.79-slouch),(side*(hand+.035),-.12,z+.18),(side*hand,-.20,z+.07)]
 tube('Body v3 shaped sleeve',points,[width*.65,width,width*.99,width*.82,width*.78],p['cream'] if shirt else p['coat'])
 S.sphere('Body v3 rolled cuff',(side*hand,-.20,z+.09),(width*.91,.145,.095),p['cream'],.01)
 paw=S.sphere('Body v3 resting paw',(side*hand,-.29,z-.015),(width*.96,.14,.125),p['skin'],.012)
 for d in [-.055,.02,.08]:S.curve('Body v3 finger crease',[(side*hand+d,-.419,z-.04),(side*hand+d,-.427,z+.015)],S.INK,.007)
 return paw

def lapels(p,shoulder=.44,neck=.19,bottom=.69,peaked=False):
 cloth('Body v3 shirt opening',[(-neck,1.35),(neck,1.35),(.12,bottom),(-.12,bottom)],p['cream'])
 for s in [-1,1]:
  shape=[(s*shoulder,1.22),(s*neck,1.34),(s*.035,bottom),(s*shoulder*.92,.95),(s*shoulder*.68,1.06)]
  if peaked:shape[0]=(s*shoulder*1.11,1.30)
  cloth('Body v3 sculpted lapel',shape,p['trim'],.045)
  seam('Body v3 lapel edge',[(s*neck,1.34),(s*.035,bottom),(s*shoulder*.92,.95)],S.INK,.011,.066)

def pocket(p,x=.31,z=.76,width=.20,silk=False):
 cloth('Body v3 pocket welt',[(x-width*.5,z),(x+width*.5,z+.012),(x+width*.5,z-.055),(x-width*.5,z-.06)],p['trim'],.05)
 if silk:cloth('Body v3 folded pocket silk',[(x-width*.40,z+.01),(x-width*.4,z+.17),(x,z+.10),(x+width*.30,z+.18),(x+width*.40,z+.01)],p['accent'],.038)

def bow(p,z=1.22,size=1):
 y=front(0,z,.08)
 for s in [-1,1]:
  o=S.sphere('Body v3 bow wing',(s*.115*size,y,z),(.14*size,.062,.09*size),p['accent'],.009);o.rotation_euler.y=s*.18
 S.sphere('Body v3 bow knot',(0,y-.02,z),(.056,.06,.055),p['gold'],.005)

def shoes(p,width=.21,separation=.22):
 for s in [-1,1]:S.sphere('Body v3 worn shoe',(s*separation,-.07,.09),(width,.29,.10),S.INK,.01)

def rook(p):
 body([(.06,.38,.25),(.12,.47,.29),(.40,.57,.34),(.73,.59,.34),(1.00,.54,.30),(1.18,.43,.24),(1.38,.22,.17)],p,'compact barrel waistcoat')
 for s in [-1,1]:sleeve(s,p,.55,.55,.30,.19,True,.10 if s<0 else .04)
 cloth('Body v3 open workshirt',[(-.25,1.35),(.25,1.35),(.16,1.10),(0,.89),(-.16,1.10)],p['cream'])
 for s in [-1,1]:seam('Body v3 waistcoat piping',[(s*.24,1.34),(s*.13,1.02),(0,.80),(s*.10,.20)],p['trim'],.014)
 for z in [.77,.57,.37]:button(.035,z,p)
 pocket(p,.30,.71,.25);pocket(p,-.29,.62,.20)
 # An actual deep cloth patch, not a texture sticker.
 patch=S.box('Body v3 repaired elbow',(-.69,.015,.63),(.055,.28,.23),p['trim'],.045,.006);patch.rotation_euler.y=-.1
 for z in [.54,.62,.70]:S.curve('Body v3 large repair stitch',[(-.727,-.115,z),(-.727,-.04,z+.022)],p['cream'],.009)
 S.box('Body v3 red neckerchief knot',(.035,-.28,1.32),(.17,.13,.14),p['trim'],.035,.009)
 cloth('Body v3 scarf tail',[(.05,1.29),(.17,1.23),(.27,.99),(.13,1.05)],p['trim'],.07)
 seam('Body v3 short pocket chain',[(-.32,.68),(-.25,.49),(-.05,.55)],p['gold'],.012)
 shoes(p,.21,.23)

def lou(p):
 body([(.035,.34,.23,-.02),(.13,.38,.25,-.035),(.42,.33,.26,-.015),(.76,.30,.25),(1.08,.40,.25,.02),(1.26,.45,.23),(1.39,.23,.18)],p,'slender slouch coat')
 sleeve(-1,p,.47,.40,.21,.135,False,.09);sleeve(1,p,.45,.40,.36,.16,False,.0)
 lapels(p,.35,.16,.72)
 cloth('Body v3 sagging left coat hem',[(-.34,.59),(-.04,.52),(-.06,.05),(-.39,.10)],p['coat'],.026)
 seam('Body v3 dangling coat seam',[(-.26,.96),(-.27,.58),(-.34,.15)],p['trim'],.01)
 S.box('Body v3 crooked tie knot',(.015,front(0,1.20,.09),1.20),(.14,.10,.13),p['accent'],.03,.008)
 cloth('Body v3 loose uneven tie',[(-.05,1.15),(.065,1.15),(.14,.69),(.045,.58),(-.04,.70)],p['accent'],.08)
 seam('Body v3 tie stripe',[(-.015,.91),(.09,.94)],p['gold'],.018,.103)
 for z in [.48,.28]:button(.045,z,p,.031)
 pocket(p,.27,.82,.19,True)
 S.box('Body v3 patched left elbow',(-.525,-.03,.63),(.055,.21,.27),p['trim'],.035,.006)
 for z in [.52,.59,.66,.73]:S.curve('Body v3 clumsy elbow stitch',[(-.558,-.115,z),(-.558,-.05,z+.012)],p['cream'],.008)
 S.box('Body v3 lucky dice lapel pin',(-.24,front(-.24,1.10,.082),1.10),(.085,.05,.085),p['gold'],.018,.006)
 for x,z in [(-.26,1.08),(-.22,1.12)]:S.sphere('Body v3 pin pip',(x,front(x,z,.113),z),(.009,.006,.009),S.INK,0,16)
 shoes(p,.16,.18)

def vex(p):
 # Coils, throat and existing jewelry remain exactly as authored.
 verts=[];faces=[];cols=7;rows=9
 for j in range(rows):
  t=j/(rows-1);z=1.31-t*1.08
  for i in range(cols):
   u=i/(cols-1);x=-.30-.42*t+u*(.25+.24*t);y=-.17-.18*t-.035*math.sin(u*math.pi*4)*(t*.6+.4)
   verts.append((x,y,z+.035*math.sin(u*math.pi*3)))
 for j in range(rows-1):
  for i in range(cols-1):a=j*cols+i;faces.append((a,a+1,a+cols+1,a+cols))
 m=bpy.data.meshes.new('Body v3 folded fortune teller shawl');m.from_pydata(verts,[],faces);m.update();o=bpy.data.objects.new(m.name,m);bpy.context.collection.objects.link(o);m.materials.append(p['coat'])
 mod=o.modifiers.new('Soft silk thickness','SOLIDIFY');mod.thickness=.018
 for poly in m.polygons:poly.use_smooth=True
 for u in [0,.5,1]:
  pts=[]
  for j in range(rows):t=j/(rows-1);pts.append((-.30-.42*t+u*(.25+.24*t),-.195-.18*t,1.31-t*1.08+.035*math.sin(u*math.pi*3)))
  S.curve('Body v3 shawl gold piping',pts,p['gold'],.012)
 for i in range(9):
  x=-.72+i*.060;S.curve('Body v3 silk fringe',[(x,-.36,.24),(x+.018,-.38,.16),(x+.01,-.36,.09+(i%2)*.025)],p['gold'],.011)
  S.sphere('Body v3 fringe bead',(x+.01,-.36,.105+(i%2)*.025),(.021,.017,.025),p['gold'],.003,16)
 S.sphere('Body v3 shawl clasp',(-.25,-.22,1.26),(.080,.030,.075),p['gold'],.008)
 S.sphere('Body v3 garnet clasp',(-.25,-.253,1.26),(.049,.015,.049),p['accent'],.004)
 for i in range(3):
  S.curve('Body v3 layered coil chain',[(-.33,-.255,.95-i*.06),(-.03,-.29,.83-i*.065),(.24,-.23,.93-i*.055)],p['gold'],.010)
 for i in range(5):
  x=.25+i*.055;S.torus('Body v3 tail bangle',(x,.02,.27),.215,.018,p['gold'],(0,math.pi/2,0),.004)

def tony(p):
 body([(.05,.57,.34),(.17,.76,.43),(.44,.89,.48),(.73,.88,.46),(1.00,.75,.37),(1.21,.63,.29),(1.39,.33,.23)],p,'heavy tight jacket')
 for s in [-1,1]:sleeve(s,p,.74,.79,.29,.225,False,.055)
 lapels(p,.54,.26,.67,True)
 cloth('Body v3 stretched shirt wedge',[(-.10,.67),(.12,.67),(.13,.40),(-.02,.31),(-.13,.42)],p['cream'],.037)
 S.box('Body v3 thick tie knot',(0,front(0,1.18,.08),1.18),(.20,.10,.18),p['accent'],.045,.009)
 cloth('Body v3 broad tie',[(-.074,1.10),(.074,1.10),(.15,.76),(0,.64),(-.15,.76)],p['accent'],.081)
 button(.15,.51,p,.048);button(.08,.29,p,.045)
 for s in [-1,1]:
  for x in [.35,.53,.67]:seam('Body v3 strained pinstripe',[(s*x*.86,1.00),(s*x,.77),(s*x*1.07,.48),(s*x*.91,.18)],p['trim'],.008)
  seam('Body v3 cloth pull crease',[(s*.13,.52),(s*.32,.57),(s*.49,.60)],S.INK,.007)
 pocket(p,.46,.91,.25,True)
 seam('Body v3 substantial watch chain',[(.17,.52),(.43,.34),(.65,.56)],p['gold'],.019)
 S.torus('Body v3 heavy signet ring',(.77,-.426,.27),.048,.016,p['gold'],(math.pi/2,0,0),.004)
 shoes(p,.27,.31)

def fox(p):
 body([(.05,.29,.20),(.20,.35,.22),(.56,.31,.23),(.88,.32,.24),(1.17,.43,.25),(1.38,.20,.17)],p,'long narrow frock coat')
 for s in [-1,1]:
  sleeve(s,p,.43,.37,.24,.125,False,.015)
  S.patch('Body v3 long split coat tail',[(s*.05,.19,.67),(s*.30,.22,.65),(s*.40,.18,.06),(s*.11,.24,.16)],p['coat'])
 lapels(p,.34,.15,.88,True)
 for s in [-1,1]:cloth('Body v3 fitted waistcoat',[(s*.15,1.15),(s*.25,.96),(s*.22,.49),(s*.03,.37),(s*.025,.91)],p['trim'],.05)
 for z in [.82,.65,.48]:button(0,z,p,.025)
 cloth('Body v3 long silk cravat',[(-.08,1.24),(.08,1.24),(.075,1.07),(0,.94),(-.07,1.07)],p['accent'],.08)
 pocket(p,.27,.92,.17,True)
 seam('Body v3 elegant watch fob',[(-.23,.74),(-.17,.53),(.0,.56)],p['gold'],.010)
 for s in [-1,1]:
  for z in [.31,.35,.39]:S.sphere('Body v3 sleeve button',(s*.405,-.28,z),(.014,.009,.014),p['gold'],.002,16)
 shoes(p,.135,.16)

def frog(p):
 body([(.12,.50,.29),(.26,.75,.40),(.55,.85,.43),(.84,.79,.39),(1.09,.62,.29),(1.34,.30,.20)],p,'broad low bookkeeper vest')
 for s in [-1,1]:
  sleeve(s,p,.66,.69,.42,.17,True,.11)
  S.torus('Body v3 bookkeeper sleeve garter',(s*.73,-.03,.82),.174,.025,p['accent'],(0,0,0),.005)
  S.sphere('Body v3 bent frog haunch',(s*.54,.08,.21),(.32,.28,.20),p['skin'],.015)
  for k in [-1,0,1]:
   tube('Body v3 webbed frog toe',[(s*.57,-.10,.16),(s*.57+k*.095,-.28,.11),(s*.57+k*.13,-.40,.08)],[.072,.063,.035],p['skin'],.008)
 cloth('Body v3 accountant shirt',[(-.28,1.32),(.28,1.32),(.17,.95),(-.17,.95)],p['cream'])
 for s in [-1,1]:cloth('Body v3 low-cut waistcoat',[(s*.45,1.12),(s*.22,1.26),(s*.045,.94),(s*.04,.31),(s*.52,.42)],p['trim'],.044)
 bow(p,1.18,1.08)
 for z in [.84,.64,.44]:button(.025,z,p,.034)
 pocket(p,.45,.86,.23)
 S.box('Body v3 ledger pages',(-.83,-.12,.60),(.16,.27,.60),p['cream'],.012,.007)
 for x in [-.925,-.735]:S.box('Body v3 battered ledger cover',(x,-.115,.60),(.032,.30,.65),p['accent'],.017,.006)
 S.box('Body v3 ledger spine',(-.83,.035,.60),(.21,.045,.64),p['accent'],.016,.006)
 S.curve('Body v3 pocket pencil',[(.49,front(.49,.92,.075),.92),(.43,front(.43,1.22,.065),1.22)],p['gold'],.018)
 seam('Body v3 bookkeeper chain',[(.05,.70),(.29,.54),(.51,.72)],p['gold'],.012)

def owl(p):
 body([(.045,.29,.20),(.18,.35,.23),(.52,.33,.25),(.90,.36,.25),(1.19,.45,.23),(1.40,.23,.17)],p,'long professor coat')
 for s in [-1,1]:
  tube('Body v3 hanging academic sleeve',[(s*.25,.07,1.29),(s*.41,.06,1.21),(s*.49,.05,.93),(s*.51,-.04,.61)],[.12,.19,.18,.14],p['coat'])
  for j in range(4):
   o=S.sphere('Body v3 long wing feather',(s*(.43+j*.055),-.10,.51-j*.015),(.065,.105,.30-j*.025),p['skin'],.009);o.rotation_euler.y=s*.13
  cloth('Body v3 long satin facing',[(s*.34,1.23),(s*.19,1.35),(s*.08,.84),(s*.14,.18),(s*.27,.13),(s*.24,.81)],p['trim'],.04)
 cloth('Body v3 narrow scholar shirt',[(-.15,1.34),(.15,1.34),(.10,.96),(-.10,.96)],p['cream'],.055)
 bow(p,1.22,.75)
 for z in [.91,.75,.59,.43]:button(0,z,p,.026)
 pocket(p,.23,.85,.17)
 S.box('Body v3 professor pocket book',(.27,front(.27,.96,.032),.96),(.16,.07,.29),p['accent'],.012,.005)
 for z in [.88,1.02]:S.curve('Body v3 book spine band',[(.19,front(.27,.96,.077),z),(.35,front(.27,.96,.077),z)],p['gold'],.006)
 seam('Body v3 watch chain',[(-.05,.70),(-.21,.55),(-.28,.71)],p['gold'],.010)
 S.sphere('Body v3 old scholar watch',(-.28,front(-.28,.73,.06),.73),(.066,.023,.066),p['gold'],.006)
 for s in [-1,1]:
  for j in [-1,0,1]:tube('Body v3 owl talon',[(s*.20,.0,.18),(s*.20+j*.045,-.12,.085),(s*.20+j*.065,-.20,.06)],[.035,.026,.012],p['gold'],.005)

def octopus(p):
 body([(.43,.56,.33),(.55,.71,.38),(.81,.70,.37),(1.05,.56,.30),(1.27,.36,.24),(1.40,.23,.18)],p,'soft cropped rounded jacket')
 # Eight separately authored limbs; front pairs gesture at different heights.
 arm_paths=[
  [(-.42,.03,.79),(-.72,-.06,.70),(-.98,-.12,.90),(-1.02,-.11,1.14),(-.90,-.12,1.19)],
  [(.42,.03,.79),(.73,-.06,.65),(1.01,-.13,.76),(1.09,-.10,.99),(.99,-.11,1.10)],
  [(-.34,-.17,.57),(-.58,-.32,.35),(-.79,-.40,.35),(-.85,-.40,.53),(-.77,-.41,.61)],
  [(.34,-.17,.57),(.58,-.31,.30),(.80,-.42,.22),(.93,-.43,.34),(.85,-.43,.47)],
  [(-.30,.18,.60),(-.64,.36,.35),(-.99,.44,.15),(-1.06,.43,.32),(-.98,.40,.43)],
  [(.30,.18,.60),(.66,.36,.35),(1.00,.45,.12),(1.08,.43,.24),(1.01,.40,.37)],
  [(-.16,.26,.54),(-.33,.59,.24),(-.40,.73,.10),(-.24,.79,.08),(-.14,.78,.18)],
  [(.16,.26,.54),(.33,.59,.24),(.43,.74,.10),(.58,.77,.11),(.62,.73,.25)]
 ]
 sucker=S.mat('Body v3 soft lilac suckers','cba0bd')
 for i,pts in enumerate(arm_paths):
  tube('Body v3 expressive octopus arm '+str(i),pts,[.155,.13,.102,.066,.022],p['skin'],.012)
  if i<4:
   a=pts[1];S.sphere('Body v3 flared tentacle cuff',a,(.17,.15,.145),p['trim'],.009)
   for j in [2,3]:
    x,y,z=pts[j];S.sphere('Body v3 suction cup',(x,y-.09,z),(.045,.027,.048),sucker,.005,20)
 lapels(p,.41,.19,.87);bow(p,1.23,1.10)
 for x in [-.15,.15]:
  for z in [.73,.55]:button(x,z,p,.034)
 seam('Body v3 rounded jacket hem',[(-.55,.52),(-.28,.46),(0,.44),(.28,.46),(.55,.52)],p['trim'],.018)

def rooster(p):
 body([(.05,.28,.20),(.23,.34,.23),(.58,.32,.25),(.90,.45,.27),(1.14,.64,.29),(1.32,.54,.24),(1.42,.25,.18)],p,'top-heavy showman cutaway')
 for s in [-1,1]:
  tube('Body v3 showman shoulder sleeve',[(s*.37,.05,1.27),(s*.56,.03,1.20),(s*.72,.02,1.05),(s*.58,-.09,.71),(s*.48,-.20,.44)],[.14,.21,.19,.145,.13],p['coat'])
  for j in range(3):
   o=S.sphere('Body v3 showman wing finger',(s*(.43+j*.055),-.29,.30+j*.025),(.063,.09,.21),p['skin'],.008);o.rotation_euler.y=s*.28
  for j in range(4):
   x=s*(.39+j*.10);S.patch('Body v3 flared shoulder feather',[(x-.09,-.16,1.35),(x+.09,-.16,1.34),(x+s*.09,-.19,1.06-j*.035)],p['cream'])
  S.sphere('Body v3 gold epaulette',(s*.61,-.005,1.20),(.23,.18,.07),p['gold'],.007)
  for j in range(4):S.curve('Body v3 epaulette fringe',[(s*(.47+j*.085),-.14,1.19),(s*(.48+j*.085),-.15,1.05)],p['gold'],.012)
  S.patch('Body v3 split swallowtail',[(s*.12,.16,.71),(s*.35,.18,.63),(s*.43,.20,.03),(s*.11,.23,.15)],p['coat'])
 cloth('Body v3 scarlet showman vest',[(-.23,1.30),(.23,1.30),(.20,.68),(0,.49),(-.20,.68)],p['accent'],.045)
 for s in [-1,1]:seam('Body v3 showman gold braid',[(s*.38,1.22),(s*.26,1.00),(s*.20,.69),(s*.30,.47)],p['gold'],.016,.069)
 bow(p,1.21,.85)
 for z in [.94,.78,.62]:button(0,z,p,.028)
 pocket(p,.30,.92,.18,True)
 for s in [-1,1]:
  for j in [-1,0,1]:tube('Body v3 rooster talon',[(s*.19,.015,.18),(s*.20+j*.06,-.12,.10),(s*.20+j*.095,-.23,.07)],[.035,.027,.012],p['gold'],.005)

def dorian(p):
 body([(.06,.36,.23),(.24,.43,.26),(.59,.37,.255),(.89,.46,.29),(1.15,.67,.31),(1.28,.66,.27),(1.41,.25,.18)],p,'structured shoulders trim waist')
 sleeve(-1,p,.64,.55,.31,.17,False,.0);sleeve(1,p,.63,.45,.48,.165,False,.03)
 lapels(p,.52,.21,.73,True)
 cloth('Body v3 open wolf collar',[(-.15,1.36),(.15,1.36),(0,1.04)],p['skin'],.06)
 for s in [-1,1]:cloth('Body v3 pressed open shirt collar',[(s*.16,1.38),(s*.33,1.23),(s*.15,1.02),(s*.055,1.13)],p['cream'],.08)
 seam('Body v3 fine gold neck chain',[(-.13,1.31),(0,1.13),(.13,1.31)],p['gold'],.009,.10)
 for s in [-1,1]:seam('Body v3 athletic jacket dart',[(s*.45,1.06),(s*.26,.67),(s*.32,.29)],p['trim'],.008)
 button(.035,.60,p,.034);button(.035,.39,p,.032)
 pocket(p,.39,1.00,.22,True)
 S.box('Body v3 square gold wristwatch',(-.56,-.32,.41),(.15,.055,.105),p['gold'],.023,.005)
 S.box('Body v3 wristwatch dark dial',(-.56,-.352,.41),(.095,.014,.070),p['coat'],.014,0)
 for z in [.45,.49,.53]:S.sphere('Body v3 three cuff buttons',(.54,-.26,z),(.016,.01,.016),p['gold'],.002,16)
 shoes(p,.17,.20)

BUILD={'Rook':rook,'LuckyLou':lou,'MadameVex':vex,'BigTony':tony,'Fox':fox,'Frog':frog,'Owl':owl,'Octopus':octopus,'Rooster':rooster,'Dorian':dorian}

def run(cid):
 source=ROOT/'ArtSource'/f'{cid}.blend';before=hashlib.sha256(source.read_bytes()).hexdigest()
 bpy.ops.wm.open_mainfile(filepath=str(source));bpy.context.view_layer.update()
 fixed={o.name:fingerprint(o) for o in bpy.context.scene.objects if o.type in ['MESH','CURVE'] and top(o)>1.45}
 deleted=[]
 if cid!='MadameVex':
  # Retain species tail silhouettes and every object intersecting the fixed head/neck band.
  def keep_lower(o):
   name=o.name.lower()
   # Whole words preserve animal tails, not old "tailored" coats. Anatomical neck
   # meshes already intersect the independently fingerprinted z>1.45 band.
   # Neckwear is deliberately rebuilt with the new garment, never retained here.
   return re.search(r'\b(?:tail|monocle)\b',name) is not None
  doomed=[o for o in bpy.context.scene.objects if o.type in ['MESH','CURVE'] and top(o)<=1.45 and not keep_lower(o)]
  for o in doomed:deleted.append(o.name);bpy.data.objects.remove(o,do_unlink=True)
 p=palette(cid);BUILD[cid](p);bpy.context.view_layer.update()
 for name,digest in fixed.items():
  assert name in bpy.data.objects and fingerprint(bpy.data.objects[name])==digest, 'Protected head/neck changed: '+name
 assert hashlib.sha256(source.read_bytes()).hexdigest()==before,'Original source was changed'
 s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH';s.render.resolution_x=s.render.resolution_y=768;s.render.resolution_percentage=100
 s.render.film_transparent=True;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA';s.display.render_aa='32'
 s.view_settings.view_transform='Standard';s.view_settings.look='None'
 sh=s.display.shading;sh.light='FLAT';sh.color_type='MATERIAL';sh.show_shadows=True;sh.show_cavity=True;sh.cavity_type='BOTH';sh.show_object_outline=True;sh.show_backface_culling=True
 cam=s.camera
 if not cam:
  data=bpy.data.cameras.new('Sprite camera');cam=bpy.data.objects.new('Sprite camera',data);bpy.context.collection.objects.link(cam);s.camera=cam
 cam.data.type='ORTHO';cam.data.ortho_scale=3.25
 def view(a):
  angle=math.radians(a*45);cam.location=(6*math.sin(angle),-6*math.cos(angle),2.15);cam.rotation_euler=(Vector((0,0,1.48))-cam.location).to_track_quat('-Z','Y').to_euler()
 view(0);bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'sources'/f'{cid}.blend'),compress=True)
 folder=OUT/'proofs'/cid;folder.mkdir(parents=True,exist_ok=True)
 s.render.resolution_x=s.render.resolution_y=512
 for a in [0,1,2]:
  view(a);s.render.filepath=str(folder/f'angle{a}.png');bpy.ops.render.render(write_still=True);print('BODY_PROOF '+cid+'/'+str(a),flush=True)
 record={'character':cid,'design':DESIGNS[cid],'source_original':os.path.relpath(source,ROOT),'source_original_sha256':before,'source_staged':os.path.relpath(OUT/'sources'/f'{cid}.blend',ROOT),'protected_object_count':len(fixed),'protected_objects_sha256':fixed,'removed_lower_objects':deleted,'scope':'Original geometry and wardrobe only. Face and all original objects crossing z=1.45 unchanged.'}
 (folder/'body-manifest.json').write_text(json.dumps(record,indent=2),encoding='utf-8')
 print('BODY_COMPLETE '+cid,flush=True)

if __name__=='__main__':
 (OUT/'sources').mkdir(parents=True,exist_ok=True);(OUT/'proofs').mkdir(parents=True,exist_ok=True)
 sys.stdout=open(OUT/'build.log','w',encoding='utf-8',buffering=1);sys.stderr=sys.stdout
 bpy.context.preferences.filepaths.save_version=0
 selected=[x for x in ARGS.ids if x in IDS] or IDS
 for cid in selected:run(cid)
 print('ALL_BODY_PROOFS_COMPLETE',flush=True)
