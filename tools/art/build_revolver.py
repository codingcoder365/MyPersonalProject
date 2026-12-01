"""Original cartoon revolver and the Devil's hand for The Racket. Blender 5.x, headless, no external assets.

Run (never touches an open Blender document):
  blender --background --factory-startup --python tools/art/build_revolver.py

Outputs
  ArtSource/Revolver.blend                                  editable source
  Assets/LiarsDen/Resources/Environment/Revolver.fbx        four parts for Unity
  Assets/LiarsDen/Resources/Environment/Revolver.manifest.json
  work/revolver/*.png                                       inspection renders

Model space (Blender): metres, barrel along +X, top +Z, sides +/-Y. Origin = frame centre.
Parts are exported like the casino props: identity-transform meshes whose geometry is relative to each
part's pivot (see PIVOTS), so Unity can spin the cylinder, cock the hammer and show/hide the hand.
"""
import bpy, bmesh, math, os, sys, json, traceback
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(__file__))
from export_casino_props import export_module_meshes, audit

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'LiarsDen', 'Resources', 'Environment')
SOURCE = os.path.join(ROOT, 'ArtSource')
WORK = os.environ.get('LIARSDEN_ART_WORK', os.path.join(ROOT, 'work', 'revolver'))
for d in (OUT, SOURCE, WORK):
    os.makedirs(d, exist_ok=True)
sys.stdout = open(os.path.join(WORK, 'revolver-build.log'), 'w', encoding='utf8', buffering=1)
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

# Materials carry their colour in the name (RV_<Name>_<hex>); Unity rebuilds URP materials from it,
# the same convention as CasinoProps (CP_<Name>_<hex>).
PALETTE = {
    'Gunmetal': '434c5c', 'GunmetalLight': '6f7a8a', 'Bore': '141117', 'Brass': 'd6aa60',
    'Grip': '6f3b22', 'GripDark': '4a2618', 'Ink': '1d1a22',
    'Devil': 'c0392b', 'DevilDark': '86221d', 'Claw': '211a1d', 'Cuff': 'f2dfb9', 'Sleeve': '2a2433', 'Smoke': '5d5266',
}
METAL = {'Gunmetal': .55, 'GunmetalLight': .55, 'Brass': .7}
MATS = {}


def srgb(h):
    v = tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in v)


for name, h in PALETTE.items():
    m = bpy.data.materials.new('RV_' + name + '_' + h)
    m.diffuse_color = (*srgb(h), 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*srgb(h), 1)
    bs.inputs['Roughness'].default_value = .45 if name in METAL else .8
    bs.inputs['Metallic'].default_value = METAL.get(name, 0)
    if name == 'Ink':
        m.use_backface_culling = True
    MATS[name] = m

# Part pivots in Blender model space. Mirrored as constants in Unity's RevolverView.
PIVOTS = {
    'RevolverFrame': (0.0, 0.0, 0.0),
    'RevolverCylinder': (0.0325, 0.0, 0.012),   # cylinder axis centre, spins about X
    'RevolverHammer': (-0.052, 0.0, 0.05),      # hammer pin, cocks about Y
    'DevilHand': (-0.09, 0.0, -0.075),          # grip centre
}
MUZZLE = (0.3395, 0.0, 0.032)
GRIP_TILT = math.radians(28.6)                  # grip leans back from vertical
GRIP_CENTER = Vector((-0.09, 0.0, -0.075))
GRIP_AXIS = Vector((math.sin(GRIP_TILT), 0.0, math.cos(GRIP_TILT)))  # points up the grip
GRIP_FRONT = Vector((math.cos(GRIP_TILT), 0.0, -math.sin(GRIP_TILT)))  # towards the trigger


def root(name):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    o.location = PIVOTS[name]
    return o


ROOTS = {n: root(n) for n in PIVOTS}
bpy.context.view_layer.update()  # parent matrices must be current before children are parented
CURRENT = [None]


def part(name):
    CURRENT[0] = ROOTS[name]


def outline(obj, amount):
    """Inverted ink hull (same trick the cast uses), parented with identity local transform."""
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


def carve(target, cutters):
    """Boolean-difference cutters out of target (cutter faces keep their material: dark holes/flutes)."""
    bpy.context.view_layer.objects.active = target
    for c in cutters:
        if MATS['Bore'].name not in [m.name for m in target.data.materials]:
            target.data.materials.append(MATS['Bore'])
        mod = target.modifiers.new('Carve', 'BOOLEAN'); mod.operation = 'DIFFERENCE'; mod.object = c
        mod.solver = 'EXACT'
        try:
            mod.material_mode = 'TRANSFER'
        except Exception:
            pass
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for c in cutters:
        bpy.data.objects.remove(c, do_unlink=True)


def cutter_cyl(p0, p1, r, mat):
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_euler()
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=r, depth=d.length, location=(p0 + p1) / 2, rotation=rot)
    o = bpy.context.object; o.data.materials.append(MATS[mat]); return o


def cutter_sph(center, radii, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1, location=center, rotation=rot)
    o = bpy.context.object; o.scale = radii
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(MATS[mat]); return o


# ---------------------------------------------------------------- frame, barrel, grip
part('RevolverFrame')
box('Frame body around the cylinder', (0.022, 0, 0.004), (0.16, 0.042, 0.082), 'Gunmetal', .012)
box('Top strap', (0.032, 0, 0.066), (0.13, 0.03, 0.016), 'Gunmetal', .006)
box('Recoil shield', (-0.043, 0, 0.022), (0.036, 0.046, 0.074), 'Gunmetal', .01)
cyl('Barrel', (0.09, 0, 0.032), (0.335, 0, 0.032), 0.021, 'Gunmetal', 28)
box('Barrel rib', (0.212, 0, 0.054), (0.24, 0.012, 0.009), 'GunmetalLight', .003)
box('Front sight blade', (0.321, 0, 0.064), (0.014, 0.006, 0.018), 'GunmetalLight', .002, hull=.002)
cyl('Ejector rod housing', (0.10, 0, 0.002), (0.30, 0, 0.002), 0.011, 'Gunmetal', 20)
cyl('Brass muzzle crown', (0.326, 0, 0.032), (0.338, 0, 0.032), 0.024, 'Brass', 28)
cyl('Bore', (0.336, 0, 0.032), (0.3398, 0, 0.032), 0.0115, 'Bore', 24, bevel=0, hull=0)
grip = box('Walnut grip', tuple(GRIP_CENTER), (0.054, 0.05, 0.14), 'Grip', .02, rot=(0, GRIP_TILT, 0), hull=.003)
box('Brass butt cap', tuple(GRIP_CENTER - GRIP_AXIS * 0.072), (0.062, 0.054, 0.016), 'Brass', .006, rot=(0, GRIP_TILT, 0))
for side in (-1, 1):
    sph('Brass grip rivet', tuple(GRIP_CENTER + Vector((0, side * 0.026, 0)) + GRIP_AXIS * 0.02), (0.007, 0.004, 0.007), 'Brass', hull=0)
    box('Devil-horn grip inlay', tuple(GRIP_CENTER + Vector((0, side * 0.0255, 0)) - GRIP_AXIS * 0.025),
        (0.018, 0.002, 0.03), 'GripDark', .002, rot=(0, GRIP_TILT, 0), hull=0)
tube('Trigger guard', [(-0.034, 0, -0.034), (-0.032, 0, -0.072), (0.008, 0, -0.088), (0.048, 0, -0.07), (0.058, 0, -0.034)], 0.0065, 'Gunmetal')
tube('Trigger', [(-0.002, 0, -0.034), (0.006, 0, -0.055), (-0.004, 0, -0.072)], 0.0048, 'GunmetalLight')
sph('Cylinder release latch', (-0.012, -0.024, 0.02), (0.008, 0.004, 0.006), 'GunmetalLight', hull=0)

# ---------------------------------------------------------------- cylinder (spins about X)
part('RevolverCylinder')
cx, cz = PIVOTS['RevolverCylinder'][0], PIVOTS['RevolverCylinder'][2]
body = cyl('Six-shot cylinder', (cx - 0.0375, 0, cz), (cx + 0.0375, 0, cz), 0.047, 'GunmetalLight', 40, bevel=.006, hull=0)
cutters = []
for k in range(6):
    a = math.radians(30 + 60 * k)
    c = Vector((cx, math.cos(a) * 0.052, cz + math.sin(a) * 0.052))
    cutters.append(cutter_sph(tuple(c), (0.03, 0.0085, 0.0085), 'Bore', rot=(a, 0, 0)))
for k in range(6):
    a = math.radians(60 * k)
    c0 = Vector((cx + 0.012, math.cos(a) * 0.026, cz + math.sin(a) * 0.026))
    cutters.append(cutter_cyl(tuple(c0), tuple(c0 + Vector((0.04, 0, 0))), 0.0095, 'Bore'))
carve(body, cutters)
outline(body, .0028)
cyl('Cylinder axle', (cx + 0.036, 0, cz), (cx + 0.042, 0, cz), 0.008, 'Brass', 16, bevel=0, hull=0)

# ---------------------------------------------------------------- hammer (cocks about Y)
part('RevolverHammer')
box('Hammer body', (-0.058, 0, 0.058), (0.02, 0.016, 0.03), 'GunmetalLight', .005, rot=(0, math.radians(-25), 0))
tube('Hammer spur', [(-0.062, 0, 0.07), (-0.072, 0, 0.081), (-0.087, 0, 0.083)], 0.0075, 'GunmetalLight')

# ---------------------------------------------------------------- the Devil's hand (holds the grip)
part('DevilHand')
g, up, front = GRIP_CENTER, GRIP_AXIS, GRIP_FRONT
sph('Palm', tuple(g - front * 0.026 + up * 0.002), (0.034, 0.044, 0.058), 'Devil', rot=(0, GRIP_TILT, 0))
for i, t in enumerate((0.022, -0.008, -0.038)):
    center = g + up * t + front * 0.003
    torus('Knuckle ring %d' % (i + 1), tuple(center), tuple(up), 0.033, 0.0135 - i * 0.0008, 'Devil', squash=(1.12, 0.96, 1.0))
    cone('Claw %d' % (i + 1), tuple(center + front * 0.046), tuple(center + front * 0.06 - up * 0.008), 0.0055, 'Claw')
tube('Trigger finger', [tuple(g + up * 0.05 + front * 0.03), (-0.024, 0, -0.06), (0.0, 0, -0.058)], 0.0105, 'Devil')
cone('Trigger finger claw', (0.006, 0, -0.057), (0.02, 0, -0.054), 0.0055, 'Claw')
tube('Thumb over the grip', [tuple(g - front * 0.02 + Vector((0, 0.03, 0)) + up * 0.01), tuple(g + up * 0.05 + Vector((0, 0.03, 0))),
                              (-0.058, 0.026, 0.012)], 0.0115, 'Devil')
cone('Thumb claw', (-0.054, 0.024, 0.016), (-0.042, 0.02, 0.026), 0.0055, 'Claw')
wrist0 = g - front * 0.045 - up * 0.03
wrist1 = wrist0 + Vector((-0.05, 0, -0.022))
cyl('Wrist', tuple(wrist0), tuple(wrist1), 0.028, 'DevilDark', 28, bevel=0)
cuff1 = wrist1 + Vector((-0.022, 0, -0.009))
cyl('Shirt cuff', tuple(wrist1), tuple(cuff1), 0.034, 'Cuff', 28, bevel=.003)
sph('Brass cufflink', tuple((wrist1 + cuff1) / 2 + Vector((0, -0.034, 0))), (0.007, 0.004, 0.007), 'Brass', hull=0)
sleeve1 = cuff1 + Vector((-0.11, 0, -0.05))
cyl('Suit sleeve', tuple(cuff1), tuple(sleeve1), 0.041, 'Sleeve', 28, bevel=.004, r2=0.047)
for i, (dx, dy, dz, r) in enumerate([(-0.01, 0.0, 0.0, 0.05), (-0.045, 0.015, 0.012, 0.042), (-0.04, -0.02, -0.022, 0.038),
                                     (-0.075, 0.005, -0.01, 0.032), (-0.095, -0.012, 0.016, 0.024)]):
    sph('Sulphur smoke puff %d' % (i + 1), tuple(sleeve1 + Vector((dx, dy, dz))), (r, r * 0.9, r * 0.85), 'Smoke', hull=.002)

# ---------------------------------------------------------------- inspection renders
def camera(name, loc, target, ortho):
    data = bpy.data.cameras.new(name); ob = bpy.data.objects.new(name, data); bpy.context.collection.objects.link(ob)
    ob.location = loc; ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    data.type = 'ORTHO'; data.ortho_scale = ortho; return ob


def show_hand(show):
    for o in ROOTS['DevilHand'].children_recursive:
        o.hide_render = not show


scene.render.resolution_x = 1280; scene.render.resolution_y = 860
views = [
    ('revolver-side-hand.png', (-0.03, -1.4, -0.02), (-0.03, 0, -0.02), 0.86, True),
    ('revolver-three-quarter-hand.png', (0.85, -1.0, 0.55), (-0.04, 0, -0.03), 0.9, True),
    ('revolver-side-table.png', (0.06, -1.4, 0.0), (0.06, 0, 0.0), 0.56, False),
    ('revolver-other-side-hand.png', (-0.03, 1.4, -0.02), (-0.03, 0, -0.02), 0.86, True),
]
for file, loc, target, ortho, hand in views:
    show_hand(hand)
    scene.camera = camera('Inspect ' + file, loc, target, ortho)
    scene.render.filepath = os.path.join(WORK, file)
    bpy.ops.render.render(write_still=True)
    print('RENDERED', file, flush=True)
show_hand(True)

bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE, 'Revolver.blend'))
fbx = os.path.join(OUT, 'Revolver.fbx')
export_module_meshes(dict(ROOTS), fbx)
result = audit(fbx)
manifest = {
    'original': 'Original Blender geometry authored for The Racket (Liars Den); no third-party assets',
    'builder': 'tools/art/build_revolver.py', 'source': 'ArtSource/Revolver.blend', 'export': 'FBX',
    'units': 'metres', 'source_up': 'Blender +Z', 'barrel': 'Blender +X', 'fbx_axes': {'forward': '-Z', 'up': 'Y'},
    'parts': list(PIVOTS.keys()),
    'pivots_blender': PIVOTS, 'muzzle_blender': MUZZLE,
    'part_notes': {'RevolverCylinder': 'spins about the barrel axis', 'RevolverHammer': 'cocks about the side axis',
                   'DevilHand': 'shown only while the gun is held up during a pull'},
    'materials': {m.name: '#' + m.name.rsplit('_', 1)[1] for m in MATS.values()},
    'fbx_audit': result,
}
with open(os.path.join(OUT, 'Revolver.manifest.json'), 'w', encoding='utf8') as f:
    json.dump(manifest, f, indent=2)
print(json.dumps(result), flush=True)
print('REVOLVER_COMPLETE', flush=True)
