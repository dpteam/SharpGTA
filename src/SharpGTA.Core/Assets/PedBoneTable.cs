namespace SharpGTA.Assets
{
    /// <summary>Game-specific ped bone id -> hierarchy node name (`ConvertBoneTag2BoneName`).</summary>
    /// <remarks>
    /// The bone tag is a raw numeric id that only means something inside one game: III and VC do
    /// not share the enum (III is a dense 0..15 list of `Sw...` names, VC is a sparse 0..53 list of
    /// 3ds Max biped names), so Core cannot own the numbers. Each game module ships its own table
    /// and everything that needs a node name - animation binding, skin binding - asks through this
    /// interface instead of guessing.
    /// </remarks>
    public interface IPedBoneTable
    {
        /// <summary>Node name for a bone tag, or null when the tag is outside the table.</summary>
        string GetBoneName(int boneTag);
    }

    /// <summary>Null-safe lookup helper for <see cref="IPedBoneTable"/>.</summary>
    /// <remarks>
    /// A game definition can still be built without a table, and every caller already has to treat
    /// "no such bone" as an ordinary miss rather than an error, so the two cases collapse into the
    /// same null result instead of forcing a manual null check at each call site.
    /// </remarks>
    public static class PedBoneTables
    {
        /// <summary>Bone name for a tag, or null when the table is missing or does not know the tag.</summary>
        public static string NameOf(IPedBoneTable table, int boneTag)
        {
            if (table == null)
                return null;
            return table.GetBoneName(boneTag);
        }
    }
}