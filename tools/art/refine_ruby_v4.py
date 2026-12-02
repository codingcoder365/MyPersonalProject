"""Ruby v4 proof: edit the tracked v3 body and facial scenes; never replace either source.

Blender --background --threads 2 --python refine_ruby_v4.py -- --project <project> --out <stage>
Only neutral front/three-quarter proofs are rendered. Existing facial animation is preserved.
"""
import bpy, math, sys, json, hashlib, argparse
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

parser=argparse.ArgumentParser()
parser.add_argument('--project',default=str(Path(__file__).resolve().parents[2]))
parser.add_argument('--out',default=str(Path(__file__).resolve().parents[2]/'work/ruby-refinement/proof-v4'))
parser.add_argument('--size',type=int,default=768)
parser.add_argument('--angles',nargs='+',type=int,default=[0,1])
args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
project=Path(args.project).resolve();out=Path(args.out).resolve();out.mkdir(parents=True,exist_ok=True)
assert out!=project and project/'Assets' not in out.parents, 'Stage output outside Assets.'
sys.stdout=open(out/'build.log','w',encoding='utf-8',buffering=1);sys.stderr=sys.stdout
sys.path.insert(0,str(project/'tools/art'));import blender_style as S

def material(prefix):
    return next(m for m in bpy.data.materials if m.name.startswith(prefix))

def sculpt_body():
    sys.path.insert(0,str(Path(__file__).resolve().parent))
    import ruby_body_volume
    ruby_body_volume.build(S,material)

def soften_neutral_face():
    # Same adult eye/head/muzzle sizes. Only ease heavy neutral lids and brow thickness.
    for o in bpy.context.scene.objects:
        if 'Ruby arched brow' in o.name and o.type=='CURVE':o.data.bevel_depth=.0205
    for i in range(2):
        eye=bpy.data.objects.get('Ruby '+str(-1 if i==0 else 1)+' eye')
        lid=bpy.data.objects.get('Neutral sculpted lid '+str(i))
        edge=bpy.data.objects.get('Neutral sculpted lid edge '+str(i))
        if not eye or not lid:raise ValueError('Missing original neutral eye/lid '+str(i))
        center=eye.matrix_world.translation;rx,ry,rz=eye.dimensions*.5
        old=.35 if i==0 else .55;cut=.57 if i==0 else .68
        inv=lid.matrix_world.inverted()
        for vertex in lid.data.vertices:
            v=lid.matrix_world@vertex.co;u=max(-1,min(1,(v.x-center.x)/rx));top=math.sqrt(max(0,1-u*u))
            zz=(v.z-center.z)/rz;t=max(0,min(1,(zz-old*top)/max(.00001,(1-old)*top)))
            newz=cut*top+(top-cut*top)*t
            vertex.co=inv@Vector((v.x,center.y-ry*math.sqrt(max(0,1-u*u-newz*newz))-.028,center.z+rz*newz))
        if edge:
            inv=edge.matrix_world.inverted()
            for p in edge.data.splines[0].bezier_points:
                v=edge.matrix_world@p.co;u=max(-1,min(1,(v.x-center.x)/rx));zz=cut*math.sqrt(max(0,1-u*u))
                p.co=inv@Vector((v.x,center.y-ry*math.sqrt(max(0,1-u*u-zz*zz))-.028,center.z+rz*zz))
                p.handle_left_type=p.handle_right_type='AUTO'

sources=[project/'ArtSource/Bodies/v3/Ruby.blend',project/'ArtSource/Expressions/v3/Ruby.blend']
hashes={p.relative_to(project).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sources}
for source in sources:
    bpy.ops.wm.open_mainfile(filepath=str(source));scene=bpy.context.scene;scene.frame_set(1)
    scene.render.threads_mode='FIXED';scene.render.threads=2
    sculpt_body();soften_neutral_face();bpy.context.view_layer.update()
    folder=out/('Expressions' if 'Expressions' in source.parts else 'Bodies');folder.mkdir(exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Ruby.blend'),compress=True)
    if 'Expressions' not in source.parts:continue
    scene.render.engine='BLENDER_WORKBENCH';scene.render.resolution_x=scene.render.resolution_y=args.size
    scene.render.resolution_percentage=100;scene.render.film_transparent=True;scene.display.render_aa='16'
    scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
    camera=scene.camera;camera.data.type='ORTHO';camera.data.ortho_scale=3.25
    for direction in args.angles:
        a=math.radians(direction*45);camera.location=(6*math.sin(a),-6*math.cos(a),2.15)
        camera.rotation_euler=(Vector((0,0,1.48))-camera.location).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath=str(out/('angle'+str(direction)+'.png'));bpy.ops.render.render(write_still=True)
        print('PROOF_DONE '+str(direction),flush=True)
for source in sources:assert hashes[source.relative_to(project).as_posix()]==hashlib.sha256(source.read_bytes()).hexdigest()
(out/'manifest.json').write_text(json.dumps({'revision':4,'character':'Ruby','stage':'front/three-quarter review only',
    'original_hashes_preserved':hashes,'geometry':'One voxel-unified smooth torso with localized rounded upper-bust forms below collar; exact flush cloth boundary, no projection shelf or painted center crease',
    'face':'Original adult head/eye/muzzle proportions and v3 expression keys retained; lighter brows and slightly more open neutral lids',
    'coverage':'Fully clothed adult lounge singer, covered nipples and lower bust','render_threads':2,'rendered':['angle'+str(i)+'.png' for i in args.angles]},indent=2))
print('RUBY_PROOF_COMPLETE',flush=True)
