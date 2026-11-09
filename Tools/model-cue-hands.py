import bpy
import math
from mathutils import Vector, Matrix
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Modeling/Resources/CueHands'
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)

def material(name, color, roughness):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*color, 1)
    bs.inputs['Roughness'].default_value = roughness
    bs.inputs['Subsurface Weight'].default_value = .08
    return m

skin = material('Warm skin', (.57, .30, .19), .52)
nail = material('Natural nails', (.68, .44, .36), .34)
edge = material('Nail free edge', (.78, .68, .56), .42)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 12
# Bake the same fine skin grain used in the studio render for Unity.
nodes = skin.node_tree.nodes
links = skin.node_tree.links
bs = nodes.get('Principled BSDF')
coord = nodes.new('ShaderNodeTexCoord')
noise = nodes.new('ShaderNodeTexNoise')
noise.inputs['Scale'].default_value = 190
noise.inputs['Detail'].default_value = 3
links.new(coord.outputs['Object'], noise.inputs['Vector'])
ramp = nodes.new('ShaderNodeValToRGB')
ramp.color_ramp.elements[0].color = (.47, .245, .15, 1)
ramp.color_ramp.elements[1].color = (.55, .30, .20, 1)
links.new(noise.outputs['Fac'], ramp.inputs[0])
links.new(ramp.outputs['Color'], bs.inputs['Base Color'])
pores = nodes.new('ShaderNodeTexNoise')
pores.inputs['Scale'].default_value = 2600
pores.inputs['Detail'].default_value = 2
links.new(coord.outputs['Object'], pores.inputs['Vector'])
bump = nodes.new('ShaderNodeBump')
bump.inputs['Strength'].default_value = .28
bump.inputs['Distance'].default_value = .00012
links.new(pores.outputs['Fac'], bump.inputs['Height'])
links.new(bump.outputs['Normal'], bs.inputs['Normal'])

def mesh_object(name, vertices, faces, pieces, mat=skin):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    pieces.append(obj)
    return obj

def spline(points, t):
    q = t*(len(points)-1)
    i = min(int(q), len(points)-2)
    u = q-i
    p0, p1, p2, p3 = [Vector(points[max(0,min(len(points)-1,k))]) for k in (i-1,i,i+1,i+2)]
    return .5*((2*p1)+(-p0+p2)*u+(2*p0-5*p1+4*p2-p3)*u*u+(-p0+3*p1-3*p2+p3)*u*u*u)

def finger_surface(points, radius, pieces, name, curled):
    vertices, faces = [], []
    rings, sides = 36, 24
    frames = []
    for j in range(rings+1):
        t = j/rings
        center = spline(points,t)
        tangent = (spline(points,min(1,t+.005))-spline(points,max(0,t-.005))).normalized()
        side = Vector((1,0,0))
        side = (side-tangent*side.dot(tangent)).normalized()
        dorsal = tangent.cross(side).normalized() * (-1 if curled else 1)
        # Rounded fingertip, a gradual taper, and modest knuckle volume.
        taper = 1-.29*t
        if t > .86: taper *= math.sqrt(max(.005,1-((t-.86)/.145)**2))
        r = radius*taper*(1+.035*math.exp(-((t-.37)/.06)**2)+.025*math.exp(-((t-.70)/.05)**2))
        frames.append((center, tangent, side, dorsal, r))
        for k in range(sides):
            a = k/sides*math.tau
            # Small paired transverse folds at each finger joint.
            folds = sum(math.exp(-((t-p)/.010)**2) for p in (.35,.38,.68,.71))
            crease = .00032*folds*max(0,math.sin(a))**4
            v = center+side*(math.cos(a)*r)+dorsal*(math.sin(a)*(r*.83-crease))
            vertices.append(tuple(v))
    for j in range(rings):
        for k in range(sides):
            a=j*sides+k; b=j*sides+(k+1)%sides
            faces.append((a,b,b+sides,a+sides))
    faces.append(tuple(reversed(range(sides))))
    faces.append(tuple(rings*sides+k for k in range(sides)))
    mesh_object(name,vertices,faces,pieces)
    return frames[int(rings*.87)]

def fingernail(frame, details, name):
    center, tangent, side, dorsal, radius = frame
    vertices, faces = [], []
    rows, columns = 4, 4
    for row in range(rows+1):
        u = row/rows
        width = radius*.65*(.68+.32*math.sin(math.pi*u)**.35)
        for column in range(columns+1):
            v = column/columns*2-1
            p = center+tangent*((u-.50)*.014)+side*(v*width)+dorsal*(radius*.77+.0008*math.sqrt(max(0,1-v*v)))
            vertices.append(tuple(p))
    for row in range(rows):
        for column in range(columns):
            a=row*(columns+1)+column
            faces.append((a,a+1,a+columns+2,a+columns+1))
    obj = mesh_object('Nail '+name,vertices,faces,details,nail)
    for poly in obj.data.polygons:
        if poly.normal.dot(dorsal) < 0: poly.flip()
    obj.data.materials.append(edge)
    for poly in obj.data.polygons:
        if poly.index//columns >= rows-2: poly.material_index=1

def bake_skin(body, name):
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.02)
    bpy.ops.object.mode_set(mode='OBJECT')
    target = nodes.new('ShaderNodeTexImage')
    nodes.active = target
    for kind in ('BaseColor','Normal'):
        image = bpy.data.images.new(name+'_'+kind, width=1024, height=1024, alpha=False)
        image.colorspace_settings.name = 'sRGB' if kind=='BaseColor' else 'Non-Color'
        target.image = image
        scene.render.bake.margin=12
        if kind == 'BaseColor':
            scene.render.bake.use_pass_direct=False
            scene.render.bake.use_pass_indirect=False
            scene.render.bake.use_pass_color=True
            bpy.ops.object.bake(type='DIFFUSE')
        else:
            bpy.ops.object.bake(type='NORMAL')
        image.filepath_raw=str(OUT/(name+'_'+kind+'.png'))
        image.file_format='PNG'
        image.save()
    nodes.remove(target)

def ellipsoid(name, center, scale, pieces, mat=skin, direction=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, location=center)
    o = bpy.context.object
    o.name = name
    o.scale = scale
    if direction is not None:
        o.rotation_euler = Vector(direction).to_track_quat('Z', 'Y').to_euler()
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(mat)
    pieces.append(o)
    return o

def segment(a, b, radius, pieces, name):
    a, b = Vector(a), Vector(b)
    return ellipsoid(name, (a+b)/2, (radius, radius*.86, (b-a).length/2+radius*.65), pieces, direction=b-a)

def make_hand(name, curled):
    pieces, details = [], []
    ellipsoid('Metacarpal palm', (0, 0, 0), (.048, .022, .062), pieces)
    ellipsoid('Thenar thumb muscle', (-.031, -.006, -.009), (.027, .024, .038), pieces)
    ellipsoid('Little finger palm pad', (.032, -.005, -.016), (.018, .019, .041), pieces)
    segment((0, -.003, -.045), (0, -.01, -.128), .029, pieces, 'Tapered wrist')
    for i in range(4):
        x = (i-1.5)*.025
        length = [.078, .087, .081, .064][i]
        r = [.0115, .012, .011, .0095][i]
        start = Vector((x, .002, .039-abs(i-1.3)*.005))
        points = [start]
        if curled:
            # Curl the phalanges around the cue axis; leave a channel for its shaft.
            offsets = [(0, .022, .023), (0, .049, .017), (0, .058, -.006)]
            for dx, dy, dz in offsets:
                points.append(start+Vector((dx, dy, dz))*(length/.083))
        else:
            spread = (i-1.4)*.13
            for fraction, y in [(.43, -.011), (.76, -.024), (1, -.026)]:
                points.append(start+Vector((math.sin(spread)*length*fraction, y, length*fraction)))
        frame = finger_surface(points, r, pieces, 'Continuous finger '+str(i+1), curled)
        fingernail(frame,details,str(i+1))
    thumb = [(-.038, -.004, -.017), (-.062, .007, .006), (-.050, .030, .031), (-.027, .034, .045)] if not curled else [(-.038, -.004, -.017), (-.057, .015, .009), (-.041, .041, .026), (-.014, .049, .023)]
    frame = finger_surface(thumb,.014,pieces,'Opposable thumb',curled)
    fingernail(frame,details,'Thumb')
    bpy.ops.object.select_all(action='DESELECT')
    for o in pieces: o.select_set(True)
    bpy.context.view_layer.objects.active = pieces[0]
    bpy.ops.object.join()
    body = bpy.context.object
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    remesh = body.modifiers.new('Continuous anatomical surface', 'REMESH')
    remesh.mode = 'VOXEL'
    remesh.voxel_size = .00085
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    smooth = body.modifiers.new('Soften skin transitions', 'SMOOTH')
    smooth.factor = .65
    smooth.iterations = 4
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    # Sculpt tendons into the dorsal skin instead of attaching raised tubes.
    for vertex in body.data.vertices:
        p = vertex.co
        if -.070 < p.z < .038 and p.y > .008:
            progress = (p.z+.070)/.108
            elevation = 0
            for i in range(4):
                x = (i-1.5)*.025*(.4+.6*progress)
                elevation += .0010*math.exp(-((p.x-x)/.0045)**2)*math.sin(math.pi*progress)
            p.y += elevation*min(1,(p.y-.008)/.008)
    dec = body.modifiers.new('Game mesh', 'DECIMATE')
    body.data.calc_loop_triangles()
    dec.ratio = min(1, 1400 / max(1,len(body.data.loop_triangles)))
    bpy.ops.object.modifier_apply(modifier=dec.name)
    for o in [body]+details:
        for p in o.data.polygons: p.use_smooth = False
    body.name = name+' Skin'
    # Recalculate outward normals after joining the individually swept surfaces.
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    bake_skin(body,name)
    # Export mesh coordinates directly in Unity's X/right Y/up Z/forward convention.
    with (OUT/(name+'.obj')).open('w') as f:
        f.write('# Blender authored cue hand, meters\n')
        offset, uv_offset = 1, 1
        for index, o in enumerate([body]+details):
            f.write('o '+('Skin' if o == body else 'Nail'+str(index))+'\ns off\n')
            for v in o.data.vertices:
                v = o.matrix_world @ v.co
                f.write(f'v {v.x:.6f} {v.y:.6f} {v.z:.6f}\n')
            uv = o.data.uv_layers.active
            if uv:
                for loop in uv.data: f.write(f'vt {loop.uv.x:.6f} {loop.uv.y:.6f}\n')
            for p in o.data.polygons:
                f.write('f '+' '.join(str(offset+o.data.loops[li].vertex_index)+(('/'+str(uv_offset+li)) if uv else '') for li in p.loop_indices)+'\n')
            offset += len(o.data.vertices)
            if uv: uv_offset += len(uv.data)
    return [body]+details

bridge = make_hand('BridgeHand', False)
grip = make_hand('GripHand', True)
for o in grip: o.location.x += .20
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Artifacts/CueHands.blend'))
# Studio view: show both poses with their dorsal surfaces facing the camera.
world = bpy.context.scene.world
world.color = (.16,.16,.16)
bpy.ops.object.camera_add(location=(.28,.40,.42))
camera = bpy.context.object
camera.rotation_euler = (Vector((.10,0,.015))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type = 'ORTHO'
camera.data.ortho_scale = .48
bpy.context.scene.camera = camera
for location, power, size in [((.1,.45,.3),45,.4), ((-.3,.1,0),20,.3)]:
    bpy.ops.object.light_add(type='AREA', location=location)
    light = bpy.context.object
    light.data.energy = power*.16
    light.data.shape = 'DISK'
    light.data.size = size
    light.rotation_euler = (Vector((.1,0,0))-light.location).to_track_quat('-Z','Y').to_euler()
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 32
scene.render.resolution_x = 1100
scene.render.resolution_y = 800
scene.render.resolution_percentage = 100
scene.render.filepath = str(ROOT/'Artifacts/CueHands.png')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Artifacts/CueHands.blend'))
bpy.ops.render.render(write_still=True)
