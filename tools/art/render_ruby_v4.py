"""Render Ruby's existing editable pose scene; does not regenerate or duplicate its rig.

Blender --background --threads 2 --python render_ruby_v4.py -- --project <project> --source <v4.blend> --out <stage>
"""
import bpy, math, sys, json, shutil, hashlib, argparse, gc
from pathlib import Path
from mathutils import Vector
parser=argparse.ArgumentParser()
parser.add_argument('--project',default=str(Path(__file__).resolve().parents[2]))
parser.add_argument('--source',default=None)
parser.add_argument('--out',default=None)
args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
project=Path(args.project).resolve();source=Path(args.source).resolve() if args.source else project/'ArtSource/Expressions/v4/Ruby.blend'
out=Path(args.out).resolve() if args.out else project/'work/ruby-refinement/rendered-v4'
assert out!=project and project/'Assets' not in out.parents,'Render only to staging.'
out.mkdir(parents=True,exist_ok=True)
sys.stdout=open(out/'render.log','w',encoding='utf-8',buffering=1);sys.stderr=sys.stdout
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
source_hash=sha(source)
originals=[project/'ArtSource/Ruby.blend',project/'ArtSource/Bodies/v3/Ruby.blend',project/'ArtSource/Expressions/v3/Ruby.blend']
historical={p.relative_to(project).as_posix():sha(p) for p in originals}
bpy.ops.wm.open_mainfile(filepath=str(source));scene=bpy.context.scene
scene.render.engine='BLENDER_WORKBENCH';scene.render.threads_mode='FIXED';scene.render.threads=2
scene.render.resolution_x=scene.render.resolution_y=768;scene.render.resolution_percentage=100
scene.render.film_transparent=True;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA';scene.render.image_settings.color_depth='8'
scene.display.render_aa='32';scene.view_settings.view_transform='Standard';scene.view_settings.look='None'
camera=scene.camera;camera.data.type='ORTHO';camera.data.ortho_scale=3.25
frames={'angle':1,'blink':40,'worried':10,'smug':20,'shocked':30};dest=out/'Ruby';dest.mkdir(parents=True,exist_ok=True)
files=[]
for expression,frame in frames.items():
    scene.frame_set(frame);bpy.context.view_layer.update()
    for i in range(8):
        a=math.radians(45*i);camera.location=(6*math.sin(a),-6*math.cos(a),2.15)
        camera.rotation_euler=(Vector((0,0,1.48))-camera.location).to_track_quat('-Z','Y').to_euler();bpy.context.view_layer.update()
        path=dest/(expression+str(i)+'.png');scene.render.filepath=str(path);bpy.ops.render.render(write_still=True)
        files.append({'source':path.relative_to(out).as_posix(),'destination':'Assets/LiarsDen/Resources/Characters/Ruby/'+path.name,'sha256':sha(path)})
        gc.collect() # Keep Python temporaries bounded; Blender reuses one Render Result.
        print('DONE '+path.name,flush=True)
phone=out/'phone/Ruby.png';phone.parent.mkdir(exist_ok=True);shutil.copyfile(dest/'angle0.png',phone)
files.append({'source':phone.relative_to(out).as_posix(),'destination':'Assets/StreamingAssets/phone/art/portraits/Ruby.png','sha256':sha(phone)})
assert sha(source)==source_hash
assert historical=={p.relative_to(project).as_posix():sha(p) for p in originals}
(out/'manifest.json').write_text(json.dumps({'revision':4,'character':'Ruby','size':[768,768],'poses':frames,
    'framing':{'ortho':3.25,'target':[0,0,1.48],'radius':6,'camera_z':2.15,'front':'-Y','positive_azimuth':'+X'},
    'source':{'path':source.relative_to(project).as_posix(),'sha256':source_hash,'recommended_destination':'ArtSource/Expressions/v4/Ruby.blend'},
    'historical_source_hashes_preserved':historical,'files':files,'existing_png_metas':'Preserve all existing GUIDs/import settings; do not replace metas.'},indent=2),encoding='utf-8')
print('RUBY_41_FILES_COMPLETE',flush=True)
