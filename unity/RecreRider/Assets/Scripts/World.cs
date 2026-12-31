using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RecreRider
{
    public enum ObKind { Cone, Bin, Puddle, Dog, Ball, Ramp, Car }
    public class Obstacle { public ObKind kind; public float x, d, r, vx; public bool on, hit, passed, big; public Transform t; }
    public class Pickup { public int kind, value; public float x, d; public bool got; public Transform t; public Puzzle owner; } // 0 bonbon, 1 canette, 2 pansement, 3 nombre
    public class Gate { public Puzzle p; public float d, boardD, revealD; public bool shown, done, memoShown; public Renderer[] panels = new Renderer[3]; public TextMesh[] labels = new TextMesh[3]; public int sum; }

    /// <summary>Monte la rue : sol, maisons, école, arbres, éclairage, obstacles, bonus et portes.</summary>
    public class World : MonoBehaviour
    {
        public static readonly float[] Lanes = { -3.6f, 0, 3.6f };
        public Track track; public readonly List<Obstacle> obs = new List<Obstacle>(); public readonly List<Pickup> picks = new List<Pickup>(); public readonly List<Gate> gates = new List<Gate>();
        public static float View = 170; public static bool SmallShadows = false; static readonly HashSet<string> Small = new HashSet<string> { "Cloture", "Haie", "Lampadaire" };
        readonly List<(Transform t, float d)> decor = new List<(Transform, float)>(); readonly List<(float x, float d)> lampsAt = new List<(float, float)>(); readonly Light[] lampLights = new Light[3];
        System.Random rng; Light sun, headlight; static Font font;
        public static Font GameFont => font ? font : font = Resources.Load<Font>("Fonts/BarlowCondensed_800ExtraBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public static Material Mat(string n) { if (!mats.TryGetValue(n, out var m) || !m) { m = Resources.Load<Material>("Materials/" + n); if (!m) Debug.LogError("Matériau absent : " + n); mats[n] = m; } return m; }
        /// <summary>Charge un modèle sous un support vide : Unity importe les FBX tournés de 180° et garde parfois une rotation de 90° à leur racine, que le jeu ne doit pas écraser.</summary>
        public static GameObject Model(string model, Transform parent)
        {
            var root = new GameObject(model); root.transform.SetParent(parent, false); var m = Instantiate(Resources.Load<GameObject>("Models/" + model), root.transform).transform;
            m.localRotation = Quaternion.Euler(0, 180, 0) * m.localRotation; return root;
        }
        public Transform Spawn(string model, float x, float d, float y = 0, float yaw = 0, float scale = 1)
        {
            var g = Model(model, transform); var t = g.transform; if (!SmallShadows && Small.Contains(model)) foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; Place(t, x, d, y, yaw); t.localScale *= scale; return t;
        }
        public void Place(Transform t, float x, float d, float y = 0, float yaw = 0) { t.position = track.At(x, d, y); t.rotation = Quaternion.Euler(0, track.Yaw(d) * Mathf.Rad2Deg + yaw, 0); }
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public void Build(LevelDef def, int diff, int seed)
        {
            track = new Track(def); rng = new System.Random(def.seed); float a = -70, z = track.Length + 200;
            track.Strip("Route", transform, Mat("Asphalte"), -6, 0, 6, 0, a, z);
            foreach (int s in new[] { -1, 1 })
            {
                void St(string n, string m, float x0, float y0, float x1, float y1) { if (s > 0) track.Strip(n, transform, Mat(m), x0, y0, x1, y1, a, z); else track.Strip(n, transform, Mat(m), -x1, y1, -x0, y0, a, z); }
                St("Bordure", "Bordure", 6, 0, 6.001f, .13f); St("Bordure", "Bordure", 6.001f, .13f, 6.25f, .13f); St("Trottoir", "Dalles", 6.25f, .13f, 9.2f, .13f); St("Jardin", "Herbe", 9.2f, .1f, 70, .1f);
                Houses(s, def); Street(s, def);
            }
            track.Strip("Ligne", transform, Mat("Marquage"), -.07f, .008f, .07f, .008f, a, z, 5, 3);
            Spawn("Portail", 9.7f, 0, .1f, -90);
            Lighting(def);
            rng = new System.Random(seed); Course(def, diff);
        }
        void Houses(int s, LevelDef def)
        {
            string[] kinds = { "MaisonBrique", "MaisonCreme", "MaisonRose", "MaisonHaute" }; float[] w = { 9.6f, 8.6f, 11.1f, 8.1f }; float d = -62; bool park = def.seed == 23;
            while (d < track.Length + 190)
            {
                if (s > 0 && d > -16 && d < 0) { decor.Add((Spawn("Ecole", 17.5f, d + 14, .1f, -90), d + 14)); d += 29; continue; }
                if (park && d > 120 && d < track.Length - 80) { decor.Add((Spawn(rng.Next(2) == 0 ? "Platane" : "Tilleul", s * R(12, 30), d, .1f, R(0, 360), R(.9f, 1.4f)), d)); d += R(3, 7); continue; }
                int k = rng.Next(4); decor.Add((Spawn(kinds[k], s * R(15.8f, 17), d + w[k] / 2, .1f, s * -90), d + w[k] / 2)); d += w[k] + R(1.2f, 4);
            }
        }
        void Street(int s, LevelDef def)
        {
            for (int k = 0; k * 4 < track.Length + 240; k++) { float d = -60 + k * 4; if (s > 0 && d > -5 && d < 5) continue; decor.Add((Spawn(((k / 4 + (s > 0 ? 1 : 0)) & 1) == 1 ? "Haie" : "Cloture", s * 9.7f, d, .1f, 90), d)); }
            for (float d = -50 + (s > 0 ? 11 : 0); d < track.Length + 160; d += 22) { decor.Add((Spawn("Lampadaire", s * 6.7f, d, .13f, s * -90), d)); lampsAt.Add((s * 5.7f, d)); }
            for (float d = -45 + s * 3; d < track.Length + 170; d += R(9, 14)) decor.Add((Spawn(rng.Next(2) == 0 ? "Platane" : "Tilleul", s * 7.9f, d, .13f, R(0, 360), R(.85f, 1.1f)), d));
        }
        public static float Day = 1.7f; // lumière du ciel dans les ombres, de jour
        void Lighting(LevelDef def)
        {
            sun = new GameObject("Soleil").AddComponent<Light>(); sun.transform.SetParent(transform); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(def.sunElevation, def.sunYaw - 180, 0);
            sun.color = def.night ? new Color(.55f, .68f, 1f) : Color.Lerp(new Color(1, .72f, .45f), new Color(1, .95f, .86f), def.sunElevation / 45f); sun.intensity = def.night ? 1.15f : 2.1f; RenderSettings.sun = sun;
            var sky = new Material(Mat("Ciel")); sky.SetFloat("_Exposure", def.night ? .24f : 1.15f); sky.SetFloat("_AtmosphereThickness", def.night ? .7f : 1.05f); sky.SetColor("_SkyTint", new Color(.45f, .5f, .56f)); RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = def.night ? new Color(.24f, .31f, .52f) : new Color(.52f, .62f, .78f) * Day; RenderSettings.ambientEquatorColor = def.night ? new Color(.20f, .22f, .34f) : new Color(.55f, .50f, .44f) * Day; RenderSettings.ambientGroundColor = def.night ? new Color(.13f, .13f, .17f) : new Color(.24f, .22f, .19f) * Day;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = def.night ? .0055f : .0042f; RenderSettings.fogColor = def.night ? new Color(.07f, .10f, .19f) : new Color(.80f, .74f, .66f);
            for (int i = 0; i < 3 && def.night; i++) { var l = lampLights[i] = new GameObject("Lampe").AddComponent<Light>(); l.transform.SetParent(transform); l.type = LightType.Point; l.range = 16; l.intensity = 32; l.color = new Color(1, .76f, .45f); }
            if (def.night) { headlight = new GameObject("Phare du vélo").AddComponent<Light>(); headlight.transform.SetParent(transform); headlight.type = LightType.Spot; headlight.range = 32; headlight.spotAngle = 58; headlight.innerSpotAngle = 20; headlight.intensity = 90; headlight.color = new Color(1, .95f, .82f); }
            var probe = new GameObject("Reflets").AddComponent<ReflectionProbe>(); probe.transform.SetParent(transform); probe.transform.position = track.At(0, 20, 3); probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.OnAwake; probe.resolution = 128; probe.size = Vector3.one * 5000; probe.boxProjection = false;
        }
        static Obstacle Ob(ObKind k, float x, float d) => new Obstacle { kind = k, x = x, d = d, r = k switch { ObKind.Cone => .3f, ObKind.Bin => .4f, ObKind.Puddle => 1.2f, ObKind.Dog => .5f, ObKind.Ball => .3f, ObKind.Ramp => 1.3f, _ => 1f } };
        void Course(LevelDef def, int diff)
        {
            float gap = (track.Length - 260) / def.gates; int baseTier = System.Array.IndexOf(LevelDef.All, def) + 1 + diff;
            for (int i = 0; i < def.gates; i++)
            {
                float d = 180 + i * gap + R(0, gap * .3f); int tier = Mathf.Clamp(baseTier + (i > def.gates / 2 ? 1 : 0), 1, 5); var kind = i == 0 ? PuzzleKind.Question : (PuzzleKind)(i % 3); // question, mémoire, compte juste en alternance
                var p = kind == PuzzleKind.Memory ? Puzzles.Memory(rng, tier) : kind == PuzzleKind.ExactSum ? Puzzles.Exact(rng, tier) : Puzzles.Question(rng, tier);
                var g = new Gate { p = p, d = d, revealD = p.kind == PuzzleKind.ExactSum ? 165 : 150 - diff * 22, boardD = d - Mathf.Min(170, gap * .7f) }; gates.Add(g); BuildGate(g);
            }
            bool Free(float d) { foreach (var g in gates) if (d > g.d - (g.p.kind == PuzzleKind.ExactSum ? 160 : 32) && d < g.d + 22) return false; return d > 60 && d < track.Length - (def.chase ? 115 : 45); }
            var bag = new[] { ObKind.Cone, ObKind.Cone, ObKind.Bin, ObKind.Puddle, ObKind.Dog, ObKind.Ball, ObKind.Ramp, ObKind.Ramp, ObKind.Car };
            for (float d = 80; d < track.Length - 50; d += R(24, 46) / (def.density * (1 + diff * .15f)))
            {
                if (!Free(d)) continue; var k = bag[rng.Next(bag.Length)]; float x = k == ObKind.Ramp ? Lanes[rng.Next(3)] : R(-4.8f, 4.8f); obs.Add(Ob(k, x, d));
                if (k == ObKind.Ramp) for (int j = 0; j < 5; j++) AddPick(0, x, d + 4 + j * 2.2f, 1.6f + Mathf.Sin((j + .5f) / 5f * Mathf.PI) * 1.4f);
                else if (rng.NextDouble() < .35 * def.density) obs.Add(Ob(ObKind.Cone, Mathf.Clamp(x + (x > 0 ? -1 : 1) * R(2, 4), -5, 5), d + R(0, 3)));
                double q = rng.NextDouble(); if (q < .4) { float x0 = R(-3.5f, 3.5f); for (int j = 0; j < 6; j++) AddPick(0, x0 + Mathf.Sin(j * .8f), d + 10 + j * 2.4f, .95f); } else if (q < .52) AddPick(1, R(-4.4f, 4.4f), d + 14, .95f); else if (q < .57) AddPick(2, R(-4.4f, 4.4f), d + 14, .95f);
            }
            foreach (var o in obs)
            {
                float side = rng.Next(2) == 0 ? -1 : 1; if (o.kind == ObKind.Dog || o.kind == ObKind.Ball) o.x = side * 8.3f; if (o.kind == ObKind.Car) o.x = side * 34;
                o.t = o.kind == ObKind.Puddle ? Puddle(o) : Spawn(o.kind switch { ObKind.Cone => "Cone", ObKind.Bin => "Poubelle", ObKind.Dog => "Chien", ObKind.Ball => "Ballon", ObKind.Ramp => "Tremplin", _ => "Voiture" }, o.x, o.d, 0, o.kind == ObKind.Bin ? R(0, 360) : 0); o.t.gameObject.SetActive(false);
            }
            if (def.chase)
            {   // saut final : la rue est barrée par des voitures, des tremplins occupent toute la largeur
                float j = track.Length - 70; for (int i = -2; i <= 2; i++) { var o = Ob(ObKind.Ramp, i * 2.4f, j); o.big = true; o.t = Spawn("Tremplin", o.x, j); obs.Add(o); }
                foreach (float x in new[] { -4.4f, 0, 4.4f }) { var o = Ob(ObKind.Car, x, j + 5.5f); o.on = true; o.t = Spawn("Voiture", x, o.d, 0, 90); obs.Add(o); }
            }
        }
        Transform Puddle(Obstacle o)
        {
            var g = new GameObject("Flaque"); g.transform.SetParent(transform, false); var v = new List<Vector3> { Vector3.zero }; var t = new List<int>(); const int n = 28;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, r = 1 + .18f * Mathf.Sin(a * 3 + o.d) + .1f * Mathf.Sin(a * 5 + o.x); v.Add(new Vector3(Mathf.Cos(a) * 1.4f * r, 0, Mathf.Sin(a) * 1.0f * r)); t.AddRange(new[] { 0, 1 + (i + 1) % n, 1 + i }); }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = Mat("Eau"); Place(g.transform, o.x, o.d, .015f); return g.transform;
        }
        void AddPick(int kind, float x, float d, float y, int value = 0, Puzzle owner = null)
        {
            var g = new GameObject("Bonus"); g.transform.SetParent(transform, false); GameObject body;
            if (kind == 3) { body = null; var tm = Label(g.transform, value.ToString(), .85f, new Color(1, .82f, .2f)); tm.transform.localRotation = Quaternion.identity; }
            else { body = GameObject.CreatePrimitive(kind == 1 ? PrimitiveType.Cylinder : kind == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube); Destroy(body.GetComponent<Collider>()); body.transform.SetParent(g.transform, false); body.transform.localScale = kind == 0 ? new Vector3(.24f, .2f, .3f) : kind == 1 ? new Vector3(.15f, .13f, .15f) : new Vector3(.42f, .14f, .16f); body.GetComponent<Renderer>().sharedMaterial = Mat(kind == 0 ? new[] { "BonbonRouge", "BonbonVert", "BonbonJaune" }[picks.Count / 6 % 3] : kind == 1 ? "Canette" : "Pansement"); }
            Place(g.transform, x, d, y); g.SetActive(false); picks.Add(new Pickup { kind = kind, x = x, d = d, t = g.transform, value = value, owner = owner });
        }
        public static TextMesh Label(Transform parent, string text, float height, Color col)
        {
            var g = new GameObject("Texte"); g.transform.SetParent(parent, false); var t = g.AddComponent<TextMesh>(); t.font = GameFont; t.fontSize = 90; t.characterSize = height * .11f; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = col; t.text = text;
            g.GetComponent<MeshRenderer>().sharedMaterial = GameFont.material; return t;
        }
        void BuildGate(Gate g)
        {
            var t = Spawn("Portique", 0, g.d); // face avant du modèle tournée vers les joueurs
            t.rotation *= Quaternion.Euler(0, 180, 0); var h = new GameObject("Réponses").transform; h.SetParent(transform, false); Place(h, 0, g.d);
            for (int i = 0; i < 3; i++)
            {
                if (g.p.kind == PuzzleKind.ExactSum && i != 1) continue; string s = g.p.kind == PuzzleKind.ExactSum ? "= " + g.p.target : g.p.answers[i];
                var l = Label(h, s, Mathf.Min(1.1f, 5.2f / Mathf.Max(3, s.Length)), new Color(.09f, .11f, .24f)); l.transform.localPosition = new Vector3(Lanes[i], 3.72f, -.075f); g.labels[i] = l;
            }
            if (g.p.kind == PuzzleKind.Memory)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>()); b.transform.SetParent(transform, false); b.GetComponent<Renderer>().sharedMaterial = Mat("Menuiserie"); b.transform.localScale = new Vector3(6.4f, 1.3f, .1f); Place(b.transform, 0, g.boardD, 5.4f);
                var bh = new GameObject("Panneau").transform; bh.SetParent(transform, false); Place(bh, 0, g.boardD, 5.4f); var l = Label(bh, string.Join("   ", g.p.show), .62f, new Color(.42f, .2f, .75f)); l.transform.localPosition = new Vector3(0, 0, -.06f);
                foreach (int s in new[] { -1, 1 }) { var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(p.GetComponent<Collider>()); p.transform.SetParent(transform, false); p.transform.localScale = new Vector3(.14f, 3, .14f); p.GetComponent<Renderer>().sharedMaterial = Mat("MetalNoir"); Place(p.transform, s * 6.5f, g.boardD, 3); }
            }
            if (g.p.kind == PuzzleKind.ExactSum)
                for (int i = 0; i < g.p.numbers.Length; i++) AddPick(3, Lanes[(i * 2 + i / 3) % 3], g.d - 128 + i * (100f / g.p.numbers.Length), 1.05f, g.p.numbers[i], g.p);
        }
        /// <summary>N'affiche que ce qui est proche et déplace les lumières de nuit.</summary>
        public void Tick(float d, float x, float time)
        {
            foreach (var (t, q) in decor) { bool v = q > d - 28 && q < d + View; if (t.gameObject.activeSelf != v) t.gameObject.SetActive(v); }
            // les textes 3D se dessinent par-dessus tout : on ne les montre que de près
            foreach (var g in gates) foreach (var l in g.labels) if (l) { bool v = g.d > d - 4 && g.d < d + 120; if (l.gameObject.activeSelf != v) l.gameObject.SetActive(v); }
            foreach (var p in picks)
            {
                bool v = !p.got && p.d > d - 8 && p.d < d + 130; if (p.t.gameObject.activeSelf != v) p.t.gameObject.SetActive(v);
                if (v && p.kind != 3) p.t.Rotate(0, 140 * Time.deltaTime, 0, Space.World); else if (v) p.t.localScale = Vector3.one * (1 + .07f * Mathf.Sin(time * 5 + p.d));
            }
            if (!headlight) return; int k = 0; foreach (var (lx, ld) in lampsAt) if (k < 3 && ld > d - 6 && ld < d + 40) lampLights[k++].transform.position = track.At(lx, ld, 4.7f);
            headlight.transform.position = track.At(x, d + .5f, 1); headlight.transform.LookAt(track.At(x, d + 13, .1f));
        }
    }
}
