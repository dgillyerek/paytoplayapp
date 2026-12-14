using Survival.Domain.Roster;

namespace Survival.Domain.Enemies
{
    /// <summary>
    /// Nightfang Design Blender quadruped. Derek's hand-placed 30-bone rig, Generic only.
    /// Rest is the bind pose. Trot is a 1 second Scene take at 30 fps
    /// (FBX LocalStop 46186158000 ticks). Reject NIGHTFANG_rig.fbx.
    /// Basecolor and normal are embedded. No metal/roughness map. No cloth.
    /// </summary>
    public static class NightfangMotion
    {
        public const string ThemePackDir = "ThemePack/fantasy_kingdom_a/art/enemies/3d/nightfang";
        public const string RestFileName = "NIGHTFANG_blenderig.fbx";
        public const string TrotFileName = "NIGHTFANG_blenderig_trot.fbx";
        public const string RestThemePackRel = ThemePackDir + "/" + RestFileName;
        public const string TrotThemePackRel = ThemePackDir + "/" + TrotFileName;
        public const string AttackPoseName = BlenderRigAttackSpec.PoseName;

        /// <summary>
        /// Battle death (<see cref="BattleDeath"/>, keyed by hand on this rig 2026-12-04): the wolf yelps and rears, its front legs fold, then the hind legs, it lies down on its belly, head low, tail limp (f30). Derek 2026-12-09: "good right up until the point he falls over at the end, stop the death there", so the clip ends and holds on the belly lie, before the roll onto its side that the FBX keys on to f64.
        /// A 30 fps Scene take. Plays once and holds the lie.
        /// </summary>
        public const string DyingFileName = "NIGHTFANG_blenderig_dying.fbx";
        public const string DyingTakeName = "Scene";
        public const float DyingFrameRate = 30f;
        public const int DyingLastFrame = 30;
        public const string AttackFileName = NightfangAttack.FileName;
        public const string RejectedMixamoFileName = "NIGHTFANG_rig.fbx";

        public const string RestPoseName = BlenderRigSpec.RestPoseName;
        public const string TrotPoseName = "trot";
        public const string TrotTakeName = "Scene";
        public const float TrotSeconds = 1f;
        public const float TrotFrameRate = 30f;
        public const int TrotLastFrame = 30;
        public const int BoneCount = 30;

        public const string TextureFolder = "NIGHTFANG_blenderig.fbm";
        public const string BaseColorFile = "NIGHTFANG_basecolor_0.jpg";
        public const string NormalFile = "NIGHTFANG_normal_2.jpg";

        public const string BoneRoot = "root";

        public static readonly string[] PoseNames = { RestPoseName, TrotPoseName, AttackPoseName, BattleDeath.PoseName };

        public static readonly string[] BoneNames =
        {
            "root", "chest", "hips",
            "thigh.L", "shin.L", "foot.L", "toe_h.L",
            "thigh.R", "shin.R", "foot.R", "toe_h.R",
            "tail_01", "tail_02", "tail_03", "tail_04", "tail_05",
            "shoulder.L", "upperarm.L", "forearm.L", "hand.L", "toe.L",
            "shoulder.R", "upperarm.R", "forearm.R", "hand.R", "toe.R",
            "neck", "head", "jaw", "snout"
        };

        public static readonly BlenderRigSpec Spec = new BlenderRigSpec(
            FighterNames.Nightfang,
            ThemePackDir,
            RestFileName,
            RejectedMixamoFileName,
            TrotPoseName,
            TrotFileName,
            TrotTakeName,
            TrotSeconds,
            TrotFrameRate,
            TrotLastFrame,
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
