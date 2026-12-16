using System;
using System.Collections.Generic;
using System.Globalization;
using SharpGTA.Mathematics;
using SharpGTA.Runtime;

namespace SharpGTA.Assets
{
    /// <summary>
    /// Blends 1..N animation clips on one skeleton, the way `FrameUpdateCallBack` does it: every
    /// node contributes its sampled rotation scaled by the blend amount, the rotations are summed
    /// and the sum is normalised; translations are summed only for channels that carry one.
    ///
    /// Sequence layouts are matched per clump frame, not per sequence index, because two clips of
    /// the same ped may bind a different number of sequences in a different order. The first clip
    /// owns the channel layout of <see cref="Pose"/>; every other clip is mapped onto it through
    /// `AnimationBinding.SequenceFrames`, so a bone only blends with the same bone.
    ///
    /// Weight semantics follow `CAnimBlendAssociation::GetBlendAmount(weight)`: an ordinary
    /// channel contributes `weight * (1 - sum(partial))`, a channel marked partial contributes its
    /// own weight verbatim. Weights are never allowed to reach the math negative, so a partial sum
    /// above 1 is scaled down proportionally instead of producing the original's subtraction.
    /// </summary>
    public sealed class AnimationBlend
    {
        /// <summary>A summed quaternion below this length squared is treated as degenerate.</summary>
        private const float DegenerateLengthSquared = 1e-12f;

        private sealed class Channel
        {
            public AnimationPlayer Player;

            /// <summary>Reference sequence index -> this clip's sequence index, -1 when absent.</summary>
            public int[] SequenceMap;

            public float Weight;
            public bool Partial;
        }

        private readonly Channel[] channels;
        private readonly string[] boneNames;
        private AnimationPose pose;
        private bool poseDirty;

        private AnimationBlend(Channel[] channels, string[] boneNames, int droppedSequences)
        {
            this.channels = channels;
            this.boneNames = boneNames;
            DroppedSequences = droppedSequences;
            poseDirty = true;
        }

        public int Count
        {
            get { return channels.Length; }
        }

        /// <summary>
        /// Sequences of the non-reference clips that no reference sequence maps to. They are not
        /// blended instead of being guessed onto a neighbouring bone.
        /// </summary>
        public int DroppedSequences { get; private set; }

        /// <summary>The binding of the first clip, i.e. the skeleton every pose is expressed on.</summary>
        public AnimationBinding Binding
        {
            get { return channels[0].Player.Binding; }
        }

        public int BoneCount
        {
            get { return boneNames.Length; }
        }

        /// <summary>Length of the longest clip, the clock a blended cycle has to cover.</summary>
        public float Duration
        {
            get
            {
                float duration = 0.0f;
                for (int i = 0; i < channels.Length; i++)
                {
                    float value = channels[i].Player.Duration;
                    if (value > duration)
                        duration = value;
                }
                return duration;
            }
        }

        /// <summary>Every clip shares the looping flag, because one blended pose cannot half-loop.</summary>
        public bool Looping
        {
            get { return channels[0].Player.Looping; }
            set
            {
                for (int i = 0; i < channels.Length; i++)
                    channels[i].Player.Looping = value;
                poseDirty = true;
            }
        }

        /// <summary>Clock speed of every clip; a blend is not a speed crossfade.</summary>
        public float Speed
        {
            get { return channels[0].Player.Speed; }
            set
            {
                for (int i = 0; i < channels.Length; i++)
                    channels[i].Player.Speed = value;
                poseDirty = true;
            }
        }

        /// <summary>True when any clip wrapped inside the last tick.</summary>
        public bool Looped
        {
            get { return Pose.Looped; }
        }

        /// <summary>Sum of the partial weights, i.e. how much of the skeleton is claimed outright.</summary>
        public float PartialWeight
        {
            get
            {
                float partial = SumPartialWeight();
                return partial > 1.0f ? 1.0f : partial;
            }
        }

        /// <summary>
        /// Weight actually handed to the node, `GetBlendAmount` semantics. A partial claim above 1
        /// is scaled down proportionally instead of letting the ordinary channels go negative, which
        /// the original would allow and this blend refuses to reproduce.
        /// </summary>
        public float EffectiveWeight(int index)
        {
            CheckIndex(index);
            Channel channel = channels[index];
            if (channel.Partial)
            {
                float partial = SumPartialWeight();
                return partial > 1.0f ? channel.Weight * (1.0f / partial) : channel.Weight;
            }
            float scale = 1.0f - PartialWeight;
            if (scale < 0.0f)
                scale = 0.0f;
            return channel.Weight * scale;
        }

        /// <summary>Sum of the effective weights; zero is rejected when the pose is built.</summary>
        public float TotalWeight
        {
            get
            {
                float total = 0.0f;
                for (int i = 0; i < channels.Length; i++)
                    total += EffectiveWeight(i);
                return total;
            }
        }

        public AnimationPlayer Player(int index)
        {
            CheckIndex(index);
            return channels[index].Player;
        }

        public string Name(int index)
        {
            CheckIndex(index);
            return channels[index].Player.Name;
        }

        public float GetWeight(int index)
        {
            CheckIndex(index);
            return channels[index].Weight;
        }

        /// <summary>
        /// Sets one blend weight. NaN/Infinity and negative weights are rejected; a value above 1 is
        /// clamped because no original association carries `blendAmount > 1` and overshooting would
        /// scale a translation past its own channel.
        /// </summary>
        public void SetWeight(int index, float weight)
        {
            CheckIndex(index);
            if (float.IsNaN(weight) || float.IsInfinity(weight))
                throw new ArgumentOutOfRangeException("weight", "Blend weight must be finite.");
            if (weight < 0.0f)
                throw new ArgumentOutOfRangeException("weight", "Blend weight must not be negative.");
            channels[index].Weight = weight > 1.0f ? 1.0f : weight;
            poseDirty = true;
        }

        public bool IsPartial(int index)
        {
            CheckIndex(index);
            return channels[index].Partial;
        }

        /// <summary>
        /// Marks a channel as `ASSOC_PARTIAL`: it keeps its weight while the other channels shrink
        /// into `1 - partial`.
        /// </summary>
        public void SetPartial(int index, bool partial)
        {
            CheckIndex(index);
            channels[index].Partial = partial;
            poseDirty = true;
        }

        /// <summary>
        /// Rescales the ordinary weights so they sum to 1, leaving partial channels alone. Use it to
        /// turn relative authoring weights (2 and 6) into a real crossfade (0.25 and 0.75).
        /// </summary>
        public void Normalize()
        {
            float sum = 0.0f;
            for (int i = 0; i < channels.Length; i++)
            {
                if (!channels[i].Partial)
                    sum += channels[i].Weight;
            }
            if (sum <= 0.0f)
                return;
            float scale = 1.0f / sum;
            for (int i = 0; i < channels.Length; i++)
            {
                if (!channels[i].Partial)
                    channels[i].Weight = channels[i].Weight * scale;
            }
            poseDirty = true;
        }

        /// <summary>
        /// Advances every clip clock by the same delta. The pose is rebuilt on the next read, so a
        /// whole tick costs one sampling pass per clip and nothing more.
        /// </summary>
        public void Advance(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException("deltaSeconds");
            if (deltaSeconds < 0.0f)
                throw new ArgumentOutOfRangeException("deltaSeconds");
            for (int i = 0; i < channels.Length; i++)
                channels[i].Player.Advance(deltaSeconds);
            poseDirty = true;
        }

        /// <summary>Jumps every clip clock to the same time, wrapping or clamping per clip.</summary>
        public void Seek(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException("seconds");
            for (int i = 0; i < channels.Length; i++)
                channels[i].Player.Seek(seconds);
            poseDirty = true;
        }

        /// <summary>
        /// The blended pose. With exactly one contributing channel at weight 1 the sample is passed
        /// through untouched, which is what makes a zero/one weight bit-identical to the single clip
        /// (`Normalise` of an already unit quaternion is only approximately the same float).
        /// A zero total weight throws: identity would silently snap the skeleton to its rest pose
        /// while claiming the blend was applied.
        /// </summary>
        public AnimationPose Pose
        {
            get
            {
                if (poseDirty || pose == null)
                {
                    pose = BuildPose();
                    poseDirty = false;
                }
                return pose;
            }
        }

        /// <summary>World frame transforms of the blended pose on the reference skeleton.</summary>
        public Matrix[] ResolveWorld()
        {
            return channels[0].Player.Binding.ResolveWorld(Pose);
        }

        /// <summary>Local frame transforms of the blended pose, same form as the binding's.</summary>
        public Matrix[] ResolveLocal()
        {
            return channels[0].Player.Binding.ResolveLocal(Pose);
        }

        /// <summary>FNV-1a digest of every blended bone, for deterministic regression checks.</summary>
        public ulong PoseHash
        {
            get
            {
                AnimationPose current = Pose;
                StateWriter writer = new StateWriter();
                for (int i = 0; i < current.Bones.Length; i++)
                {
                    BonePose bone = current.Bones[i];
                    writer.WriteSingle(bone.Rotation.X);
                    writer.WriteSingle(bone.Rotation.Y);
                    writer.WriteSingle(bone.Rotation.Z);
                    writer.WriteSingle(bone.Rotation.W);
                    writer.WriteSingle(bone.Translation.X);
                    writer.WriteSingle(bone.Translation.Y);
                    writer.WriteSingle(bone.Translation.Z);
                    writer.WriteByte(bone.HasTranslation ? (byte)1 : (byte)0);
                }
                return writer.Digest;
            }
        }

        /// <summary>Hex form of <see cref="PoseHash"/>.</summary>
        public string PoseDigest()
        {
            return PoseHash.ToString("x16", CultureInfo.InvariantCulture);
        }

        public static AnimationBlend Create(DffClump clump, params IfpAnimation[] animations)
        {
            return Create(clump, null, animations);
        }

        /// <summary>
        /// Builds a blend of `animations` on `clump`. The first clip owns the channel layout and gets
        /// weight 1, the rest start at 0, so a freshly built blend is exactly its first clip until
        /// the caller assigns weights.
        /// </summary>
        public static AnimationBlend Create(DffClump clump, IPedBoneTable bones,
            params IfpAnimation[] animations)
        {
            if (clump == null)
                throw new ArgumentNullException("clump");
            if (animations == null)
                throw new ArgumentNullException("animations");
            if (animations.Length == 0)
                throw new ArgumentException("A blend needs at least one animation.", "animations");

            Channel[] channels = new Channel[animations.Length];
            for (int i = 0; i < animations.Length; i++)
            {
                if (animations[i] == null)
                    throw new ArgumentException("Animation " + i.ToString(CultureInfo.InvariantCulture) +
                        " is null.", "animations");
                Channel channel = new Channel();
                channel.Player = AnimationPlayer.Create(clump, animations[i], bones);
                channel.Weight = i == 0 ? 1.0f : 0.0f;
                channels[i] = channel;
            }

            int[] referenceFrames = channels[0].Player.Binding.SequenceFrames;
            string[] boneNames = new string[referenceFrames.Length];
            for (int i = 0; i < boneNames.Length; i++)
                boneNames[i] = channels[0].Player.Binding.Animation.Sequences[i].Name;
            channels[0].SequenceMap = IdentityMap(referenceFrames.Length);

            int dropped = 0;
            for (int i = 1; i < channels.Length; i++)
            {
                int[] frames = channels[i].Player.Binding.SequenceFrames;
                int[] map = new int[referenceFrames.Length];
                for (int r = 0; r < referenceFrames.Length; r++)
                    map[r] = FindFrame(frames, referenceFrames[r]);
                channels[i].SequenceMap = map;
                dropped += CountUnmapped(frames, referenceFrames);
            }

            return new AnimationBlend(channels, boneNames, dropped);
        }

        private AnimationPose BuildPose()
        {
            float rawPartial = SumPartialWeight();
            float partialScale = rawPartial > 1.0f ? 1.0f / rawPartial : 1.0f;
            float partial = PartialWeight;
            float scale = 1.0f - partial;
            if (scale < 0.0f)
                scale = 0.0f;

            float[] weights = new float[channels.Length];
            float total = 0.0f;
            for (int i = 0; i < channels.Length; i++)
            {
                Channel channel = channels[i];
                weights[i] = channel.Partial ? channel.Weight * partialScale : channel.Weight * scale;
                total += weights[i];
            }
            if (!(total > 0.0f))
            {
                throw new InvalidOperationException(
                    "Animation blend has no weighted clip; a pose needs at least one positive weight.");
            }

            BonePose[] bones = new BonePose[boneNames.Length];
            float time = 0.0f;
            bool looped = false;
            for (int r = 0; r < bones.Length; r++)
            {
                Quaternion rotation = new Quaternion(0.0f, 0.0f, 0.0f, 0.0f);
                Vector3 translation = Vector3.Zero;
                bool hasTranslation = false;
                int contributors = 0;
                float singleWeight = 0.0f;

                for (int i = 0; i < channels.Length; i++)
                {
                    float weight = weights[i];
                    if (weight <= 0.0f)
                        continue;
                    int sequence = channels[i].SequenceMap[r];
                    if (sequence < 0)
                        continue;
                    BonePose sample = channels[i].Player.Pose.Bones[sequence];
                    Quaternion value = sample.Rotation;
                    if (contributors != 0 && Dot(rotation, value) < 0.0f)
                    {
                        // `FIX_BUGS` in FrameUpdateCallBack: a quaternion and its negation are the
                        // same rotation, so keep the sum in one hemisphere or it can cancel out.
                        value = new Quaternion(-value.X, -value.Y, -value.Z, -value.W);
                    }
                    rotation = new Quaternion(
                        rotation.X + weight * value.X,
                        rotation.Y + weight * value.Y,
                        rotation.Z + weight * value.Z,
                        rotation.W + weight * value.W);
                    if (sample.HasTranslation)
                    {
                        // Only channels the sequence actually carries: `pos += vec` is guarded by
                        // `sequence->HasTranslation()` in the original, so a positionless clip does
                        // not pull a translated bone towards zero.
                        hasTranslation = true;
                        translation = new Vector3(
                            translation.X + weight * sample.Translation.X,
                            translation.Y + weight * sample.Translation.Y,
                            translation.Z + weight * sample.Translation.Z);
                    }
                    contributors++;
                    singleWeight = weight;
                }

                BonePose bone = new BonePose();
                bone.Name = boneNames[r];
                if (contributors == 0)
                {
                    // No active clip animates this bone: the pose is a full sample, so the bone
                    // keeps its rest rotation instead of borrowing a neighbour's.
                    bone.Rotation = Quaternion.Identity;
                    bone.HasTranslation = false;
                }
                else if (contributors == 1 && singleWeight == 1.0f)
                {
                    bone.Rotation = rotation;
                    bone.HasTranslation = hasTranslation;
                }
                else
                {
                    bone.Rotation = NormalizeSafe(rotation);
                    bone.HasTranslation = hasTranslation;
                }
                bone.Translation = hasTranslation ? translation : Vector3.Zero;
                bones[r] = bone;
            }

            for (int i = 0; i < channels.Length; i++)
            {
                if (weights[i] <= 0.0f)
                    continue;
                time = channels[i].Player.Time;
                looped |= channels[i].Player.Pose.Looped;
            }

            AnimationPose result = new AnimationPose();
            result.Time = time;
            result.Looped = looped;
            result.Bones = bones;
            return result;
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= channels.Length)
                throw new ArgumentOutOfRangeException("index");
        }

        private float SumPartialWeight()
        {
            float partial = 0.0f;
            for (int i = 0; i < channels.Length; i++)
            {
                if (channels[i].Partial)
                    partial += channels[i].Weight;
            }
            return partial;
        }

        private static int[] IdentityMap(int count)
        {
            int[] map = new int[count];
            for (int i = 0; i < count; i++)
                map[i] = i;
            return map;
        }

        private static int FindFrame(int[] frames, int frame)
        {
            if (frame < 0)
                return -1;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] == frame)
                    return i;
            }
            return -1;
        }

        /// <summary>Sequences of one clip whose bound frame the reference layout does not own.</summary>
        private static int CountUnmapped(int[] frames, int[] referenceFrames)
        {
            if (frames.Length == 0)
                return 0;
            HashSet<int> covered = new HashSet<int>();
            for (int i = 0; i < referenceFrames.Length; i++)
            {
                if (referenceFrames[i] >= 0)
                    covered.Add(referenceFrames[i]);
            }
            int count = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] >= 0 && !covered.Contains(frames[i]))
                    count++;
            }
            return count;
        }

        private static float Dot(Quaternion left, Quaternion right)
        {
            return left.X * right.X + left.Y * right.Y + left.Z * right.Z + left.W * right.W;
        }

        /// <summary>`CQuaternion::Normalise`, with the degenerate sum falling back to identity.</summary>
        private static Quaternion NormalizeSafe(Quaternion value)
        {
            float lengthSquared = value.X * value.X + value.Y * value.Y + value.Z * value.Z +
                value.W * value.W;
            if (!(lengthSquared > DegenerateLengthSquared))
                return Quaternion.Identity;
            float inverse = 1.0f / (float)Math.Sqrt(lengthSquared);
            return new Quaternion(value.X * inverse, value.Y * inverse, value.Z * inverse,
                value.W * inverse);
        }
    }
}