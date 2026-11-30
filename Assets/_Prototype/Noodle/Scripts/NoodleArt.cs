using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Prototype.Noodle
{
    /// <summary>Colours, runtime materials and procedural meshes for the noodle prototype.</summary>
    public static class NoodleArt
    {
        // palette ----------------------------------------------------------------
        public static readonly Color Paper = new Color(0.95f, 0.92f, 0.86f);
        public static readonly Color SteamCol = new Color(0.93f, 0.92f, 0.89f);
        public static readonly Color[] NoodleTints =
        {
            new Color(0.95f, 0.88f, 0.72f),
            new Color(0.93f, 0.85f, 0.68f),
            new Color(0.97f, 0.91f, 0.77f),
            new Color(0.91f, 0.82f, 0.64f),
            new Color(0.96f, 0.89f, 0.74f),
            new Color(0.89f, 0.80f, 0.62f),
        };
        public static readonly Color BugBody = new Color(0.16f, 0.15f, 0.17f);
        public static readonly Color BugShell = new Color(0.30f, 0.33f, 0.40f);

        static Shader litShader, unlitShader;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Shader Lit
        {
            get
            {
                if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
                if (litShader == null) litShader = Shader.Find("Standard");
                return litShader;
            }
        }

        static Shader Unlit
        {
            get
            {
                if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
                return unlitShader;
            }
        }

        /// <summary>Opaque lit material (URP Lit), cached by key.</summary>
        public static Material Opaque(string key, Color c, float smooth = 0.15f, float metal = 0f)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Lit) { name = "N_" + key };
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        /// <summary>Lit material with emission (flames, glows).</summary>
        public static Material Emissive(string key, Color c, Color emission)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = Opaque(key, c, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        /// <summary>Alpha-blended URP Lit (bubbles, water sheen).</summary>
        public static Material Transparent(string key, Color c, float smooth = 0.95f)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Lit) { name = "N_" + key };
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            cache[key] = m;
            return m;
        }

        /// <summary>Soft round particle material (unlit, alpha blended, uses vertex colour).</summary>
        public static Material SoftParticle(string key)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Unlit) { name = "N_" + key };
            m.mainTexture = SoftDot(64);
            m.renderQueue = (int)RenderQueue.Transparent + 10;
            cache[key] = m;
            return m;
        }

        static Texture2D softDot;
        public static Texture2D SoftDot(int size)
        {
            if (softDot != null) return softDot;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
            var px = new Color32[size * size];
            float h = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            softDot.SetPixels32(px);
            softDot.Apply();
            return softDot;
        }

        // meshes -----------------------------------------------------------------
        static Mesh baseCube;

        /// <summary>Unit cube spanning x,z in [-0.5,0.5] and y in [0,1] (pivot at the base).</summary>
        public static Mesh BaseCube
        {
            get
            {
                if (baseCube != null) return baseCube;
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var f in n)
                {
                    // two axes spanning the face, chosen so (u x v) == f  -> counter-clockwise seen from outside
                    Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 v = Vector3.Cross(f, u);
                    Vector3 c = f * 0.5f + new Vector3(0f, 0.5f, 0f);
                    int i = verts.Count;
                    verts.Add(c - u * 0.5f - v * 0.5f);
                    verts.Add(c - u * 0.5f + v * 0.5f);
                    verts.Add(c + u * 0.5f + v * 0.5f);
                    verts.Add(c + u * 0.5f - v * 0.5f);
                    for (int k = 0; k < 4; k++) norms.Add(f);
                    uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                    // Unity front face: Cross(b - a, c - a) points out along f
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                }
                baseCube = new Mesh { name = "NoodleBaseCube" };
                baseCube.SetVertices(verts);
                baseCube.SetNormals(norms);
                baseCube.SetUVs(0, uvs);
                baseCube.SetTriangles(tris, 0);
                baseCube.RecalculateBounds();
                baseCube.RecalculateTangents();
                return baseCube;
            }
        }

        /// <summary>Open tube (pot wall) with inner + outer faces and a flat rim.</summary>
        public static Mesh Tube(float innerR, float outerR, float y0, float y1, int seg)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(na); norms.Add(nb); norms.Add(nb); norms.Add(na);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            for (int s = 0; s < seg; s++)
            {
                float a0 = s * Mathf.PI * 2f / seg, a1 = (s + 1) * Mathf.PI * 2f / seg;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                // outer (faces out)
                Quad(d0 * outerR + Vector3.up * y0, d0 * outerR + Vector3.up * y1, d1 * outerR + Vector3.up * y1, d1 * outerR + Vector3.up * y0, d0, d1);
                // inner (faces in)
                Quad(d1 * innerR + Vector3.up * y0, d1 * innerR + Vector3.up * y1, d0 * innerR + Vector3.up * y1, d0 * innerR + Vector3.up * y0, -d1, -d0);
                // rim
                Quad(d0 * innerR + Vector3.up * y1, d1 * innerR + Vector3.up * y1, d1 * outerR + Vector3.up * y1, d0 * outerR + Vector3.up * y1, Vector3.up, Vector3.up);
            }

            var m = new Mesh { name = "Tube" };
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // object helpers -----------------------------------------------------------
        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col); // immediate: the bug must never collide with its own parts
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
