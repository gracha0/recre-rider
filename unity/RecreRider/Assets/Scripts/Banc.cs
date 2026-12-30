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
            string u = Application.absoluteURL; foreach (var p in u.Substring(u.IndexOf('?') + 1).Split('&')) { var kv = p.Split('='); q[kv[0]] = kv[1]; }
            mode = q["mode"]; at = F("d", 250); Race.Seed = 7; Game.AutoScale = F("auto", 0) > 0; World.View = F("vue", World.View); World.SmallShadows = F("po", World.SmallShadows ? 1 : 0) > 0;
            var a = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; a.shadowDistance = F("ombre", a.shadowDistance); a.shadowCascadeCount = (int)F("cascades", a.shadowCascadeCount); a.msaaSampleCount = (int)F("msaa", a.msaaSampleCount); a.renderScale = F("echelle", a.renderScale);
            a.useSRPBatcher = GraphicsSettings.useScriptableRenderPipelineBatching = F("sb", a.useSRPBatcher ? 1 : 0) > 0; QualitySettings.meshLodThreshold = F("lod", QualitySettings.meshLodThreshold);
            var v = FindFirstObjectByType<Volume>().profile; if (v.TryGet<MotionBlur>(out var mb)) mb.active = F("flou", 1) > 0; if (v.TryGet<Bloom>(out var bl)) bl.active = F("bloom", 1) > 0;
        }
        void LateUpdate()
        {
            if (!game) game = FindFirstObjectByType<Game>(); if (!started && Time.timeSinceLevelLoad > .5f) { started = true; game.StartRace((int)F("niveau", 0)); } var r = game.race; if (!started || !r) return;
            if (F("sanslod", 0) > 0) foreach (var x in r.GetComponentsInChildren<Renderer>()) x.forceMeshLod = 0;
            foreach (var o in r.riders) o.inv = 1;
            if (mode == "fige") { r.count = 0; for (int i = 0; i < r.riders.Count; i++) { var o = r.riders[i]; o.x = -3.4f + i % 3 * 3.4f; o.d = at + (o == r.me ? 0 : 3 + i * 3); o.v = 12; } return; }
            if (mode == "fin" && !moved && r.count <= 0) { moved = true; foreach (var o in r.riders) o.d += r.world.track.Length - 60; }
            if (F("eclats", 0) > 0 && Time.frameCount % 25 == 0) r.Burst(r.world.track.At(r.me.x, r.me.d, 1.2f), Time.frameCount % 50 == 0 ? new Color(.35f, .9f, .5f) : new Color(1, .8f, .25f), 34); float t = 0; foreach (var g in r.world.gates) if (!g.done && g.d > r.me.d) { if (g.p.kind != PuzzleKind.ExactSum) t = World.Lanes[g.p.correct]; break; } r.me.x = Mathf.MoveTowards(r.me.x, t, 6 * Time.deltaTime);
        }
    }
}
#endif
