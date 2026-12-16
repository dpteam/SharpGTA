using SharpGTA.Assets;

namespace SharpGTA.Games.VC
{
    /// <summary>
    /// `ConvertBoneTag2BoneName` for VC (reVC `src/animation/Bones.cpp`). Unlike III the tags are
    /// sparse 3ds Max biped ids, so the switch is explicit and every hole stays null.
    /// </summary>
    public sealed class VCPedBoneTable : IPedBoneTable
    {
        /// <summary>The shared table; the original has no per-instance state.</summary>
        public static readonly VCPedBoneTable Instance = new VCPedBoneTable();

        public string GetBoneName(int boneTag)
        {
            switch (boneTag)
            {
                // Spine chain: BONE_root .. BONE_head.
                case 0: return "Root";
                case 1: return "Pelvis";
                case 2: return "Spine";
                case 3: return "Spine1";
                case 4: return "Neck";
                case 5: return "Head";

                // Right arm: BONE_r_clavicle 21 .. BONE_r_finger 25.
                case 21: return "Bip01 R Clavicle";
                case 22: return "R UpperArm";
                case 23: return "R Forearm";
                case 24: return "R Hand";
                case 25: return "R Fingers";

                // Left arm: BONE_l_clavicle 31 .. BONE_l_finger 35.
                case 31: return "Bip01 L Clavicle";
                case 32: return "L UpperArm";
                case 33: return "L Forearm";
                case 34: return "L Hand";
                case 35: return "L Fingers";

                // Left leg: BONE_l_thigh 41 .. BONE_l_foot 43.
                case 41: return "L Thigh";
                case 42: return "L Calf";
                case 43: return "L Foot";

                // Right leg: BONE_r_thigh 51 .. BONE_r_foot 53.
                case 51: return "R Thigh";
                case 52: return "R Calf";
                case 53: return "R Foot";
            }
            return null;
        }
    }
}