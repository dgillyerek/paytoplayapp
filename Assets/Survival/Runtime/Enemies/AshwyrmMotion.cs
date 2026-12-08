using Survival.Domain.Roster;

namespace Survival.Domain.Enemies
{
    /// <summary>
    /// Ashwyrm Design Blender dragon. Derek 30-bone rig with arms, Generic only.
    /// Rest is the bind pose. Wing flap and walk are 1 second Scene takes at 30 fps
    /// (FBX LocalStop 46186158000 ticks). Reject ASHWYRM_rig.fbx.
    /// Basecolor and normal are embedded. No metal/roughness map.
    /// </summary>
    public static class AshwyrmMotion
    {
        public const string ThemePackDir = "ThemePack/fantasy_kingdom_a/art/enemies/3d/ashwyrm";
        public const string RestFileName = "ASHWYRM_blenderig.fbx";
        public const string FlapFileName = "ASHWYRM_blenderig_wingflap.fbx";
        public const string WalkFileName = "ASHWYRM_blenderig_walk.fbx";
        public const string RestThemePackRel = ThemePackDir + "/" + RestFileName;
        public const string FlapThemePackRel = ThemePackDir + "/" + FlapFileName;
        public const string WalkThemePackRel = ThemePackDir + "/" + WalkFileName;
        public const string AttackPoseName = BlenderRigAttackSpec.PoseName;

        /// <summary>
        /// Battle death (<see cref="BattleDeath"/>, keyed by hand on this rig 2026-12-04): it rears back with a roar, wings flaring wide, staggers and topples over backward, wings sprawled, rolling a little onto its left side (f56).
        /// A 30 fps Scene take. Plays once and holds the lie.
        /// </summary>
        public const string DyingFileName = "ASHWYRM_blenderig_dying.fbx";
        public const string DyingTakeName = "Scene";
        public const float DyingFrameRate = 30f;
        public const int DyingLastFrame = 56;
        public const string AttackFileName = AshwyrmAttack.FileName;
        public const string RejectedMixamoFileName = "ASHWYRM_rig.fbx";

        public const string RestPoseName = BlenderRigSpec.RestPoseName;
        public const string FlapPoseName = "wing flap";
        public const string FlapTakeName = "Scene";
        public const float FlapSeconds = 1f;
        public const float FlapFrameRate = 30f;
        public const int FlapLastFrame = 30;
        public const string WalkPoseName = "walk";
        public const string WalkTakeName = "Scene";
        public const float WalkSeconds = 1f;
        public const float WalkFrameRate = 30f;
        public const int WalkLastFrame = 30;
        public const int BoneCount = 30;

        public const string TextureFolder = "ASHWYRM_blenderig.fbm";
        public const string BaseColorFile = "ASHWYRM_basecolor_0.jpg";
        public const string NormalFile = "ASHWYRM_normal_2.jpg";

        public const string BoneRoot = "root";

        public static readonly string[] PoseNames = { RestPoseName, FlapPoseName, WalkPoseName, AttackPoseName, BattleDeath.PoseName };

        public static readonly string[] BoneNames =
        {
            "root", "spine",
            "wing_root.R", "wing_arm.R", "wing_f1.R", "wing_f2.R", "wing_f3.R", "wing_f4.R", "wing_inner.R",
            "wing_root.L", "wing_arm.L", "wing_f2.L", "wing_f3.L", "wing_f4.L", "wing_f1.L", "wing_inner.L",
            "thigh.R", "shin.R", "thigh.L", "shin.L",
            "tail_01", "tail_02", "tail_03", "tail_04", "tail_05", "tail_06",
            "upperarm.L", "forearm.L", "upperarm.R", "forearm.R"
        };

        public static readonly BlenderRigSpec Spec = new BlenderRigSpec(
            FighterNames.Ashwyrm,
            ThemePackDir,
            RestFileName,
            RejectedMixamoFileName,
            FlapPoseName,
            FlapFileName,
            FlapTakeName,
            FlapSeconds,
            FlapFrameRate,
            FlapLastFrame,
            BlenderRigAvatar.CustomGeneric,
            BoneCount,
            BoneNames,
            BoneRoot,
            TextureFolder,
            BaseColorFile,
            NormalFile,
            "",
            new[]
            {
                new BlenderRigClip(
                    WalkPoseName,
                    WalkFileName,
                    WalkTakeName,
                    WalkSeconds,
                    WalkFrameRate,
                    WalkLastFrame),
                new BlenderRigClip(
                    AttackPoseName,
                    AttackFileName,
                    BlenderRigAttackSpec.TakeName,
                    BlenderRigAttackSpec.ClipSeconds,
                    BlenderRigAttackSpec.FrameRate,
                    BlenderRigAttackSpec.LastFrame),
                new BlenderRigClip(
                    BattleDeath.PoseName,
                    DyingFileName,
                    DyingTakeName,
                    DyingLastFrame / DyingFrameRate,
                    DyingFrameRate,
                    DyingLastFrame)
            });
    }
}
