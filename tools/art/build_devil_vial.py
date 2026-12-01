"""The Devil's hand tipping a poison vial, for moonshine "spike and shuffle". Blender 5.x, headless, no external assets.

Run (never touches an open Blender document):
  blender --background --factory-startup --python tools/art/build_devil_vial.py

Outputs
  ArtSource/DevilVial.blend                                  editable source
  Assets/LiarsDen/Resources/Environment/DevilVial.fbx        one part, pivot at the vial's mouth
  Assets/LiarsDen/Resources/Environment/DevilVial.manifest.json
  work/devilvial/*.png                                       inspection renders

The hand is the same claw as the revolver's (tools/art/build_revolver.py), wrapped around a squat apothecary
vial instead of a gun grip. Model space: metres, top +Z. The vial runs along VIAL_AXIS; its mouth is the part
pivot, so Unity can hold the mouth straight over a shot glass and tip it.
"""
import bpy, bmesh, math, os, sys, json, traceback
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(__file__))
from export_casino_props import export_module_meshes, audit

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'LiarsDen', 'Resources', 'Environment')
SOURCE = os.path.join(ROOT, 'ArtSource')
WORK = os.environ.get('LIARSDEN_ART_WORK', os.path.join(ROOT, 'work', 'devilvial'))
for d in (OUT, SOURCE, WORK):
    os.makedirs(d, exist_ok=True)
sys.stdout = open(os.path.join(WORK, 'devilvial-build.log'), 'w', encoding='utf8', buffering=1)
sys.stderr = sys.stdout
sys.excepthook = lambda et, ev, tb: traceback.print_exception(et, ev, tb)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
sh = scene.display.shading
sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_shadows = False
sh.show_cavity = True; sh.cavity_type = 'BOTH'; sh.curvature_ridge_factor = 1.2; sh.curvature_valley_factor = 1.0
sh.show_object_outline = True; sh.object_outline_color = (.03, .02, .03); sh.show_specular_highlight = True
sh.show_backface_culling = True  # the inverted ink hulls only work with culling, as in Unity
scene.display.render_aa = '32'
scene.view_settings.view_transform = 'Standard'; scene.view_settings.look = 'None'
scene.render.film_transparent = True
scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_mode = 'RGBA'

# Materials carry their colour in the name (DV_<Name>_<hex>); Unity rebuilds URP materials from it.
PALETTE = {
    'Devil': 'c0392b', 'DevilDark': '86221d', 'Claw': '211a1d', 'Cuff': 'f2dfb9', 'Sleeve': '2a2433', 'Smoke': '5d5266',
    'Brass': 'd6aa60', 'Ink': '1d1a22', 'VialGlass': '2e6a45', 'Poison': '8fe04a', 'Label': 'efe3c2', 'LabelInk': '2a1c1e',
}
METAL = {'Brass': .7}
MATS = {}


def srgb(h):
    v = tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in v)


for name, h in PALETTE.items():
    m = bpy.data.materials.new('DV_' + name + '_' + h)
    m.diffuse_color = (*srgb(h), 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*srgb(h), 1)
    bs.inputs['Roughness'].default_value = .2 if name == 'VialGlass' else .45 if name in METAL else .8
    bs.inputs['Metallic'].default_value = METAL.get(name, 0)
    if name == 'Ink':
        m.use_backface_culling = True
    MATS[name] = m

TILT = math.radians(28.6)
CENTER = Vector((0.0, 0.0, 0.0))                                   # where the fist closes around the vial
AXIS = Vector((math.sin(TILT), 0.0, math.cos(TILT)))               # points from the vial's base to its mouth
FRONT = Vector((math.cos(TILT), 0.0, -math.sin(TILT)))             # the fingers' side
MOUTH = CENTER + AXIS * 0.095
PIVOTS = {'DevilVial': tuple(MOUTH)}

ROOTS = {}
for n, p in PIVOTS.items():
    o = bpy.data.objects.new(n, None); bpy.context.collection.objects.link(o); o.location = p; ROOTS[n] = o
bpy.context.view_layer.update()
CURRENT = [ROOTS['DevilVial']]


def outline(obj, amount):
    if amount <= 0 or obj.type != 'MESH':
        return
    du = obj.copy(); du.data = obj.data.copy(); bpy.context.collection.objects.link(du)
    du.name = obj.name + ' ink hull'
    bm = bmesh.new(); bm.from_mesh(du.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * amount
    bmesh.ops.reverse_faces(bm, faces=bm.faces); bm.to_mesh(du.data); bm.free()
    du.data.materials.clear(); du.data.materials.append(MATS['Ink'])
    du.parent = obj; du.matrix_parent_inverse = Matrix.Identity(4)
    du.location = (0, 0, 0); du.rotation_euler = (0, 0, 0); du.scale = (1, 1, 1)


def smooth(o, angle=40):
    try:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
        o.select_set(False)
    except Exception:
        for p in o.data.polygons:
            p.use_smooth = True


def finish(o, name, mat, bevel=0.0, hull=.0028, smooth_angle=40):
    for other in bpy.context.selected_objects:
        if other != o:
            other.select_set(False)
    o.name = name
    if o.type == 'CURVE':
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.convert(target='MESH')
        o = bpy.context.view_layer.objects.active
        o.name = name
    if bevel:
        mod = o.modifiers.new('Rounded edge', 'BEVEL'); mod.width = bevel; mod.segments = 3; mod.limit_method = 'ANGLE'
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=mod.name)
    o.data.materials.clear(); o.data.materials.append(MATS[mat])
    smooth(o, smooth_angle)
    parent = CURRENT[0]
    o.parent = parent; o.matrix_parent_inverse = parent.matrix_world.inverted()
    outline(o, hull)
    o.select_set(False)
    return o


def box(name, center, size, mat, bevel=.006, rot=(0, 0, 0), hull=.0028):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center, rotation=rot)
    o = bpy.context.object; o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, name, mat, bevel, hull)


def cyl(name, p0, p1, r, mat, verts=32, bevel=.003, hull=.0028, r2=None):
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_euler()
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(p0 + p1) / 2, rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=d.length, location=(p0 + p1) / 2, rotation=rot)
    return finish(bpy.context.object, name, mat, bevel, hull)


def sph(name, center, radii, mat, rot=(0, 0, 0), hull=.0028):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=1, location=center, rotation=rot)
    o = bpy.context.object; o.scale = radii
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, name, mat, 0, hull, 60)


def tube(name, points, r, mat, hull=.0025):
    cd = bpy.data.curves.new(name, 'CURVE'); cd.dimensions = '3D'; cd.resolution_u = 10
    cd.bevel_depth = r; cd.bevel_resolution = 4; cd.use_fill_caps = True
    sp = cd.splines.new('BEZIER'); sp.bezier_points.add(len(points) - 1)
    for bp, co in zip(sp.bezier_points, points):
        bp.co = co; bp.handle_left_type = bp.handle_right_type = 'AUTO'
    o = bpy.data.objects.new(name, cd); bpy.context.collection.objects.link(o)
    return finish(o, name, mat, 0, hull, 60)


def cone(name, base, tip, r, mat):
    return cyl(name, base, tip, r, mat, verts=16, bevel=0, hull=0, r2=0.0004)


def torus(name, center, axis, major, minor, mat, squash=(1, 1, 1), hull=.0025):
    rot = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_euler()
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=36, minor_segments=12)
    o = bpy.context.object; o.scale = squash
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_euler = rot; o.location = center
    return finish(o, name, mat, 0, hull, 60)


g, up, front = CENTER, AXIS, FRONT

# ---------------------------------------------------------------- the vial (squat apothecary bottle)
cyl('Vial body', tuple(g - up * 0.06), tuple(g + up * 0.042), 0.026, 'VialGlass', 32, bevel=.006)
cyl('Vial shoulder', tuple(g + up * 0.042), tuple(g + up * 0.062), 0.026, 'VialGlass', 32, bevel=0, r2=0.011)
cyl('Vial neck', tuple(g + up * 0.06), tuple(g + up * 0.088), 0.0105, 'VialGlass', 24, bevel=.002)
torus('Vial lip', tuple(g + up * 0.089), tuple(up), 0.0115, 0.004, 'VialGlass', hull=.002)
cyl('Poison at the lip', tuple(g + up * 0.084), tuple(g + up * 0.093), 0.0072, 'Poison', 20, bevel=0, hull=0)
cyl('Brass neck band', tuple(g + up * 0.066), tuple(g + up * 0.071), 0.0125, 'Brass', 24, bevel=0, hull=.0015)
# Bone label with an ink skull on the side facing away from the fingers (towards the camera in use).
label_c = g - front * 0.0262 - up * 0.012
box('Skull label', tuple(label_c), (0.004, 0.034, 0.042), 'Label', .0015, rot=(0, TILT, 0), hull=.0015)
sph('Label skull', tuple(label_c - front * 0.0025 + up * 0.004), (0.0015, 0.0085, 0.0085), 'LabelInk', rot=(0, TILT, 0), hull=0)
box('Label skull jaw', tuple(label_c - front * 0.0025 - up * 0.006), (0.0015, 0.008, 0.005), 'LabelInk', 0, rot=(0, TILT, 0), hull=0)

# ---------------------------------------------------------------- the Devil's hand (same claw as the revolver's)
for i, t in enumerate((0.016, -0.014, -0.044)):
    center = g + up * t + front * 0.004
    torus('Knuckle ring %d' % (i + 1), tuple(center), tuple(up), 0.031, 0.0135 - i * 0.0008, 'Devil', squash=(1.1, 0.98, 1.0))
    cone('Claw %d' % (i + 1), tuple(center + front * 0.043), tuple(center + front * 0.057 - up * 0.008), 0.0055, 'Claw')
sph('Palm', tuple(g + front * 0.03 + up * -0.004), (0.026, 0.042, 0.052), 'Devil', rot=(0, TILT, 0))
tube('Thumb over the shoulder', [tuple(g + front * 0.02 + Vector((0, 0.03, 0)) + up * 0.02), tuple(g + up * 0.05 + Vector((0, 0.028, 0))),
                                  tuple(g + up * 0.058 - front * 0.012 + Vector((0, 0.012, 0)))], 0.0112, 'Devil')
cone('Thumb claw', tuple(g + up * 0.058 - front * 0.012 + Vector((0, 0.012, 0))), tuple(g + up * 0.064 - front * 0.024 + Vector((0, 0.004, 0))), 0.0055, 'Claw')
wrist0 = g + front * 0.05 - up * 0.03
wrist1 = wrist0 + Vector((0.05, 0, -0.022))
cyl('Wrist', tuple(wrist0), tuple(wrist1), 0.028, 'DevilDark', 28, bevel=0)
cuff1 = wrist1 + Vector((0.022, 0, -0.009))
cyl('Shirt cuff', tuple(wrist1), tuple(cuff1), 0.034, 'Cuff', 28, bevel=.003)
sph('Brass cufflink', tuple((wrist1 + cuff1) / 2 + Vector((0, -0.034, 0))), (0.007, 0.004, 0.007), 'Brass', hull=0)
sleeve1 = cuff1 + Vector((0.11, 0, -0.05))
cyl('Suit sleeve', tuple(cuff1), tuple(sleeve1), 0.041, 'Sleeve', 28, bevel=.004, r2=0.047)
for i, (dx, dy, dz, r) in enumerate([(0.01, 0.0, 0.0, 0.05), (0.045, 0.015, 0.012, 0.042), (0.04, -0.02, -0.022, 0.038),
                                     (0.075, 0.005, -0.01, 0.032), (0.095, -0.012, 0.016, 0.024)]):
    sph('Sulphur smoke puff %d' % (i + 1), tuple(sleeve1 + Vector((dx, dy, dz))), (r, r * 0.9, r * 0.85), 'Smoke', hull=.002)


# ---------------------------------------------------------------- inspection renders
def camera(name, loc, target, ortho):
    data = bpy.data.cameras.new(name); ob = bpy.data.objects.new(name, data); bpy.context.collection.objects.link(ob)
    ob.location = loc; ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    data.type = 'ORTHO'; data.ortho_scale = ortho; return ob


scene.render.resolution_x = 1100; scene.render.resolution_y = 900
for file, loc, target, ortho in [
    ('vial-side.png', (0.06, -1.4, 0.0), (0.06, 0, 0.0), 0.42),
    ('vial-three-quarter.png', (-0.8, -1.0, 0.55), (0.06, 0, 0.0), 0.46),
    ('vial-other-side.png', (0.06, 1.4, 0.0), (0.06, 0, 0.0), 0.42),
]:
    scene.camera = camera('Inspect ' + file, loc, target, ortho)
    scene.render.filepath = os.path.join(WORK, file)
    bpy.ops.render.render(write_still=True)
    print('RENDERED', file, flush=True)

bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE, 'DevilVial.blend'))
fbx = os.path.join(OUT, 'DevilVial.fbx')
export_module_meshes(dict(ROOTS), fbx)
result = audit(fbx)
manifest = {
    'original': 'Original Blender geometry authored for The Racket (Liars Den); no third-party assets',
    'builder': 'tools/art/build_devil_vial.py', 'source': 'ArtSource/DevilVial.blend', 'export': 'FBX',
    'units': 'metres', 'source_up': 'Blender +Z', 'fbx_axes': {'forward': '-Z', 'up': 'Y'},
    'parts': list(PIVOTS.keys()), 'pivots_blender': PIVOTS,
    'vial_axis_blender': tuple(AXIS), 'notes': 'Pivot is the vial mouth; the axis points from the base to the mouth.',
    'materials': {m.name: '#' + m.name.rsplit('_', 1)[1] for m in MATS.values()},
    'fbx_audit': result,
}
with open(os.path.join(OUT, 'DevilVial.manifest.json'), 'w', encoding='utf8') as f:
    json.dump(manifest, f, indent=2)
print(json.dumps(result), flush=True)
print('DEVILVIAL_COMPLETE', flush=True)
