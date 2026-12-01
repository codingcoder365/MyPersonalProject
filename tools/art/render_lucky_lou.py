"""Re-render the saved LuckyLou.blend without rebuilding its geometry.
blender --background ArtSource/LuckyLou.blend --python this_file.py
"""
import bpy, math, os, sys, json, traceback
from mathutils import Vector
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
OUT=os.path.join(ROOT,'Assets','LiarsDen','Resources','Characters','LuckyLou')
LOG=os.path.join(ROOT,'ArtSource','lucky_lou_render.log')
sys.stdout=open(LOG,'w',encoding='utf8',buffering=1);sys.stderr=sys.stdout
print('BEGIN_RENDER '+bpy.app.version_string,flush=True)
sys.excepthook=lambda et,ev,tb:traceback.print_exception(et,ev,tb)
scene=bpy.context.scene
cam=scene.camera
if '--workbench' in sys.argv:
    scene.render.engine='BLENDER_WORKBENCH'
    shading=scene.display.shading
    shading.light='STUDIO' if '--studio' in sys.argv else 'FLAT';shading.color_type='MATERIAL'
    shading.show_specular_highlight=False
    shading.show_shadows=True;shading.show_cavity=True
    shading.cavity_type='BOTH';shading.curvature_ridge_factor=1.15
    shading.curvature_valley_factor=1.05
    shading.show_object_outline=True;shading.object_outline_color=(.028,.019,.03)
    shading.show_backface_culling=True
    scene.display.render_aa='32'
    print('USING_WORKBENCH',flush=True)
eyes=[o for o in scene.objects if any(s in o.name for s in ['ivory eye','Looking sideways pupil','Tiny eye glint'])]
blinks=[o for o in scene.objects if 'Blink crease' in o.name]
brows=[o for o in scene.objects if 'crooked eyebrow' in o.name]
for brow in brows:
    if brow.location.length<.01:
        pts=brow.data.splines[0].bezier_points
        center=sum((p.co for p in pts),Vector())/len(pts)
        for p in pts:p.co-=center
        brow.location=center
browPos=[o.location.copy() for o in brows]
eyeScales=[o.scale.copy() for o in eyes]
mouth=bpy.data.objects.get('Crooked knowing grin')
worried=bpy.data.objects.get('Worried mouth')
smug=bpy.data.objects.get('Smug mouth')
shocked=bpy.data.objects.get('Shocked mouth')
scene.render.resolution_x=scene.render.resolution_y=768
scene.render.resolution_percentage=100
for kind in (['neutral'] if '--preview' in sys.argv else ['neutral','blink','worried','smug','shocked']):
    for obj in eyes:obj.hide_render=kind=='blink'
    for obj in blinks:obj.hide_render=kind!='blink'
    for i,obj in enumerate(brows):
        obj.rotation_euler.y=(-.18 if i==0 else .18) if kind=='worried' else 0
        obj.location=browPos[i]+Vector((0,0,.045 if kind=='worried' else 0))
        if kind=='smug':
            obj.rotation_euler.y=.12 if i==0 else -.12
            obj.location.z+=-.025 if i==0 else .04
        if kind=='shocked':obj.location.z+=.12
    for obj,scale in zip(eyes,eyeScales):
        obj.scale=scale
        if kind=='worried':obj.scale.z*=1.09
        if kind=='smug':obj.scale.z*=.72
        if kind=='shocked':
            if 'pupil' in obj.name or 'glint' in obj.name:obj.scale*=.75
            else:obj.scale.z*=1.14
    if mouth:mouth.hide_render=kind in ['worried','smug','shocked']
    if worried:worried.hide_render=kind!='worried'
    if smug:smug.hide_render=kind!='smug'
    if shocked:shocked.hide_render=kind!='shocked'
    for index in (range(1) if '--preview' in sys.argv else range(8)):
        a=math.radians(index*45)
        cam.location=(6*math.sin(a),-6*math.cos(a),2.15)
        cam.rotation_euler=(Vector((0,0,1.48))-cam.location).to_track_quat('-Z','Y').to_euler()
        name=('angle' if kind=='neutral' else kind)+str(index)+'.png'
        scene.render.filepath=os.path.join(OUT,name)
        bpy.ops.render.render(write_still=True)
        print('SPRITE_DONE '+name,flush=True)
print('PREVIEW_DONE' if '--preview' in sys.argv else 'ALL_40_SPRITES_DONE',flush=True)
