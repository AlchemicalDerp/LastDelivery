"""Builds Male178.fbx from male178.glb (the source model, generated and owned by the project).

Adds two clips the source lacks: Pose_Cover (a low hunched crouch whose head stays under a 1.05 m
counter) and CrouchWalk (the walk with the hips lowered). Legs are re-solved with an analytic two-bone
IK so the feet stay where the source clip put them. The bone-display mesh and empty shape-key takes
are dropped, the armature is named "Rig".

Run from this folder with Blender 4.2+ or the bpy module:
    blender -b -P make_fbx.py -- ../Male178.fbx
    python make_fbx.py -- ../Male178.fbx
"""
import bpy, math, sys
from mathutils import Matrix, Vector
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "Male178.fbx"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath="male178.glb")
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
arm.name = "Rig"
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.parent is None:
        bpy.data.objects.remove(o)
scene = bpy.context.scene
pbs = arm.pose.bones
order = []
def walk(b):
    order.append(b.name)
    for c in b.children: walk(c)
for b in arm.data.bones:
    if b.parent is None: walk(b)

def use(action):
    arm.animation_data_create(); arm.animation_data.action = action
    if action is not None and action.slots: arm.animation_data.action_slot = action.slots[0]

def sample(action, frame):
    use(action)
    scene.frame_set(int(math.floor(frame)), subframe=frame - math.floor(frame))
    bpy.context.view_layer.update()
    return {n: pbs[n].matrix.copy() for n in order}

def rot_about(point, axis, deg):
    return Matrix.Translation(point) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-point)

def two_bone(hip, ankle, l1, l2, forward):
    d = ankle - hip; dist = min(d.length, l1 + l2 - 1e-4); dist = max(dist, abs(l1 - l2) + 1e-4)
    dn = d.normalized()
    # knee bends toward the pole (forward), in the plane of hip->ankle and the pole
    pole = (forward - dn * forward.dot(dn)).normalized()
    a = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist)
    h = math.sqrt(max(l1 * l1 - a * a, 0.0))
    return hip + dn * a + pole * h

def aim(m, new_head, new_dir, child_head):
    old_dir = (child_head - m.translation).normalized()
    r = old_dir.rotation_difference(new_dir.normalized()).to_matrix().to_4x4()
    rot = r @ m.to_3x3().to_4x4()
    rot.translation = new_head
    return rot

FORWARD = Vector((0, -1, 0))   # glTF +Z forward is Blender -Y
X = Vector((1, 0, 0))

def modify(orig, hips_drop, bends):
    """orig: bone -> pose matrix. bends: bone -> extra pitch (deg, + = forward). Legs keep orig feet."""
    want, solved = {}, set()
    for n in order:
        if n in solved:
            continue
        b = arm.data.bones[n]
        if b.parent is None:
            want[n] = Matrix.Translation((0, 0, -hips_drop)) @ orig[n]
        else:
            p = b.parent.name
            want[n] = want[p] @ orig[p].inverted() @ orig[n]
        if n in bends:
            want[n] = rot_about(want[n].translation.copy(), X, bends[n]) @ want[n]
        if n.endswith("UpLeg"):
            side = n[:-5]
            up, low, foot = side + "UpLeg", side + "Leg", side + "Foot"
            hip = want[n].translation.copy()
            ankle = orig[foot].translation.copy()
            l1 = (orig[low].translation - orig[up].translation).length
            l2 = (orig[foot].translation - orig[low].translation).length
            knee = two_bone(hip, ankle, l1, l2, FORWARD)
            child = (want[n] @ orig[up].inverted() @ orig[low]).translation
            want[up] = aim(want[n], hip, knee - hip, child)
            low_m = want[up] @ orig[up].inverted() @ orig[low]
            foot_head = (low_m @ orig[low].inverted() @ orig[foot]).translation
            want[low] = aim(low_m, knee, ankle - knee, foot_head)
            want[foot] = orig[foot].copy()
            solved.update({low, foot})
    return want

def bake(name, frames_out):
    """frames_out: list of (frame, matrices)."""
    use(None)
    for pb in pbs:
        pb.rotation_mode = "QUATERNION"
    act = bpy.data.actions.new(name)
    use(act)
    act = arm.animation_data.action
    for frame, mats in frames_out:
        for n in order:
            pbs[n].matrix = mats[n]
            bpy.context.view_layer.update()
        drift = max(pbs[n].location.length for n in order if n != "Hips")
        if drift > 0.002 and frame == 0.0: print([(n, tuple(round(v,3) for v in pbs[n].location)) for n in order if pbs[n].location.length > 0.002])
        if drift > 0.002:
            print("WARNING", name, frame, "child bone offset", round(drift, 4))
        for n in order:
            if n == "Hips":
                pbs[n].keyframe_insert("location", frame=frame, group=n)
            pbs[n].keyframe_insert("rotation_quaternion", frame=frame, group=n)
    act.use_fake_user = True
    return act

COVER_BENDS = {"Spine": 14, "Spine1": 14, "Spine2": 12, "Neck": -20, "Head": -18}
crouch = sample(bpy.data.actions["Pose_Crouch"], 0)
cover = modify(crouch, 0.17, COVER_BENDS)

walk_act = bpy.data.actions["WalkCycle"]
end = walk_act.frame_range[1]
steps = 20
WALK_BENDS = {"Spine": 12, "Spine1": 12, "Spine2": 10, "Neck": -14, "Head": -14}
cw = []
for i in range(steps + 1):
    f = end * i / steps
    cw.append((f, modify(sample(walk_act, f), 0.27, WALK_BENDS)))

bake("Pose_Cover", [(0.0, cover), (0.8, cover)])
bake("CrouchWalk", cw)

def report(name, frame=0.0):
    m = sample(bpy.data.actions[name], frame)
    g = lambda n: tuple(round(v, 3) for v in (arm.matrix_world @ m[n]).translation)
    top = arm.matrix_world @ pbs["HeadTop_End"].matrix.translation if "HeadTop_End" in pbs else None
    print(name, frame, "hips", g("Hips"), "head", g("Head"), "top", g("HeadTop_End"), "Lfoot", g("LeftFoot"), "Lknee", g("LeftLeg"), "Rfoot", g("RightFoot"))
for n, f in [("Pose_Crouch", 0), ("Pose_Cover", 0), ("WalkCycle", 6.6), ("CrouchWalk", 6.6), ("CrouchWalk", 19.8)]:
    report(n, f)

# export
for a in bpy.data.actions:
    for slot in list(a.slots):
        if slot.target_id_type == "KEY":
            a.slots.remove(slot)
for key in bpy.data.shape_keys:
    key.animation_data_clear()
use(None)
for pb in pbs:
    pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.scale = (1, 1, 1)
# Unity takes a model's default pose from its first take (the file names no current take), and builds
# the humanoid avatar from that pose. "BindPose" sorts first and holds the rest T-pose.
bind = bpy.data.actions.new("BindPose")
use(bind)
for frame in (0.0, 1.0):
    for n in order:
        if n == "Hips":
            pbs[n].keyframe_insert("location", frame=frame, group=n)
        pbs[n].keyframe_insert("rotation_quaternion", frame=frame, group=n)
bind.use_fake_user = True
assert sorted(a.name for a in bpy.data.actions)[0] == "BindPose"
use(bpy.data.actions["Pose_Standing"])
scene.frame_set(0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    use_armature_deform_only=True, add_leaf_bones=False, mesh_smooth_type="FACE", use_mesh_modifiers=False,
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
print("exported", OUT)
