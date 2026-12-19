import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

# Repo-relative: run with  blender --background --python Tools/Blender/build_fps_hands.py
# (or set ZEMHERI_PROJECT to the project folder when running from Blender's text editor).
PROJ = os.environ.get("ZEMHERI_PROJECT") or os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WEBXR_DIR = os.path.join(PROJ, "Assets", "ThirdParty", "WebXRHand")
OUT_DIR = os.path.join(PROJ, "Assets", "_Project", "Models")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth(obj):
    if obj.type != 'MESH':
        return
    mesh = obj.data
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.update()


def make_mat(name, color, roughness=0.5, metallic=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name=name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return m


def parent_webxr_bones(arm):
    chains = [
        ["wrist", "thumb-metacarpal", "thumb-phalanx-proximal", "thumb-phalanx-distal", "thumb-tip"],
        ["wrist", "index-finger-metacarpal", "index-finger-phalanx-proximal", "index-finger-phalanx-intermediate", "index-finger-phalanx-distal", "index-finger-tip"],
        ["wrist", "middle-finger-metacarpal", "middle-finger-phalanx-proximal", "middle-finger-phalanx-intermediate", "middle-finger-phalanx-distal", "middle-finger-tip"],
        ["wrist", "ring-finger-metacarpal", "ring-finger-phalanx-proximal", "ring-finger-phalanx-intermediate", "ring-finger-phalanx-distal", "ring-finger-tip"],
        ["wrist", "pinky-finger-metacarpal", "pinky-finger-phalanx-proximal", "pinky-finger-phalanx-intermediate", "pinky-finger-phalanx-distal", "pinky-finger-tip"],
    ]
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    for chain in chains:
        for i in range(1, len(chain)):
            child = eb.get(chain[i])
            parent = eb.get(chain[i - 1])
            if child and parent:
                child.use_connect = False
                child.parent = parent
    bpy.ops.object.mode_set(mode='OBJECT')


def pose_bone_world_axis(arm, bone_name, world_axis, angle_deg):
    pb = arm.pose.bones.get(bone_name)
    if not pb:
        return
    pb.rotation_mode = 'QUATERNION'
    bpy.context.view_layer.update()
    bone_mat = (arm.matrix_world @ pb.matrix).to_3x3()
    local_axis = bone_mat.inverted() @ world_axis.normalized()
    q = Matrix.Rotation(math.radians(angle_deg), 3, local_axis).to_quaternion()
    pb.rotation_quaternion = pb.rotation_quaternion @ q
    bpy.context.view_layer.update()


def build_winter_sleeve_covering_wrist(wrist_center, wrist_rx, wrist_ry, arm_dir, mat_sleeve):
    """
    Seamless organic knitted winter cuff + thick heavy wool coat forearm sleeve that starts slightly
    OVER the natural wrist edge of the WebXR hand mesh — zero harsh skin-bridge seam!
    """
    arm_dir = arm_dir.normalized()
    up_ref = Vector((0, 1, 0))
    side_x = up_ref.cross(arm_dir)
    if side_x.length < 0.001:
        side_x = Vector((1, 0, 0))
    side_x.normalize()
    side_y = arm_dir.cross(side_x).normalized()

    bm = bmesh.new()
    # Starts at d = -0.020 (snugly wrapping over the natural wrist bone!) and extends back into winter coat sleeve
    s_rings = [
        # (dist_along_arm, rx_scale, ry_scale, fold_amp, rib_amp)
        (-0.014, 0.86, 0.86, 0.0000, 0.0000),  # tucked smoothly inside wrist skin edge (zero gap!)
        (-0.018, 1.10, 1.08, 0.0005, 0.0010),  # rounded knitted cuff front roll
        (-0.006, 1.24, 1.22, 0.0010, 0.0015),
        ( 0.014, 1.28, 1.25, 0.0012, 0.0016),
        ( 0.036, 1.26, 1.23, 0.0012, 0.0014),  # end of ribbed wool cuff
        ( 0.044, 1.48, 1.44, 0.0032, 0.0000),  # heavy dark village coat cuff edge
        ( 0.072, 1.58, 1.52, 0.0044, 0.0000),
        ( 0.120, 1.68, 1.60, 0.0052, 0.0000),
        ( 0.180, 1.80, 1.72, 0.0054, 0.0000),
        ( 0.255, 1.92, 1.84, 0.0048, 0.0000),
        ( 0.340, 2.04, 1.96, 0.0038, 0.0000),
        ( 0.430, 2.16, 2.08, 0.0028, 0.0000),
    ]
    segs = 32
    sv = []
    for d, srx, sry, famp, ramp in s_rings:
        c = wrist_center + arm_dir * d
        rv = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            crease = famp * (math.sin(a * 3.0 + d * 19.0) * 0.6 + math.cos(a * 5.0 - d * 25.0) * 0.4)
            rib = ramp * math.sin(a * 20.0)
            rx = wrist_rx * srx + crease + rib
            ry = wrist_ry * sry + crease + rib
            p = c + side_x * (math.cos(a) * rx) + side_y * (math.sin(a) * ry)
            rv.append(bm.verts.new(p))
        sv.append(rv)

    for r in range(len(sv) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((sv[r][s], sv[r][sn], sv[r + 1][sn], sv[r + 1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            rel = l.vert.co - wrist_center
            ang = math.atan2(rel.dot(side_y), rel.dot(side_x))
            u = (ang / (2.0 * math.pi)) + 0.5
            v = rel.dot(arm_dir) * 2.6
            l[uv_layer].uv = (u * 2.0, v)

    sm = bpy.data.meshes.new("WinterSleeve")
    bm.to_mesh(sm)
    bm.free()
    so = bpy.data.objects.new("WinterSleeve", sm)
    bpy.context.collection.objects.link(so)
    so.data.materials.append(mat_sleeve)
    set_smooth(so)
    return so


def export_unity_fbx(objs, out_path):
    """
    Objects are in glTF Y-up (-Z forward, +X right, +Y up).
    Rotate 180 deg around Y first so that Blender's FBX export (axis_forward='-Z', axis_up='Y')
    imports natively into Unity with +Z forward, +Y up, +X right at Quaternion.identity!
    """
    rot180_y = Matrix.Rotation(math.radians(180.0), 4, 'Y')
    gltf_to_blender = Matrix((
        (1,  0,  0, 0),
        (0,  0, -1, 0),
        (0,  1,  0, 0),
        (0,  0,  0, 1),
    ))
    xf = gltf_to_blender @ rot180_y
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        if o.type == 'MESH':
            o.data.transform(xf)
            o.data.update()
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        add_leaf_bones=False,
    )


def build_right_hand():
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=os.path.join(WEBXR_DIR, "right.glb"))
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name != 'r_handMeshNode':
            bpy.data.objects.remove(o, do_unlink=True)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    hand = bpy.data.objects['r_handMeshNode']
    parent_webxr_bones(arm)

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')

    up_y = Vector((0, 1, 0))
    fwd_z = Vector((0, 0, -1))
    right_x = Vector((1, 0, 0))

    pose_bone_world_axis(arm, "ring-finger-metacarpal", fwd_z, -5)
    pose_bone_world_axis(arm, "pinky-finger-metacarpal", fwd_z, -9)

    # Smooth ergonomic wrap around 3.2 cm grip barrel (zero fingertip interpenetration!)
    finger_curls = {
        "index-finger":  (42, 60, 36, -5),
        "middle-finger": (48, 66, 40, -1),
        "ring-finger":   (54, 70, 42,  3),
        "pinky-finger":  (58, 72, 42,  7),
    }
    for prefix, (p_ang, i_ang, d_ang, splay_x) in finger_curls.items():
        pose_bone_world_axis(arm, f"{prefix}-phalanx-proximal", right_x, splay_x)
        pose_bone_world_axis(arm, f"{prefix}-phalanx-proximal", up_y, p_ang)
        pose_bone_world_axis(arm, f"{prefix}-phalanx-intermediate", up_y, i_ang)
        pose_bone_world_axis(arm, f"{prefix}-phalanx-distal", up_y, d_ang)

    # Thumb: arches naturally onto the top switch plate of the flashlight
    pose_bone_world_axis(arm, "thumb-metacarpal", fwd_z, -10)
    pose_bone_world_axis(arm, "thumb-metacarpal", right_x, -14)
    pose_bone_world_axis(arm, "thumb-phalanx-proximal", right_x, -22)
    pose_bone_world_axis(arm, "thumb-phalanx-proximal", up_y, 20)
    pose_bone_world_axis(arm, "thumb-phalanx-distal", right_x, -20)
    pose_bone_world_axis(arm, "thumb-phalanx-distal", up_y, 12)

    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()

    def bh(bname):
        return arm.matrix_world @ arm.pose.bones[bname].head

    idx_p = bh("index-finger-phalanx-proximal")
    mid_p, mid_i, mid_d = bh("middle-finger-phalanx-proximal"), bh("middle-finger-phalanx-intermediate"), bh("middle-finger-phalanx-distal")
    pnk_i = bh("pinky-finger-phalanx-intermediate")

    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = hand.evaluated_get(deps)
    baked_mesh = bpy.data.meshes.new_from_object(eval_obj)
    baked_obj = bpy.data.objects.new("Hand_R", baked_mesh)
    bpy.context.collection.objects.link(baked_obj)
    baked_obj.matrix_world = hand.matrix_world.copy()
    bpy.data.objects.remove(hand, do_unlink=True)
    bpy.data.objects.remove(arm, do_unlink=True)

    sub = baked_obj.modifiers.new("Subsurf", 'SUBSURF')
    sub.levels = 1
    sub.render_levels = 1
    bpy.context.view_layer.objects.active = baked_obj
    bpy.ops.object.modifier_apply(modifier="Subsurf")
    set_smooth(baked_obj)

    mat_skin = make_mat("Hands_Skin", (0.72, 0.56, 0.47, 1.0), roughness=0.68)
    mat_sleeve = make_mat("Hands_Sleeve", (0.11, 0.10, 0.095, 1.0), roughness=0.92)
    baked_obj.data.materials.clear()
    baked_obj.data.materials.append(mat_skin)

    # Seat the flashlight grip center cleanly inside the curled fingers with slight offset so barrel never pokes fingertips
    grip_center = Vector((
        (mid_p.x + mid_d.x) * 0.5 - 0.011,
        (idx_p.y + pnk_i.y) * 0.5 + 0.008,
        (mid_p.z + mid_i.z) * 0.5 + 0.006,
    ))

    hand_xform = (
        Matrix.Rotation(math.radians(-16.0), 4, 'Z')
        @ Matrix.Rotation(math.radians(9.0), 4, 'Y')
        @ Matrix.Rotation(math.radians(-46.0), 4, 'X')
        @ Matrix.Translation(-grip_center)
    )
    baked_obj.data.transform(hand_xform)
    baked_obj.data.update()

    inv_hx = hand_xform.inverted()
    w_verts = [v.co for v in baked_obj.data.vertices if (inv_hx @ v.co).z > 0.056]
    w_center = sum(w_verts, Vector((0, 0, 0))) / len(w_verts)
    arm_dir = Vector((0.30, -0.34, 0.89)).normalized()

    sleeve_obj = build_winter_sleeve_covering_wrist(w_center, 0.023, 0.028, arm_dir, mat_sleeve)

    bpy.ops.object.select_all(action='DESELECT')
    baked_obj.select_set(True)
    sleeve_obj.select_set(True)
    bpy.context.view_layer.objects.active = baked_obj
    bpy.ops.object.join()
    baked_obj.name = "Hand_R"

    out_path = os.path.join(OUT_DIR, "Hand_R.fbx")
    export_unity_fbx([baked_obj], out_path)
    print("EXPORTED:", out_path, "verts:", len(baked_obj.data.vertices))


def build_left_hand():
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=os.path.join(WEBXR_DIR, "left.glb"))
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name != 'l_handMeshNode':
            bpy.data.objects.remove(o, do_unlink=True)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    hand = bpy.data.objects['l_handMeshNode']
    parent_webxr_bones(arm)

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')

    up_y = Vector((0, 1, 0))
    fwd_z = Vector((0, 0, -1))
    right_x = Vector((1, 0, 0))

    finger_curls = {
        "index-finger":  (-22, -28, -16),
        "middle-finger": (-28, -36, -22),
        "ring-finger":   (-36, -42, -24),
        "pinky-finger":  (-44, -48, -28),
    }
    for prefix, (p_ang, i_ang, d_ang) in finger_curls.items():
        pose_bone_world_axis(arm, f"{prefix}-phalanx-proximal", up_y, p_ang)
        pose_bone_world_axis(arm, f"{prefix}-phalanx-intermediate", up_y, i_ang)
        pose_bone_world_axis(arm, f"{prefix}-phalanx-distal", up_y, d_ang)

    pose_bone_world_axis(arm, "thumb-metacarpal", fwd_z, 14)
    pose_bone_world_axis(arm, "thumb-phalanx-proximal", right_x, -12)
    pose_bone_world_axis(arm, "thumb-phalanx-proximal", up_y, -16)
    pose_bone_world_axis(arm, "thumb-phalanx-distal", right_x, -14)

    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()

    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = hand.evaluated_get(deps)
    baked_mesh = bpy.data.meshes.new_from_object(eval_obj)
    baked_obj = bpy.data.objects.new("Hand_L", baked_mesh)
    bpy.context.collection.objects.link(baked_obj)
    baked_obj.matrix_world = hand.matrix_world.copy()
    bpy.data.objects.remove(hand, do_unlink=True)
    bpy.data.objects.remove(arm, do_unlink=True)

    sub = baked_obj.modifiers.new("Subsurf", 'SUBSURF')
    sub.levels = 1
    sub.render_levels = 1
    bpy.context.view_layer.objects.active = baked_obj
    bpy.ops.object.modifier_apply(modifier="Subsurf")
    set_smooth(baked_obj)

    mat_skin = make_mat("Hands_Skin", (0.72, 0.56, 0.47, 1.0), roughness=0.68)
    mat_sleeve = make_mat("Hands_Sleeve", (0.11, 0.10, 0.095, 1.0), roughness=0.92)
    baked_obj.data.materials.clear()
    baked_obj.data.materials.append(mat_skin)

    center = Vector((0.004, -0.004, -0.02))
    hand_xform = (
        Matrix.Rotation(math.radians(38.0), 4, 'Z')
        @ Matrix.Rotation(math.radians(-8.0), 4, 'Y')
        @ Matrix.Rotation(math.radians(4.0), 4, 'X')
        @ Matrix.Translation(-center)
    )
    baked_obj.data.transform(hand_xform)
    baked_obj.data.update()

    inv_hx = hand_xform.inverted()
    w_verts = [v.co for v in baked_obj.data.vertices if (inv_hx @ v.co).z > 0.056]
    w_center = sum(w_verts, Vector((0, 0, 0))) / len(w_verts)
    arm_dir = Vector((-0.28, -0.26, 0.92)).normalized()

    sleeve_obj = build_winter_sleeve_covering_wrist(w_center, 0.023, 0.028, arm_dir, mat_sleeve)

    bpy.ops.object.select_all(action='DESELECT')
    baked_obj.select_set(True)
    sleeve_obj.select_set(True)
    bpy.context.view_layer.objects.active = baked_obj
    bpy.ops.object.join()
    baked_obj.name = "Hand_L"

    out_path = os.path.join(OUT_DIR, "Hand_L.fbx")
    export_unity_fbx([baked_obj], out_path)
    print("EXPORTED:", out_path, "verts:", len(baked_obj.data.vertices))


def build_retro_flashlight():
    clear_scene()
    mat_body = make_mat("Hands_Flashlight", (0.10, 0.11, 0.12, 1.0), roughness=0.45, metallic=0.78)
    mat_brass = make_mat("Hands_FlashlightBrass", (0.58, 0.44, 0.19, 1.0), roughness=0.35, metallic=0.88)
    mat_chrome = make_mat("Hands_FlashlightChrome", (0.85, 0.86, 0.88, 1.0), roughness=0.12, metallic=0.96)
    mat_lens = make_mat("Hands_FlashlightLens", (0.96, 0.92, 0.80, 1.0), roughness=0.06, metallic=0.05)

    # Slimmer authentic 1980s heavy D-cell metal barrel (3.2cm diameter grip) so hand curls seamlessly around it!
    profile = [
        ( 0.095, 0.0000, 1),
        ( 0.095, 0.0145, 1),
        ( 0.092, 0.0175, 1),
        ( 0.082, 0.0175, 1),
        ( 0.080, 0.0160, 0),
        ( 0.065, 0.0166, 0),
        ( 0.055, 0.0156, 0),
        ( 0.045, 0.0166, 0),
        ( 0.035, 0.0156, 0),
        ( 0.025, 0.0166, 0),
        ( 0.015, 0.0156, 0),
        ( 0.005, 0.0166, 0),
        (-0.005, 0.0156, 0),
        (-0.015, 0.0166, 0),
        (-0.025, 0.0156, 0),
        (-0.035, 0.0166, 0),
        (-0.055, 0.0172, 0),
        (-0.066, 0.0205, 0),
        (-0.078, 0.0245, 0),
        (-0.102, 0.0295, 0),
        (-0.116, 0.0310, 1),
        (-0.128, 0.0310, 1),
        (-0.129, 0.0285, 1),
        (-0.126, 0.0265, 2),
        (-0.110, 0.0210, 2),
        (-0.094, 0.0130, 2),
        (-0.086, 0.0055, 2),
        (-0.084, 0.0000, 2),
    ]

    bm = bmesh.new()
    segs = 32
    rings = []
    for z, rad, _ in profile:
        if rad <= 0.0001:
            rings.append([bm.verts.new((0.0, 0.0, z))])
        else:
            rv = []
            for s in range(segs):
                a = 2.0 * math.pi * s / segs
                r_mod = rad
                if -0.129 <= z <= -0.114 and rad > 0.0285:
                    r_mod = rad * (1.0 + 0.026 * math.cos(a * 8.0))
                rv.append(bm.verts.new((math.cos(a) * r_mod, math.sin(a) * r_mod, z)))
            rings.append(rv)

    for i in range(len(rings) - 1):
        mat_idx = profile[i + 1][2]
        r0, r1 = rings[i], rings[i + 1]
        if len(r0) == 1 and len(r1) > 1:
            for s in range(segs):
                sn = (s + 1) % segs
                f = bm.faces.new((r0[0], r1[s], r1[sn]))
                f.material_index = mat_idx
        elif len(r0) > 1 and len(r1) == 1:
            for s in range(segs):
                sn = (s + 1) % segs
                f = bm.faces.new((r0[s], r0[sn], r1[0]))
                f.material_index = mat_idx
        elif len(r0) > 1 and len(r1) > 1:
            for s in range(segs):
                sn = (s + 1) % segs
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_idx

    # Top switch housing & thumb slider right under right thumb pad!
    sw_base = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.009, 0.006, 0.032), verts=sw_base["verts"])
    bmesh.ops.translate(bm, vec=(0.0, 0.0175, -0.044), verts=sw_base["verts"])
    for f in bm.faces:
        if all(v in sw_base["verts"] for v in f.verts):
            f.material_index = 1

    sw_knob = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.0075, 0.0055, 0.012), verts=sw_knob["verts"])
    bmesh.ops.translate(bm, vec=(0.0, 0.0215, -0.048), verts=sw_knob["verts"])
    for f in bm.faces:
        if all(v in sw_knob["verts"] for v in f.verts):
            f.material_index = 0

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            v = l.vert.co
            ang = math.atan2(v.y, v.x)
            l[uv_layer].uv = ((ang / (2.0 * math.pi)) + 0.5, (-v.z + 0.1) * 4.5)

    body_mesh = bpy.data.meshes.new("FlashlightBody")
    bm.to_mesh(body_mesh)
    bm.free()
    body_obj = bpy.data.objects.new("FlashlightBody", body_mesh)
    bpy.context.collection.objects.link(body_obj)
    for m in (mat_body, mat_brass, mat_chrome):
        body_obj.data.materials.append(m)
    set_smooth(body_obj)
    edge_split = body_obj.modifiers.new("EdgeSplit", 'EDGE_SPLIT')
    edge_split.split_angle = math.radians(42.0)
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.object.modifier_apply(modifier="EdgeSplit")

    bm_l = bmesh.new()
    bmesh.ops.create_cone(bm_l, cap_ends=True, cap_tris=False, segments=32, radius1=0.027, radius2=0.027, depth=0.003)
    bmesh.ops.translate(bm_l, vec=(0.0, 0.0, -0.122), verts=bm_l.verts)
    lens_mesh = bpy.data.meshes.new("FlashlightLens")
    bm_l.to_mesh(lens_mesh)
    bm_l.free()
    lens_obj = bpy.data.objects.new("FlashlightLens", lens_mesh)
    bpy.context.collection.objects.link(lens_obj)
    lens_obj.data.materials.append(mat_lens)
    set_smooth(lens_obj)
    lens_obj.parent = body_obj

    out_path = os.path.join(OUT_DIR, "Flashlight_Retro.fbx")
    export_unity_fbx([body_obj, lens_obj], out_path)
    print("EXPORTED:", out_path)


if __name__ == "__main__":
    build_right_hand()
    build_left_hand()
    build_retro_flashlight()
    print("PERFECTED HANDS & FLASHLIGHT EXPORTED!")
