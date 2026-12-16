using System;
using SharpGTA;
using SharpGTA.Assets;
using SharpGTA.Data;
using SharpGTA.World;

namespace SharpGTA.Games.VC
{
    public sealed class VCDefinition : GameDefinition
    {
        private static readonly VCDefinition instance = new VCDefinition();

        private VCDefinition()
            : base(GameId.ViceCity, "Grand Theft Auto: Vice City", "DATA/GTA_VC.DAT",
                "beach", 21, 7, CollisionStorageKind.StreamedSlots, DataSchema.VC,
                new GameLimits(6500, 1385, 35, 450, 9650, 20400, 67, 16, 7000, 460, 140, 110, 2340, 1))
        {
        }

        public static VCDefinition Instance
        {
            get { return instance; }
        }

        public override void ScanTrafficLights(StaticWorld world, PathGraph graph)
        {
            if (world == null)
                throw new ArgumentNullException("world");
            if (graph == null)
                throw new ArgumentNullException("graph");
            VCTrafficLightScan.Apply(world, graph);
        }

        /// <summary>`ConvertBoneTag2BoneName` from reVC `Bones.cpp`; sparse 3ds Max biped tags.</summary>
        public override IPedBoneTable PedBones
        {
            get { return VCPedBoneTable.Instance; }
        }
    }
}
