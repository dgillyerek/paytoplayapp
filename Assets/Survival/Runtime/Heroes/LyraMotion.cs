using Survival.Domain.Roster;

namespace Survival.Domain.Heroes
{
/// <summary>
/// Lyra fitted/tighten (Design blender_rig_tighten_20261008, look PASS 2026-10-08).
/// Mixamo-compatible mixamorig, 20 bones (Derek removed both ToeBase bones 2026-10-08; toes ride the Foot). Rest bind, 1 s Scene walk at 30 fps,
/// attack add-on (attack_20261008). Replaces prior blenderig + attack_20261007.
/// Bones bound by name. Staff stays in RightHand. Imported Generic (2026-10-12): Humanoid retargeting with root motion off
/// stripped the attack's 72 deg body turn and hip travel into discarded root motion.
/// </summary>
    public static class LyraMotion
    {
        public const string ThemePackDir = "ThemePack/fantasy_kingdom_a/art/heroes/3d/lyra";
        public const string RestFileName = "LYRA_blenderig.fbx";
        public const string WalkFileName = "LYRA_blenderig_walk.fbx";
        public const string RestThemePackRel = ThemePackDir + "/" + RestFileName;
        public const string WalkThemePackRel = ThemePackDir + "/" + WalkFileName;
        public const string AttackPoseName = BlenderRigAttackSpec.PoseName;
        public const string AttackFileName = LyraAttack.FileName;
        public const string RejectedMixamoFileName = "LYRA_rig.fbx";

        public const string RestPoseName = BlenderRigSpec.RestPoseName;
        public const string WalkPoseName = "walk";
        public const string WalkTakeName = "Scene";
        public const float WalkSeconds = 1f;
        public const float WalkFrameRate = 30f;
        public const int WalkLastFrame = 30;
        public const int BoneCount = 20;

        /// <summary>
        /// Spawn yaw (Unity degrees about +Y) that squares Lyra to the camera. Derek's mesh is sculpted turned
        /// about 8 deg to her right in the bind pose (chest mirror plane -8 deg, pelvis -10 deg, hip-joint line -5.6 deg,
        /// while the shoulder bones are square), so with no yaw she reads as facing her right. -8 turns her 8 deg to her
        /// left. Set on the actor transform, so the clips, the staff and the bolt rotate with her; the attack aims 8 deg to
        /// her right in clip space so the bolt still flies straight at the camera (+Z). Not used by the battle scene.
        /// </summary>
        public const float FacingYawDegrees = -8f;

        public const string TextureFolder = "LYRA_blenderig.fbm";
        public const string BaseColorFile = "LYRA_tighten_basecolor_0.jpg";
        public const string NormalFile = "LYRA_tighten_normal_2.jpg";

        public const string BoneRoot = MixamoHumanoidBones.Root;

        // Attack rotation (2026-10-18): Mixamo clips downloaded on the auto-rigged LYRA.fbx (same 20 mixamorig names),
        // retargeted onto this rig by world rotation from rest, body bones only, hips' ground travel removed, blended in
        // from rest (left foot steps forward first) and back out, both hands IK'd onto the staff (right hand keeps
        // Derek's grip, left hand on the shaft below it). Design mixamo_attacks_20261018.
        public const string DesignMixamoAttacksDir = "design/survival-theme-a-fantasy/heroes/anim/lyra/mixamo_attacks_20261018";

        /// <summary>Attack 2, staff sweep: Mixamo "Standing Melee Attack Horizontal".</summary>
        public const string Attack2PoseName = "attack2";
        public const string Attack2FileName = "LYRA_blenderig_attack2_staff_sweep.fbx";
        public const string Attack2Md5 = "934283e8764d3b4034f6c94ca508248d";
        public const int Attack2LastFrame = 94;

        /// <summary>The staff crystal sweeps across her front fastest on frame 40.</summary>
        public const int Attack2ContactFrame = 40;

        /// <summary>Attack 3, arcane nova: Mixamo "Standing 2H Magic Area Attack 01".</summary>
        public const string Attack3PoseName = "attack3";
        public const string Attack3FileName = "LYRA_blenderig_attack3_arcane_nova.fbx";
        public const string Attack3Md5 = "e3d6ea7931b60ff285b646fb5faa795b";
        public const int Attack3LastFrame = 111;

        /// <summary>Both hands drive the staff down to their lowest (hands 0.5-0.64 m up) on frame 51.</summary>
        public const int Attack3ContactFrame = 51;

        /// <summary>
        /// Battle death (<see cref="BattleDeath"/>, keyed by hand on her own rig 2026-12-04, forward fold 2026-12-14): struck in the chest she rocks back
        /// a step, her knees go, and she folds forward onto her knees and chest and settles face down (f74). The staff leaves her hand
        /// early and drops clear behind her (see <see cref="BattleDeath.DropsHeldProp"/>). Plays once and holds the lie.
        /// </summary>
        public const string DyingFileName = "LYRA_blenderig_dying.fbx";
        public const int DyingLastFrame = 74;

        public static readonly string[] AttackPoseNames = { AttackPoseName, Attack2PoseName, Attack3PoseName };

        public static readonly string[] PoseNames = { RestPoseName, WalkPoseName, AttackPoseName, Attack2PoseName, Attack3PoseName, BattleDeath.PoseName };
        public static readonly string[] BoneNames =
        {
            "mixamorig:Hips",
            "mixamorig:Spine",
            "mixamorig:Spine1",
            "mixamorig:Spine2",
            "mixamorig:Neck",
            "mixamorig:Head",
            "mixamorig:LeftShoulder",
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightShoulder",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
            "mixamorig:LeftUpLeg",
            "mixamorig:LeftLeg",
            "mixamorig:LeftFoot",
            "mixamorig:RightUpLeg",
            "mixamorig:RightLeg",
            "mixamorig:RightFoot"
        };



        /// <summary>Staff for every clip: Design props/LYRA_staff.fbx on RightHand. It stands in for the attack's LYRA_staff track (same mesh and grip), so the attack never loads a second, untextured copy.</summary>
        public static readonly BlenderRigIdlePropSpec[] IdleProps =
        {
            new BlenderRigIdlePropSpec(
                "LYRA_staff_rest",
                "LYRA_staff_rest.fbx",
                "69872fb5cf0f1a515b0e17ca884bccc1",
                "mixamorig:RightHand",
                new[] { 0.54468f, 1.2833f, 0.13197f, 0.01582f, -0.00068f, -0.04293f, 0.99895f },
                new[] { 0.27652f, 1.88927f, 0.11728f },
                "Design props/LYRA_staff.fbx on RightHand in rest, walk and attack (rest_world from LYRA_staff_meta.json). Stands in for the attack's LYRA_staff track so one textured staff serves every clip.",
                "LYRA_staff")
        };

        public static readonly BlenderRigSpec Spec = new BlenderRigSpec(
            FighterNames.Lyra,
            ThemePackDir,
            RestFileName,
            RejectedMixamoFileName,
            WalkPoseName,
            WalkFileName,
            WalkTakeName,
            WalkSeconds,
            WalkFrameRate,
            WalkLastFrame,
            BlenderRigAvatar.CustomGeneric,
            BoneCount,
            BoneNames,
            BoneRoot,
            TextureFolder,
            BaseColorFile,
            NormalFile,
            "LYRA_tighten_metal_rough_1.png",
            new[]
            {
                new BlenderRigClip(
                    AttackPoseName,
                    AttackFileName,
                    BlenderRigAttackSpec.TakeName,
                    BlenderRigAttackSpec.ClipSeconds,
                    BlenderRigAttackSpec.FrameRate,
                    BlenderRigAttackSpec.LastFrame),
                new BlenderRigClip(Attack2PoseName, Attack2FileName, WalkTakeName, Attack2LastFrame / WalkFrameRate, WalkFrameRate, Attack2LastFrame),
                new BlenderRigClip(Attack3PoseName, Attack3FileName, WalkTakeName, Attack3LastFrame / WalkFrameRate, WalkFrameRate, Attack3LastFrame),
                new BlenderRigClip(BattleDeath.PoseName, DyingFileName, WalkTakeName, DyingLastFrame / WalkFrameRate, WalkFrameRate, DyingLastFrame)
            });
    }
}
