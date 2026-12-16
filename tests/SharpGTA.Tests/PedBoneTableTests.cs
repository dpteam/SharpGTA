using System;
using SharpGTA.Assets;
using SharpGTA.Games.III;
using SharpGTA.Games.VC;

namespace SharpGTA.Tests
{
    /// <summary>
    /// Ped bone tables: the III dense 0..15 `Sw...` list and the VC sparse biped id list, both taken
    /// verbatim from `ConvertBoneTag2BoneName`, plus the null-safe lookup helper.
    /// </summary>
    public sealed class PedBoneTableTests
    {
        /// <summary>`BONE_waist` .. `BONE_Lhand` in re3 enum order.</summary>
        private static readonly string[] IIIBoneNames =
        {
            "Swaist", "Supperlegr", "Slowerlegr", "Sfootr", "Supperlegl", "Slowerlegl", "Sfootl",
            "Smid", "Storso", "Shead", "Supperarmr", "Slowerarmr", "SRhand", "Supperarml",
            "Slowerarml", "SLhand"
        };

        [Test]
        public void IIIBoneTagsMatchTheRe3Table()
        {
            IPedBoneTable table = IIIPedBoneTable.Instance;
            Assert.Equal(IIIBoneNames.Length, IIIPedBoneTable.BoneCount);
            for (int tag = 0; tag < IIIBoneNames.Length; tag++)
                Assert.Equal(IIIBoneNames[tag], table.GetBoneName(tag), "III tag " + tag);
        }

        [Test]
        public void IIIRejectsTagsOutsideTheTable()
        {
            IPedBoneTable table = IIIPedBoneTable.Instance;
            // 16 is one past the last `BONE_*`, and the original returns null for everything else.
            Assert.True(table.GetBoneName(16) == null);
            Assert.True(table.GetBoneName(99) == null);
            Assert.True(table.GetBoneName(-1) == null);
            Assert.True(table.GetBoneName(int.MinValue) == null);
            Assert.True(table.GetBoneName(int.MaxValue) == null);
        }

        [Test]
        public void VCBoneTagsMatchTheReVCBipedIds()
        {
            IPedBoneTable table = VCPedBoneTable.Instance;
            // Spine chain.
            Assert.Equal("Root", table.GetBoneName(0));
            Assert.Equal("Pelvis", table.GetBoneName(1));
            Assert.Equal("Spine", table.GetBoneName(2));
            Assert.Equal("Spine1", table.GetBoneName(3));
            Assert.Equal("Neck", table.GetBoneName(4));
            Assert.Equal("Head", table.GetBoneName(5));
            // Right arm.
            Assert.Equal("Bip01 R Clavicle", table.GetBoneName(21));
            Assert.Equal("R UpperArm", table.GetBoneName(22));
            Assert.Equal("R Forearm", table.GetBoneName(23));
            Assert.Equal("R Hand", table.GetBoneName(24));
            Assert.Equal("R Fingers", table.GetBoneName(25));
            // Left arm.
            Assert.Equal("Bip01 L Clavicle", table.GetBoneName(31));
            Assert.Equal("L UpperArm", table.GetBoneName(32));
            Assert.Equal("L Forearm", table.GetBoneName(33));
            Assert.Equal("L Hand", table.GetBoneName(34));
            Assert.Equal("L Fingers", table.GetBoneName(35));
            // Left leg.
            Assert.Equal("L Thigh", table.GetBoneName(41));
            Assert.Equal("L Calf", table.GetBoneName(42));
            Assert.Equal("L Foot", table.GetBoneName(43));
            // Right leg.
            Assert.Equal("R Thigh", table.GetBoneName(51));
            Assert.Equal("R Calf", table.GetBoneName(52));
            Assert.Equal("R Foot", table.GetBoneName(53));
        }

        [Test]
        public void VCLeavesEveryHoleBetweenTheGroupsEmpty()
        {
            IPedBoneTable table = VCPedBoneTable.Instance;
            int known = 0;
            for (int tag = 0; tag <= 53; tag++)
            {
                if (table.GetBoneName(tag) != null)
                    known++;
            }
            // 6 spine + 5 right arm + 5 left arm + 3 left leg + 3 right leg.
            Assert.Equal(22, known);

            Assert.True(table.GetBoneName(6) == null);
            Assert.True(table.GetBoneName(20) == null);
            Assert.True(table.GetBoneName(26) == null);
            Assert.True(table.GetBoneName(30) == null);
            Assert.True(table.GetBoneName(36) == null);
            Assert.True(table.GetBoneName(40) == null);
            Assert.True(table.GetBoneName(44) == null);
            Assert.True(table.GetBoneName(50) == null);
            Assert.True(table.GetBoneName(54) == null);
            Assert.True(table.GetBoneName(99) == null);
            Assert.True(table.GetBoneName(-1) == null);
        }

        [Test]
        public void TablesAreStatelessSingletons()
        {
            Assert.NotNull(IIIPedBoneTable.Instance);
            Assert.NotNull(VCPedBoneTable.Instance);
            // The originals are free functions, so the tables carry no state and one instance serves all.
            Assert.True(object.ReferenceEquals(IIIPedBoneTable.Instance, IIIPedBoneTable.Instance));
            Assert.True(object.ReferenceEquals(VCPedBoneTable.Instance, VCPedBoneTable.Instance));
            Assert.Equal("Swaist", IIIPedBoneTable.Instance.GetBoneName(0));
            Assert.Equal("Root", VCPedBoneTable.Instance.GetBoneName(0));
        }

        [Test]
        public void NameOfIsNullSafe()
        {
            // A game definition without a table must miss instead of throwing.
            Assert.True(PedBoneTables.NameOf(null, 0) == null);
            Assert.True(PedBoneTables.NameOf(null, -1) == null);

            Assert.Equal("Shead", PedBoneTables.NameOf(IIIPedBoneTable.Instance, 9));
            Assert.True(PedBoneTables.NameOf(IIIPedBoneTable.Instance, 99) == null);
            Assert.Equal("Head", PedBoneTables.NameOf(VCPedBoneTable.Instance, 5));
            Assert.True(PedBoneTables.NameOf(VCPedBoneTable.Instance, 99) == null);
        }
    }
}