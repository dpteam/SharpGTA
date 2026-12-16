using System;
using System.Collections.Generic;
using SharpGTA.Rendering;

namespace SharpGTA.D3D9
{
    /// <summary>Static non-skinned DFF meshes with original normals, colors and materials.</summary>
    internal sealed class D3D9ModelRenderer : IDisposable
    {
        private readonly D3D9Device device;
        private readonly RenderResourceManager resources;
        private readonly Dictionary<MeshData, D3D9ModelMesh> meshes =
            new Dictionary<MeshData, D3D9ModelMesh>();
        private readonly Dictionary<TextureResourceKey, D3D9Texture> textures =
            new Dictionary<TextureResourceKey, D3D9Texture>();
        private readonly HashSet<TextureResourceKey> missingTextures =
            new HashSet<TextureResourceKey>();
        private bool disposed;

        internal D3D9ModelRenderer(D3D9Device device, RenderResourceManager resources)
        {
            if (device == null) throw new ArgumentNullException("device");
            if (resources == null) throw new ArgumentNullException("resources");
            this.device = device;
            this.resources = resources;
        }

        public int TextureCount
        {
            get
            {
                int count = 0;
                foreach (D3D9Texture texture in textures.Values)
                {
                    if (texture != null)
                        count++;
                }
                return count;
            }
        }
        public int MeshCount { get { return meshes.Count; } }
        public long VertexCount { get; private set; }
        public long IndexCount { get; private set; }
        /// <summary>Vertex-buffer rewrites for CPU-skinned meshes since start-up.</summary>
        public long MeshUpdateCount { get; private set; }
        /// <summary>Vertices written into GPU buffers by those rewrites.</summary>
        public long UpdatedVertexCount { get; private set; }

        internal void Prepare(RenderSceneSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException("snapshot");
            for (int i = 0; i < snapshot.DrawCalls.Count; i++)
            {
                RenderDrawCall call = snapshot.DrawCalls[i];
                MeshData mesh = call.Mesh;
                if (!meshes.ContainsKey(mesh))
                {
                    meshes.Add(mesh, device.CreateModelMesh(ConvertVertices(mesh), mesh.Indices));
                    VertexCount += mesh.Vertices.Length;
                    IndexCount += mesh.Indices.Length;
                }
                if (call.Material != null)
                    GetTexture(call.Geometry, call.Material);
            }
        }

        internal void Render(RenderSceneSnapshot snapshot, D3dMatrix view, D3dMatrix projection)
        {
            Render(snapshot, view, projection, 0xFFA0A0A0);
        }

        internal void Render(RenderSceneSnapshot snapshot, D3dMatrix view, D3dMatrix projection, uint ambient)
        {
            Render(snapshot, view, projection, ambient, null);
        }

        internal void Render(RenderSceneSnapshot snapshot, D3dMatrix view, D3dMatrix projection,
            uint ambient, RenderLineBatch overlay)
        {
            if (disposed)
                throw new ObjectDisposedException("D3D9ModelRenderer");
            if (snapshot == null)
                throw new ArgumentNullException("snapshot");
            Prepare(snapshot);
            device.BeginFrame(0xFF18222E);
            try
            {
                device.SetTransform(D3dConstants.StateView, ref view);
                device.SetTransform(D3dConstants.StateProjection, ref projection);
                device.SetDirectionalLight(new D3dVector(-0.35f, -0.45f, -1.0f), ambient);
                for (int i = 0; i < snapshot.DrawCalls.Count; i++)
                {
                    RenderDrawCall call = snapshot.DrawCalls[i];
                    D3dMatrix world = D3dMatrix.FromGtaMatrix(call.Transform);
                    device.SetTransform(D3dConstants.StateWorld, ref world);
                    MaterialData material = call.Material;
                    uint color = material == null ? 0xFFFFFFFFu : ToD3dColor(material.ColorRgba);
                    D3D9Texture texture = material == null ? null : GetTexture(call.Geometry, material);
                    device.DrawModelMesh(texture, color, meshes[call.Mesh]);
                }
                if (overlay != null)
                    device.DrawLines(overlay);
                device.EndFrame();
            }
            finally
            {
                if (device.SceneOpen)
                {
                    try { device.EndFrame(); }
                    catch { /* Preserve the original rendering failure. */ }
                }
            }
        }

        /// <summary>
        /// Rewrites the vertices of one already-created mesh. Returns false when the mesh has not
        /// been prepared yet, so a caller can never silently draw an undeformed buffer. The
        /// per-mesh arrays are private clones, so a rewrite here never touches another placement
        /// of the same model.
        /// </summary>
        internal bool TryUpdateMesh(MeshData mesh, RenderVertex[] vertices)
        {
            if (disposed)
                throw new ObjectDisposedException("D3D9ModelRenderer");
            if (mesh == null)
                throw new ArgumentNullException("mesh");
            if (vertices == null)
                throw new ArgumentNullException("vertices");
            D3D9ModelMesh gpuMesh;
            if (!meshes.TryGetValue(mesh, out gpuMesh))
                return false;
            if (vertices.Length != gpuMesh.VertexCount)
            {
                throw new ArgumentException("Updated vertices must match the prepared mesh (" +
                    vertices.Length + " != " + gpuMesh.VertexCount + ").", "vertices");
            }
            device.UpdateModelMeshVertices(gpuMesh, ConvertVertices(vertices));
            MeshUpdateCount++;
            UpdatedVertexCount += vertices.Length;
            return true;
        }

        /// <summary>Drops one private mesh, for meshes the streaming pool does not own.</summary>
        internal bool ReleaseMesh(MeshData mesh)
        {
            if (mesh == null)
                throw new ArgumentNullException("mesh");
            D3D9ModelMesh gpuMesh;
            if (!meshes.TryGetValue(mesh, out gpuMesh))
                return false;
            meshes.Remove(mesh);
            VertexCount -= mesh.Vertices.Length;
            IndexCount -= mesh.Indices.Length;
            gpuMesh.Dispose();
            return true;
        }

        internal void ReleaseGeometry(GeometryRenderData[] atomics)
        {
            if (atomics == null)
                throw new ArgumentNullException("atomics");
            for (int i = 0; i < atomics.Length; i++)
            {
                MeshData[] geometryMeshes = atomics[i].Meshes;
                for (int j = 0; j < geometryMeshes.Length; j++)
                {
                    MeshData mesh = geometryMeshes[j];
                    D3D9ModelMesh gpuMesh;
                    if (!meshes.TryGetValue(mesh, out gpuMesh))
                        continue;
                    meshes.Remove(mesh);
                    VertexCount -= mesh.Vertices.Length;
                    IndexCount -= mesh.Indices.Length;
                    gpuMesh.Dispose();
                }
            }
        }

        internal void ReleaseTextureDictionary(string dictionaryName)
        {
            if (dictionaryName == null)
                throw new ArgumentNullException("dictionaryName");
            List<TextureResourceKey> keys = new List<TextureResourceKey>();
            foreach (KeyValuePair<TextureResourceKey, D3D9Texture> pair in textures)
            {
                if (string.Equals(pair.Key.Dictionary, dictionaryName,
                    StringComparison.OrdinalIgnoreCase))
                    keys.Add(pair.Key);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                D3D9Texture texture = textures[keys[i]];
                textures.Remove(keys[i]);
                missingTextures.Remove(keys[i]);
                texture.Dispose();
            }
            List<TextureResourceKey> missing = new List<TextureResourceKey>();
            foreach (TextureResourceKey key in missingTextures)
            {
                if (string.Equals(key.Dictionary, dictionaryName, StringComparison.OrdinalIgnoreCase))
                    missing.Add(key);
            }
            for (int i = 0; i < missing.Count; i++)
                missingTextures.Remove(missing[i]);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            foreach (D3D9Texture texture in textures.Values)
            {
                if (texture != null)
                    texture.Dispose();
            }
            textures.Clear();
            missingTextures.Clear();
            foreach (D3D9ModelMesh mesh in meshes.Values)
                mesh.Dispose();
            meshes.Clear();
            VertexCount = 0;
            IndexCount = 0;
        }

        private D3D9Texture GetTexture(GeometryRenderData geometry, MaterialData material)
        {
            if (material.TextureName == null)
                return null;
            TextureResourceKey key = new TextureResourceKey(
                geometry.TextureDictionary, material.TextureName);
            D3D9Texture texture;
            if (textures.TryGetValue(key, out texture))
                return texture;
            if (missingTextures.Contains(key))
                return null;
            TextureData data = string.IsNullOrEmpty(geometry.TextureDictionary)
                ? resources.GetTexture(material.TextureName)
                : resources.GetTexture(geometry.TextureDictionary, material.TextureName);
            if (data == null)
            {
                missingTextures.Add(key);
                return null;
            }
            texture = device.CreateTextureRgba(data.Width, data.Height, data.Rgba);
            textures.Add(key, texture);
            return texture;
        }

        internal static D3dModelVertex[] ConvertVertices(MeshData mesh)
        {
            if (mesh == null)
                throw new ArgumentNullException("mesh");
            return ConvertVertices(mesh.Vertices);
        }

        internal static D3dModelVertex[] ConvertVertices(RenderVertex[] vertices)
        {
            if (vertices == null)
                throw new ArgumentNullException("vertices");
            D3dModelVertex[] result = new D3dModelVertex[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                RenderVertex source = vertices[i];
                result[i].X = source.Position.X;
                result[i].Y = source.Position.Y;
                result[i].Z = source.Position.Z;
                result[i].NormalX = source.Normal.X;
                result[i].NormalY = source.Normal.Y;
                result[i].NormalZ = source.Normal.Z;
                result[i].Color = ToD3dColor(source.ColorRgba);
                result[i].U = source.Uv.X;
                result[i].V = source.Uv.Y;
            }
            return result;
        }

        internal static uint ToD3dColor(uint rgba)
        {
            return (rgba & 0xFF000000u) |
                ((rgba & 0x000000FFu) << 16) |
                (rgba & 0x0000FF00u) |
                ((rgba & 0x00FF0000u) >> 16);
        }
    }
}
