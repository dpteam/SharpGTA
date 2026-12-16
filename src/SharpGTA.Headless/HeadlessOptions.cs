using System;
using System.Collections.Generic;
using System.Globalization;
using SharpGTA.Data;

namespace SharpGTA.Headless
{
    internal sealed class CommandLineException : Exception
    {
        public CommandLineException(string message)
            : base(message)
        {
        }
    }

    internal sealed class HeadlessOptions
    {
        public HeadlessOptions()
        {
            Game = "iii";
            DatPaths = new List<string>();
            ImagePaths = new List<string>();
            RenderWarePaths = new List<string>();
            RenderWareEntries = new List<string>();
            DffPaths = new List<string>();
            IfpPaths = new List<string>();
            IfpEntries = new List<string>();
            DffEntries = new List<string>();
            TxdPaths = new List<string>();
            TxdEntries = new List<string>();
            PathNearestKind = PathKind.Car;
            PathNearestRadius = 100.0f;
            PathVerifyLength = 200.0f;
            SpawnCarSpeed = 12.0f;
            SpawnPedSpeed = 1.5f;
            IfpBlendWeight = 0.5f;
            RayDistance = 100.0f;
        }

        public string Game { get; set; }
        public string Root { get; set; }
        public bool Standard { get; set; }
        public bool HasExplicitAssetAction { get; set; }
        public bool Strict { get; set; }
        public bool Verbose { get; set; }
        public bool DffScan { get; set; }
        public bool TxdScan { get; set; }
        public bool RenderPreview { get; set; }
        public List<string> TxdPaths { get; private set; }
        public List<string> TxdEntries { get; private set; }
        public bool Help { get; set; }
        public bool Version { get; set; }
        public string GxtPath { get; set; }
        public string GxtKey { get; set; }
        public List<string> DatPaths { get; private set; }
        public List<string> ImagePaths { get; private set; }
        public List<string> RenderWarePaths { get; private set; }
        public List<string> RenderWareEntries { get; private set; }
        public List<string> DffPaths { get; private set; }
        public List<string> IfpPaths { get; private set; }
        /// <summary>IFP entries read from the loaded IMG archives, in command-line order.</summary>
        public List<string> IfpEntries { get; private set; }
        /// <summary>`--ifp-scan`: read every IFP entry in the loaded images and report aggregates.</summary>
        public bool IfpScan { get; set; }
        public string IfpAnimation { get; set; }
        public string IfpModel { get; set; }
        public float IfpTime { get; set; }
        public bool HasIfpTime { get; set; }
        public bool Skin { get; set; }
        public float IfpPlay { get; set; }
        public bool HasIfpPlay { get; set; }
        /// <summary>`--ifp-blend`: second clip blended with the `--ifp-animation` clip.</summary>
        public string IfpBlend { get; set; }
        public float IfpBlendWeight { get; set; }
        public bool HasIfpBlendWeight { get; set; }
        public bool AnimateActors { get; set; }
        public List<string> DffEntries { get; private set; }
        public ulong Ticks { get; set; }
        public ulong StateAt { get; set; }
        public bool HasStateAt { get; set; }
        public bool HasGroundQuery { get; set; }
        public float GroundX { get; set; }
        public float GroundY { get; set; }
        public float GroundMinZ { get; set; }
        public float GroundMaxZ { get; set; }
        /// <summary>`--query-ray`: one world-space collision ray, lines included.</summary>
        public bool HasRayQuery { get; set; }
        public float RayX { get; set; }
        public float RayY { get; set; }
        public float RayZ { get; set; }
        public float RayDirectionX { get; set; }
        public float RayDirectionY { get; set; }
        public float RayDirectionZ { get; set; }
        public float RayDistance { get; set; }
        public bool HasRayDistance { get; set; }
        /// <summary>`--coll-lines`: summary of placed COLL line segments and probe hits.</summary>
        public bool CollLines { get; set; }
        public bool HasZoneQuery { get; set; }
        public float ZoneX { get; set; }
        public float ZoneY { get; set; }
        public float ZoneZ { get; set; }
        public bool HasPathQuery { get; set; }

        public bool HasBuildingQuery { get; set; }
        public int BuildingHandle { get; set; }

        public bool HasPathNearestQuery { get; set; }
        public float PathNearestX { get; set; }
        public float PathNearestY { get; set; }
        public float PathNearestZ { get; set; }
        public bool HasPathRouteQuery { get; set; }
        public bool VerifyPaths { get; set; }
        public float PathVerifyLength { get; set; }
        public float PathRouteStartX { get; set; }
        public float PathRouteStartY { get; set; }
        public float PathRouteStartZ { get; set; }
        public float PathRouteEndX { get; set; }
        public float PathRouteEndY { get; set; }
        public float PathRouteEndZ { get; set; }
        public PathKind PathNearestKind { get; set; }
        public float PathNearestRadius { get; set; }
        public float PathMergeDistance { get; set; }
        public bool HasPathMergeDistance { get; set; }
        public bool HasPathKindOption { get; set; }
        public bool HasPathRadiusOption { get; set; }

        public bool HasSpawnObjects { get; set; }
        public int SpawnObjectCount { get; set; }
        public string SpawnModel { get; set; }
        /// <summary>`--object-physics`: give spawned objects gravity and COLL ground contact.</summary>
        public bool ObjectPhysics { get; set; }
        /// <summary>`--spawn-at X Y Z`: origin of the `--spawn-objects` line.</summary>
        public bool HasSpawnOrigin { get; set; }
        public float SpawnOriginX { get; set; }
        public float SpawnOriginY { get; set; }
        public float SpawnOriginZ { get; set; }
        public bool HasSpawnCars { get; set; }
        public int SpawnCarCount { get; set; }
        public float SpawnCarSpeed { get; set; }
        public int SpawnPedCount { get; set; }
        public float SpawnPedSpeed { get; set; }
        /// <summary>
        /// Turns the one-shot actor spawn into a sustained population: finished actors are
        /// despawned and replaced, so the count stays the same for the whole run.
        /// </summary>
        public bool Recycle { get; set; }

        /// <summary>`--walk`: spawn one ped and drive it from scripted forward input.</summary>
        public bool HasWalk { get; set; }
        public float WalkX { get; set; }
        public float WalkY { get; set; }
        public float WalkZ { get; set; }
        public float WalkDirectionX { get; set; }
        public float WalkDirectionY { get; set; }
        public float WalkSpeed { get; set; }
        public int PathGroupIndex { get; set; }
        public int PathNodeIndex { get; set; }

        public static HeadlessOptions Parse(string[] args)
        {
            HeadlessOptions options = new HeadlessOptions();
            if (args == null)
                throw new ArgumentNullException("args");
            for (int i = 0; i < args.Length; i++)
            {
                string argument = args[i];
                switch (argument)
                {
                    case "--help":
                    case "-h":
                    case "/?":
                        options.Help = true;
                        break;
                    case "--version":
                        options.Version = true;
                        break;
                    case "--game":
                        options.Game = Value(args, ref i, argument);
                        break;
                    case "--root":
                        options.Root = Value(args, ref i, argument);
                        break;
                    case "--standard":
                        options.Standard = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--dat":
                        options.DatPaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--img":
                        options.ImagePaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--gxt":
                        options.GxtPath = Value(args, ref i, argument);
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--gxt-key":
                        options.GxtKey = Value(args, ref i, argument);
                        break;
                    case "--rw":
                        options.RenderWarePaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--rw-entry":
                        options.RenderWareEntries.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--dff":
                        options.DffPaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp":
                        options.IfpPaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp-entry":
                        options.IfpEntries.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp-scan":
                        options.IfpScan = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp-animation":
                        options.IfpAnimation = Value(args, ref i, argument);
                        break;
                    case "--ifp-model":
                        options.IfpModel = Value(args, ref i, argument);
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp-time":
                        options.IfpTime = ParseSingle(Value(args, ref i, argument), "--ifp-time");
                        options.HasIfpTime = true;
                        break;
                    case "--skin":
                        options.Skin = true;
                        break;
                    case "--ifp-play":
                        options.IfpPlay = ParseSingle(Value(args, ref i, argument), "--ifp-play");
                        options.HasIfpPlay = true;
                        break;
                    case "--ifp-blend":
                        options.IfpBlend = Value(args, ref i, argument);
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ifp-blend-weight":
                        options.IfpBlendWeight = ParseSingle(Value(args, ref i, argument),
                            "--ifp-blend-weight");
                        options.HasIfpBlendWeight = true;
                        break;
                    case "--animate-actors":
                        options.AnimateActors = true;
                        break;
                    case "--dff-entry":
                        options.DffEntries.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--dff-scan":
                        options.DffScan = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--txd":
                        options.TxdPaths.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--txd-entry":
                        options.TxdEntries.Add(Value(args, ref i, argument));
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--txd-scan":
                        options.TxdScan = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--render-preview":
                        options.RenderPreview = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--ticks":
                        options.Ticks = ParseUInt64(Value(args, ref i, argument), argument);
                        break;
                    case "--state-at":
                        options.StateAt = ParseUInt64(Value(args, ref i, argument), argument);
                        options.HasStateAt = true;
                        break;
                    case "--query-ground":
                        options.GroundX = ParseSingle(Value(args, ref i, argument), argument);
                        options.GroundY = ParseSingle(Value(args, ref i, argument), argument);
                        options.GroundMinZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.GroundMaxZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasGroundQuery = true;
                        break;
                    case "--query-ray":
                        if (i + 6 >= args.Length)
                            throw new CommandLineException("--query-ray needs X Y Z DX DY DZ.");
                        options.RayX = ParseSingle(Value(args, ref i, argument), argument);
                        options.RayY = ParseSingle(Value(args, ref i, argument), argument);
                        options.RayZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.RayDirectionX = ParseSingle(Value(args, ref i, argument), argument);
                        options.RayDirectionY = ParseSingle(Value(args, ref i, argument), argument);
                        options.RayDirectionZ = ParseSingle(Value(args, ref i, argument), argument);
                        if (options.RayDirectionX == 0.0f && options.RayDirectionY == 0.0f &&
                            options.RayDirectionZ == 0.0f)
                            throw new CommandLineException("--query-ray direction must be non-zero.");
                        options.HasRayQuery = true;
                        break;
                    case "--ray-distance":
                        options.RayDistance = ParseSingle(Value(args, ref i, argument), argument);
                        if (!(options.RayDistance > 0.0f))
                            throw new CommandLineException("--ray-distance must be positive.");
                        options.HasRayDistance = true;
                        break;
                    case "--coll-lines":
                        // Only summarises the loaded world, so it must not suppress --standard.
                        options.CollLines = true;
                        break;
                    case "--query-zone":
                        options.ZoneX = ParseSingle(Value(args, ref i, argument), argument);
                        options.ZoneY = ParseSingle(Value(args, ref i, argument), argument);
                        options.ZoneZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasZoneQuery = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--query-path":
                        options.PathGroupIndex = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        options.PathNodeIndex = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        options.HasPathQuery = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--query-building":
                        options.BuildingHandle = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        options.HasBuildingQuery = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--query-path-nearest":
                        options.PathNearestX = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathNearestY = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathNearestZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasPathNearestQuery = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--path-kind":
                        options.PathNearestKind = ParsePathKind(Value(args, ref i, argument));
                        options.HasPathKindOption = true;
                        break;
                    case "--query-path-route":
                        options.PathRouteStartX = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathRouteStartY = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathRouteStartZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathRouteEndX = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathRouteEndY = ParseSingle(Value(args, ref i, argument), argument);
                        options.PathRouteEndZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasPathRouteQuery = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--path-radius":
                        options.PathNearestRadius = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasPathRadiusOption = true;
                        break;
                    case "--verify-paths":
                        options.VerifyPaths = true;
                        options.HasExplicitAssetAction = true;
                        break;
                    case "--path-verify-length":
                        options.PathVerifyLength = ParseSingle(Value(args, ref i, argument), argument);
                        if (!(options.PathVerifyLength > 0.0f))
                            throw new CommandLineException("--path-verify-length must be positive.");
                        break;
                    case "--path-merge-distance":
                        // Only changes how the path graph is built from already-requested map
                        // data, so it must not suppress the implicit --standard load.
                        options.PathMergeDistance = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasPathMergeDistance = true;
                        break;
                    case "--spawn-objects":
                        // Spawning needs a loaded world, not a one-shot asset action, so it
                        // does not suppress the implicit --standard load.
                        options.SpawnObjectCount = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        options.HasSpawnObjects = true;
                        break;
                    case "--object-physics":
                        // Gravity for spawned objects only; it changes nothing without a spawn.
                        options.ObjectPhysics = true;
                        break;
                    case "--spawn-at":
                        // Raw origin for the spawn line, like --walk; not a ground height, so the
                        // object physics module resolves the surface it starts inside.
                        if (i + 3 >= args.Length)
                            throw new CommandLineException("--spawn-at needs X Y Z.");
                        options.SpawnOriginX = ParseSingle(Value(args, ref i, argument), argument);
                        options.SpawnOriginY = ParseSingle(Value(args, ref i, argument), argument);
                        options.SpawnOriginZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.HasSpawnOrigin = true;
                        break;
                    case "--spawn-cars":
                        // Cars need a loaded path graph, so they do not suppress --standard.
                        options.SpawnCarCount = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        options.HasSpawnCars = true;
                        break;
                    case "--spawn-peds":
                        options.SpawnPedCount = ParseNonNegativeInt32(Value(args, ref i, argument), argument);
                        break;
                    case "--spawn-ped-speed":
                        options.SpawnPedSpeed = ParseSingle(Value(args, ref i, argument), argument);
                        if (!(options.SpawnPedSpeed > 0.0f))
                            throw new CommandLineException("--spawn-ped-speed must be positive.");
                        break;
                    case "--recycle":
                        options.Recycle = true;
                        break;
                    case "--walk":
                        if (i + 6 >= args.Length)
                            throw new CommandLineException("--walk needs X Y Z DX DY SPEED.");
                        options.WalkX = ParseSingle(Value(args, ref i, argument), argument);
                        options.WalkY = ParseSingle(Value(args, ref i, argument), argument);
                        options.WalkZ = ParseSingle(Value(args, ref i, argument), argument);
                        options.WalkDirectionX = ParseSingle(Value(args, ref i, argument), argument);
                        options.WalkDirectionY = ParseSingle(Value(args, ref i, argument), argument);
                        options.WalkSpeed = ParseSingle(Value(args, ref i, argument), argument);
                        if (!(options.WalkSpeed > 0.0f))
                            throw new CommandLineException("--walk speed must be positive.");
                        if (options.WalkDirectionX == 0.0f && options.WalkDirectionY == 0.0f)
                            throw new CommandLineException("--walk direction must be non-zero.");
                        options.HasWalk = true;
                        break;
                    case "--spawn-car-speed":
                        options.SpawnCarSpeed = ParseSingle(Value(args, ref i, argument), argument);
                        if (!(options.SpawnCarSpeed > 0.0f))
                            throw new CommandLineException("--spawn-car-speed must be positive.");
                        break;
                    case "--spawn-model":
                        options.SpawnModel = Value(args, ref i, argument);
                        break;
                    case "--strict":
                        options.Strict = true;
                        break;
                    case "--verbose":
                        options.Verbose = true;
                        break;
                    default:
                        throw new CommandLineException("Unknown option: " + argument);
                }
            }

            if (!options.Help && !options.Version)
            {
                if (options.HasStateAt && options.StateAt > options.Ticks)
                    throw new CommandLineException("--state-at cannot be greater than --ticks.");
                if ((options.HasPathKindOption || options.HasPathRadiusOption) &&
                    !(options.HasPathNearestQuery || options.HasPathRouteQuery))
                {
                    throw new CommandLineException(
                        "--path-kind and --path-radius require --query-path-nearest or --query-path-route.");
                }
                if ((options.HasPathNearestQuery || options.HasPathRouteQuery) &&
                    !(options.PathNearestRadius > 0.0f))
                {
                    throw new CommandLineException("--path-radius must be a positive number.");
                }
                if (options.HasPathMergeDistance && !(options.PathMergeDistance > 0.0f))
                    throw new CommandLineException("--path-merge-distance must be a positive number.");
                if (options.GxtKey != null && options.GxtPath == null)
                    throw new CommandLineException("--gxt-key requires --gxt.");
                if (options.IfpModel != null)
                {
                    if (options.IfpAnimation == null)
                        throw new CommandLineException("--ifp-model requires --ifp-animation.");
                    if (options.IfpPaths.Count + options.IfpEntries.Count == 0)
                        throw new CommandLineException("--ifp-model requires at least one --ifp or --ifp-entry.");
                }
                else if (options.HasIfpTime)
                {
                    throw new CommandLineException("--ifp-time requires --ifp-model.");
                }
                if (options.IfpTime < 0.0f)
                    throw new CommandLineException("--ifp-time must not be negative.");
                if (options.Skin && options.IfpModel == null)
                    throw new CommandLineException("--skin requires --ifp-model.");
                if (options.HasIfpPlay)
                {
                    if (options.IfpModel == null)
                        throw new CommandLineException("--ifp-play requires --ifp-model.");
                    if (options.IfpPlay < 0.0f)
                        throw new CommandLineException("--ifp-play must not be negative.");
                }
                if (options.IfpBlend != null && options.IfpModel == null)
                    throw new CommandLineException("--ifp-blend requires --ifp-model.");
                if (options.HasIfpBlendWeight && options.IfpBlend == null)
                    throw new CommandLineException("--ifp-blend-weight requires --ifp-blend.");
                if (options.IfpBlendWeight < 0.0f || options.IfpBlendWeight > 1.0f)
                    throw new CommandLineException("--ifp-blend-weight must be between 0 and 1.");
                if (options.AnimateActors)
                {
                    if (!options.HasSpawnCars && options.SpawnPedCount == 0)
                        throw new CommandLineException("--animate-actors requires --spawn-peds or --spawn-cars.");
                    if (options.IfpPaths.Count + options.IfpEntries.Count == 0 || options.IfpAnimation == null)
                        throw new CommandLineException("--animate-actors requires --ifp (or --ifp-entry) and --ifp-animation.");
                    if (options.HasSpawnCars && options.SpawnPedCount == 0)
                    {
                        throw new CommandLineException(
                            "--animate-actors needs peds; vehicles have no clip in ped.ifp yet.");
                    }
                }
                if (options.RenderPreview && options.DffPaths.Count + options.DffEntries.Count == 0)
                    throw new CommandLineException("--render-preview requires at least one --dff or --dff-entry.");
                // Object gravity only makes sense for objects this run spawned; accepting the
                // flag alone would silently load a whole game tree and change nothing.
                if (options.ObjectPhysics && !options.HasSpawnObjects)
                    throw new CommandLineException("--object-physics requires --spawn-objects.");
                if (options.HasSpawnOrigin && !options.HasSpawnObjects)
                    throw new CommandLineException("--spawn-at requires --spawn-objects.");
                if (options.HasGroundQuery)
                    options.HasExplicitAssetAction = true;
                if (options.HasRayQuery)
                    options.HasExplicitAssetAction = true;
                if (options.HasRayDistance && !options.HasRayQuery)
                {
                    // A bare distance would silently do nothing without a ray to cast.
                    throw new CommandLineException("--ray-distance requires --query-ray.");
                }
                bool needsRoot = options.Standard || options.DatPaths.Count != 0 || options.ImagePaths.Count != 0 ||
                    options.GxtPath != null || options.RenderWarePaths.Count != 0 || options.RenderWareEntries.Count != 0 ||
                    options.DffPaths.Count != 0 || options.DffEntries.Count != 0 || options.DffScan ||
                    options.IfpPaths.Count != 0 || options.IfpEntries.Count != 0 || options.IfpScan || options.IfpModel != null ||
                    options.TxdPaths.Count != 0 || options.TxdEntries.Count != 0 || options.TxdScan ||
                    options.HasGroundQuery || options.HasZoneQuery || options.HasPathQuery ||
                    options.HasBuildingQuery || options.HasSpawnObjects || options.RenderPreview ||
                    options.HasPathNearestQuery || options.HasPathMergeDistance || options.HasPathRouteQuery ||
                    options.VerifyPaths || options.HasSpawnCars || options.SpawnPedCount > 0 || options.HasWalk ||
                    options.HasRayQuery || options.CollLines;
                if (needsRoot && options.Root == null)
                    throw new CommandLineException("Asset loading and ground queries require --root PATH.");
                if (options.Root != null && !options.HasExplicitAssetAction)
                    options.Standard = true;
                // Recycling only exists for path actors; accepting it alone would silently do
                // nothing while still loading a whole game tree.
                if (options.Recycle && !options.HasSpawnCars && options.SpawnPedCount == 0)
                {
                    throw new CommandLineException(
                        "--recycle requires --spawn-cars or --spawn-peds.");
                }
            }
            return options;
        }

        private static string Value(string[] args, ref int index, string option)
        {
            if (index + 1 >= args.Length)
                throw new CommandLineException("Missing value for " + option + ".");
            index++;
            return args[index];
        }

        private static ulong ParseUInt64(string value, string option)
        {
            ulong result;
            if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result))
                throw new CommandLineException("Invalid non-negative integer for " + option + ": " + value);
            return result;
        }

        private static int ParseNonNegativeInt32(string value, string option)
        {
            int result;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) || result < 0)
                throw new CommandLineException("Invalid non-negative integer for " + option + ": " + value);
            return result;
        }

        private static float ParseSingle(string value, string option)
        {
            float result;
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
                float.IsNaN(result) || float.IsInfinity(result))
                throw new CommandLineException("Invalid finite number for " + option + ": " + value);
            return result;
        }

        private static PathKind ParsePathKind(string value)
        {
            if (string.Equals(value, "car", StringComparison.OrdinalIgnoreCase))
                return PathKind.Car;
            if (string.Equals(value, "ped", StringComparison.OrdinalIgnoreCase))
                return PathKind.Ped;
            if (string.Equals(value, "water", StringComparison.OrdinalIgnoreCase))
                return PathKind.Water;
            throw new CommandLineException("Invalid path kind for --path-kind: " + value +
                " (expected car, ped or water).");
        }
    }
}
