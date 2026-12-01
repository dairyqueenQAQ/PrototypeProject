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
        public static readonly Color SteamDim = new Color(0.6f, 0.61f, 0.62f);
        public static readonly Color[] NoodleTints =
        {
            new Color(0.95f, 0.88f, 0.72f),
            new Color(0.93f, 0.85f, 0.68f),
            new Color(0.97f, 0.91f, 0.77f),
            new Color(0.91f, 0.82f, 0.64f),
            new Color(0.96f, 0.89f, 0.74f),
            new Color(0.89f, 0.80f, 0.62f),
        };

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

        static Sprite bubbleSprite, filmSprite, glintSprite;
        static Material bubbleMat, filmMat;

        static Sprite MakeSprite(string name, int w, int h, System.Func<float, float, Color> shade)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = shade((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f);
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h, 0, SpriteMeshType.FullRect);
        }

        static SpriteRenderer AddSprite(GameObject go, Sprite sprite, bool overEverything)
        {
            if (bubbleMat == null) bubbleMat = new Material(Unlit) { name = "N_BubbleSprite", renderQueue = (int)RenderQueue.Transparent + 20 };
            if (filmMat == null) filmMat = new Material(Unlit) { name = "N_BubbleFilm", renderQueue = (int)RenderQueue.Transparent + 40 };
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = overEverything ? filmMat : bubbleMat;
            return sr;
        }

        static float Spot(float u, float v, float cu, float cv, float ru, float rv)
            => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1.4f - 1.4f * new Vector2((u - cu) / ru, (v - cv) / rv).magnitude));

        /// <summary>A white, pearly bubble billboard of diameter 1 (a sprite, so the fog doesn't swallow it).</summary>
        public static SpriteRenderer BubbleSprite(GameObject go)
        {
            if (bubbleSprite == null)
                bubbleSprite = MakeSprite("BubbleTex", 256, 256, (u, v) =>
                {
                    float d = Mathf.Sqrt(u * u + v * v);
                    float edge = Mathf.Clamp01((0.985f - d) / 0.02f);
                    float rim = Mathf.Pow(Mathf.Clamp01(d), 6f);
                    // white all through; a hint of grey just inside the edge and underneath keeps it round against white steam
                    float shadeAmt = 0.1f * Mathf.Pow(Mathf.Clamp01(d), 20f) + 0.07f * Mathf.Clamp01(-v * 0.8f + u * 0.4f) * d;
                    float g = 1f - shadeAmt;
                    float shine = Mathf.Max(Spot(u, v, -0.38f, 0.46f, 0.26f, 0.16f), 0.7f * Spot(u, v, 0.46f, -0.48f, 0.11f, 0.11f));
                    Color c = Color.Lerp(new Color(g, g, g * 1.005f), Color.white, shine);
                    c.a = Mathf.Max((0.34f + 0.66f * rim) * edge, shine * 0.95f * edge);
                    return c;
                });
            return AddSprite(go, bubbleSprite, false);
        }

        /// <summary>
        /// The view from inside a bubble: a white skin over the whole frame, clear in the middle and milky towards the
        /// edges and corners, curving away. Height 1, 16:9.
        /// </summary>
        public static SpriteRenderer FilmSprite(GameObject go)
        {
            if (filmSprite == null)
                filmSprite = MakeSprite("FilmTex", 640, 360, (u, v) =>
                {
                    // a rounded frame: somewhere between an ellipse and the screen rectangle
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 2.6f) + Mathf.Pow(Mathf.Abs(v), 2.6f), 1f / 2.6f);
                    float a = 0.05f + 0.16f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, d))
                                    + 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, d));
                    // the bright line where the skin turns edge-on, and the thicker white beyond it
                    float line = Mathf.Exp(-Mathf.Pow((d - 0.9f) / 0.022f, 2f));
                    a = Mathf.Clamp01(a + 0.3f * line + 0.2f * Mathf.InverseLerp(0.92f, 1.15f, d));
                    float g = 1f - 0.07f * Mathf.InverseLerp(0.94f, 1.3f, d) - 0.05f * Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.05f, 2f));
                    return new Color(g, g, g, a);
                });
            return AddSprite(go, filmSprite, true);
        }

        /// <summary>Soft white reflections that slide over the inside of the bubble. Height 1, 16:9.</summary>
        public static SpriteRenderer GlintSprite(GameObject go)
        {
            if (glintSprite == null)
                glintSprite = MakeSprite("GlintTex", 640, 360, (u, v) =>
                {
                    float d = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
                    // two curved window reflections, upper left and lower right
                    float arc = Mathf.Exp(-Mathf.Pow((d - 0.74f) / 0.06f, 2f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1.3f - Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 138f)) / 24f));
                    float arc2 = Mathf.Exp(-Mathf.Pow((d - 0.8f) / 0.03f, 2f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1.2f - Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, -38f)) / 17f));
                    float a = Mathf.Max(0.62f * arc, 0.5f * arc2);
                    a = Mathf.Max(a, 0.5f * Spot(u, v, -0.66f, 0.27f, 0.035f, 0.06f));
                    return new Color(1f, 1f, 1f, a);
                });
            return AddSprite(go, glintSprite, true);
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
                if (col != null) Object.DestroyImmediate(col);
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
