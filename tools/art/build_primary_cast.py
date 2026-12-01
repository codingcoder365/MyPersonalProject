"""Build the original principal Liars Den cast; no external assets required.
blender --background --factory-startup --python build_primary_cast.py
Append -- --preview for one front view of each character, or -- Rook etc.
"""
import bpy, math, os, sys, traceback
sys.path.insert(0,os.path.dirname(__file__))
import blender_style as S
LOG=os.path.join(os.environ.get('TEMP','.'),'liarsden_primary_cast.log')
sys.stdout=open(LOG,'w',encoding='utf8',buffering=1);sys.stderr=sys.stdout
sys.excepthook=lambda et,ev,tb:traceback.print_exception(et,ev,tb)

def chain(name,points,material,thickness=.025):return S.curve(name,points,material,thickness)

def tube(name,points,material,thickness=.20):
    o=S.curve(name,points,material,thickness)
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    for other in bpy.context.selected_objects:
        if other!=o:other.select_set(False)
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;S.outline(o,.018)
    return o

def tony():
    S.setup('BigTony')
    skin=S.mat('Tony rose skin','d6949b');snout=S.mat('Snout soft rose','e6a1ac')
    inner=S.mat('Ear inner wine pink','b95c73');suit=S.mat('Tony midnight suit','37445e')
    lapel=S.mat('Tony satin lapels','51617d');red=S.mat('Tony brick tie','a23845')
    gold=S.mat('Tony brass','dfac56');stripe=S.mat('Tony chalk pinstripe','768293')
    S.sphere('Impossibly broad tailored jacket',(0,.06,.68),(.76,.37,.72),suit,.025)
    for sign in [-1,1]:
        arm=S.sphere('Huge sleeve',(sign*.72,.02,.65),(.23,.29,.53),suit,.022)
        arm.rotation_euler.y=sign*.12
        S.sphere('Starchy cuff',(sign*.61,-.28,.27),(.18,.12,.09),S.CREAM,.012)
        paw=S.sphere('Meaty pig fist',(sign*.60,-.38,.23),(.21,.14,.14),skin,.016)
        for d in [-.07,.02,.11]:S.curve('Knuckle line',[(sign*.60+d,-.51,.20),(sign*.60+d,-.52,.27)],inner,.012)
        for d in [-.1,0,.1]:S.curve('Sleeve pinstripe',[(sign*.73+d,-.245,.40),(sign*.77+d,-.275,.72),(sign*.67+d,-.22,1.0)],stripe,.008)
    S.patch('Broad crisp shirt',[(-.33,-.34,1.28),(.33,-.34,1.28),(0,-.41,.55)],S.CREAM)
    S.patch('Left power lapel',[(-.57,-.29,1.17),(-.27,-.40,1.30),(-.02,-.44,.60),(-.52,-.36,.98),(-.38,-.37,1.03)],lapel)
    S.patch('Right power lapel',[(.57,-.29,1.17),(.27,-.40,1.30),(.02,-.44,.60),(.52,-.36,.98),(.38,-.37,1.03)],lapel)
    S.curve('Lapel left ink',[(-.27,-.43,1.30),(-.02,-.465,.60),(-.52,-.38,.98)],S.INK,.014,True)
    S.curve('Lapel right ink',[(.27,-.43,1.30),(.02,-.465,.60),(.52,-.38,.98)],S.INK,.014,True)
    S.box('Fat tie knot',(0,-.39,1.18),(.20,.10,.19),red,.045)
    S.patch('Broad tie',[(-.075,-.42,1.09),(.075,-.42,1.09),(.14,-.45,.64),(0,-.46,.53),(-.14,-.45,.64)],red)
    for x in [-.49,-.33,.33,.49]:S.curve('Fine coat stripe',[(x,-.28,.23),(x,-.36,.55),(x*.97,-.34,.86)],stripe,.008)
    for z in [.43,.23]:S.sphere('Big jacket brass button',(.03,-.313,z),(.055,.025,.055),gold,.006)
    chain('Pocket watch chain',[(.09,-.407,.48),(.27,-.43,.33),(.48,-.31,.50)],gold,.018)
    S.patch('Square breast pocket',[(.36,-.335,.89),(.60,-.255,.91),(.58,-.28,.82),(.36,-.36,.80)],lapel)
    S.patch('White folded pocket square',[(.40,-.345,.90),(.41,-.345,1.05),(.48,-.323,.99),(.55,-.29,1.08),(.55,-.30,.91)],S.CREAM)
    S.sphere('Thick bull neck',(0,.02,1.38),(.35,.28,.24),skin,.017)
    S.sphere('Big Tony pig head',(0,0,2.00),(.61,.39,.53),skin,.026)
    for sign in [-1,1]:
        ear=S.sphere('Pointed pig ear',(sign*.48,.045,2.48),(.20,.11,.30),skin,.019)
        ear.rotation_euler.y=sign*.54
        inside=S.sphere('Pink ear interior',(sign*.48,-.062,2.49),(.125,.035,.21),inner,.006)
        inside.rotation_euler.y=sign*.54
        S.sphere('Heavy jowl',(sign*.35,-.19,1.79),(.27,.25,.29),skin,.018)
        S.eye('Tony '+str(sign),(sign*.265,-.343,2.18),(.143,.085,.125),(-.01,-.075,-.012),(.045,.024,.065))
        S.brow('Tony intimidating brow',[(sign*.265-.155,-.37,2.34),(sign*.265,-.425,2.33),(sign*.265+.15,-.37,2.31)],thickness=.053)
    S.sphere('Big pig snout',(0,-.47,1.94),(.33,.20,.22),snout,.021)
    for x in [-.125,.125]:
        nostril=S.sphere('Velvet oval nostril',(x,-.655,1.96),(.063,.029,.084),inner,.006)
        nostril.rotation_euler.y=-.16 if x<0 else .16
    S.mouth('Tony mumble',[(-.24,-.48,1.71),(-.05,-.59,1.66),(.21,-.49,1.70)],shocked_center=(0,-.59,1.67))
    tooth=S.box('One crooked tusk',(.20,-.48,1.73),(.11,.12,.21),S.CREAM,.04,.008);tooth.rotation_euler.y=-.28
    S.curve('Cheek scar',[(-.43,-.44,1.94),(-.45,-.44,1.79)],inner,.014)
    for z in [1.82,1.87,1.92]:S.curve('Scar stitch',[(-.475,-.45,z),(-.412,-.45,z+.01)],inner,.008)
    for x in [-.10,0,.10]:S.curve('Bristly haircut',[(x,-.01,2.50),(x+.04,-.03,2.65),(x+.09,-.04,2.62)],S.INK,.019)
    S.render('BigTony')

def rook():
    S.setup('Rook')
    fur=S.mat('Rook smoky grey fur','8e929d');muzzle=S.mat('Rook warm pale fur','d7d6c6')
    mask=S.mat('Rook charcoal mask','373643');inner=S.mat('Rook dusty pink ears','b57e85')
    vest=S.mat('Rook oxblood waistcoat','824356');seam=S.mat('Rook waistcoat piping','bc6b73')
    shirt=S.mat('Rook rolled cream shirt','e1ceb0');cap=S.mat('Rook slate cap','485f72')
    capSeam=S.mat('Rook cap seam','728995');gold=S.mat('Rook old gold','d8a553')
    S.sphere('Cream rolled shirt torso',(0,.06,.70),(.55,.31,.66),shirt,.021)
    S.sphere('Fitted oxblood waistcoat',(0,-.075,.64),(.49,.285,.61),vest,.019)
    for sign in [-1,1]:
        arm=S.sphere('Rolled up shirt sleeve',(sign*.51,0,.69),(.18,.23,.44),shirt,.017);arm.rotation_euler.y=sign*.16
        S.sphere('Folded cuff',(sign*.50,-.19,.39),(.18,.14,.12),shirt,.012)
        S.curve('Cuff fold',[(sign*.50-.13,-.31,.40),(sign*.50,-.34,.39),(sign*.50+.13,-.31,.40)],gold,.01)
        S.sphere('Grey raccoon paw',(sign*.48,-.28,.25),(.18,.14,.15),fur,.016)
        for d in [-.065,.01,.08]:S.curve('Raccoon finger crease',[(sign*.48+d,-.418,.21),(sign*.48+d,-.425,.28)],mask,.009)
    S.patch('Cream v shirt',[(-.23,-.36,1.29),(.23,-.36,1.29),(0,-.402,.76)],shirt)
    for sign in [-1,1]:
        S.patch('Pointed waistcoat lapel',[(sign*.29,-.33,1.22),(sign*.16,-.405,1.26),(0,-.43,.73),(sign*.31,-.37,.93)],vest)
        S.curve('Contrasting waistcoat edge',[(sign*.16,-.425,1.26),(0,-.45,.73),(sign*.31,-.39,.93)],seam,.012,True)
    for z in [.66,.48,.30]:S.sphere('Waistcoat button',(0,-.36,z),(.031,.021,.031),gold,.005)
    chain('Rook pocket chain',[(-.32,-.31,.63),(-.24,-.4,.42),(-.05,-.39,.48)],gold,.012)
    S.patch('Pocket welt',[(.20,-.335,.59),(.40,-.27,.62),(.39,-.29,.56),(.20,-.35,.53)],seam)
    S.patch('Tucked playing card',[(.25,-.35,.62),(.24,-.35,.79),(.37,-.31,.79),(.37,-.31,.63)],S.CREAM)
    S.sphere('Card red pip',(.30,-.36,.72),(.027,.008,.03),seam,0)
    S.sphere('Raccoon neck',(0,.01,1.34),(.23,.22,.25),fur,.015)
    S.sphere('Broad raccoon face',(0,0,1.96),(.48,.32,.50),fur,.022)
    for sign in [-1,1]:
        e=S.sphere('Raccoon pointed round ear',(sign*.37,.01,2.40),(.22,.12,.26),mask,.017);e.rotation_euler.y=sign*.22
        e=S.sphere('Raccoon inner ear',(sign*.37,-.11,2.41),(.13,.028,.17),inner,.006);e.rotation_euler.y=sign*.22
        S.sphere('Eye mask patch',(sign*.205,-.29,2.05),(.24,.105,.225),mask,.009)
        S.eye('Rook '+str(sign),(sign*.205,-.378,2.08),(.127,.055,.145),(.025,-.055,0),(.045,.02,.067))
        S.brow('Rook sly eyebrow',[(sign*.205-.13,-.36,2.27),(sign*.205,-.39,2.29),(sign*.205+.12,-.35,2.28)],thickness=.029)
        S.sphere('Pale cheek ruff',(sign*.29,-.16,1.76),(.23,.19,.23),muzzle,.015)
        for k in range(2):
            t=S.sphere('Cheek fur spear',(sign*(.38+k*.055),-.09,1.86-k*.13),(.105,.12,.19),fur,.012)
            t.rotation_euler.y=sign*(.8+k*.15)
    S.sphere('Raccoon tapered muzzle',(0,-.36,1.77),(.245,.24,.17),muzzle,.017)
    S.sphere('Soft black raccoon nose',(0,-.576,1.82),(.11,.067,.073),mask,.011)
    S.sphere('Nose tiny highlight',(-.026,-.637,1.846),(.029,.01,.012),muzzle,0)
    S.mouth('Rook grin',[(-.17,-.515,1.70),(0,-.57,1.66),(.18,-.49,1.73)],shocked_center=(0,-.567,1.65))
    for sign in [-1,1]:
        for k in range(2):S.curve('Short raccoon whisker',[(sign*.17,-.49,1.79-k*.045),(sign*.43,-.39,1.82-k*.09)],mask,.008)
    S.box('Rook red neckerchief knot',(.045,-.43,1.27),(.17,.12,.15),seam,.04)
    S.patch('Rook neckerchief flap',[(.04,-.45,1.25),(.15,-.45,1.20),(.26,-.45,.96),(.12,-.46,1.02)],seam)
    capbase=S.sphere('Slouched newsboy cap',(0,.015,2.49),(.49,.32,.22),cap,.019)
    capbase.rotation_euler.y=-.09
    brim=S.sphere('Newsboy visor',(.025,-.25,2.42),(.44,.28,.05),cap,.015);brim.rotation_euler.y=-.09
    for x in [-.27,0,.27]:S.curve('Cap sewn panel',[(x*.8,.24,2.54),(x,-.02,2.67),(x*.8,-.26,2.50)],capSeam,.009)
    S.sphere('Cap top covered button',(0,.015,2.705),(.04,.04,.022),cap,.006)
    # The raised tail consists of distinct rings, so every direction reads as raccoon.
    pts=[(.32,.25,.22),(.61,.23,.18),(.81,.19,.37),(.86,.15,.65),(.78,.13,.90),(.62,.14,1.03)]
    tail=tube('Raccoon striped tail',pts,fur,.115)
    tail.data.materials.append(mask)
    for poly in tail.data.polygons:
        z=sum(tail.data.vertices[i].co.z for i in poly.vertices)/len(poly.vertices)
        poly.material_index=1 if (.26<z<.39 or .57<z<.70 or .88<z<.99) else 0
    S.sphere('Round tail tip',pts[-1],(.113,.113,.113),fur,.015)
    S.render('Rook')

def vex():
    S.setup('MadameVex')
    jade=S.mat('Vex jade scales','427d6a');jadeLight=S.mat('Vex mint highlights','70aa89')
    belly=S.mat('Vex golden belly','d7c78f');pink=S.mat('Vex plum silk','8f426e')
    fold=S.mat('Vex turban rose folds','bb6991');gold=S.mat('Vex antique gold','e0b85c')
    ruby=S.mat('Vex ruby jewel','b62f58');lip=S.mat('Vex lipstick','91364e')
    # Three broad overlapping coils make a different silhouette from clothed mammals.
    S.sphere('Snake broad bottom coil',(0,.08,.26),(.73,.40,.24),jade,.024)
    S.sphere('Snake middle coil',(-.10,.04,.56),(.60,.34,.24),jade,.021)
    S.sphere('Snake lifted coil',(.10,.06,.84),(.47,.30,.24),jade,.019)
    S.sphere('Bottom belly band',(0,-.284,.24),(.56,.055,.13),belly,.008)
    S.sphere('Middle belly band',(-.10,-.274,.54),(.45,.045,.12),belly,.007)
    tube('Sinuous rising snake neck',[(.10,.07,.80),(-.16,.08,1.15),(-.06,.07,1.49),(.08,.04,1.81)],jade,.235)
    for z,x in [(1.01,-.04),(1.17,-.12),(1.34,-.11),(1.51,-.02),(1.67,.055)]:
        S.sphere('Segmented golden throat',(x,-.165,z),(.17,.045,.105),belly,.006)
        S.curve('Throat scale crease',[(x-.13,-.206,z-.05),(x,-.225,z-.065),(x+.13,-.206,z-.05)],gold,.008)
    tube('Coiled tail flourish',[(.43,.15,.25),(.78,.1,.28),(.90,.06,.53),(.85,0,.72),(.71,-.04,.76)],jade,.09)
    S.sphere('Elegant rounded tail tip',(.71,-.04,.76),(.09,.09,.09),jade,.012)
    S.sphere('Vex broad snake head',(.06,.0,1.98),(.49,.33,.39),jade,.023)
    S.sphere('Vex graceful jaw',(.06,-.25,1.81),(.36,.21,.16),jadeLight,.015)
    for sign in [-1,1]:
        x=.06+sign*.205
        S.eye('Vex '+str(sign),(x,-.282,2.04),(.145,.065,.15),(.015,-.06,-.005),(.035,.02,.083))
        S.brow('Arched diva eyebrow',[(x-.14,-.29,2.22),(x-.01,-.35,2.27),(x+.14,-.29,2.24)],thickness=.025)
        for k in range(3):
            xx=x+sign*(.10+k*.015)
            S.curve('Diva long eyelash',[(xx,-.344,2.12-k*.025),(xx+sign*(.06+.01*k),-.32,2.21-k*.03)],S.INK,.009)
        S.sphere('Small nostril',(.06+sign*.12,-.429,1.88),(.021,.01,.014),jade,0)
    S.mouth('Vex sly lips',[(-.15,-.403,1.77),(.06,-.46,1.735),(.28,-.399,1.79)],shocked_center=(.06,-.46,1.73))
    S.curve('Painted lower lip',[(-.025,-.46,1.727),(.065,-.472,1.714),(.14,-.45,1.736)],lip,.022)
    # Turban wraps overlap as soft colored rolls; center brooch and plume give personality.
    S.sphere('Plum silk turban',(.06,.035,2.39),(.50,.35,.28),pink,.02)
    for j in range(4):
        z=2.26+j*.07
        S.curve('Sweeping silk turban fold',[(-.39,-.11,z+.06),(-.20,-.30,z+.04),(.08,-.345,z+.015),(.34,-.26,z+.10),(.48,-.08,z+.15)],fold,.036)
    knot=S.sphere('Turban front twist',(.065,-.337,2.43),(.125,.085,.18),pink,.013);knot.rotation_euler.y=.3
    jewel=S.sphere('Turban gold brooch',(.065,-.422,2.40),(.090,.035,.12),gold,.009)
    S.sphere('Large ruby in brooch',(.065,-.456,2.40),(.055,.02,.083),ruby,.005)
    S.sphere('Ruby glint',(.048,-.477,2.44),(.014,.008,.020),S.CREAM,0)
    feather=S.sphere('Peacock plume',(.32,.02,2.75),(.105,.045,.27),jadeLight,.009);feather.rotation_euler.y=.25
    feather=S.sphere('Peacock plum eye',(.33,-.025,2.80),(.055,.018,.12),pink,.006);feather.rotation_euler.y=.25
    S.curve('Feather spine',[(.23,-.03,2.51),(.33,-.055,2.79),(.39,-.02,2.97)],gold,.009)
    for sign in [-1,1]:
        x=.06+sign*.49
        S.sphere('Ruby ear stud',(x,-.04,2.02),(.045,.04,.05),ruby,.006)
        S.torus('Large gold hoop earring',(x,-.045,1.86),.11,.024,gold,(math.pi/2,0,0))
        S.sphere('Earring pearl drop',(x,-.045,1.71),(.045,.037,.055),S.CREAM,.005)
    for i in range(9):
        a=math.pi*(.12+.76*i/8)
        S.sphere('Statement necklace pearl',(.04+.27*math.cos(a),-.08-.21*math.sin(a),1.64-.16*math.sin(a)),(.037,.03,.045),gold,.005,20)
    S.sphere('Necklace ruby pendant',(.04,-.302,1.42),(.062,.03,.085),ruby,.008)
    # Fan of tarot-like cards carried by a raised little coil.
    tube('Fan holding coil',[(-.32,.02,.63),(-.53,-.02,.83),(-.50,-.10,1.01)],jade,.085)
    for i,color in enumerate([pink,jadeLight,fold]):
        card=S.box('Painted fan card',(-.53+i*.10,-.155,1.03+i*.025),(.15,.04,.30),S.CREAM,.02,.006)
        card.rotation_euler.y=(i-1)*-.25
        S.sphere('Fan card jewel',(-.53+i*.10,-.182,1.07+i*.025),(.035,.01,.05),color,0)
    S.render('MadameVex')

selected=[x for x in ['BigTony','Rook','MadameVex'] if x in sys.argv]
for name,fn in [('BigTony',tony),('Rook',rook),('MadameVex',vex)]:
    if not selected or name in selected:
        print('BUILDING '+name,flush=True);fn()
print('PRIMARY_CAST_COMPLETE',flush=True)
