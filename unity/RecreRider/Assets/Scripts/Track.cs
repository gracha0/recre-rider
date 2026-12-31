using System.Collections.Generic;
using UnityEngine;

namespace RecreRider
{
    [System.Serializable]
    public class LevelDef
    {
        public string name, desc; public int length, gates; public float curve, hills, density, sunElevation, sunYaw; public bool night, chase; public int seed;
        public static readonly LevelDef[] All =
        {
            new LevelDef { name = "Rue de l'École", desc = "Quartier calme, soleil doré", length = 1000, gates = 4, curve = .55f, hills = .8f, density = 1f, sunElevation = 20, sunYaw = 215, seed = 11 },
            new LevelDef { name = "Allée du Parc", desc = "Virages, flaques et chiens", length = 1300, gates = 5, curve = 1f, hills = 2.2f, density = 1.2f, sunElevation = 38, sunYaw = 140, seed = 23 },
            new LevelDef { name = "La Grande Côte", desc = "De nuit, ça monte et ça descend", length = 1600, gates = 6, curve = 1.2f, hills = 5.5f, density = 1.4f, sunElevation = 24, sunYaw = 250, night = true, seed = 37 },
        };
    }

    /// <summary>Route sinueuse : (x latéral, d distance) vers une position du monde, plus les maillages au sol.</summary>
    public class Track
    {
        public const float HalfRoad = 6f, MaxX = 5.4f, Step = 2f, Before = 80f, After = 220f;
        public readonly LevelDef Def; public readonly float Length;
        readonly Vector3[] pos; readonly float[] yaw;

        public Track(LevelDef def)
        {
            Def = def; Length = def.length;
            int n = Mathf.CeilToInt((Length + Before + After) / Step) + 2;
            pos = new Vector3[n]; yaw = new float[n];
            var p = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float d = i * Step - Before, k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - 40) / 120f));
                yaw[i] = k * def.curve * (.42f * Mathf.Sin(d * .0113f + def.seed) + .26f * Mathf.Sin(d * .0241f + def.seed * 2.1f));
                p.y = k * def.hills * (Mathf.Sin(d * .0127f + def.seed) + .55f * Mathf.Sin(d * .0293f));
                pos[i] = p;
                p += new Vector3(Mathf.Sin(yaw[i]), 0, Mathf.Cos(yaw[i])) * Step;
            }
        }
        void Locate(float d, out int i, out float t)
        {
            float f = Mathf.Clamp((d + Before) / Step, 0, pos.Length - 1.001f); i = (int)f; t = f - i;
        }
        public float Yaw(float d) { Locate(d, out int i, out float t); return Mathf.Lerp(yaw[i], yaw[i + 1], t); }
        public Vector3 At(float x, float d, float y = 0)
        {
            Locate(d, out int i, out float t); float a = Mathf.Lerp(yaw[i], yaw[i + 1], t);
            return Vector3.Lerp(pos[i], pos[i + 1], t) + new Vector3(Mathf.Cos(a) * x, y, -Mathf.Sin(a) * x);
        }
        public float Slope(float d) => (At(0, d + 2).y - At(0, d - 2).y) / 4f;
        public Quaternion Rot(float d) => Quaternion.LookRotation(At(0, d + 1) - At(0, d - 1), Vector3.up);

        /// <summary>Bande de sol entre deux décalages latéraux. UV en mètres, comme dans Blender.</summary>
        public GameObject Strip(string name, Transform parent, Material mat, float x0, float y0, float x1, float y1, float from, float to, float period = 0, float dash = 0)
        {
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            const float chunk = 100;     // découpé pour que la caméra n'affiche que l'utile
            for (float c = from; c < to; c += chunk)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float end = Mathf.Min(to, c + chunk);
                int n = period > 0 ? -1 : Mathf.Max(1, Mathf.CeilToInt((end - c) / Step));
                // pointillés : tous les traits du tronçon dans un seul maillage
                for (float s = c; period > 0 && s < end; s += period) for (int i = 0; i < 3; i++)
                {
                    float d = s + dash * i / 2; int k = v.Count; v.Add(At(x0, d, y0)); v.Add(At(x1, d, y1)); uv.Add(new Vector2(x0 + y0, d)); uv.Add(new Vector2(x1 + y1, d)); if (i > 0) tri.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
                }
                for (int i = 0; i <= n; i++)
                {
                    float d = Mathf.Lerp(c, end, i / (float)n); v.Add(At(x0, d, y0)); v.Add(At(x1, d, y1)); uv.Add(new Vector2(x0 + y0, d)); uv.Add(new Vector2(x1 + y1, d));
                    if (i > 0 && period <= 0) { int k = i * 2; tri.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 }); }
                }
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                var g = new GameObject(name); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }
    }
}
