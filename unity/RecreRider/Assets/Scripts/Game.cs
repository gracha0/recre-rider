using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RecreRider
{
    /// <summary>Point d'entrée : menus, commandes, caméra, affichage en course.</summary>
    public partial class Game : MonoBehaviour
    {
        internal Race race; Sfx sfx; Camera cam; ParticleSystem fx; RectTransform safe, menu, hud, result, pausePane, quizBox; Text quizQ, rankT, scoreT, comboT, speedT, countT, flashT, heartsT, memoTimer; readonly Text[] ans = new Text[3]; Image energy; RectTransform[] dots;
        Hold left, right, sprint, kickL, kickR, hop; float flash, scale = 1; int level, diff; bool paused; Vector3 camPos, camLook; Transform[] parade = new Transform[0]; World menuWorld; readonly float[] edge = new float[5]; Vector4 seen; CanvasScaler scaler; System.Action showResult; bool low; float menuT, frame = 1 / 60f, settle = .3f; bool sized; int useless; float budget = 1300000; float before, previous; public static bool AutoScale = true;
        void Start()
        {
            Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep; diff = PlayerPrefs.GetInt("diff", 1); sfx = gameObject.AddComponent<Sfx>(); sfx.on = PlayerPrefs.GetInt("son", 1) == 1; cam = Camera.main; BuildFx(); BuildUi(); ShowMenu();
        }
        void BuildFx()
        {
            fx = new GameObject("Particules").AddComponent<ParticleSystem>(); fx.Stop(); var m = fx.main; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = .8f; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .9f); m.startSize = new ParticleSystem.MinMaxCurve(.06f, .20f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5); m.maxParticles = 600;
            var e = fx.emission; e.enabled = false; var s = fx.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .2f; var fade = fx.colorOverLifetime; fade.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) }); fade.color = gr; fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = World.Mat("Particule");
        }
        void Burst(Vector3 p, Color c, int n)
        {
            // les éclats suivent en partie le vélo, sinon la caméra les dépasse avant qu'on les voie
            var go = race ? race.world.track.Rot(race.me.d) * Vector3.forward * (race.me.v * .8f) : Vector3.zero; var vel = fx.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = go.x; vel.y = go.y; vel.z = go.z;
            fx.transform.position = p; fx.Emit(new ParticleSystem.EmitParams { startColor = c, applyShapeToPosition = true, position = p }, n); }

        // ---------------------------------------------------------------- interface
        void BuildUi()
        {
            var cv = new GameObject("Interface", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); cv.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; var sc = cv.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler = sc;
            if (!FindFirstObjectByType<EventSystem>()) new GameObject("Evenements", typeof(EventSystem), typeof(StandaloneInputModule)); safe = Ui.Full("Zone sûre", cv.transform);
            Vector2 T = new Vector2(.5f, 1), TL = new Vector2(0, 1), TR = Vector2.one, BL = Vector2.zero, BR = new Vector2(1, 0), C = Vector2.one * .5f;
            hud = Ui.Full("Course", safe); var bar = Ui.Rect("Progression", hud, T, T, new Vector2(-22, -10), new Vector2(330, 8)); Ui.Box(bar, new Color(0, 0, 0, .45f)); dots = new RectTransform[6];
            for (int i = 0; i < 6; i++) { dots[i] = Ui.Rect("p" + i, bar, new Vector2(0, .5f), C, Vector2.zero, Vector2.one * (i == 5 ? 16 : 10)); Ui.Box(dots[i], i == 5 ? Ui.Gold : Race.Kids[i].c, true); }
            rankT = Ui.Txt(Ui.Rect("Place", hud, TL, TL, new Vector2(16, -28), new Vector2(140, 60)), "", 52, Color.white, TextAnchor.UpperLeft, true); heartsT = Ui.Txt(Ui.Rect("Vies", hud, TL, TL, new Vector2(18, -88), new Vector2(160, 26)), "", 20, new Color(1, .74f, .6f), TextAnchor.UpperLeft, true);
            scoreT = Ui.Txt(Ui.Rect("Score", hud, TR, TR, new Vector2(-16, -58), new Vector2(180, 32)), "", 26, Color.white, TextAnchor.UpperRight, true); comboT = Ui.Txt(Ui.Rect("Combo", hud, TR, TR, new Vector2(-16, -88), new Vector2(180, 32)), "", 26, Ui.Gold, TextAnchor.UpperRight, true);
            quizBox = Ui.Rect("Énigme", hud, T, T, new Vector2(0, -124), new Vector2(392, 132)); Ui.Box(quizBox, new Color(.96f, .93f, .85f, .96f)); quizQ = Ui.Txt(Ui.Rect("q", quizBox, T, T, new Vector2(0, -8), new Vector2(370, 66)), "", 25, Ui.Ink);
            for (int i = 0; i < 3; i++) { var b = Ui.Rect("r" + i, quizBox, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2((i - 1) * 126, 9), new Vector2(120, 44)); Ui.Box(b, Ui.Ink); ans[i] = Ui.Txt(Ui.Full("t", b), "", 25, Color.white); }
            flashT = Ui.Txt(Ui.Rect("Message", hud, C, C, new Vector2(0, 60), new Vector2(400, 90)), "", 36, Color.white, TextAnchor.MiddleCenter, true); countT = Ui.Txt(Ui.Rect("Décompte", hud, C, C, new Vector2(0, 110), new Vector2(400, 160)), "", 110, Color.white, TextAnchor.MiddleCenter, true); speedT = Ui.Txt(Ui.Rect("Vitesse", hud, BL, BL, new Vector2(18, 188), new Vector2(140, 40)), "", 28, Color.white, TextAnchor.LowerLeft, true);
            var dark = new Color(.05f, .07f, .18f, .62f); left = Ui.Pad(hud, "<", BL, new Vector2(52, 62), 82, dark, Color.white, 44); right = Ui.Pad(hud, ">", BL, new Vector2(142, 62), 82, dark, Color.white, 44); kickL = Ui.Pad(hud, "Pied\n<", BR, new Vector2(-132, 58), 74, Ui.Paper, Ui.Ink, 20); kickR = Ui.Pad(hud, "Pied\n>", BR, new Vector2(-50, 58), 74, Ui.Paper, Ui.Ink, 20); sprint = Ui.Pad(hud, "Sprint", BR, new Vector2(-50, 146), 82, Ui.Gold, Ui.Ink, 22); hop = Ui.Pad(hud, "Saut", BR, new Vector2(-138, 138), 70, Ui.Orange, Color.white, 22);
            left.Slide = right.Slide = true; kickL.Pressed = () => race?.Kick(race.me, -1); kickR.Pressed = () => race?.Kick(race.me, 1); hop.Pressed = () => race?.Hop();
            var eb = Ui.Rect("Énergie", hud, BR, BR, new Vector2(-12, 198), new Vector2(76, 10)); Ui.Box(eb, new Color(0, 0, 0, .5f)); var ei = Ui.Rect("e", eb, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(76, 10)); energy = Ui.Box(ei, Ui.Gold);
            Ui.Btn(hud, "II", TR, new Vector2(-32, -30), new Vector2(44, 44), dark, Color.white, 20, () => Pause(true));
            BuildStoryUi(); ApplySafe(); }
        void PauseUi()
        {
            Vector2 C = Vector2.one * .5f; if (pausePane) Destroy(pausePane.gameObject); pausePane = Pane("Pause"); Ui.Btn(pausePane, "Reprendre", C, new Vector2(0, 0), new Vector2(240, 58), Ui.Gold, Ui.Ink, 28, () => Pause(false)); Ui.Btn(pausePane, "Menu", C, new Vector2(0, -74), new Vector2(240, 58), Ui.Paper, Ui.Ink, 28, () => { Pause(false); ShowMenu(); }); pausePane.gameObject.SetActive(paused);
        }
        RectTransform Pane(string title) { var r = Ui.Full(title, safe); var bg = Ui.Full("fond", r); bg.offsetMin = Vector2.one * -400; bg.offsetMax = Vector2.one * 400; Ui.Box(bg, new Color(.04f, .05f, .13f, .72f)); Ui.Txt(Ui.Rect("titre", r, Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, low ? 146 : 230), new Vector2(400, 90)), title, title.Length > 14 ? 50 : 64, Color.white, TextAnchor.MiddleCenter, true); return r; }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RecreEcran(float[] v);
#else
        static void RecreEcran(float[] v) { var a = Screen.safeArea; v[0] = Screen.height - a.yMax; v[1] = Screen.width - a.xMax; v[2] = a.yMin; v[3] = a.xMin; v[4] = Screen.dpi > 0 ? Screen.dpi / 160 : 1; }
#endif
        /// <summary>Garde boutons et textes hors de l'encoche et de la barre du bas, et choisit la disposition : debout, large, ou « low » (téléphone couché).</summary>
        void ApplySafe()
        {
            RecreEcran(edge); float W = Screen.width, H = Screen.height, w = W - edge[1] - edge[3], h = H - edge[0] - edge[2]; if (w < 50 || h < 50) return; var now = new Vector4(W, H, edge[0] + edge[1] * 7, edge[2] + edge[3] * 7); if (now == seen) return; bool first = seen == Vector4.zero; seen = now;
            safe.anchorMin = new Vector2(edge[3] / W, edge[2] / H); safe.anchorMax = new Vector2(1 - edge[1] / W, 1 - edge[0] / H); bool wide = w > h, l = wide && h / Mathf.Max(.5f, edge[4]) < 560; scaler.scaleFactor = l ? Mathf.Min(h / 430, w / 740) : wide ? h / 860 : Mathf.Min(w / 430, h / 700);
            if (!first && l == low) return; low = l; flashT.rectTransform.anchoredPosition = new Vector2(0, low ? 12 : 60); quizBox.anchoredPosition = new Vector2(0, low ? -26 : -124); countT.rectTransform.anchoredPosition = new Vector2(0, low ? 0 : 110); PauseUi(); if (menu) MenuUi(); if (result) showResult(); if (box) SceneUi();
        }

        void Clear() { StopScene(); if (race) Destroy(race.gameObject); race = null; if (menuWorld) Destroy(menuWorld.gameObject); menuWorld = null; parade = new Transform[0]; if (menu) Destroy(menu.gameObject); if (result) Destroy(result.gameObject); }
        void ShowMenu()
        {
            Clear(); hud.gameObject.SetActive(false); MenuUi(); Lighten(false);
            menuWorld = new GameObject("Rue du menu").AddComponent<World>(); menuWorld.Build(LevelDef.All[0], 0, 5); parade = new Transform[6]; for (int i = 0; i < 6; i++) { var v = RiderView.Create(i == 5 ? "Toi" : Race.Kids[i].n, i == 5 ? Ui.Orange : Race.Kids[i].c, menuWorld.transform); parade[i] = v.transform; }
        }
        /// <summary>Titre en haut et boutons en bas ; sur un téléphone couché, titre à gauche et boutons à droite.</summary>
        void MenuUi()
        {
            if (menu) Destroy(menu.gameObject); menu = Ui.Full("Menu", safe); Vector2 T = low ? new Vector2(0, .5f) : new Vector2(.5f, 1), P = low ? Vector2.one * .5f : T, B = low ? new Vector2(1, 0) : new Vector2(.5f, 0); float dx = low ? -216 : 0, dy = low ? 26 : 0;
            Ui.Txt(Ui.Rect("l1", menu, T, P, low ? new Vector2(160, 44) : new Vector2(-34, -46), new Vector2(400, 92)), "Récré", 96, Color.white, TextAnchor.MiddleCenter, true); Ui.Txt(Ui.Rect("l2", menu, T, P, low ? new Vector2(228, -32) : new Vector2(34, -122), new Vector2(400, 92)), "Rider", 96, Ui.Gold, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++) { int k = i; Ui.Btn(menu, Difficulty.All[i].name, B, new Vector2(dx + (i - 1) * 134, 318 + dy), new Vector2(128, 48), i == diff ? Ui.Gold : new Color(.05f, .07f, .18f, .7f), i == diff ? Ui.Ink : Color.white, 19, () => { diff = k; PlayerPrefs.SetInt("diff", k); MenuUi(); }); }
            StoryButton();
            int open = PlayerPrefs.GetInt("ouvert", 1);
            for (int i = 0; i < LevelDef.All.Length; i++) { int k = i; var l = LevelDef.All[i]; bool ok = i < open; int st = PlayerPrefs.GetInt("etoiles" + i); var b = Ui.Btn(menu, $"{i + 1}. {l.name}" + (st > 0 ? "  " + new string('*', st) : ""), B, new Vector2(dx, 252 + dy - i * 66), new Vector2(396, 58), ok ? Ui.Paper : new Color(.5f, .5f, .55f, .6f), Ui.Ink, 27, () => StartRace(k)); b.interactable = ok; }
            Ui.Btn(menu, sfx.on ? "Son : oui" : "Son : non", B, new Vector2(dx, 52 + dy * .5f), new Vector2(150, 48), new Color(.05f, .07f, .18f, .7f), Color.white, 18, () => { sfx.on = !sfx.on; PlayerPrefs.SetInt("son", sfx.on ? 1 : 0); MenuUi(); });
        }
        internal void StartRace(int li, Stage st = null)
        {
            Clear(); level = li; useless = 0; before = 0; sized = false; Lighten((st != null ? st.def : LevelDef.All[li]).night); race = new GameObject("Course").AddComponent<Race>(); race.Flash = (s, c) => { flashT.text = s; flashT.color = c; flash = 1.6f; }; race.Sound = sfx.Play; race.Burst = Burst; race.Ended = End; race.Begin(li, diff, st); stage = st; hud.gameObject.SetActive(true); flash = 0; scale = 1; camPos = race.world.track.At(0, -20, 3); camLook = race.world.track.At(0, 0, 1);
        }
        void Pause(bool on) { if (race == null || on && race.over) return; paused = on; if (on) quizBox.gameObject.SetActive(false); pausePane.gameObject.SetActive(on); pausePane.SetAsLastSibling(); }
        void OnApplicationPause(bool p) { if (p) Pause(true); }
        void OnApplicationFocus(bool f) { if (!f) Pause(true); } // appel, changement d'onglet : la course attend
        void End(bool ok)
        {
            if (stage != null) { StageEnd(ok); return; }
            hud.gameObject.SetActive(false); int place = ok ? race.me.finish : 0, stars = !ok ? 0 : Mathf.Max(0, 4 - place), total = Mathf.RoundToInt((race.score + (ok ? new[] { 0, 1000, 700, 450, 250, 120, 50 }[place] + race.me.hearts * 100 : 0)) * new[] { 1, 1.25f, 1.6f }[diff]);
            if (stars > PlayerPrefs.GetInt("etoiles" + level)) PlayerPrefs.SetInt("etoiles" + level, stars); if (stars > 0 && PlayerPrefs.GetInt("ouvert", 1) < level + 2) PlayerPrefs.SetInt("ouvert", Mathf.Min(3, level + 2)); bool record = total > PlayerPrefs.GetInt("record" + level); if (record) PlayerPrefs.SetInt("record" + level, total); PlayerPrefs.Save();
            string title = !ok ? "Abandon" : place == 1 ? "Premier !" : place + "e", text = $"Score : {total}{(record ? "  (record !)" : "")}\nÉnigmes réussies : {race.good} sur {race.world.gates.Count}\nRivaux renversés : {race.kicks}\nMeilleur combo : {race.bestCombo}\nChutes : {race.falls}"; showResult = () => ResultUi(title, text, stars > 0 && level < 2); showResult();
        }
        void ResultUi(string title, string text, bool next)
        {
            if (result) Destroy(result.gameObject); result = Pane(title); Vector2 C = Vector2.one * .5f; var card = Ui.Rect("Bilan", result, C, C, low ? new Vector2(-170, -34) : new Vector2(0, 60), low ? new Vector2(340, 230) : new Vector2(380, 230)); Ui.Box(card, Ui.Paper); Ui.Txt(Ui.Full("t", card), text, 27, Ui.Ink);
            Ui.Btn(result, "Rejouer", C, low ? new Vector2(170, 46) : new Vector2(-98, -110), new Vector2(low ? 300 : 184, 58), Ui.Gold, Ui.Ink, 28, () => StartRace(level)); Ui.Btn(result, "Menu", C, low ? new Vector2(170, -30) : new Vector2(98, -110), new Vector2(low ? 300 : 184, 58), Ui.Paper, Ui.Ink, 28, ShowMenu); if (next) Ui.Btn(result, "Parcours suivant", C, low ? new Vector2(170, -106) : new Vector2(0, -182), new Vector2(low ? 300 : 380, 58), Ui.Orange, Color.white, 28, () => StartRace(level + 1));
        }

        // ---------------------------------------------------------------- boucle
        void Update()
        {
            float rt = Mathf.Min(.05f, Time.unscaledDeltaTime); ApplySafe(); if (AutoScale) Adapt();
            if (race == null) { MenuFrame(rt); return; }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Pause(!paused); if (paused) { sfx.Ride(0, false, false, false); return; }
            if (scene != null) { SceneFrame(rt); return; }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.J)) race.Kick(race.me, -1); if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.L)) race.Kick(race.me, 1); if (Input.GetKeyDown(KeyCode.Space)) race.Hop();
            float st = (right.Down || Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1 : 0) - (left.Down || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1 : 0); bool sp = sprint.Down || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.UpArrow);
#if RECRE_BANC
            Banc.Pilot(race, ref st, ref sp);
#endif
            race.slow = Mathf.Max(0, race.slow - rt); scale = Mathf.Lerp(scale, race.slow > 0 ? .3f : 1, 1 - Mathf.Exp(-14 * rt)); race.Tick(rt * scale, st, sp); if (race == null || scene != null) return; Thrill(rt);
            Follow(rt); Hud(rt); sfx.Ride(race.me.v, race.me.air, race.me.sprint, !race.over);
        }
        /// <summary>Si l'appareil peine, réduit la finesse de l'image 3D (jamais les textes), mais seulement si cela accélère vraiment le jeu : quand c'est le processeur ou le mode économie d'énergie qui limite, la finesse est rendue.</summary>
        void Adapt()
        {
            if (Time.unscaledDeltaTime > .5f) return; frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, .05f); if ((settle -= Time.unscaledDeltaTime) > 0) return;
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!a) return; float px = Screen.width * Screen.height, min = Mathf.Clamp(Mathf.Sqrt(Mathf.Min(700000, budget * .7f) / px), .5f, 1);
            // au départ, pas plus d'environ 1,3 million de pixels en 3D (0,85 la nuit, où chaque réverbère coûte) : inutile de calculer toute la finesse d'un écran Retina
            if (!sized) { sized = true; a.renderScale = Mathf.Clamp(Mathf.Sqrt(budget / px), .5f, 1); settle = 2; return; }
            if (before > 0) { if (frame > before * .93f) { a.renderScale = previous; useless++; } before = 0; settle = 1; return; }
            if (useless < 2 && frame > 1 / 36f && a.renderScale > min + .01f) { previous = a.renderScale; before = frame; a.renderScale = Mathf.Max(min, a.renderScale - .125f); settle = 2; }
        }
        /// <summary>Sur téléphone : pas de flou de mouvement, ombres et halo plus légers. La nuit, seules les ombres proches comptent.</summary>
        void Lighten(bool night)
        {
            budget = night ? 850000 : 1300000;
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!a) return; bool tel = Application.isMobilePlatform; a.shadowDistance = night ? 16 : tel ? 32 : 45; if (!tel) return; a.mainLightShadowmapResolution = night ? 512 : 1024;
            var v = FindFirstObjectByType<Volume>().profile; if (v.TryGet<MotionBlur>(out var mb)) mb.active = false; if (v.TryGet<Bloom>(out var b)) { b.downscale.Override(BloomDownscaleMode.Quarter); b.maxIterations.Override(4); }
        }
        void Follow(float dt)
        {
            var p = race.me; var tr = race.world.track; float back = 4.3f + p.v * .055f, up = 1.75f + p.v * .018f; bool wide = Screen.width > Screen.height; if (wide) { back *= .85f; up *= .9f; }
            Vector3 want = tr.At(p.x * .82f, p.d - back, up + p.y * .5f), look = tr.At(p.x * .9f, p.d + 6.5f, 1.05f + p.y * .6f); if (p.crash > 0) { want = tr.At(p.x + 2.2f, p.d - 3, 1.1f); look = tr.At(p.x, p.d, .5f); }
            StoryCam(p, tr, ref want, ref look, dt);
            camPos = Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-(p.crash > 0 ? 3.5f : 9) * dt)); camLook = Vector3.Lerp(camLook, look, 1 - Mathf.Exp(-11 * dt)); race.shake = Mathf.Max(0, race.shake - dt); float road = p.v * .0011f; float n = Time.time * 23;
            cam.transform.position = camPos + new Vector3(Mathf.PerlinNoise(n, 0) - .5f, Mathf.PerlinNoise(0, n) - .5f, 0) * (race.shake * .8f + (p.air ? 0 : road)); cam.transform.rotation = Quaternion.LookRotation(camLook - cam.transform.position, Vector3.up) * Quaternion.Euler(0, 0, -p.steerV * 3.2f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, (wide ? 52 : 64) + Mathf.Clamp(p.v - 11, 0, 11) * 1.4f + p.effort * 2.5f + (p.boost > 0 ? 7 : 0), 1 - Mathf.Exp(-5 * dt));
        }
        void Hud(float dt)
        {
            var p = race.me; rankT.text = race.rank == 1 ? "1er" : race.rank + "e"; heartsT.text = "Pansements : " + Mathf.Max(0, p.hearts); scoreT.text = race.score + " pts"; comboT.text = race.combo > 1 ? "Combo x" + race.combo : p.draft > .6f ? "Aspiration" : ""; speedT.text = Mathf.RoundToInt(p.v * 3.6f) + " km/h"; energy.rectTransform.sizeDelta = new Vector2(76 * p.energy, 10);
            int last = race.riders.Count - 1; for (int i = 0; i < 6; i++) { bool has = i == 5 || i < last; if (dots[i].gameObject.activeSelf != has) dots[i].gameObject.SetActive(has); if (has) dots[i].anchoredPosition = new Vector2(Mathf.Clamp01(race.riders[i == 5 ? last : i].d / race.world.track.Length) * 330, 0); } countT.text = race.count > 0 ? (race.count > 3 ? "" : Mathf.CeilToInt(race.count).ToString()) : race.count > -.8f ? "Partez !" : ""; StoryHud(); flash -= dt; var c = flashT.color; c.a = Mathf.Clamp01(flash * 2.5f); flashT.color = c;
            var g = race.memo ?? race.quiz; quizBox.gameObject.SetActive(g != null); if (g == null) return; bool mem = race.memo != null, sum = g.p.kind == PuzzleKind.ExactSum; quizQ.text = mem ? "Mémorise le panneau" : sum ? g.p.text + ", ni plus, ni moins" : g.p.text; quizQ.fontSize = quizQ.text.Length > 46 ? 20 : 27;
            for (int i = 0; i < 3; i++) { ans[i].transform.parent.gameObject.SetActive(!sum || i == 1); ans[i].text = mem ? g.p.show[i] : sum ? g.sum + " / " + g.p.target : g.p.answers[i]; }
        }
        void MenuFrame(float dt)
        {
            sfx.Ride(0, false, false, false); if (!menuWorld) return; menuT += dt; var tr = menuWorld.track; float lead = 20 + menuT * 5.5f % (tr.Length - 100);
            for (int i = 0; i < parade.Length; i++) { float x = -2.6f + i % 3 * 2.4f + Mathf.Sin(menuT * .7f + i) * .3f, d = lead - i / 3 * 2.8f - i % 3 * .8f; parade[i].position = tr.At(x, d); parade[i].rotation = tr.Rot(d); parade[i].GetComponent<RiderView>().Tick(dt, 5.5f, Mathf.Cos(menuT * .7f + i) * .2f, 0, 0, false, 0, 1, Mathf.Sin(menuT * .5f + i * 2) * 30); }
            menuWorld.Tick(lead, 0, menuT); float a = Mathf.Sin(menuT * .22f); cam.transform.position = tr.At(a * 3.2f, lead + 5.2f, 1.15f + .25f * Mathf.Sin(menuT * .31f)); cam.transform.LookAt(tr.At(-.2f, lead - 1.5f, .35f)); cam.fieldOfView = Screen.width > Screen.height ? 46 : 62;
        }
    }
}
