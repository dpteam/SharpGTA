using System;
using SharpGTA.Assets;
using SharpGTA.Games.VC;
using SharpGTA.IO;
using SharpGTA.Mathematics;
using SharpGTA.Rendering;

namespace SharpGTA.Tests
{
    public sealed class SkinDeformerTests
    {
        private const float Pi = 3.14159265358979323846f;

        [Test]
        public void BindPoseReproducesStoredVerticesForBothSkinFormats()
        {
            // A two-bone skeleton and one geometry; the bind pose must deform back onto the vertices
            // whether the file stores the bind matrices (old) or their inverses (34003+).
            Vector3[] vertices = { new Vector3(0.0f, 0.0f, 0.5f), new Vector3(0.5f, 0.0f, 1.0f) };
            AssertBindPoseMatches(vertices, false);
            AssertBindPoseMatches(vertices, true);
        }

        [Test]
        public void DeformationUsesBindMatricesAroundTheRightPivot()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(false, out skin);
            SkinBinding binding = SkinBinding.Bind(clump, skin);
            Quaternion rotation = Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f);

            Matrix[] posed = SkinDeformer.ResolveRestWorld(clump);
            Matrix rotated = rotation.ToMatrix();
            posed[1] = new Matrix(rotated.Right, rotated.Forward, rotated.Up, posed[1].Position);
            Vector3[] positions = SkinDeformer.DeformPositions(geometry, skin,
                binding.ComputeBoneMatrices(posed));

            // Vertex 0 hangs off the root bone, so it stays put.
            Assert.Near(0.0f, positions[0].X, 1e-4f);
            Assert.Near(0.5f, positions[0].Z, 1e-4f);
            // Vertex 1 is bound to the child bone and rotates about that bone's origin (0,0,1).
            Vector3 local = new Vector3(0.5f, 0.0f, 1.0f - 1.0f);
            Vector3 expected = rotation.ToMatrix().TransformPoint(local);
            Assert.Near(expected.X, positions[1].X, 1e-4f);
            Assert.Near(expected.Y, positions[1].Y, 1e-4f);
            Assert.Near(1.0f + expected.Z, positions[1].Z, 1e-4f);
        }

        [Test]
        public void NormalsRotateWithoutBeingTranslated()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(false, out skin);
            geometry.MorphTargets[0].Normals = new[]
            {
                new Vector3(0.0f, 0.0f, 1.0f), new Vector3(0.0f, 0.0f, 1.0f)
            };
            SkinBinding binding = SkinBinding.Bind(clump, skin);
            Quaternion rotation = Quaternion.FromAxisAngle(Vector3.UnitY, Pi / 2.0f);
            Matrix[] posed = SkinDeformer.ResolveRestWorld(clump);
            Matrix rotated = rotation.ToMatrix();
            posed[1] = new Matrix(rotated.Right, rotated.Forward, rotated.Up, posed[1].Position);

            Vector3[] normals = SkinDeformer.DeformNormals(geometry, skin,
                binding.ComputeBoneMatrices(posed));
            Assert.Near(1.0f, normals[0].Z, 1e-4f);
            Assert.Near(1.0f, Math.Abs(normals[1].X), 1e-4f);
            Assert.Near(0.0f, normals[1].Z, 1e-4f);
        }

        [Test]
        public void DeformsRenderVerticesWithoutTouchingColoursOrUvs()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(false, out skin);
            geometry.MorphTargets[0].Normals = new[]
            {
                new Vector3(0.0f, 0.0f, 1.0f), new Vector3(0.0f, 0.0f, 1.0f)
            };
            DffColor[] colours = new[]
            {
                new DffColor(10, 20, 30, 255), new DffColor(40, 50, 60, 255)
            };
            geometry.PrelitColors = colours;
            geometry.TexCoords = new[] { new[] { new Vector2(0.0f, 0.0f), new Vector2(1.0f, 1.0f) } };

            GeometryRenderData render = DffRenderConverter.ConvertSingleGeometry(geometry, "ped");
            Assert.Equal(2, render.Vertices.Length);
            SkinBinding binding = SkinBinding.Bind(clump, skin);
            Matrix[] bones = binding.ComputeBoneMatrices(SkinDeformer.ResolveRestWorld(clump));
            RenderVertex[] deformed = SkinDeformer.DeformRenderVertices(render.Vertices, geometry, skin, bones);

            for (int i = 0; i < render.Vertices.Length; i++)
            {
                // The bind pose reproduces the geometry, and colour/UV survive the copy.
                Assert.Near(render.Vertices[i].Position.X, deformed[i].Position.X, 1e-4f);
                Assert.Near(render.Vertices[i].Position.Z, deformed[i].Position.Z, 1e-4f);
                Assert.Equal(render.Vertices[i].ColorRgba, deformed[i].ColorRgba);
                Assert.Near(render.Vertices[i].Uv.X, deformed[i].Uv.X, 1e-6f);
                Assert.Near(render.Vertices[i].Uv.Y, deformed[i].Uv.Y, 1e-6f);
                Assert.Near(1.0f, deformed[i].Normal.Z, 1e-4f);
            }
        }

        [Test]
        public void RejectsRenderVertexCountsThatDifferFromTheGeometry()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(false, out skin);
            Matrix[] bones = SkinBinding.Bind(clump, skin)
                .ComputeBoneMatrices(SkinDeformer.ResolveRestWorld(clump));
            RenderVertex[] shortList = new RenderVertex[1];
            Assert.Throws<AssetFormatException>(delegate
            {
                SkinDeformer.DeformRenderVertices(shortList, geometry, skin, bones);
            });
        }

        [Test]
        public void RejectsSkinsThatDoNotCoverTheVertices()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(false, out skin);
            Matrix[] bones = SkinBinding.Bind(clump, skin)
                .ComputeBoneMatrices(SkinDeformer.ResolveRestWorld(clump));
            // Two vertices need eight indices; four are not enough.
            skin.BoneIndices = new byte[4];
            Assert.Throws<AssetFormatException>(delegate
            {
                SkinDeformer.DeformPositions(geometry, skin, bones);
            });
            skin.BoneIndices = new byte[8];
            skin.BoneWeights = new float[4];
            Assert.Throws<AssetFormatException>(delegate
            {
                SkinDeformer.DeformPositions(geometry, skin, bones);
            });
        }

        [Test]
        public void RejectsBindMatricesThatDoNotMatchTheSkeleton()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin = GetValidSkin();
            skin.InverseMatrices[0] = 1.0f;
            // Push the first bone far away so no frame can match it.
            skin.InverseMatrices[12] = 40.0f;
            Assert.Throws<AssetFormatException>(delegate { SkinBinding.Bind(clump, skin); });
        }

        [Test]
        public void LegacyAtomicSkinsUseTheirOwnBoneIndexTable()
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin = GetValidSkin();
            skin.IsLegacyAtomic = true;
            skin.LegacyBones = new[]
            {
                LegacyBone(1), LegacyBone(0)
            };
            SkinBinding binding = SkinBinding.Bind(clump, skin);
            Assert.Equal(1, binding.BoneFrames[0]);
            Assert.Equal(0, binding.BoneFrames[1]);
        }

        [Test]
        public void OldFormatSkinResolvesBonesThroughTheDffNodeIds()
        {
            // The real VC old-format peds hang an extra root frame above the HAnim holder, and that
            // holder's own matrix is a permutation rotation. The bind matrices live in the space of
            // the atomic frame (the spare root), so the HAnim hierarchy frame must not be divided
            // out - and bone 0 is the HAnim holder itself, which the duplicated frame name `Root`
            // cannot express: only the node id can.
            DffClump clump = VcPedClump();
            DffSkin skin;
            DffGeometry geometry = VcPedGeometry(false, out skin);
            Matrix[] rest = SkinDeformer.ResolveRestWorld(clump);
            HAnimOldBindPose(skin, rest[1], rest[2]);
            geometry.Skin = skin;
            clump.Atomics = new[] { SkinnedAtomic(0, geometry) };

            SkinBinding binding = SkinBinding.Bind(clump, skin, VCPedBoneTable.Instance);
            Assert.Equal(1, binding.BoneFrames[0]);
            Assert.Equal(2, binding.BoneFrames[1]);
            Assert.Equal(0, binding.ReferenceFrame);
            Assert.True(object.ReferenceEquals(VCPedBoneTable.Instance, binding.Bones));

            // The bind pose reproduces the stored vertices exactly, because the stored matrices are
            // the inverses of those frames in the reference space.
            Vector3[] deformed = SkinDeformer.DeformPositions(geometry, skin,
                binding.ComputeBoneMatrices(rest));
            Assert.Near(0.0f, deformed[0].X, 1e-4f);
            Assert.Near(0.5f, deformed[0].Z, 1e-4f);
            Assert.Near(0.5f, deformed[1].X, 1e-4f);
            Assert.Near(1.0f, deformed[1].Z, 1e-4f);
        }

        [Test]
        public void BoneTableResolvesBonesEvenWhenTheBindMatricesMissTheFrames()
        {
            // Node ids are authoritative once a table is supplied: a skin whose stored matrices do
            // not sit on the rest frames still binds, and the table-less overload keeps refusing it
            // instead of guessing.
            DffClump clump = VcPedClump();
            DffSkin skin;
            DffGeometry geometry = VcPedGeometry(false, out skin);
            Matrix[] rest = SkinDeformer.ResolveRestWorld(clump);
            HAnimOldBindPose(skin, Offset(rest[1], 0.4f), Offset(rest[2], 0.4f));
            geometry.Skin = skin;
            clump.Atomics = new[] { SkinnedAtomic(0, geometry) };

            Assert.Throws<AssetFormatException>(delegate { SkinBinding.Bind(clump, skin); });
            SkinBinding binding = SkinBinding.Bind(clump, skin, VCPedBoneTable.Instance);
            Assert.Equal(1, binding.BoneFrames[0]);
            Assert.Equal(2, binding.BoneFrames[1]);
        }

        [Test]
        public void BoneTableResolvesAFrameThatOnlyCarriesAName()
        {
            // A frame without its own HAnim plugin has no node id, so the game's bone table name is
            // the fallback. The bind matrices deliberately do not match, which proves the name was
            // used and not a lucky matrix match.
            DffFrame root = Frame("Root", -1, new Matrix(new Vector3(0.0f, 0.0f, 1.0f),
                new Vector3(1.0f, 0.0f, 0.0f), new Vector3(0.0f, 1.0f, 0.0f), Vector3.Zero),
                Hanim(0, 0, 5));
            DffFrame head = Frame("Head", 0, Matrix.CreateTranslation(0.0f, 0.0f, 1.0f), null);
            DffClump clump = Clump(new[] { root, head });
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(true, out skin);
            geometry.MorphTargets[0].Vertices = new[]
            {
                new Vector3(0.0f, 0.0f, 0.5f), new Vector3(0.5f, 0.0f, 1.0f)
            };
            Matrix[] rest = SkinDeformer.ResolveRestWorld(clump);
            HAnimOldBindPose(skin, Offset(rest[0], 0.3f), Offset(rest[1], 0.3f));
            geometry.Skin = skin;
            clump.Atomics = new[] { SkinnedAtomic(0, geometry) };

            SkinBinding binding = SkinBinding.Bind(clump, skin, VCPedBoneTable.Instance);
            Assert.Equal(0, binding.BoneFrames[0]);
            // Id 5 is `Head` in the VC table, and frame 1 is the only frame named like that.
            Assert.Equal(1, binding.BoneFrames[1]);
        }

        [Test]
        public void UnknownBoneNameIsAnHonestError()
        {
            // Node id 5 is `Head` in VC, but the clump's frame is called `Tail` and carries no id,
            // so neither the id nor the name reaches it: the binding must say so instead of
            // silently skinning with the wrong bone.
            DffFrame root = Frame("Root", -1, Matrix.Identity, Hanim(0, 0, 5));
            DffFrame tail = Frame("Tail", 0, Matrix.CreateTranslation(0.0f, 0.0f, 1.0f), null);
            DffClump clump = Clump(new[] { root, tail });
            DffSkin skin = GetValidSkin();
            skin.IsOldFormat = true;
            skin.InverseMatrices = new float[32];
            Identity(skin.InverseMatrices, 0);
            Store(SkinDeformer.InvertAffine(Matrix.CreateTranslation(0.0f, 0.0f, 1.0f)),
                skin.InverseMatrices, 16);
            clump.Atomics = new[] { SkinnedAtomic(0, null) };

            AssetFormatException error = Assert.Throws<AssetFormatException>(delegate
            {
                SkinBinding.Bind(clump, skin, VCPedBoneTable.Instance);
            });
            Assert.True(error.Message.Contains("Head"), error.Message);
        }

        private static void AssertBindPoseMatches(Vector3[] vertices, bool oldFormat)
        {
            DffClump clump = TwoBoneClump();
            DffSkin skin;
            DffGeometry geometry = TwoBoneGeometry(oldFormat, out skin);
            geometry.MorphTargets[0].Vertices = vertices;
            SkinBinding binding = SkinBinding.Bind(clump, skin);
            Vector3[] deformed = SkinDeformer.DeformPositions(geometry, skin,
                binding.ComputeBoneMatrices(SkinDeformer.ResolveRestWorld(clump)));
            for (int i = 0; i < vertices.Length; i++)
            {
                Assert.Near(vertices[i].X, deformed[i].X, 1e-4f);
                Assert.Near(vertices[i].Y, deformed[i].Y, 1e-4f);
                Assert.Near(vertices[i].Z, deformed[i].Z, 1e-4f);
            }
        }

        private static DffClump TwoBoneClump()
        {
            DffFrame root = new DffFrame();
            root.Name = "Root";
            root.ParentIndex = -1;
            root.LocalTransform = Matrix.Identity;
            DffFrame child = new DffFrame();
            child.Name = "Child";
            child.ParentIndex = 0;
            child.LocalTransform = Matrix.CreateTranslation(0.0f, 0.0f, 1.0f);
            DffClump clump = new DffClump();
            clump.Frames = new DffFrame[] { root, child };
            clump.Atomics = new DffAtomic[0];
            clump.Geometries = new DffGeometry[0];
            return clump;
        }

        /// <summary>
        /// VC old-format ped skeleton in miniature: a clump root frame with no HAnim plugin (the
        /// atomic frame), then the HAnim holder whose own matrix is a permutation rotation, then one
        /// node frame. The HAnim holder is node 0 (`Root`), the child is node 5 (`Head`), and both
        /// frames of the real files that carry these ids sit one level lower than the holder.
        /// </summary>
        private static DffClump VcPedClump()
        {
            DffFrame atomicRoot = Frame("", -1, Matrix.Identity, null);
            DffFrame hierarchy = Frame("Root", 0, new Matrix(
                new Vector3(0.0f, 0.0f, 1.0f), new Vector3(1.0f, 0.0f, 0.0f),
                new Vector3(0.0f, 1.0f, 0.0f), Vector3.Zero), Hanim(0, 0, 5));
            DffFrame head = Frame("Head", 1, Matrix.CreateTranslation(0.0f, 0.0f, 1.0f),
                Hanim(5));
            return Clump(new[] { atomicRoot, hierarchy, head });
        }

        /// <summary>Vertex 0 hangs off node 0, vertex 1 off the `Head` node.</summary>
        private static DffGeometry VcPedGeometry(bool oldFormat, out DffSkin skin)
        {
            DffMorphTarget target = new DffMorphTarget();
            target.Vertices = new[] { new Vector3(0.0f, 0.0f, 0.5f), new Vector3(0.5f, 0.0f, 1.0f) };
            DffGeometry geometry = new DffGeometry();
            geometry.MorphTargets = new DffMorphTarget[] { target };
            geometry.Meshes = new DffMesh[0];
            geometry.Materials = new DffMaterial[0];
            geometry.TexCoords = new Vector2[0][];
            skin = GetValidSkin();
            skin.IsOldFormat = oldFormat;
            geometry.Skin = skin;
            return geometry;
        }

        /// <summary>Old skins store the inverse of the bind pose both bones report.</summary>
        private static void HAnimOldBindPose(DffSkin skin, Matrix first, Matrix second)
        {
            skin.IsOldFormat = true;
            skin.InverseMatrices = new float[32];
            Store(SkinDeformer.InvertAffine(first), skin.InverseMatrices, 0);
            Store(SkinDeformer.InvertAffine(second), skin.InverseMatrices, 16);
        }

        private static DffClump Clump(DffFrame[] frames)
        {
            DffClump clump = new DffClump();
            clump.Frames = frames;
            clump.Atomics = new DffAtomic[0];
            clump.Geometries = new DffGeometry[0];
            return clump;
        }

        private static DffFrame Frame(string name, int parent, Matrix local, DffHAnim hanim)
        {
            DffFrame frame = new DffFrame();
            frame.Name = name;
            frame.ParentIndex = parent;
            frame.LocalTransform = local;
            frame.HAnim = hanim;
            return frame;
        }

        /// <summary>HAnim plugin carrying the node id of the frame and, when given, the node list.</summary>
        private static DffHAnim Hanim(int id, params int[] nodeIds)
        {
            DffHAnim hanim = new DffHAnim();
            hanim.Id = id;
            DffHAnimNode[] nodes = new DffHAnimNode[nodeIds.Length];
            for (int i = 0; i < nodeIds.Length; i++)
            {
                nodes[i] = new DffHAnimNode();
                nodes[i].Id = nodeIds[i];
            }
            hanim.Nodes = nodes;
            return hanim;
        }

        private static DffAtomic SkinnedAtomic(int frame, DffGeometry geometry)
        {
            DffAtomic atomic = new DffAtomic();
            atomic.FrameIndex = frame;
            atomic.Geometry = geometry;
            return atomic;
        }

        private static Matrix Offset(Matrix matrix, float x)
        {
            return new Matrix(matrix.Right, matrix.Forward, matrix.Up,
                new Vector3(matrix.Position.X + x, matrix.Position.Y, matrix.Position.Z));
        }

        /// <summary>Vertex 0 is bound to the root bone, vertex 1 to the child at (0,0,1).</summary>
        private static DffGeometry TwoBoneGeometry(bool oldFormat, out DffSkin skin)
        {
            DffMorphTarget target = new DffMorphTarget();
            target.Vertices = new[] { new Vector3(0.0f, 0.0f, 0.5f), new Vector3(0.5f, 0.0f, 1.0f) };
            DffGeometry geometry = new DffGeometry();
            geometry.MorphTargets = new DffMorphTarget[] { target };
            geometry.Meshes = new DffMesh[0];
            geometry.Materials = new DffMaterial[0];
            geometry.TexCoords = new Vector2[0][];

            skin = GetValidSkin();
            skin.IsOldFormat = oldFormat;
            if (oldFormat)
            {
                // Both layouts store the inverse bind matrix; only the legacy Atomic Skin plugin
                // stores the bind matrix itself. The child bone sits at (0,0,1).
                skin.InverseMatrices = new float[32];
                Identity(skin.InverseMatrices, 0);
                Matrix child = SkinDeformer.InvertAffine(
                    Matrix.CreateTranslation(0.0f, 0.0f, 1.0f));
                Store(child, skin.InverseMatrices, 16);
            }
            geometry.Skin = skin;
            return geometry;
        }

        /// <summary>New format: the stored matrices are already inverted.</summary>
        private static DffSkin GetValidSkin()
        {
            DffSkin skin = new DffSkin();
            skin.NumBones = 2;
            skin.NumUsedBones = 2;
            skin.NumWeights = 1;
            skin.InverseMatrices = new float[32];
            Identity(skin.InverseMatrices, 0);
            Matrix inverse = SkinDeformer.InvertAffine(Matrix.CreateTranslation(0.0f, 0.0f, 1.0f));
            Store(inverse, skin.InverseMatrices, 16);
            skin.BoneIndices = new byte[] { 0, 0, 0, 0, 1, 0, 0, 0 };
            skin.BoneWeights = new float[] { 1.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f };
            return skin;
        }

        private static DffSkinBone LegacyBone(int index)
        {
            DffSkinBone bone = new DffSkinBone();
            bone.Index = index;
            bone.Id = index;
            return bone;
        }

        private static void Identity(float[] target, int offset)
        {
            for (int i = 0; i < 16; i++)
                target[offset + i] = 0.0f;
            target[offset + 0] = 1.0f;
            target[offset + 5] = 1.0f;
            target[offset + 10] = 1.0f;
            target[offset + 15] = 1.0f;
        }

        private static void Store(Matrix matrix, float[] target, int offset)
        {
            target[offset + 0] = matrix.Right.X;
            target[offset + 1] = matrix.Right.Y;
            target[offset + 2] = matrix.Right.Z;
            target[offset + 3] = 0.0f;
            target[offset + 4] = matrix.Forward.X;
            target[offset + 5] = matrix.Forward.Y;
            target[offset + 6] = matrix.Forward.Z;
            target[offset + 7] = 0.0f;
            target[offset + 8] = matrix.Up.X;
            target[offset + 9] = matrix.Up.Y;
            target[offset + 10] = matrix.Up.Z;
            target[offset + 11] = 0.0f;
            target[offset + 12] = matrix.Position.X;
            target[offset + 13] = matrix.Position.Y;
            target[offset + 14] = matrix.Position.Z;
            target[offset + 15] = 1.0f;
        }
    }
}