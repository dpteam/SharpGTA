using System;
using System.Collections.Generic;
using System.Globalization;
using SharpGTA.Assets;
using SharpGTA.IO;
using SharpGTA.Mathematics;
using SharpGTA.Rendering;
using SharpGTA.Runtime;
using SharpGTA.World;

namespace SharpGTA.D3D9
{
    /// <summary>
    /// Plays one IFP clip on one spawned actor inside the D3D9 preview.
    ///
    /// Two very different things are called "the pose" in the original engine, and this class keeps
    /// them apart instead of pretending they are the same:
    ///
    /// * A rigid hierarchy (every GTA III ped: `cop.dff`, `male01.dff`, `PLAYER.DFF`) is posed by
    ///   its frame transforms only - `atomicTransforms[i] = frameWorld[atomic.FrameIndex]` - and the
    ///   shared, streamed GPU vertex buffers stay untouched. `mode=rigid`, `uploads=0`.
    /// * A skinned clump (VC `FIREMAN.DFF` and the other split-skin peds) needs the CPU skin
    ///   matrices, and the deformed vertices have to be written back into a private vertex buffer
    ///   every frame, because the streamed buffers are shared with every other placement of that
    ///   model. `mode=skinned`, one buffer rewrite per mesh per frame.
    ///
    /// Skinned vertices are produced in the space of the clump's skin reference frame, so their
    /// draw transform is `restFrameWorld[ReferenceFrame] * placement`, not the atomic's frame
    /// transform - `SkinBinding` divides that frame out on purpose (`invAtomicLTM` in librw).
    ///
    /// The clip is root-locked: III `walk_civi` moves the root 1.567 units forward per cycle (it is
    /// a locomotion mover, see `IFP-Play`), and the actor's position is owned by the path follower
    /// or the character controller, so leaving the root translation in would slide the ped forward
    /// and snap it back on every wrap.
    ///
    /// Rigid atomics keep pointing at the streamed model, which the streaming pool may evict and
    /// reload between frames, so they are re-resolved from the resource manager every frame; the
    /// skinned atomics own their buffers and their rest vertices and never depend on that lifetime.
    /// </summary>
    internal sealed class AnimatedActorView : IDisposable
    {
        private readonly D3D9ModelRenderer renderer;
        private readonly DynamicEntity entity;
        private readonly string clipName;
        private readonly string modelName;
        private readonly DffClump[] clumps;
        private readonly AnimationBinding[] bindings;
        private readonly AnimationPlayer[] players;
        private readonly Matrix[][] restWorld;
        private readonly int[] rootFrames;
        private readonly int[] atomicClump;
        private readonly DffSkin[] skins;
        private readonly DffGeometry[] geometries;
        private readonly SkinBinding[] skinBindings;
        private readonly MeshData[][] privateMeshes;
        private readonly GeometryRenderData[] skinnedAtomics;
        private readonly RenderVertex[][] restVertices;
        private readonly RenderVertex[][] lastDeformed;
        private readonly GeometryRenderData[] drawAtomics;
        private readonly Matrix[] drawTransforms;
        private readonly Matrix[][] poseWorld;
        private readonly StateWriter poseDigest = new StateWriter();
        private readonly List<int> pendingUploads = new List<int>();
        private readonly float originLift;
        private readonly string mode;
        private readonly int skinnedGeometries;
        private readonly int rigidAtomics;
        private readonly int unsupportedAtomics;
        private readonly int bones;
        private readonly int bufferCount;
        private readonly float bindDelta;
        private float maxDelta;
        private float maxPoseDelta;
        private float time;
        private int frames;
        private int missingFrames;
        private long uploads;
        private long uploadedVertices;
        private bool disposed;

        private AnimatedActorView(D3D9ModelRenderer renderer, DynamicEntity entity,
            string clipName, DffDocument document, GeometryRenderData[] atomics,
            IfpAnimation animation, IPedBoneTable boneTable, float originLift)
        {
            this.renderer = renderer;
            this.entity = entity;
            this.clipName = clipName;
            modelName = entity.Model.Name;
            this.originLift = originLift;
            clumps = document.Clumps;
            bindings = new AnimationBinding[clumps.Length];
            players = new AnimationPlayer[clumps.Length];
            restWorld = new Matrix[clumps.Length][];
            rootFrames = new int[clumps.Length];
            poseWorld = new Matrix[clumps.Length][];
            for (int c = 0; c < clumps.Length; c++)
            {
                // The bone table is game-specific: VC ped nodes are 3ds Max biped names and III
                // uses its own dense tag list, so the definition supplies it, never Core.
                bindings[c] = AnimationBinding.Bind(clumps[c], animation, boneTable);
                players[c] = AnimationPlayer.Create(clumps[c], animation, boneTable);
                restWorld[c] = bindings[c].RestWorld();
                rootFrames[c] = FindRootFrame(clumps[c]);
                poseWorld[c] = restWorld[c];
            }

            atomicClump = MapAtomicsToClumps(clumps);
            if (atomicClump.Length != atomics.Length)
            {
                throw new AssetFormatException("Converted atomic count (" + atomics.Length +
                    ") does not match the DFF clump atomics (" + atomicClump.Length + ").");
            }

            skins = new DffSkin[atomics.Length];
            geometries = new DffGeometry[atomics.Length];
            skinBindings = new SkinBinding[atomics.Length];
            privateMeshes = new MeshData[atomics.Length][];
            restVertices = new RenderVertex[atomics.Length][];
            lastDeformed = new RenderVertex[atomics.Length][];
            skinnedAtomics = new GeometryRenderData[atomics.Length];
            drawAtomics = new GeometryRenderData[atomics.Length];
            drawTransforms = new Matrix[atomics.Length];
            int maxBones = 0;
            int buffers = 0;
            float bind = 0.0f;
            for (int i = 0; i < atomics.Length; i++)
            {
                GeometryRenderData source = atomics[i];
                drawAtomics[i] = source;
                DffAtomic atomic = FindAtomic(atomicClump[i], i);
                if (atomic == null || atomic.Geometry == null)
                    continue;
                DffGeometry geometry = atomic.Geometry;
                DffSkin skin = geometry.Skin != null ? geometry.Skin : atomic.LegacySkin;
                if (skin == null)
                {
                    rigidAtomics++;
                    continue;
                }
                if (source.Vertices.Length != geometry.MorphTargets[0].Vertices.Length)
                {
                    unsupportedAtomics++;
                    Console.WriteLine("World-Skin-Unsupported: atomic=" +
                        i.ToString(CultureInfo.InvariantCulture) + " old=" +
                        (skin.IsOldFormat ? "yes" : "no") + " split=" +
                        (skin.SplitMeshCount != 0 ? "yes" : "no") +
                        " reason=render vertices do not match the geometry vertex count");
                    continue;
                }

                SkinBinding skinBinding;
                RenderVertex[] rest;
                try
                {
                    skinBinding = SkinBinding.Bind(clumps[atomicClump[i]], skin, boneTable);
                    // The bind skeleton must reproduce the stored vertices exactly - the same
                    // self-check the headless `IFP-Skin:` diagnostic uses - otherwise the bone to
                    // frame mapping is wrong and the deformed mesh is garbage that happens to be
                    // uploaded every frame.
                    rest = SkinDeformer.DeformRenderVertices(source.Vertices, geometry, skin,
                        skinBinding.ComputeBoneMatrices(restWorld[atomicClump[i]]));
                }
                catch (AssetFormatException exception)
                {
                    // Old-format skins cannot be matched to frames yet; report and keep the mesh
                    // rigid instead of drawing whatever the partial mapping produced.
                    unsupportedAtomics++;
                    Console.WriteLine("World-Skin-Unsupported: atomic=" +
                        i.ToString(CultureInfo.InvariantCulture) + " old=" +
                        (skin.IsOldFormat ? "yes" : "no") + " split=" +
                        (skin.SplitMeshCount != 0 ? "yes" : "no") +
                        " reason=" + exception.Message);
                    continue;
                }

                for (int v = 0; v < rest.Length; v++)
                {
                    Vector3 delta = rest[v].Position - source.Vertices[v].Position;
                    float length = delta.Length();
                    if (length > bind)
                        bind = length;
                }

                skins[i] = skin;
                geometries[i] = geometry;
                skinBindings[i] = skinBinding;
                restVertices[i] = source.Vertices;
                if (skin.NumBones > maxBones)
                    maxBones = skin.NumBones;
                skinnedGeometries++;

                MeshData[] meshes = new MeshData[source.Meshes.Length];
                for (int m = 0; m < meshes.Length; m++)
                {
                    MeshData original = source.Meshes[m];
                    meshes[m] = new MeshData(original.Name + "#skinned", source.Vertices,
                        original.Indices, original.MaterialIndex);
                }
                privateMeshes[i] = meshes;
                buffers += meshes.Length;
                GeometryRenderData clone = new GeometryRenderData(source.Name + "#skinned",
                    source.Vertices, source.Materials, meshes, source.AtomicFrameIndex);
                clone.TextureDictionary = source.TextureDictionary;
                skinnedAtomics[i] = clone;
                drawAtomics[i] = clone;
            }

            bones = maxBones;
            bufferCount = buffers;
            bindDelta = bind;
            mode = skinnedGeometries == 0 ? "rigid" :
                rigidAtomics == 0 && unsupportedAtomics == 0 ? "skinned" : "mixed";
        }

        internal string Mode { get { return mode; } }
        internal string ClipName { get { return clipName; } }
        internal string ModelName { get { return modelName; } }
        internal float BindDelta { get { return bindDelta; } }
        internal float MaxDelta { get { return maxDelta; } }
        internal int BoundSequences
        {
            get
            {
                int count = 0;
                for (int c = 0; c < bindings.Length; c++)
                    count += bindings[c].BoundCount;
                return count;
            }
        }
        internal int SkinnedGeometries { get { return skinnedGeometries; } }
        internal int RigidAtomics { get { return rigidAtomics; } }
        internal int UnsupportedAtomics { get { return unsupportedAtomics; } }
        internal int BoneCount { get { return bones; } }
        internal int BufferCount { get { return bufferCount; } }
        internal int AtomicCount { get { return drawAtomics.Length; } }
        internal long Uploads { get { return uploads; } }
        internal long UploadedVertices { get { return uploadedVertices; } }
        internal int MissingFrames { get { return missingFrames; } }
        internal string PoseHash { get { return poseDigest.ToHex(); } }

        /// <summary>
        /// Binds a clip to one actor. The model bytes are read again from the image because the
        /// streaming pool keeps only converted render data; a DFF is small and this happens once.
        /// </summary>
        internal static AnimatedActorView TryCreate(GameDataLoader loader,
            D3D9ModelRenderer renderer, DynamicEntity entity, GeometryRenderData[] atomics,
            IfpAnimation animation, string clipName, float originLift)
        {
            if (loader == null)
                throw new ArgumentNullException("loader");
            if (renderer == null)
                throw new ArgumentNullException("renderer");
            if (entity == null)
                throw new ArgumentNullException("entity");
            if (animation == null)
                throw new ArgumentNullException("animation");
            if (atomics == null || atomics.Length == 0)
                return null;
            DffDocument document = loader.LoadDffEntry(entity.Model.Name + ".DFF");
            if (document.Clumps == null || document.Clumps.Length == 0)
                return null;
            return new AnimatedActorView(renderer, entity, clipName, document, atomics, animation,
                loader.Definition.PedBones, originLift);
        }

        /// <summary>
        /// Advances the clip and returns this actor's draw calls, or null when the streamed model
        /// is momentarily not resident. Rigid atomics reuse the streamed mesh and only change
        /// transform; skinned atomics swap in a private mesh that <see cref="Upload"/> rewrites
        /// after the renderer has prepared the frame's buffers.
        /// </summary>
        internal RenderSceneSnapshot Advance(float deltaSeconds, GeometryRenderData[] atomics)
        {
            if (disposed)
                throw new ObjectDisposedException("AnimatedActorView");
            if (deltaSeconds < 0.0f)
                throw new ArgumentOutOfRangeException("deltaSeconds");
            if (atomics == null || atomics.Length != drawAtomics.Length)
            {
                // The model was evicted (or reloaded into a new converted set) between frames; its
                // old GPU buffers are gone, so there is nothing valid to draw this frame.
                missingFrames++;
                return null;
            }

            time += deltaSeconds;
            frames++;
            for (int c = 0; c < players.Length; c++)
            {
                players[c].Advance(deltaSeconds);
                Matrix[] world = bindings[c].ResolveWorld(players[c].Pose);
                int root = rootFrames[c];
                if (root >= 0 && root < world.Length)
                {
                    // Root-lock: the clip's mover translation is dropped, rotation is kept.
                    world[root].Position = restWorld[c][root].Position;
                    poseDigest.WriteSingle(world[root].Position.X);
                    poseDigest.WriteSingle(world[root].Position.Y);
                    poseDigest.WriteSingle(world[root].Position.Z);
                }
                poseWorld[c] = world;
            }

            pendingUploads.Clear();
            for (int i = 0; i < drawAtomics.Length; i++)
            {
                int clump = atomicClump[i];
                if (skins[i] == null)
                {
                    drawAtomics[i] = atomics[i];
                    int frame = atomics[i].AtomicFrameIndex;
                    drawTransforms[i] = frame >= 0 && frame < poseWorld[clump].Length
                        ? poseWorld[clump][frame]
                        : restWorld[clump][0];
                    if (frame >= 0 && frame < restWorld[clump].Length)
                    {
                        Vector3 shift = drawTransforms[i].Position - restWorld[clump][frame].Position;
                        float length = shift.Length();
                        if (length > maxPoseDelta)
                            maxPoseDelta = length;
                    }
                    poseDigest.WriteSingle(drawTransforms[i].Position.X);
                    poseDigest.WriteSingle(drawTransforms[i].Position.Y);
                    poseDigest.WriteSingle(drawTransforms[i].Position.Z);
                    continue;
                }

                drawAtomics[i] = skinnedAtomics[i];
                Matrix[] boneMatrices = skinBindings[i].ComputeBoneMatrices(poseWorld[clump]);
                RenderVertex[] deformed = SkinDeformer.DeformRenderVertices(
                    restVertices[i], geometries[i], skins[i], boneMatrices);
                RenderVertex[] rest = restVertices[i];
                for (int v = 0; v < deformed.Length; v++)
                {
                    Vector3 value = deformed[v].Position;
                    Vector3 delta = value - rest[v].Position;
                    float length = delta.Length();
                    if (length > maxDelta)
                        maxDelta = length;
                    poseDigest.WriteSingle(value.X);
                    poseDigest.WriteSingle(value.Y);
                    poseDigest.WriteSingle(value.Z);
                }
                pendingUploads.Add(i);
                lastDeformed[i] = deformed;
                int reference = skinBindings[i].ReferenceFrame;
                drawTransforms[i] = reference >= 0 && reference < restWorld[clump].Length
                    ? restWorld[clump][reference]
                    : restWorld[clump][0];
            }

            // The actor's position is its ground contact point, so the model origin lift is applied on
            // top of the live entity transform exactly as the gameplay entity pass does.
            Matrix placement = originLift == 0.0f
                ? entity.Transform
                : DffFrameTransforms.Concatenate(Matrix.CreateTranslation(0.0f, 0.0f, originLift),
                    entity.Transform);
            return DffRenderSceneBuilder.Build(drawAtomics, drawTransforms, placement);
        }

        /// <summary>
        /// Writes the deformations of the last <see cref="Advance"/> into the private vertex
        /// buffers. Must run after the renderer prepared this frame, because that is when a new
        /// private mesh gets its GPU buffer.
        /// </summary>
        internal void Upload()
        {
            if (pendingUploads.Count == 0)
                return;
            for (int p = 0; p < pendingUploads.Count; p++)
            {
                int i = pendingUploads[p];
                RenderVertex[] deformed = lastDeformed[i];
                if (deformed == null)
                    continue;
                MeshData[] meshes = privateMeshes[i];
                for (int m = 0; m < meshes.Length; m++)
                {
                    if (!renderer.TryUpdateMesh(meshes[m], deformed))
                        continue;
                    uploads++;
                    uploadedVertices += deformed.Length;
                }
            }
            pendingUploads.Clear();
        }

        internal string Describe()
        {
            return "World-Skin: actors=1 model=" + modelName + " clip=" + clipName +
                " mode=" + mode +
                " bound=" + BoundSequences.ToString(CultureInfo.InvariantCulture) +
                " skinnedGeometries=" + skinnedGeometries.ToString(CultureInfo.InvariantCulture) +
                " rigid=" + rigidAtomics.ToString(CultureInfo.InvariantCulture) +
                " unsupported=" + unsupportedAtomics.ToString(CultureInfo.InvariantCulture) +
                " bones=" + bones.ToString(CultureInfo.InvariantCulture) +
                " buffers=" + bufferCount.ToString(CultureInfo.InvariantCulture) +
                " uploadedVertices=" + uploadedVertices.ToString(CultureInfo.InvariantCulture) +
                " rootLock=" + (RootLocked ? "yes" : "no") +
                " lift=" + originLift.ToString("0.###", CultureInfo.InvariantCulture) +
                " bindDelta=" + bindDelta.ToString("0.###", CultureInfo.InvariantCulture);
        }

        internal string DescribeFinal()
        {
            return "World-Skin-Final: frames=" + frames.ToString(CultureInfo.InvariantCulture) +
                " uploads=" + uploads.ToString(CultureInfo.InvariantCulture) +
                " uploadedVertices=" + uploadedVertices.ToString(CultureInfo.InvariantCulture) +
                " missing=" + missingFrames.ToString(CultureInfo.InvariantCulture) +
                " maxDelta=" + maxDelta.ToString("0.###", CultureInfo.InvariantCulture) +
                " poseDelta=" + maxPoseDelta.ToString("0.###", CultureInfo.InvariantCulture) +
                " bindDelta=" + bindDelta.ToString("0.###", CultureInfo.InvariantCulture) +
                " t=" + time.ToString("0.###", CultureInfo.InvariantCulture) +
                " posehash=" + poseDigest.ToHex();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            for (int i = 0; i < privateMeshes.Length; i++)
            {
                MeshData[] meshes = privateMeshes[i];
                if (meshes == null)
                    continue;
                for (int m = 0; m < meshes.Length; m++)
                    renderer.ReleaseMesh(meshes[m]);
            }
        }

        private bool RootLocked { get { return true; } }

        /// <summary>Index of the clump every converted atomic came from, in converter order.</summary>
        private static int[] MapAtomicsToClumps(DffClump[] clumps)
        {
            List<int> map = new List<int>();
            for (int c = 0; c < clumps.Length; c++)
            {
                int count = clumps[c].Atomics == null ? 0 : clumps[c].Atomics.Length;
                for (int i = 0; i < count; i++)
                    map.Add(c);
            }
            return map.ToArray();
        }

        /// <summary>
        /// The atomic that produced converted atomic <paramref name="index"/>. The render resource
        /// manager concatenates clumps in order, so the offset is the sum of the previous clumps.
        /// </summary>
        private DffAtomic FindAtomic(int clump, int index)
        {
            int local = index;
            for (int c = 0; c < clump; c++)
                local -= clumps[c].Atomics.Length;
            DffAtomic[] source = clumps[clump].Atomics;
            return local >= 0 && local < source.Length ? source[local] : null;
        }

        private static int FindRootFrame(DffClump clump)
        {
            if (clump.Frames == null)
                return -1;
            for (int i = 0; i < clump.Frames.Length; i++)
            {
                if (clump.Frames[i] != null && clump.Frames[i].ParentIndex < 0)
                    return i;
            }
            return -1;
        }
    }
}