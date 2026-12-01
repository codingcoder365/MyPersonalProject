"""Original Liar's Den selectable animal gamblers, modeled and baked in Blender.

Hidden headless Blender: --background --factory-startup --python this_file.py --
  --ids Fox Frog ... [--preview]
Source scenes are editable .blend files; runtime assets are transparent PNGs.
"""
import bpy, math, os, sys, argparse, traceback
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import blender_style as S

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
IDS = ['Fox', 'Frog', 'Owl', 'Bear', 'Octopus', 'Rooster', 'Unicorn', 'Wolf', 'Monkey', 'Devil']
parser = argparse.ArgumentParser()
parser.add_argument('--ids', nargs='+', choices=IDS, default=IDS)
parser.add_argument('--preview', action='store_true')
args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
os.makedirs(os.path.join(ROOT, 'ArtSource'), exist_ok=True)
log = os.path.join(ROOT, 'ArtSource', 'avatar_roster_' + '_'.join(args.ids) + '.log')
sys.stdout = open(log, 'w', encoding='utf-8', buffering=1)
sys.stderr = sys.stdout
sys.excepthook = lambda et, ev, tb: traceback.print_exception(et, ev, tb)


def palette(**colors):
    return {name: S.mat(name.replace('_', ' ').title(), color) for name, color in colors.items()}


def ball(name, pos, size, material, line=.016, rotation=None):
    obj = S.sphere(name, pos, size, material, line=line)
    if rotation: obj.rotation_euler = rotation
    return obj


def cone(name, pos, bottom, top, height, material, rotation=None):
    """Soft 3D cones give ears, horns and plumage readable silhouettes at every view."""
    bpy.ops.mesh.primitive_cone_add(vertices=40, radius1=bottom, radius2=top, depth=height, location=pos)
    obj = bpy.context.object; obj.name = name
    obj.data.materials.append(material)
    for face in obj.data.polygons: face.use_smooth = True
    bevel = obj.modifiers.new('Soft tip and edges', 'BEVEL'); bevel.width=.015; bevel.segments=2
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    if hasattr(S, 'outline'): S.outline(obj, .014)
    if rotation: obj.rotation_euler=rotation
    return obj


def tapered(name, points, radii, material):
    """Curved, capped tapered horn/tail, independent of the camera direction."""
    # Interpolate the centerline so silhouettes curl instead of forming elbows.
    control=[Vector(p) for p in points]; smooth=[]; widths=[]
    for i in range(len(control)-1):
        a=control[max(i-1,0)];b=control[i];c=control[i+1];d=control[min(i+2,len(control)-1)]
        for step in range(6):
            t=step/6; smooth.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
            widths.append(radii[i]+(radii[i+1]-radii[i])*t)
    smooth.append(control[-1]);widths.append(radii[-1]);points=smooth;radii=widths
    verts=[]; faces=[]; n=12
    for i, co in enumerate(points):
        center=Vector(co)
        tangent=Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])
        tangent.normalize(); right=tangent.cross(Vector((0,1,0))).normalized()
        if right.length < .1: right=tangent.cross(Vector((1,0,0))).normalized()
        up=tangent.cross(right).normalized()
        for j in range(n):
            a=j*math.tau/n; verts.append(center+radii[i]*(right*math.cos(a)+up*math.sin(a)))
    faces.append(tuple(reversed(range(n))))
    for i in range(len(points)-1):
        for j in range(n):
            a=i*n+j;b=i*n+(j+1)%n;faces.append((a,b,b+n,a+n))
    faces.append(tuple((len(points)-1)*n+j for j in range(n)))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);mesh.materials.append(material)
    for face in mesh.polygons:face.use_smooth=True
    if hasattr(S,'outline'):S.outline(obj,.012)
    return obj


def ear(name, x, z, fur, lining, size=.24, lean=0):
    obj=cone(name,(x,.02,z),size,.018,size*2.4,fur,(0,lean,0))
    S.patch(name+' lining',[(x-size*.66,-.155,z-size*.7),(x+size*.66,-.155,z-size*.7),(x+lean*.3,-.105,z+size*.85)],lining)
    return obj


def jacket(p, width=.59, style='lapel', tie=True, hands=True):
    ball('Tailored jacket',(0,.08,.68),(width,.33,.66),p['coat'],.022)
    for s in [-1,1]:
        ball('Bent jacket sleeve',(s*width*.92,-.015,.65),(.20,.25,.47),p['coat'],.018,(0,s*.14,s*.09))
        if hands:
            ball('Ivory shirt cuff',(s*width*.76,-.25,.31),(.16,.10,.085),p['cream'],.010)
            ball('Resting hand',(s*width*.78,-.34,.23),(.18,.13,.12),p['skin'],.013)
    S.patch('Shirt bib',[(-.24,-.30,1.29),(.24,-.30,1.29),(.20,-.35,.67),(-.20,-.35,.67)],p['cream'])
    if style=='lapel':
        for s in [-1,1]:
            S.patch('Angular broad lapel',[(s*.43,-.24,1.23),(s*.18,-.38,1.27),(s*.02,-.40,.69),(s*.35,-.32,.96),(s*.26,-.35,1.08)],p['lapel'])
            S.curve('Lapel ink seam',[(s*.18,-.408,1.25),(s*.025,-.43,.72),(s*.34,-.35,.96)],p['ink'],.011,angular=True)
    else:
        for s in [-1,1]:
            S.patch('Waistcoat front',[(s*.40,-.27,1.17),(s*.15,-.37,1.24),(s*.045,-.41,.92),(s*.045,-.36,.30),(s*.42,-.28,.44)],p['lapel'])
    if tie:
        S.box('Crooked tie knot',(0,-.39,1.17),(.14,.08,.13),p['accent'],bevel=.03)
        S.patch('Loose tie',[(-.05,-.405,1.12),(.06,-.405,1.12),(.11,-.42,.76),(.03,-.42,.66),(-.045,-.42,.76)],p['accent'])
    for z in [.53,.34]:ball('Brass jacket button',(.02,-.27,z),(.042,.025,.042),p['gold'],.006)
    ball('Neck',(0,.02,1.38),(.22,.21,.27),p['skin'])


def bowtie(pos, p, size=1):
    x,y,z=pos
    for s in [-1,1]:
        ball('Butterfly bow tie',(x+s*.12*size,y,z),(.145*size,.06*size,.10*size),p['accent'],.010,(0,s*.15,s*.2))
    ball('Bow tie knot',pos,(.065*size,.075*size,.065*size),p['gold'],.007)


def face(p, eye_x=.21, eye_y=-.32, eye_z=2.13, size=(.15,.075,.17), mouth_y=-.39, mouth_z=1.77, mouth_width=.19):
    for s in [-1,1]:
        x=s*eye_x
        S.eye(('Left' if s<0 else 'Right')+' expressive eye',(x,eye_y,eye_z+.015*(s==1)),size=size,pupil_offset=(.018,-size[1]*.86,-.006))
        S.brow(('Left' if s<0 else 'Right')+' crooked brow',[(x-.13,eye_y-.025,eye_z+size[2]+.05),(x,eye_y-.065,eye_z+size[2]+.07),(x+.13,eye_y-.025,eye_z+size[2]+(.03 if s<0 else .10))],p['ink'])
    w=mouth_width;z=mouth_z;y=mouth_y
    S.mouth('Knowing crooked smile',[(-w,y+.05,z+.025),(0,y,z-.025),(w,y+.035,z+.06)],
            worried_points=[(-w,y+.04,z-.035),(0,y,z+.035),(w,y+.035,z-.035)],
            smug_points=[(-w,y+.05,z),(0,y,z-.035),(w,y+.035,z+.095)],
            shocked_center=(0,y-.015,z))


def fox():
    p=palette(ink='241e29',skin='c96d42',cream='f6ddac',coat='294e4a',lapel='3e7969',accent='a53450',gold='d9a950',lining='cb8790',nose='493342')
    jacket(p,width=.56,style='vest')
    for s in [-1,1]:ear('Tall fox ear',s*.38,2.49,p['skin'],p['lining'],.225,s*.19)
    ball('Tapered fox skull',(0,0,1.99),(.46,.32,.52),p['skin'],.021)
    for s in [-1,1]:
        ball('Fox cream cheek',(s*.25,-.19,1.83),(.27,.22,.23),p['cream'],.012,(0,s*.22,s*.3))
        cone('Pointed cheek ruff',(s*.43,-.02,1.83),.19,.012,.46,p['skin'],(0,s*1.0,0))
    ball('Long cream muzzle',(0,-.37,1.79),(.24,.31,.16),p['cream'],.014)
    ball('Fox plum nose',(0,-.67,1.84),(.11,.07,.075),p['nose'],.009)
    face(p,eye_x=.205,eye_y=-.31,eye_z=2.11,mouth_y=-.61,mouth_z=1.69,mouth_width=.145)
    S.torus('Brass monocle',(.205,-.412,2.12),.17,.012,p['gold'],rotation=(math.pi/2,0,0))
    S.curve('Monocle chain',[(.35,-.37,2.06),(.47,-.32,1.68),(.31,-.36,1.18)],p['gold'],.009)
    tail=ball('Bushy fox tail',(.64,.30,.72),(.23,.24,.55),p['skin'],.022,(0,.46,0))
    ball('Cream tail tip',(.84,.28,1.13),(.19,.21,.25),p['cream'],.014,(0,.46,0))
    S.patch('Pocket silk',[(.32,-.26,.76),(.33,-.28,.93),(.40,-.28,.83),(.47,-.25,.92),(.48,-.25,.74)],p['accent'])


def frog():
    p=palette(ink='241e29',skin='81ab65',cream='f1e1bc',coat='7d6441',lapel='b6964f',accent='71476c',gold='d9ac58',light='afca80')
    jacket(p,width=.64,style='vest',tie=False)
    ball('Wide frog head',(0,0,1.91),(.64,.36,.40),p['skin'],.023)
    ball('Pale throat',(0,-.13,1.58),(.43,.27,.22),p['light'],.012)
    for s in [-1,1]:ball('Raised frog eye socket',(s*.34,-.035,2.24),(.25,.26,.28),p['skin'],.019)
    face(p,eye_x=.34,eye_y=-.28,eye_z=2.27,size=(.18,.085,.19),mouth_y=-.365,mouth_z=1.82,mouth_width=.42)
    for s in [-1,1]:ball('Tiny nostril',(s*.10,-.354,2.0),(.025,.014,.018),p['ink'],0)
    bowtie((0,-.4,1.22),p,1.2)
    visor=ball('Bookkeeper visor',(0,-.13,2.56),(.48,.35,.055),p['lapel'],.015,(-.10,0,.08))
    S.box('Visor head band',(0,.03,2.54),(.64,.43,.14),p['coat'],bevel=.06)
    S.curve('Watch chain',[(.05,-.35,.68),(.28,-.38,.54),(.48,-.29,.70)],p['gold'],.012)
    ball('Lily lapel badge',(-.33,-.35,1.08),(.075,.022,.065),p['light'],.007)


def owl():
    p=palette(ink='241e29',skin='8f6d5b',cream='f4dbad',coat='4c415d',lapel='71617f',accent='ae6655',gold='d7aa55',beak='bd8a43',light='bf9a72')
    jacket(p,width=.65,tie=False,hands=False)
    for s in [-1,1]:
        ball('Layered owl wing',(s*.55,-.03,.66),(.24,.27,.49),p['skin'],.018,(0,s*.15,s*.14))
        for i in range(3):ball('Wing flight feather',(s*(.48+i*.07),-.25,.45-i*.015),(.075,.07,.24),p['light'],.009,(0,s*.18,s*.1))
        ear('Owl ear plume',s*.43,2.48,p['skin'],p['light'],.17,s*.4)
    ball('Broad owl head',(0,.015,2.02),(.64,.33,.55),p['skin'],.024)
    for s in [-1,1]:ball('Cream facial disc',(s*.265,-.27,2.08),(.30,.15,.34),p['cream'],.014)
    face(p,eye_x=.27,eye_y=-.405,eye_z=2.16,size=(.165,.065,.18),mouth_y=-.40,mouth_z=1.71,mouth_width=.14)
    cone('Downturned owl beak',(0,-.43,1.90),.10,.005,.22,p['beak'],(math.pi,0,0))
    for s in [-1,1]:S.torus('Round professor spectacles',(s*.27,-.487,2.16),.205,.015,p['gold'],rotation=(math.pi/2,0,0))
    S.curve('Spectacle bridge',[(-.06,-.49,2.18),(0,-.51,2.21),(.06,-.49,2.18)],p['gold'],.014)
    bowtie((0,-.39,1.22),p,1.2)
    S.curve('Pocket watch chain',[(.07,-.32,.64),(.24,-.37,.48),(.43,-.30,.65)],p['gold'],.011)
    ball('Pocket watch',(.44,-.28,.65),(.085,.025,.085),p['gold'],.009)


def bear():
    p=palette(ink='241e29',skin='976b4e',cream='eed7af',coat='59405b',lapel='86627c',accent='bc6551',gold='d5a453',muzzle='c9a57e',nose='48303a')
    jacket(p,width=.75,tie=False)
    for s in [-1,1]:
        ball('Round bear ear',(s*.46,.01,2.43),(.23,.13,.24),p['skin'],.021)
        ball('Soft inner ear',(s*.46,-.105,2.43),(.14,.035,.14),p['muzzle'],.008)
    ball('Heavy bear head',(0,0,1.97),(.59,.36,.55),p['skin'],.024)
    ball('Plush bear muzzle',(0,-.36,1.80),(.32,.20,.23),p['muzzle'],.017)
    ball('Broad bear nose',(0,-.54,1.88),(.15,.075,.095),p['nose'],.010)
    face(p,eye_x=.24,eye_y=-.325,eye_z=2.13,size=(.14,.07,.14),mouth_y=-.535,mouth_z=1.70,mouth_width=.22)
    bowtie((0,-.405,1.23),p,1.35)
    cone('High roller fez',(.02,.06,2.60),.245,.20,.31,p['accent'],(0,.06,-.11))
    S.curve('Fez golden tassel',[(.02,.03,2.78),(.24,-.01,2.75),(.28,-.07,2.51)],p['gold'],.025)
    ball('Tassel tip',(.28,-.07,2.50),(.045,.045,.08),p['gold'],.009)
    for s in [-1,1]:S.torus('Chunky lucky ring',(s*.58,-.455,.25),.048,.014,p['gold'],rotation=(math.pi/2,0,0))


def octopus():
    p=palette(ink='241e29',skin='96729c',cream='f7dbbc',coat='4f6670',lapel='708d95',accent='bb5466',gold='d7a653',sucker='cba0bd')
    jacket(p,width=.58,tie=False,hands=False)
    # Eight actual curved arms retain a recognizable silhouette from the rear.
    for i in range(8):
        a=i*math.tau/8
        x=math.cos(a);y=math.sin(a)
        pts=[(x*.27,y*.22,.70),(x*.55,y*.38,.35),(x*.84,y*.53,.18),(x*.94,y*.60,.30),(x*.82,y*.58,.44)]
        tapered('Curled octopus arm '+str(i),pts,[.15,.13,.105,.075,.025],p['skin'])
        if y<.01:
            for j in range(3):
                ball('Soft suction cup',(x*(.49+j*.14),y*(.36+j*.08)-.075,.33-j*.045),(.045,.025,.04),p['sucker'],.006)
    ball('Pear shaped octopus mantle',(0,.015,2.04),(.61,.39,.64),p['skin'],.024)
    for s in [-1,1]:ball('Octopus cheek',(s*.33,-.25,1.78),(.23,.16,.22),p['skin'],.011)
    face(p,eye_x=.24,eye_y=-.355,eye_z=2.13,size=(.15,.075,.18),mouth_y=-.385,mouth_z=1.79,mouth_width=.17)
    bowtie((0,-.40,1.27),p,1.25)
    # The lounge singer's tiny silk bow breaks the smooth mantle silhouette.
    bowtie((.35,-.09,2.57),p,.9)
    for s in [-1,1]:ball('Brass collar stud',(s*.33,-.34,1.19),(.045,.025,.045),p['gold'],.006)


def rooster():
    p=palette(ink='241e29',skin='e4cfaa',cream='fff0cf',coat='304960',lapel='4d6b83',accent='b9474f',gold='d7a042',beak='dfa44c',tail='467a70')
    jacket(p,width=.57,tie=False,hands=False)
    for s in [-1,1]:ball('Cream wing hand',(s*.46,-.27,.31),(.18,.13,.24),p['skin'],.013,(0,s*.35,0))
    ball('Rooster head',(0,.005,2.02),(.43,.32,.51),p['skin'],.022)
    for x,h in [(-.23,.23),(0,.29),(.23,.20)]:ball('Scarlet comb',(x,.035,2.55),(.14,.12,h),p['accent'],.014,(0,x,0))
    for s in [-1,1]:
        S.patch('Pointed neck plumage',[(s*.42,-.16,1.75),(s*.30,-.31,1.30),(s*.19,-.34,1.48),(s*.08,-.37,1.22),(0,-.34,1.68)],p['cream'])
        ball('Red wattle',(s*.085,-.36,1.69),(.09,.07,.17),p['accent'],.010)
    face(p,eye_x=.185,eye_y=-.29,eye_z=2.13,size=(.14,.07,.17),mouth_y=-.48,mouth_z=1.86,mouth_width=.15)
    cone('Golden rooster beak',(0,-.46,1.94),.17,.012,.38,p['beak'],(math.pi/2,0,0))
    S.curve('Beak seam',[(-.13,-.46,1.90),(0,-.64,1.90),(.13,-.46,1.90)],p['ink'],.010)
    for i in range(3):
        tapered('Swept tail feather',[(.22,.28,.63),(.63+i*.09,.37,.91),(.69+i*.08,.41,1.40+i*.08),(.48+i*.10,.42,1.51+i*.07),(.40+i*.10,.42,1.47+i*.07)],[.045,.09,.10,.055,.003],p['tail'] if i%2==0 else p['accent'])
    bowtie((0,-.41,1.19),p,1.1)
    S.patch('Showman pocket square',[(.29,-.29,.73),(.32,-.29,.94),(.39,-.28,.84),(.48,-.25,.92),(.47,-.25,.71)],p['gold'])


def unicorn():
    p=palette(ink='241e29',skin='c2b1c8',cream='f4dfc2',coat='477770',lapel='73a295',accent='b5718c',gold='d6ae64',mane='816380',nose='8d6f91')
    jacket(p,width=.54,tie=False)
    ball('Slender unicorn neck',(0,.05,1.56),(.25,.25,.41),p['skin'],.018)
    for s in [-1,1]:ear('Slender horse ear',s*.28,2.40,p['skin'],p['accent'],.145,s*.15)
    ball('Long unicorn face',(0,.015,2.03),(.40,.32,.56),p['skin'],.022)
    ball('Long cream horse muzzle',(0,-.29,1.77),(.30,.27,.25),p['cream'],.016)
    for s in [-1,1]:ball('Horse nostril',(s*.14,-.53,1.82),(.04,.016,.024),p['nose'],.006)
    for i in range(5):ball('Swept violet mane lock',(-.29-i*.023,.10,2.43-i*.22),(.18,.27,.25),p['mane'],.014,(0,-.2,-.24))
    cone('Ivory spiral horn',(0,-.01,2.69),.095,.004,.47,p['cream'],(-.13,0,0))
    for z,r in [(2.52,.088),(2.61,.065),(2.70,.044),(2.79,.025)]:S.torus('Brass horn spiral',(0,-.015,z),r,.012,p['gold'])
    face(p,eye_x=.18,eye_y=-.285,eye_z=2.13,size=(.13,.065,.165),mouth_y=-.54,mouth_z=1.66,mouth_width=.18)
    for s in [-1,1]:
        for i in range(2):S.curve('Long eyelashes',[(s*(.25+i*.035),-.35,2.23),(s*(.31+i*.045),-.36,2.29)],p['ink'],.011)
    S.patch('Silk socialite scarf',[(-.23,-.35,1.31),(.26,-.34,1.28),(.21,-.42,1.07),(-.11,-.44,1.06),(-.25,-.38,1.18)],p['accent'])
    S.patch('Long silk scarf end',[(.07,-.43,1.12),(.24,-.40,1.10),(.33,-.41,.62),(.13,-.43,.73)],p['accent'])
    ball('Sunburst scarf brooch',(.10,-.47,1.14),(.06,.025,.06),p['gold'],.007)
    S.curve('Curled unicorn tail',[(.31,.29,.45),(.67,.30,.33),(.82,.29,.55),(.74,.27,.82)],p['mane'],.10)


def wolf():
    p=palette(ink='241e29',skin='84909e',cream='e4d9c0',coat='343c50',lapel='56647d',accent='9d5d55',gold='cba45b',muzzle='bbc0c6',nose='34303d')
    jacket(p,width=.64,tie=False)
    for s in [-1,1]:ear('Tall wolf ear',s*.39,2.49,p['skin'],p['muzzle'],.22,s*.22)
    ball('Shaggy wolf head',(0,0,2.00),(.48,.34,.52),p['skin'],.022)
    for s in [-1,1]:
        for i in range(2):cone('Jagged cheek fur',(s*(.36+i*.07),-.06,1.81+i*.14),.15,.01,.35,p['skin'],(0,s*(.9+i*.2),0))
        ball('Pale wolf cheek',(s*.23,-.20,1.84),(.23,.20,.22),p['muzzle'],.010)
    ball('Long wolf muzzle',(0,-.39,1.81),(.24,.33,.18),p['muzzle'],.016)
    ball('Wolf charcoal nose',(0,-.70,1.86),(.12,.075,.08),p['nose'],.010)
    face(p,eye_x=.205,eye_y=-.31,eye_z=2.13,size=(.13,.065,.145),mouth_y=-.64,mouth_z=1.69,mouth_width=.16)
    for i in range(3):cone('Slick spiky hair',(-.17+i*.16,.055,2.48),.115,.015,.26,p['skin'],(0,-.4,0))
    S.curve('Heavy gold chain',[(-.25,-.36,1.23),(0,-.47,1.02),(.25,-.36,1.23)],p['gold'],.024)
    ball('Lucky coin pendant',(0,-.48,1.02),(.08,.023,.08),p['gold'],.007)
    S.curve('Jacket diagonal zipper',[(-.21,-.375,1.08),(.04,-.39,.67),(.14,-.31,.28)],p['gold'],.009)
    ball('Wolf brush tail',(.61,.30,.71),(.20,.21,.51),p['skin'],.019,(0,.50,0))
    ball('Wolf dark tail tip',(.79,.29,1.10),(.16,.19,.22),p['coat'],.013,(0,.50,0))


def monkey():
    p=palette(ink='241e29',skin='89654f',cream='edd4a3',coat='684c65',lapel='ba9151',accent='b35f55',gold='d9ac5a',face='cda574',nose='825646')
    jacket(p,width=.56,style='vest')
    for s in [-1,1]:
        ball('Round monkey ear',(s*.49,.0,2.07),(.25,.13,.30),p['skin'],.022)
        ball('Warm inner ear',(s*.49,-.12,2.07),(.16,.03,.20),p['face'],.009)
    ball('Monkey head',(0,.01,2.04),(.46,.32,.53),p['skin'],.022)
    for s in [-1,1]:ball('Heart shaped face mask',(s*.175,-.26,2.11),(.24,.14,.30),p['face'],.010)
    ball('Rounded monkey muzzle',(0,-.34,1.78),(.30,.22,.23),p['face'],.015)
    ball('Small monkey nose',(0,-.43,1.94),(.10,.055,.055),p['nose'],.006)
    face(p,eye_x=.185,eye_y=-.365,eye_z=2.13,size=(.135,.065,.16),mouth_y=-.54,mouth_z=1.71,mouth_width=.21)
    for i in range(3):ball('Swept monkey pompadour',(-.19+i*.15,.02,2.50),(.14,.20,.19),p['skin'],.012,(0,-.3,-.2))
    S.curve('Questionable pencil behind ear',[(.49,-.02,2.18),(.57,-.01,2.52)],p['gold'],.025)
    cone('Pencil graphite point',(.59,-.01,2.57),.025,.002,.10,p['ink'],(0,.23,0))
    S.curve('Long curled monkey tail',[(.27,.29,.34),(.78,.28,.40),(.94,.25,.85),(.80,.23,1.11),(.62,.22,.98),(.71,.20,.83)],p['skin'],.063)
    S.torus('Grifter wrist watch',(-.44,-.36,.32),.085,.021,p['gold'],rotation=(math.pi/2,0,0))


def devil():
    p=palette(ink='241e29',skin='bd5b55',cream='f2d6aa',coat='4d3556',lapel='76516f',accent='b8864c',gold='dfb65f',nose='9d414b')
    jacket(p,width=.61,tie=False)
    ball('Elegant devil head',(0,.015,2.02),(.48,.33,.56),p['skin'],.022)
    for s in [-1,1]:
        tapered('Swept ivory horn',[(s*.34,.03,2.37),(s*.51,.05,2.53),(s*.54,.06,2.75),(s*.42,.05,2.89)],[.13,.10,.055,.003],p['cream'])
        S.patch('Pointed devil ear',[(s*.39,-.02,2.19),(s*.73,.04,2.31),(s*.52,-.04,1.99)],p['skin'])
        S.patch('Dark ear inset',[(s*.44,-.045,2.17),(s*.65,.015,2.25),(s*.52,-.065,2.07)],p['nose'])
    ball('Long devil nose',(0,-.33,1.99),(.11,.16,.14),p['nose'],.011)
    face(p,eye_x=.205,eye_y=-.30,eye_z=2.18,size=(.15,.07,.15),mouth_y=-.35,mouth_z=1.77,mouth_width=.25)
    for s in [-1,1]:cone('Comic ivory fang',(s*.15,-.362,1.74),.028,.002,.10,p['cream'],(math.pi,0,0))
    tapered('Pointed ink goatee',[(0,-.30,1.69),(0,-.26,1.54),(.04,-.23,1.47)],[.10,.065,.004],p['ink'])
    bowtie((0,-.40,1.25),p,1.2)
    S.curve('Dealer watch chain',[(-.35,-.30,.71),(-.19,-.39,.51),(.01,-.36,.59)],p['gold'],.014)
    S.curve('Devil curling tail',[(-.27,.27,.30),(-.69,.26,.25),(-.92,.24,.51),(-.87,.23,.87)],p['skin'],.046)
    S.patch('Devil tail spade',[(-1.01,.21,.82),(-.87,.21,1.05),(-.72,.21,.82),(-.87,.21,.88)],p['skin'])


BUILDERS={'Fox':fox,'Frog':frog,'Owl':owl,'Bear':bear,'Octopus':octopus,'Rooster':rooster,'Unicorn':unicorn,'Wolf':wolf,'Monkey':monkey,'Devil':devil}
for character in args.ids:
    print('BUILD_START '+character,flush=True)
    S.setup(character)
    bpy.context.scene.render.resolution_x=bpy.context.scene.render.resolution_y=512
    BUILDERS[character]()
    S.render(character, expressions=['angle'] if args.preview else ['angle','blink','worried','smug','shocked'], angles=[0] if args.preview else range(8))
    print('CHARACTER_COMPLETE '+character,flush=True)
print('ROSTER_COMPLETE',flush=True)
