"""Export module meshes without nested FBX unit/axis compensation.

The editable source retains its material mesh hierarchy. The FBX contains
one top-level multi-material mesh per named prop, with identity transforms.
"""
import bpy, os, sys, json
from mathutils import Matrix

def export_module_meshes(groups,filepath):
    temporary=[];renamed=[]
    try:
        for name,root in groups.items():
            root.name=name+'__EditableSource';renamed.append((root,name))
            inv=root.matrix_world.inverted();pieces=[]
            for child in root.children_recursive:
                if child.type!='MESH':continue
                du=bpy.data.objects.new(name+'__ExportPiece',child.data.copy())
                bpy.context.collection.objects.link(du)
                du.data.transform(inv @ child.matrix_world);du.data.update();du.matrix_world=Matrix.Identity(4)
                pieces.append(du);temporary.append(du)
            if not pieces:continue
            bpy.ops.object.select_all(action='DESELECT')
            for du in pieces:du.select_set(True)
            bpy.context.view_layer.objects.active=pieces[0]
            if len(pieces)>1:bpy.ops.object.join()
            joined=bpy.context.object;joined.name=name;joined.data.name=name
        bpy.ops.object.select_all(action='DESELECT')
        for name in groups:
            ob=bpy.data.objects.get(name)
            if ob and ob.type=='MESH':ob.select_set(True)
        bpy.ops.export_scene.fbx(filepath=filepath,use_selection=True,object_types={'MESH'},
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',global_scale=1.0,
            axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,
            use_mesh_modifiers=True,mesh_smooth_type='FACE',path_mode='AUTO')
    finally:
        for name in groups:
            ob=bpy.data.objects.get(name)
            if ob and ob.type=='MESH':
                data=ob.data;bpy.data.objects.remove(ob,do_unlink=True)
                if data.users==0:bpy.data.meshes.remove(data)
        for root,name in renamed:root.name=name

def audit(filepath):
    from io_scene_fbx import parse_fbx
    root,version=parse_fbx.parse(filepath)
    find=lambda ob,n:next((e for e in ob.elems if e.id==n),None)
    globalprops=find(find(root,b'GlobalSettings'),b'Properties70')
    units=next(e.props[-1] for e in globalprops.elems if e.props[0]==b'UnitScaleFactor')
    models={};geometries={}
    for ob in find(root,b'Objects').elems:
        name=ob.props[1].split(b'\x00')[0].decode('utf8') if len(ob.props)>1 and isinstance(ob.props[1],bytes) else ''
        if ob.id==b'Model':
            props=find(ob,b'Properties70');transforms={}
            if props:
                for p in props.elems:
                    if p.props[0] in [b'Lcl Translation',b'Lcl Rotation',b'Lcl Scaling']:transforms[p.props[0].decode()]=list(p.props[-3:])
            models[name]=transforms
        if ob.id==b'Geometry':
            vertices=find(ob,b'Vertices').props[0]
            geometries[name]={'size':[max(vertices[j::3])-min(vertices[j::3]) for j in range(3)]}
    return {'fbx_version':version,'UnitScaleFactor':units,'model_transforms':models,'geometry_bounds':geometries}

if __name__=='__main__':
    rootdir=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))
    work=r'C:\Users\ghosh\Documents\Codex\2026-11-30\c\work\blender-lou'
    sys.stdout=open(os.path.join(work,'casino_props_export_fix.log'),'w',encoding='utf8',buffering=1);sys.stderr=sys.stdout
    names=['BackBarCabinet','Jukebox','FramedPortrait','PendantLamp','CuriosityTray','BarnBeam','WoodCrate','Barrel']
    groups={name:bpy.data.objects[name] for name in names}
    output=os.path.join(rootdir,'Assets','LiarsDen','Resources','Environment','CasinoProps.fbx')
    export_module_meshes(groups,output)
    result=audit(output)
    with open(os.path.join(work,'casino_props_fbx_audit.json'),'w',encoding='utf8') as f:json.dump(result,f,indent=2)
    print(json.dumps(result),flush=True)
    print('EXPORT_FIX_COMPLETE',flush=True)
