using System;
using SharpGTA.Assets;
using SharpGTA.Mathematics;

namespace SharpGTA.Tests
{
    public sealed class AnimationBlendTests
    {
        private const float Pi = 3.14159265358979323846f;

        [Test]
        public void WeightZeroAndOneMatchTheSingleClip()
        {
            IfpAnimation a = TwoFrameClip("walk", 1.0f, Quaternion.Identity,
                Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f), Vector3.Zero,
                new Vector3(0.0f, 0.0f, 2.0f), true);
            IfpAnimation b = TwoFrameClip("run", 1.5f, Quaternion.Identity,
                Quaternion.FromAxisAngle(Vector3.UnitZ, Pi), Vector3.Zero,
                new Vector3(0.0f, 0.0f, 6.0f), true);
            DffClump clump = Clump();

            AnimationBlend blend = AnimationBlend.Create(clump, a, b);
            AnimationPlayer soloA = AnimationPlayer.Create(clump, a);
            AnimationPlayer soloB = AnimationPlayer.Create(clump, b);

            blend.SetWeight(0, 1.0f);
            blend.SetWeight(1, 0.0f);
            blend.Seek(0.37f);
            soloA.Seek(0.37f);
            SameBone(soloA.Pose.Bones[0], blend.Pose.Bones[0], "weight 1 on clip A");

            // A weight of exactly 1 has to survive untouched, not just "close enough": the sample is
            // passed through instead of being multiplied and re-normalised.
            blend.SetWeight(0, 0.0f);
            blend.SetWeight(1, 1.0f);
            blend.Seek(0.37f);
            soloB.Seek(0.37f);
            SameBone(soloB.Pose.Bones[0], blend.Pose.Bones[0], "weight 1 on clip B");

            // Zero weight really is a no-op and does not perturb the surviving channel.
            Assert.Near(0.0f, blend.EffectiveWeight(0), 1e-7f);
            Assert.Near(1.0f, blend.EffectiveWeight(1), 1e-7f);
        }

        [Test]
        public void HalfWeightOfTwoIdenticalClipsRebuildsThatClip()
        {
            IfpAnimation a = TwoFrameClip("walk", 1.0f, Quaternion.Identity,
                Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f), Vector3.Zero,
                new Vector3(0.0f, 0.0f, 2.0f), true);
            DffClump clump = Clump();

            AnimationBlend blend = AnimationBlend.Create(clump, a, a);
            blend.SetWeight(0, 0.5f);
            blend.SetWeight(1, 0.5f);
            blend.Seek(0.37f);

            AnimationPlayer solo = AnimationPlayer.Create(clump, a);
            solo.Seek(0.37f);
            SameBone(solo.Pose.Bones[0], blend.Pose.Bones[0], "0.5 / 0.5 of one clip");
        }

        [Test]
        public void HalfWeightBetweenZeroAndNinetyDegreesIsFortyFive()
        {
            IfpAnimation a = ConstantClip("rest", Quaternion.Identity, Vector3.Zero, false, 1.0f);
            IfpAnimation b = ConstantClip("lift", Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f),
                Vector3.Zero, false, 1.0f);
            DffClump clump = Clump();

            AnimationBlend blend = AnimationBlend.Create(clump, a, b);
            blend.SetWeight(0, 0.5f);
            blend.SetWeight(1, 0.5f);
            blend.Seek(0.2f);

            Quaternion rotation = blend.Pose.Bones[0].Rotation;
            Assert.Near(1.0f, rotation.Length(), 1e-5f);
            // Angle of a unit quaternion is 2 * acos(w); the sum of two unit quaternions with equal
            // weights lands exactly on the bisector, i.e. 45 degrees between 0 and 90.
            float angle = 2.0f * (float)Math.Acos(rotation.W);
            Assert.Near(Pi / 4.0f, angle, 1e-4f);
            Assert.True(Math.Abs(rotation.Y) > Math.Abs(rotation.X), "Blend axis must stay on Y.");
        }

        [Test]
        public void TranslationSumsWithWeightsAndSkipsChannelsWithoutOne()
        {
            IfpAnimation a = ConstantClip("walk", Quaternion.Identity, new Vector3(0.0f, 0.0f, 2.0f),
                true, 1.0f);
            IfpAnimation b = ConstantClip("run", Quaternion.Identity, new Vector3(0.0f, 0.0f, 6.0f),
                true, 1.0f);
            DffClump clump = Clump();

            AnimationBlend blend = AnimationBlend.Create(clump, a, b);
            blend.SetWeight(0, 0.5f);
            blend.SetWeight(1, 0.5f);
            blend.Seek(0.1f);
            Assert.True(blend.Pose.Bones[0].HasTranslation);
            Assert.Near(4.0f, blend.Pose.Bones[0].Translation.Z, 1e-5f);

            // `pos += vec` in the original is guarded by `sequence->HasTranslation()`: a clip
            // without a position channel contributes nothing instead of dragging the bone to zero.
            b.Sequences[0].HasTranslation = false;
            AnimationBlend mixed = AnimationBlend.Create(clump, a, b);
            mixed.SetWeight(0, 0.5f);
            mixed.SetWeight(1, 0.5f);
            mixed.Seek(0.1f);
            Assert.True(mixed.Pose.Bones[0].HasTranslation);
            Assert.Near(1.0f, mixed.Pose.Bones[0].Translation.Z, 1e-5f);

            // When no contributor carries a translation the bone simply has none.
            a.Sequences[0].HasTranslation = false;
            AnimationBlend none = AnimationBlend.Create(clump, a, b);
            none.SetWeight(0, 0.5f);
            none.SetWeight(1, 0.5f);
            none.Seek(0.1f);
            Assert.False(none.Pose.Bones[0].HasTranslation);
        }

        [Test]
        public void RejectsNaNAndNegativeWeights()
        {
            AnimationBlend blend = AnimationBlend.Create(Clump(),
                ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f),
                ConstantClip("b", Quaternion.Identity, Vector3.Zero, false, 1.0f));
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.SetWeight(0, float.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.SetWeight(0, float.PositiveInfinity); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.SetWeight(1, -0.25f); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.SetWeight(2, 0.5f); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.SetWeight(-1, 0.5f); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.Advance(float.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { blend.Advance(-0.1f); });

            // Above 1 is clamped instead of overshooting the channel it scales.
            blend.SetWeight(0, 3.0f);
            Assert.Near(1.0f, blend.GetWeight(0), 1e-7f);
        }

        [Test]
        public void ZeroTotalWeightThrowsInsteadOfSnappingToRest()
        {
            AnimationBlend blend = AnimationBlend.Create(Clump(),
                ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f),
                ConstantClip("b", Quaternion.Identity, Vector3.Zero, false, 1.0f));
            blend.SetWeight(0, 0.0f);
            blend.SetWeight(1, 0.0f);
            Assert.Near(0.0f, blend.TotalWeight, 1e-7f);
            Assert.Throws<InvalidOperationException>(delegate { Matrix[] world = blend.ResolveWorld(); });
        }

        [Test]
        public void PartialWeightScopesTheOtherChannels()
        {
            IfpAnimation a = ConstantClip("rest", Quaternion.Identity, Vector3.Zero, false, 1.0f);
            IfpAnimation b = ConstantClip("lift", Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f),
                Vector3.Zero, false, 1.0f);
            DffClump clump = Clump();

            // `ASSOC_PARTIAL`: the partial channel keeps its own amount and the others shrink into
            // 1 - partial, exactly like GetBlendAmount(weight) in the original.
            AnimationBlend partial = AnimationBlend.Create(clump, a, b);
            partial.SetPartial(1, true);
            partial.SetWeight(1, 0.25f);
            partial.SetWeight(0, 1.0f);
            partial.Seek(0.1f);
            Assert.Near(0.25f, partial.PartialWeight, 1e-7f);
            Assert.Near(0.75f, partial.EffectiveWeight(0), 1e-7f);
            Assert.Near(1.0f, partial.TotalWeight, 1e-6f);

            AnimationBlend explicitWeights = AnimationBlend.Create(clump, a, b);
            explicitWeights.SetWeight(0, 0.75f);
            explicitWeights.SetWeight(1, 0.25f);
            explicitWeights.Seek(0.1f);

            Assert.Equal(explicitWeights.PoseDigest(), partial.PoseDigest(),
                "A partial channel must equal the same weight written out by hand.");

            // An over-claimed partial sum is scaled down proportionally instead of driving the
            // ordinary channels negative, which the original would allow silently.
            AnimationBlend overclaimed = AnimationBlend.Create(clump, a, b);
            overclaimed.SetPartial(0, true);
            overclaimed.SetPartial(1, true);
            overclaimed.SetWeight(0, 0.8f);
            overclaimed.SetWeight(1, 0.8f);
            overclaimed.Seek(0.1f);
            Assert.Near(1.0f, overclaimed.PartialWeight, 1e-6f);
            Assert.Near(0.5f, overclaimed.EffectiveWeight(0), 1e-6f);
            float angle = 2.0f * (float)Math.Acos(overclaimed.Pose.Bones[0].Rotation.W);
            Assert.Near(Pi / 4.0f, angle, 1e-4f);
        }

        [Test]
        public void NormalizeRescalesTheOrdinaryWeights()
        {
            AnimationBlend blend = AnimationBlend.Create(Clump(),
                ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f),
                ConstantClip("b", Quaternion.Identity, Vector3.Zero, false, 1.0f));
            blend.SetWeight(0, 0.6f);
            blend.SetWeight(1, 0.2f);
            blend.Normalize();
            Assert.Near(0.75f, blend.GetWeight(0), 1e-6f);
            Assert.Near(0.25f, blend.GetWeight(1), 1e-6f);
            Assert.Near(1.0f, blend.TotalWeight, 1e-6f);
        }

        [Test]
        public void DigestIsDeterministicAndSensitiveToWeights()
        {
            IfpAnimation a = TwoFrameClip("walk", 1.0f, Quaternion.Identity,
                Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f), Vector3.Zero,
                new Vector3(0.0f, 0.0f, 2.0f), true);
            IfpAnimation b = TwoFrameClip("run", 1.5f, Quaternion.Identity,
                Quaternion.FromAxisAngle(Vector3.UnitZ, Pi), Vector3.Zero,
                new Vector3(0.0f, 0.0f, 6.0f), true);

            ulong first = RunBlend(a, b, 0.5f);
            ulong second = RunBlend(a, b, 0.5f);
            ulong other = RunBlend(a, b, 0.4f);
            Assert.Equal(first, second, "The same clips and weights must produce the same digest.");
            Assert.True(first != other, "A different weight must change the digest.");
            Assert.Equal(16, first.ToString("x16").Length);
        }

        [Test]
        public void DurationIsTheLongestClipAndAdvanceMovesEveryClip()
        {
            IfpAnimation a = ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f);
            IfpAnimation b = ConstantClip("b", Quaternion.Identity, Vector3.Zero, false, 2.5f);
            AnimationBlend blend = AnimationBlend.Create(Clump(), a, b);
            Assert.Near(2.5f, blend.Duration, 1e-5f);

            blend.Advance(0.5f);
            Assert.Near(0.5f, blend.Player(0).Time, 1e-5f);
            Assert.Near(0.5f, blend.Player(1).Time, 1e-5f);

            blend.Looping = false;
            Assert.False(blend.Player(0).Looping);
            Assert.False(blend.Player(1).Looping);
        }

        [Test]
        public void RejectsMissingInputs()
        {
            DffClump clump = Clump();
            Assert.Throws<ArgumentNullException>(delegate
            {
                AnimationBlend.Create(null, ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f));
            });
            Assert.Throws<ArgumentNullException>(delegate { AnimationBlend.Create(clump, (IfpAnimation[])null); });
            Assert.Throws<ArgumentException>(delegate { AnimationBlend.Create(clump, new IfpAnimation[0]); });
            Assert.Throws<ArgumentException>(delegate
            {
                AnimationBlend.Create(clump, ConstantClip("a", Quaternion.Identity, Vector3.Zero, false, 1.0f), null);
            });
        }

        private static ulong RunBlend(IfpAnimation a, IfpAnimation b, float weight)
        {
            AnimationBlend blend = AnimationBlend.Create(Clump(), a, b);
            blend.SetWeight(0, 1.0f - weight);
            blend.SetWeight(1, weight);
            for (int i = 0; i < 10; i++)
                blend.Advance(1.0f / 30.0f);
            return blend.PoseHash;
        }

        private static void SameBone(BonePose expected, BonePose actual, string context)
        {
            Assert.Equal(expected.Name, actual.Name, context);
            Assert.Equal(expected.Rotation.X, actual.Rotation.X, context + " rotation.x");
            Assert.Equal(expected.Rotation.Y, actual.Rotation.Y, context + " rotation.y");
            Assert.Equal(expected.Rotation.Z, actual.Rotation.Z, context + " rotation.z");
            Assert.Equal(expected.Rotation.W, actual.Rotation.W, context + " rotation.w");
            Assert.Equal(expected.HasTranslation, actual.HasTranslation, context + " hasTranslation");
            Assert.Equal(expected.Translation.X, actual.Translation.X, context + " translation.x");
            Assert.Equal(expected.Translation.Y, actual.Translation.Y, context + " translation.y");
            Assert.Equal(expected.Translation.Z, actual.Translation.Z, context + " translation.z");
        }

        /// <summary>A two-frame clip: the sampler interpolates between the keys.</summary>
        private static IfpAnimation TwoFrameClip(string name, float duration, Quaternion from,
            Quaternion to, Vector3 translationFrom, Vector3 translationTo, bool hasTranslation)
        {
            IfpKeyFrame first = new IfpKeyFrame();
            first.Rotation = from;
            first.Translation = translationFrom;
            first.DeltaTime = 0.0f;
            IfpKeyFrame last = new IfpKeyFrame();
            last.Rotation = to;
            last.Translation = translationTo;
            last.DeltaTime = duration;
            return Clip(name, duration, hasTranslation, first, last);
        }

        /// <summary>A one-frame clip: the sampler returns the key whatever the time is.</summary>
        private static IfpAnimation ConstantClip(string name, Quaternion rotation, Vector3 translation,
            bool hasTranslation, float duration)
        {
            IfpKeyFrame only = new IfpKeyFrame();
            only.Rotation = rotation;
            only.Translation = translation;
            only.DeltaTime = 0.0f;
            return Clip(name, duration, hasTranslation, only);
        }

        private static IfpAnimation Clip(string name, float duration, bool hasTranslation,
            params IfpKeyFrame[] frames)
        {
            IfpSequence sequence = new IfpSequence();
            sequence.Name = "root";
            sequence.BoneTag = -1;
            sequence.HasTranslation = hasTranslation;
            sequence.Frames = frames;
            sequence.Duration = duration;

            IfpAnimation animation = new IfpAnimation();
            animation.Name = name;
            animation.Sequences = new[] { sequence };
            animation.FrameCount = frames.Length;
            animation.Duration = duration;
            return animation;
        }

        private static DffClump Clump()
        {
            DffFrame frame = new DffFrame();
            frame.Name = "root";
            frame.ParentIndex = -1;
            frame.LocalTransform = Matrix.Identity;
            DffClump clump = new DffClump();
            clump.Frames = new DffFrame[] { frame };
            clump.Atomics = new DffAtomic[0];
            clump.Geometries = new DffGeometry[0];
            return clump;
        }
    }
}