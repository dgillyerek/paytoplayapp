namespace Survival.Domain.Enemies
{
    /// <summary>
    /// Ironhowl Mixamo body. Bone root mixamorig:Hips. Generic import.
    /// Rest, walk, and attack are separate skinned FBX files on this skeleton.
    /// Rest hangs the arms at the sides with a slight elbow bend. It is not the T-pose body.
    /// Rest curve paths match walk: mixamorig:Hips is the root. No Armature wrapper.
    /// Take is mixamo.com at 30 fps (FBX TimeMode Frames30). Keys sit on every frame.
    /// Rest LocalStop 1539538600 ticks is frame 1. Walk LocalStop 47725696600 is frame 31.
    /// Attack LocalStop 40028003600 is frame 26. No mirror. No keyframe reduction.
    /// The look JPEG and the atlas are QC stills and are not bound.
    /// </summary>
    public static class IronhowlMotion
    {
        public const string ThemePackDir = "ThemePack/fantasy_kingdom_a/art/enemies/3d/ironhowl";
        public const string DesignMixamoDir = "design/survival-theme-a-fantasy/enemies/anim/ironhowl/mixamo";

        public const string BodyFileName = "IRONHOWL_rig.fbx";
        public const string RestFileName = "IRONHOWL_rig_rest.fbx";
        public const string WalkFileName = "IRONHOWL_rig_walk.fbx";
        public const string AttackFileName = "IRONHOWL_rig_attack.fbx";
        public const string AtlasFileName = "IRONHOWL_rig_atlas.png";
        public const string LookReferenceFileName = "Ironhowl_meshy_look.jpg";

        public const string BodyThemePackRel = ThemePackDir + "/" + BodyFileName;
        public const string RestThemePackRel = ThemePackDir + "/" + RestFileName;
        public const string WalkThemePackRel = ThemePackDir + "/" + WalkFileName;
        public const string AttackThemePackRel = ThemePackDir + "/" + AttackFileName;

        public const string BaseColorFileName = "ironhowl_basecolor.png";
        public const string NormalFileName = "ironhowl_normal.png";
        public const string MetallicFileName = "ironhowl_metallic.png";
        public const string RoughnessFileName = "ironhowl_roughness.png";

        public const string RestPoseName = "rest";
        public const string WalkPoseName = "walk";
        public const string AttackPoseName = "attack";

        /// <summary>
        /// Crossfade between poses (rest, walk, attack and back), Derek on #65: the rest to attack
        /// switch popped. The outgoing clip freezes on its current frame while the incoming one
        /// plays from frame 0 and takes over along <see cref="CrossfadeWeight"/>.
        /// </summary>
        public const float CrossfadeSeconds = 0.25f;

        /// <summary>
        /// Weight of the incoming pose, 0 at the switch and 1 after <see cref="CrossfadeSeconds"/>.
        /// Smootherstep (6t^5 - 15t^4 + 10t^3): zero slope and zero acceleration at both ends, so
        /// neither the start nor the end of the blend adds a velocity jump on any bone.
        /// </summary>
        public static float CrossfadeWeight(float secondsSinceSwitch)
        {
            if (secondsSinceSwitch <= 0f)
            {
                return 0f;
            }

            if (secondsSinceSwitch >= CrossfadeSeconds)
            {
                return 1f;
            }

            var t = secondsSinceSwitch / CrossfadeSeconds;
            return t * t * t * ((t * ((t * 6f) - 15f)) + 10f);
        }

        /// <summary>Verified AnimationStack on every Ironhowl Mixamo FBX. Not a Blender Scene take.</summary>
        public const string TakeName = "mixamo.com";

        public const float FrameRate = 30f;
        public const int RestLastFrame = 1;
        public const float RestSeconds = 1f / 30f;
        public const int WalkLastFrame = 31;
        public const float WalkSeconds = 31f / 30f;
        public const int AttackLastFrame = 26;
        public const float AttackSeconds = 26f / 30f;
        public const bool Mirror = false;

        public const string BodyMd5 = "2076255b828787ba8db7ea24d075f231";
        public const string RestMd5 = "3c04265d7dc6d25693c373f8cb4e5e27";
        public const string WalkMd5 = "8c49b0f95c70418c2e7938036080040d";
        public const string AttackMd5 = "21cd216d46c3363ad9af8993a92daba3";
        public const string AtlasMd5 = "7c4b6b14ef204acf51139789b76d498d";

        public const string BoneRoot = "mixamorig:Hips";
        public const string SceneName = "Ironhowl";

        public static readonly string[] PoseNames = { RestPoseName, WalkPoseName, AttackPoseName };

        // Attack rotation (2026-10-18). Derek: Ironhowl's attacks must differ from Blightroot's mutant moves,
        // so the Mutant Jump Attack / Mutant Roaring picks were dropped. Downloaded on the IRONHOWL Mixamo
        // character: FBX for Unity, without skin, 30 fps, no keyframe reduction, no mirror. Same 33-bone
        // mixamorig skeleton as IRONHOWL_rig, so they play on the body as-is (generic, no retarget). Mixamo
        // offered no In Place, so the battle holds the hips' ground travel on the spot
        // (LockedBattleAttack.InPlace); the files are kept byte-identical to the downloads.
        public const string DesignMixamoAttacksDir = "design/survival-theme-a-fantasy/enemies/anim/ironhowl/mixamo_attacks";

        /// <summary>Attack 2, overhead smash: Mixamo "Standing Melee Attack Downward". Hips travel at most 0.17 m and come back.</summary>
        public const string Attack2PoseName = "attack2";
        public const string Attack2FileName = "IRONHOWL_mixamo_standing_melee_attack_downward.fbx";
        public const string Attack2ThemePackRel = ThemePackDir + "/" + Attack2FileName;
        public const string Attack2Md5 = "b9424842fd939da1c349993ffe0b84d8";
        public const int Attack2LastFrame = 68;

        /// <summary>The right claw comes down to 0.58 m, 0.88 m ahead of the hips, and stops on frame 28.</summary>
        public const int Attack2ContactFrame = 28;

        /// <summary>Attack 3, claw combo: Mixamo "Standing Melee Combo Attack Ver. 2". Hips travel up to 0.47 m forward and come back.</summary>
        public const string Attack3PoseName = "attack3";
        public const string Attack3FileName = "IRONHOWL_mixamo_standing_melee_combo_attack_v2.fbx";
        public const string Attack3ThemePackRel = ThemePackDir + "/" + Attack3FileName;
        public const string Attack3Md5 = "53449519ca7b87c34699dbab97c291b0";
        public const int Attack3LastFrame = 126;

        /// <summary>
        /// Combo hits (frame of each claw's furthest reach): right swipe 29, left swipe 46, left low
        /// hook 59, right overhead smash into the ground 82.
        /// </summary>
        public static readonly int[] Attack3HitFrames = { 29, 46, 59, 82 };

        public static readonly string[] Attack3HitBones =
        {
            "mixamorig:RightHand", "mixamorig:LeftHand", "mixamorig:LeftHand", "mixamorig:RightHand"
        };

        // Authored attacks (2026-10-24). Derek: "iron howl needs more attack motions. he just punches."
        // Keyposed in Blender on IRONHOWL_rig.fbx's own skeleton (mesh, rig and weights untouched), starting
        // and ending on frame 0 of the overhead smash's stance, feet pinned by IK. The motion is written into a
        // copy of the overhead smash FBX (its PreRotations, mixamo.com take, mixamorig:Hips root, no Armature
        // node), so the curve paths are the walk's and the clips play on the body as-is, like the Mixamo ones.
        // Sources, specs and tools: DesignAuthoredAttacksDir.
        public const string DesignAuthoredAttacksDir = "design/survival-theme-a-fantasy/enemies/anim/ironhowl/authored_attacks";

        /// <summary>
        /// Attack 4, ground pound: both fists clasp high over the head (frame 17), then he folds forward and
        /// hammers both fists into the ground in front of him (frame 22), holds the crouch and rises back.
        /// </summary>
        public const string Attack4PoseName = "attack4";
        public const string Attack4FileName = "IRONHOWL_rig_ground_pound.fbx";
        public const string Attack4ThemePackRel = ThemePackDir + "/" + Attack4FileName;
        public const string Attack4Md5 = "b2e7b6f1b12bdeb230deaab063204bd1";
        public const int Attack4LastFrame = 52;

        /// <summary>Both fists hit the ground 0.62 m ahead of the stance hips.</summary>
        public const int Attack4ContactFrame = 22;

        /// <summary>
        /// Attack 5, backhand sweep: the lead (left) arm coils across his chest as the torso winds to the
        /// right (frame 12), then whips out flat to his left side (frame 15) and follows through behind.
        /// </summary>
        public const string Attack5PoseName = "attack5";
        public const string Attack5FileName = "IRONHOWL_rig_backhand_sweep.fbx";
        public const string Attack5ThemePackRel = ThemePackDir + "/" + Attack5FileName;
        public const string Attack5Md5 = "5d933a147d5cf6ef5d1358603cb62164";
        public const int Attack5LastFrame = 40;
        public const int Attack5ContactFrame = 15;

        /// <summary>
        /// Attack 6, shoulder charge: he sinks back (frame 10), then drives two steps forward with both arms
        /// tucked and the lead (left) shoulder low in front, hips 0.62 m ahead at the hit (frame 20), and backs up.
        /// </summary>
        public const string Attack6PoseName = "attack6";
        public const string Attack6FileName = "IRONHOWL_rig_shoulder_charge.fbx";
        public const string Attack6ThemePackRel = ThemePackDir + "/" + Attack6FileName;
        public const string Attack6Md5 = "5b5eb4b9fd4b19cb9e5e0583c54c86c0";
        public const int Attack6LastFrame = 46;
        public const int Attack6ContactFrame = 20;

        /// <summary>
        /// Battle death (<see cref="Roster.BattleDeath"/>, keyed by hand 2026-12-04 the same way as attacks 4-6): a last howl
        /// to the sky with his arms flung wide (frame 13), his legs go and he drops onto both knees (frame 27), sways there
        /// a beat and topples over onto his right side, knees still bent (frame 54), and settles (frame 76).
        /// Plays once and holds the lie.
        /// </summary>
        public const string DyingFileName = "IRONHOWL_rig_dying.fbx";
        public const string DyingThemePackRel = ThemePackDir + "/" + DyingFileName;
        public const int DyingLastFrame = 76;

        public static readonly string[] AttackPoseNames =
        {
            AttackPoseName, Attack2PoseName, Attack3PoseName, Attack4PoseName, Attack5PoseName, Attack6PoseName
        };
    }
}
