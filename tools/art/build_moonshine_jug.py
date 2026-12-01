"""Editable Blender study of the original runtime MoonshineView lathed jug.
Headless factory scene only; never touches the user's open Blender document.
Unity rebuilds its matching low-poly profile directly, avoiding another model import dependency.
"""
import bpy, math, os, sys
from mathutils import Vector
sys.path.insert(0,os.path.dirname(__file__))
import blender_style as style
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
WORK=os.environ.get('LIARSDEN_ART_WORK',os.path.join(ROOT,'work','moonshine'))
os.makedirs(WORK,exist_ok=True)
sys.stdout=open(os.path.join(WORK,'moonshine-jug.log'),'w',encoding='utf8',buffering=1);sys.stderr=sys.stdout
scene=style.setup('MoonshineJug');scene.render.resolution_x=scene.render.resolution_y=768
cream=style.mat('Worn salt-glaze ceramic','cbbb8d');brown=style.mat('Oxide shoulder glaze','634b34')
ink=style.mat('Label ink','26352e');cork=style.mat('Dry cork','917247');paper=style.mat('Old paper','e3d5ae')
def lathe(name,profile,material,sides=32):
    vs=[];fs=[]
    for r,z in profile:
        for i in range(sides):
            a=i*math.tau/sides;vs.append((math.cos(a)*r,math.sin(a)*r,z))
    for j in range(len(profile)-1):
        for i in range(sides):
            a=j*sides+i;b=j*sides+(i+1)%sides;fs.append((a,b,b+sides,a+sides))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vs,[],fs);mesh.update()
    ob=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(ob);ob.data.materials.append(material)
    for face in mesh.polygons:face.use_smooth=True
    return ob
lathe('Wheel-thrown jug belly',[(0,0),(.112,0),(.139,.015),(.155,.045),(.163,.10),(.168,.225),(.158,.285),(.143,.315),(.109,.35),(.067,.375),(0,.375)],cream)
lathe('Oxide-glazed shoulder and neck',[(0,.31),(.146,.31),(.139,.33),(.101,.36),(.062,.385),(.052,.412),(.052,.443),(.063,.449),(.063,.463),(.041,.466),(.037,.452),(.038,.419),(0,.419)],brown)
lathe('Unglazed foot ring',[(.102,.004),(.128,.007),(.136,.018),(.133,.027),(.119,.03)],brown)
stopper=lathe('Removable natural cork',[(0,-.023),(.034,-.023),(.039,.015),(.043,.019),(.043,.035),(.035,.040),(0,.040)],cork,20);stopper.location.z=.474
points=[]
for i in range(27):
    a=-math.pi*.52+i/26*math.pi*1.04;points.append((.113+math.cos(a)*.112,0,.295+math.sin(a)*.089))
style.curve('Hand-pulled loop handle',points,brown,.024)
for i in range(5):
    a=i*1.17+.3
    style.sphere('Uneven glaze drip',(math.sin(a)*.145,math.cos(a)*.145,.307),(.0125,.009,.0205+(i%3)*.004),brown,0,16)
label=style.box('Crooked paper label',(0,-.170,.202),(.217,.002,.171),paper,.005,0);label.rotation_euler.y=math.radians(-6)
for text,z,size in [('XXX',.216,.053),('HOUSE RESERVE',.166,.011),('REGRETS GUARANTEED',.137,.0085)]:
    data=bpy.data.curves.new('Label '+text,'FONT');data.body=text;data.align_x='CENTER';data.align_y='CENTER';data.size=size;data.space_character=1.15
    ob=bpy.data.objects.new('Label '+text,data);bpy.context.collection.objects.link(ob);ob.location=(0,-.175,z);ob.rotation_euler=(math.pi/2,0,0);data.materials.append(ink)
camera=bpy.data.cameras.new('Jug inspection camera');ob=bpy.data.objects.new('Jug inspection camera',camera);bpy.context.collection.objects.link(ob)
ob.location=(.85,-2.6,1.0);target=Vector((.03,0,.25));ob.rotation_euler=(target-ob.location).to_track_quat('-Z','Y').to_euler();camera.type='ORTHO';camera.ortho_scale=.72;scene.camera=ob
scene.render.filepath=os.path.join(WORK,'moonshine-jug.png')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT,'ArtSource','MoonshineJug.blend'))
bpy.ops.render.render(write_still=True)
print('Saved editable original MoonshineJug.blend and inspected preview')
