using SharpGTA.Assets;

namespace SharpGTA.Games.III
{
    /// <summary>
    /// `ConvertBoneTag2BoneName` for III (re3 `src/animation/Bones.cpp`). The enum is dense, so the
    /// table is a plain array indexed by tag; order is the enum order and must not be sorted.
    /// </summary>
    public sealed class IIIPedBoneTable : IPedBoneTable
    {
        /// <summary>Number of `BONE_*` entries in the III enum.</summary>
        public const int BoneCount = 16;

        /// <summary>The shared table; the original has no per-instance state.</summary>
        public static readonly IIIPedBoneTable Instance = new IIIPedBoneTable();

        /// <summary>`BONE_waist` .. `BONE_Lhand`, in re3 enum order (tags 0..15).</summary>
        private static readonly string[] Names =
        {
            "Swaist",       // 0  BONE_waist
            "Supperlegr",   // 1  BONE_upperlegr
            "Slowerlegr",   // 2  BONE_lowerlegr
            "Sfootr",       // 3  BONE_footr
            "Supperlegl",   // 4  BONE_upperlegl
            "Slowerlegl",   // 5  BONE_lowerlegl
            "Sfootl",       // 6  BONE_footl
            "Smid",         // 7  BONE_mid
            "Storso",       // 8  BONE_torso
            "Shead",        // 9  BONE_head
            "Supperarmr",   // 10 BONE_upperarmr
            "Slowerarmr",   // 11 BONE_lowerarmr
            "SRhand",       // 12 BONE_Rhand
            "Supperarml",   // 13 BONE_upperarml
            "Slowerarml",   // 14 BONE_lowerarml
            "SLhand"        // 15 BONE_Lhand
        };

        public string GetBoneName(int boneTag)
        {
            if (boneTag < 0 || boneTag >= Names.Length)
                return null;
            return Names[boneTag];
        }
    }
}