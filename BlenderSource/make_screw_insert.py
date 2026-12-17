import bpy, bmesh, math, os
from mathutils import Vector

OUT = os.path.expanduser("~/workspace/kurukuru-work/BlenderSource")
os.makedirs(OUT, exist_ok=True)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()

def lathe(name, profile, steps=96):
    # profile: list of (r, z). Build an edge loop in XZ plane and spin it
    # with Blender's Screw modifier, then apply.
    verts = [(r, 0.0, z) for r, z in profile]
    edges = [(i, i + 1) for i in range(len(verts) - 1)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, edges, [])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    mod = obj.modifiers.new("Spin", 'SCREW')
    mod.axis = 'Z'
    mod.angle = math.radians(360)
    mod.steps = steps
    mod.render_steps = steps
    mod.use_merge_vertices = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)
    return obj

def helical_thread(name, r_root, r_crest, pitch, z_start, turns, crest_w=0.05, root_w=0.12, inward=False):
    # Trapezoidal thread profile face, wound with the Screw modifier
    # (screw_offset = pitch), the standard Blender thread technique.
    if inward:
        prof = [(r_crest, z_start), (r_root, z_start + (root_w - crest_w) / 2),
                (r_root, z_start + (root_w + crest_w) / 2), (r_crest, z_start + root_w)]
    else:
        prof = [(r_root, z_start), (r_crest, z_start + (root_w - crest_w) / 2),
                (r_crest, z_start + (root_w + crest_w) / 2), (r_root, z_start + root_w)]
    verts = [(r, 0.0, z) for r, z in prof]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], [(0, 1, 2, 3)])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    mod = obj.modifiers.new("Thread", 'SCREW')
    mod.axis = 'Z'
    mod.angle = math.radians(360)
    mod.screw_offset = pitch
    mod.iterations = turns
    mod.steps = 72
    mod.render_steps = 72
    mod.use_merge_vertices = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)
    return obj

def boolean_union(a, b):
    bpy.context.view_layer.objects.active = a
    mod = a.modifiers.new("Union", 'BOOLEAN')
    mod.operation = 'UNION'
    mod.solver = 'EXACT'
    mod.object = b
    a.select_set(True)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    a.select_set(False)
    bpy.data.objects.remove(b, do_unlink=True)
    return a

def join_into(a, b):
    bpy.ops.object.select_all(action='DESELECT')
    a.select_set(True); b.select_set(True)
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.join()
    return a

def fix_normals(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()

def shade(obj):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    obj.select_set(False)

# ---------- Screw (pan head, real proportions: head dia = 2x shaft) ----------
screw_profile = [
    (0.001, -0.30), (0.10, -0.30), (0.148, -0.22),
    (0.148, 1.02), (0.160, 1.10), (0.200, 1.16),
    (0.330, 1.18), (0.359, 1.26), (0.355, 1.36),
    (0.320, 1.45), (0.240, 1.50), (0.120, 1.515), (0.001, 1.52),
]
screw = lathe("ScrewBody", screw_profile)
thread = helical_thread("ScrewThread", 0.140, 0.188, 0.20, -0.28, 7)
screw = boolean_union(screw, thread)
screw.name = "ScrewBody"
fix_normals(screw)
shade(screw)

# Cross recess: tapered cross prism sitting in the head top (dark submesh)
def cross_prism(name, half_len, half_w_top, half_w_bot, z_top, thickness):
    # 12-point cross outline
    def outline(hw):
        L = half_len
        return [(L, hw), (hw, hw), (hw, L), (-hw, L), (-hw, hw), (-L, hw),
                (-L, -hw), (-hw, -hw), (-hw, -L), (hw, -L), (hw, -hw), (L, -hw)]
    top = [(x, y, z_top) for x, y in outline(half_w_top)]
    bot = [(x, y, z_top - thickness) for x, y in outline(half_w_bot)]
    verts = top + bot
    faces = [tuple(range(12)), tuple(range(23, 11, -1))]
    for i in range(12):
        j = (i + 1) % 12
        faces.append((i, j, 12 + j, 12 + i))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj

# Cross recess: actually carve a tapered cross into the head top with a
# boolean difference, so it reads as one continuous recess, then tag the
# recess faces with the second material.
def cross_cutter(name, half_len, half_w_top, half_w_bot, z_bot, z_top):
    def outline(hw):
        L = half_len
        return [(L, hw), (hw, hw), (hw, L), (-hw, L), (-hw, hw), (-L, hw),
                (-L, -hw), (-hw, -hw), (-hw, -L), (hw, -L), (hw, -hw), (L, -hw)]
    bot = [(x, y, z_bot) for x, y in outline(half_w_bot)]
    top = [(x, y, z_top) for x, y in outline(half_w_top)]
    verts = bot + top
    faces = [tuple(range(11, -1, -1)), tuple(range(12, 24))]
    for i in range(12):
        j = (i + 1) % 12
        faces.append((i, j, 12 + j, 12 + i))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj

cutter = cross_cutter("CrossCutter", 0.235, 0.085, 0.055, 1.425, 1.620)
bpy.context.view_layer.objects.active = screw
mod = screw.modifiers.new("CrossRecess", 'BOOLEAN')
mod.operation = 'DIFFERENCE'
mod.solver = 'EXACT'
mod.object = cutter
screw.select_set(True)
bpy.ops.object.modifier_apply(modifier=mod.name)
screw.select_set(False)
bpy.data.objects.remove(cutter, do_unlink=True)
fix_normals(screw)
shade(screw)

def add_material(obj, name, color, metallic, roughness):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    obj.data.materials.append(mat)
    return len(obj.data.materials) - 1

screw_metal = add_material(screw, "ScrewMetal", (0.95, 0.65, 0.25), 0.85, 0.38)
screw_recess = add_material(screw, "ScrewRecess", (0.30, 0.19, 0.10), 0.60, 0.55)
for poly in screw.data.polygons:
    c = poly.center
    # recess walls and floor: inside the cross footprint, below the crown
    t = max(0.0, min(1.0, (c.z - 1.425) / 0.10))
    hw = 0.055 + (0.085 - 0.055) * t + 0.012
    in_cross = (abs(c.x) <= 0.245 and abs(c.y) <= hw) or (abs(c.y) <= 0.245 and abs(c.x) <= hw)
    poly.material_index = screw_recess if (in_cross and 1.40 < c.z < 1.505) else screw_metal

# ---------- Insert nut (brass, diamond knurl + circumferential groove) ----------
insert_profile = [
    (0.500, 0.000), (0.500, 0.050), (0.440, 0.090), (0.412, 0.140),
    (0.412, 0.260), (0.385, 0.300), (0.385, 0.360), (0.412, 0.400),
    (0.412, 0.520), (0.400, 0.575), (0.200, 0.575), (0.190, 0.550),
    (0.190, 0.060), (0.200, 0.000), (0.500, 0.000),
]
insert = lathe("InsertNut", insert_profile)

# Internal thread, half-pitch offset so it meshes with the screw thread
inner = helical_thread("InsertThread", 0.192, 0.152, 0.20, 0.0, 2, inward=True)
insert = join_into(insert, inner)

# Diamond knurl: 4-sided pyramids in offset rows around the body bands
studs = []
for row, z in enumerate([0.175, 0.235, 0.435, 0.495]):
    for i in range(36):
        a = (i + (0.5 if row % 2 else 0.0)) / 36 * math.tau
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.034, radius2=0.0,
                                        depth=0.035, location=(0.412 * math.cos(a), 0.412 * math.sin(a), z))
        stud = bpy.context.active_object
        stud.rotation_euler = (math.radians(90), 0, a + math.radians(45))
        # point the cone radially outward
        stud.rotation_euler = Vector((0, 0, 1)).rotation_difference(
            Vector((math.cos(a), math.sin(a), 0))).to_euler()
        studs.append(stud)
for s in studs:
    insert = join_into(insert, s)
insert.name = "InsertNut"
fix_normals(insert)
shade(insert)

add_material(insert, "BrassInsert", (0.85, 0.58, 0.28), 0.85, 0.42)

def smart_uv(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.003)
    bpy.ops.object.mode_set(mode='OBJECT')
    obj.select_set(False)

smart_uv(screw)
smart_uv(insert)

for obj in (screw, insert):
    print(obj.name, "verts", len(obj.data.vertices),
          "dims", tuple(round(d, 3) for d in obj.dimensions))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "kairo_screw_insert.blend"))

def export_obj(obj, filename):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.wm.obj_export(filepath=os.path.join(OUT, filename),
                          export_selected_objects=True,
                          export_materials=True,
                          export_uv=True,
                          export_normals=True,
                          up_axis='Y', forward_axis='NEGATIVE_Z')

export_obj(screw, "ScrewBody.obj")
export_obj(insert, "InsertNut.obj")
print("EXPORTED to", OUT)
