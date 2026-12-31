#if RECRE_BANC
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RecreRider
{
    /// <summary>Banc de mesure, absent du jeu normal. Adresse : ?mode=fige|auto|fin&amp;niveau=0&amp;d=250 plus les réglages à essayer.</summary>
    public class Banc : MonoBehaviour
    {
        readonly Dictionary<string, string> q = new Dictionary<string, string>(); Game game; string mode; float at; bool started, moved;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Init() { if (Application.absoluteURL.Contains("mode=")) new GameObject("Banc").AddComponent<Banc>(); }
        float F(string k, float def) => q.TryGetValue(k, out var v) ? float.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : def;
        void OnGUI() { if (F("auto", 0) > 0) GUI.Label(new Rect(10, Screen.height - 30, 400, 30), "finesse " + ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).renderScale.ToString("0.00") + "  " + Screen.width + "x" + Screen.height); }
        void Awake()
        {
            me = this; string u = Application.absoluteURL; foreach (var p in u.Substring(u.IndexOf('?') + 1).Split('&')) { var kv = p.Split('='); q[kv[0]] = kv[1]; }
            mode = q["mode"]; World.Day = F("jour", World.Day); Game.FillPower = F("visage", Game.FillPower); Race.Elan = F("elan", Race.Elan); Race.Tempo = F("tempo", Race.Tempo); if (q.ContainsKey("diff")) PlayerPrefs.SetInt("diff", (int)F("diff", 1)); at = F("d", 250); Race.Seed = (int)F("graine", 7); Random.InitState(Race.Seed); Game.AutoScale = F("auto", 0) > 0; World.View = F("vue", World.View); World.SmallShadows = F("po", World.SmallShadows ? 1 : 0) > 0;
            var a = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; a.shadowDistance = F("ombre", a.shadowDistance); a.shadowCascadeCount = (int)F("cascades", a.shadowCascadeCount); a.msaaSampleCount = (int)F("msaa", a.msaaSampleCount); a.renderScale = F("echelle", a.renderScale);
            a.useSRPBatcher = GraphicsSettings.useScriptableRenderPipelineBatching = F("sb", a.useSRPBatcher ? 1 : 0) > 0; QualitySettings.meshLodThreshold = F("lod", QualitySettings.meshLodThreshold);
            var v = FindFirstObjectByType<Volume>().profile; if (v.TryGet<MotionBlur>(out var mb)) mb.active = F("flou", 1) > 0; if (v.TryGet<Bloom>(out var bl)) bl.active = F("bloom", 1) > 0;
        }
        // ---- poursuite : pilote=passif | esquive | frappe ; vite=4 accélère la partie ; bilan écrit dans la console
        static Banc me; int atks, last, ends; float lastWarn, sum, minGap = 99, through; bool acted;
        internal static void Pilot(Race r, ref float st, ref bool sp)
        {
            if (!me || !me.q.TryGetValue("pilote", out var p)) return; var m = r.me; st = 0; sp = false; if (p == "passif") return; float tx = m.x * .9f;
            foreach (var g in r.world.gates) if (!g.done && g.d > m.d && g.d - m.d < 60) { if (g.p.kind != PuzzleKind.ExactSum) tx = World.Lanes[g.p.correct]; break; }
            foreach (var o in r.world.obs) { float dd = o.d - m.d; if (dd < .5f || dd > 17 || o.kind == ObKind.Ramp || o.kind == ObKind.Puddle) continue; if (Mathf.Abs(o.x - m.x) < o.r + .8f) { tx = o.x > 0 ? o.x - o.r - 1.4f : o.x + o.r + 1.4f; break; } }
            st = Mathf.Clamp((tx - m.x) / 1.2f, -1, 1); sp = m.energy > .5f && r.warn == 0;
            if (r.warn == 0) { me.acted = false; return; } foreach (var c in r.riders) if (c.crow && c.atk == 2 && !me.acted && c.atkT < (p == "frappe" ? .45f : .22f)) { me.acted = true; if (p == "frappe") r.Kick(m, (int)c.side); else r.Hop(); }
        }
        void Story(Race r)
        {
            if (!moved && F("saut", 0) > 0 && r.count <= 0 && r.lookBack <= 0) { moved = true; foreach (var o in r.riders) o.d += r.world.track.Length - 150 - r.me.d; }
            for (int k = 1; k < (int)F("vite", 1) && !r.over && r.count <= 0; k++) { float st = 0; bool sp = false; Pilot(r, ref st, ref sp); r.Tick(1 / 60f, st, sp); Watch(r); } Watch(r);
            if (r.over && ends++ == 0) Debug.Log($"BILAN etape={F("etape", 0)} pilote={(q.TryGetValue("pilote", out var p) ? p : "-")} gagne={r.won} s={r.time:0} d={r.me.d:0}/{r.world.track.Length:0} attaques={atks} intervalle={(atks > 1 ? sum / (atks - 1) : 0):0.0} chutes={r.falls} prise={r.grip:0.00} esquives={r.dodges} renverses={r.kicks} coeurs={r.me.hearts} traverses={through:0.0}s");
        }
        void Watch(Race r)
        {
            if (r.warn != 0 && last == 0) { if (atks++ > 0) sum += r.time - lastWarn; lastWarn = r.time; } last = r.warn;
            foreach (var c in r.riders) if (c.crow && c.crash <= 0) foreach (var o in r.world.obs) if (o.kind != ObKind.Ramp && o.kind != ObKind.Puddle && Mathf.Abs(o.d - c.d) < .4f && Mathf.Abs(o.x - c.x) < .3f && c.y < .4f) through += 1 / 60f;
        }
        void LateUpdate()
        {
            if (!game) game = FindFirstObjectByType<Game>(); if (!started && Time.timeSinceLevelLoad > .5f) { started = true; if (mode == "histoire") { game.StartStory((int)F("etape", 0)); if (F("jouer", 0) > 0) game.EndScene(); } else game.StartRace((int)F("niveau", 0)); } var r = game.race; if (!started || !r) return;
            if (F("sanslod", 0) > 0) foreach (var x in r.GetComponentsInChildren<Renderer>()) x.forceMeshLod = 0;
            if (mode == "histoire") { if (F("ligne", -1) >= 0) game.Figer((int)F("ligne", 0)); else Story(r); return; }
            foreach (var o in r.riders) o.inv = 1;
            if (mode == "fige") { r.count = 0; for (int i = 0; i < r.riders.Count; i++) { var o = r.riders[i]; o.x = -3.4f + i % 3 * 3.4f; o.d = at + (o == r.me ? 0 : 3 + i * 3); o.v = 12; } return; }
            if (mode == "fin" && !moved && r.count <= 0) { moved = true; foreach (var o in r.riders) o.d += r.world.track.Length - 60; }
            if (F("eclats", 0) > 0 && Time.frameCount % 25 == 0) r.Burst(r.world.track.At(r.me.x, r.me.d, 1.2f), Time.frameCount % 50 == 0 ? new Color(.35f, .9f, .5f) : new Color(1, .8f, .25f), 34); float t = 0; foreach (var g in r.world.gates) if (!g.done && g.d > r.me.d) { if (g.p.kind != PuzzleKind.ExactSum) t = World.Lanes[g.p.correct]; break; } r.me.x = Mathf.MoveTowards(r.me.x, t, 6 * Time.deltaTime);
        }
    }
}
#endif
