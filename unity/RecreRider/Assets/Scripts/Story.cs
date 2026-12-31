using UnityEngine;
using UnityEngine.UI;

namespace RecreRider
{
    public enum Shot { Wide, Face, Me, Book, Crows }
    public class Line { public string who, text; public Shot shot; public string sound; public Line(string w, string t, Shot s, string snd = null) { who = w; text = t; shot = s; sound = snd; } }
    /// <summary>Une étape jouable d'un chapitre : son parcours, sa scène d'ouverture et sa scène de fin.</summary>
    public class Stage
    {
        public LevelDef def; public string goal, lostTitle, lostText; public Line[] intro, outro;
        public static readonly Stage[] Chapter1 =
        {
            new Stage
            {
                def = new LevelDef { name = "La dernière course", length = 620, gates = 2, curve = .55f, hills = .8f, density = 1.15f, sunElevation = 20, sunYaw = 215, seed = 11 }, goal = "Fais la course jusqu'au bout !", lostTitle = "Trop de chutes", lostText = "Plus de pansements ! Lina t'attend sur la ligne de départ.",
                intro = new[]
                {
                    new Line("", "Vendredi, 16 h 30. La dernière sonnerie.", Shot.Wide, "bell"),
                    new Line("Lina", "Tu as entendu ? Lundi, l'école ferme. Pour toujours.", Shot.Face),
                    new Line("Sami", "Alors une dernière course. Autour du quartier, comme avant.", Shot.Face),
                    new Line("Lina", "Et cette fois, je ne te laisse pas gagner !", Shot.Face),
                },
            },
            new Stage
            {
                def = new LevelDef { name = "Les Corbeaux", length = 900, gates = 2, curve = .9f, hills = 2f, density = 1.4f, sunElevation = 10, sunYaw = 205, seed = 29, chase = true }, goal = "Sème les Corbeaux !", lostTitle = "Ils ont le carnet !", lostText = "Frappe quand ils arrivent à ta hauteur, ou saute au dernier moment. Le sprint les distance.",
                intro = new[]
                {
                    new Line("", "Ta roue cogne une dalle descellée. Dessous, un vieux carnet.", Shot.Book, "land"),
                    new Line("Le carnet", "« À qui sait compter, lire et se souvenir : le trésor de l'école t'attend. »", Shot.Book, "memo"),
                    new Line("Lina", "Un trésor... On pourrait sauver l'école !", Shot.Face),
                    new Line("Rex", "Joli carnet. Donne-le-moi, et personne ne tombe.", Shot.Crows, "warn"),
                    new Line("Lina", "Les Corbeaux ! Ne réfléchis pas, roule !", Shot.Face),
                },
                outro = new[]
                {
                    new Line("Lina", "On les a semés ! Tu as vu ce saut ?", Shot.Face),
                    new Line("Le carnet", "« La première clé dort sous l'horloge du marché. »", Shot.Me, "memo"),
                    new Line("", "Mais au marché, quelqu'un t'attend déjà...", Shot.Wide, "heart"),
                },
            },
        };
    }

    // -------------------------------------------------------------------- règles de la poursuite
    public partial class Race
    {
        static readonly float[] CrowCap = { 14.2f, 15.1f, 15.9f }, Warning = { .95f, .75f, .58f }, Pause = { 4.6f, 3.3f, 2.4f }, Rhythm = { 7f, 3.4f, 2.6f }, Hold = { .5f, 1, 1 }; public static float Elan = 3, Tempo = .65f; float quiet; Transform book;
        public Rider Named(string n) => riders.Find(r => r.name == n);
        void Cast()
        {
            riders.Add(new Rider { name = "Lina", color = Kids[0].c, ai = true, pal = true, x = 1.7f, d = -3, basis = 12 });
            string[] n = { "Rex", "Vic", "Zed" }, m = { "Tom", "Noe", "Jade" };
            for (int i = 0; i < 3; i++) riders.Add(new Rider { name = n[i], model = m[i], color = new Color(.10f, .10f, .12f), ai = true, crow = true, x = (i == 0 ? 0 : i == 1 ? -1.35f : 1.35f), d = i == 0 ? -12.4f : -13.6f, basis = 13 + i, atkT = 5 + i * 3 });
        }
        static readonly System.Collections.Generic.Dictionary<string, Material> dark = new System.Collections.Generic.Dictionary<string, Material>();
        /// <summary>Les Corbeaux : plus grands, tout en noir.</summary>
        static void Darken(Rider r)
        {
            r.view.transform.localScale = Vector3.one * 1.13f;
            foreach (var q in r.view.GetComponentsInChildren<Renderer>())
            {
                var ms = q.sharedMaterials; for (int i = 0; i < ms.Length; i++)
                {
                    var o = ms[i]; if (!o) continue; string k = o.name; if (!(k.StartsWith("Tissu") || k.StartsWith("Jean") || k.StartsWith("Cartable") || k.StartsWith("Casque") || k.StartsWith("Basket"))) continue;
                    if (!dark.TryGetValue(k, out var d) || !d) { d = new Material(o); d.SetColor("_BaseColor", k.StartsWith("Casque") ? new Color(.70f, .04f, .03f) : new Color(.075f, .075f, .095f)); dark[k] = d; } ms[i] = d;
                }
                q.sharedMaterials = ms;
            }
        }
        /// <summary>Vitesse qui ramène un poursuivant vers la distance voulue.</summary>
        float Chase(Rider r, float d, float cap) => Mathf.Clamp(me.v + Mathf.Clamp((d - r.d) * 1.3f, -7, 6), 0, cap);
        void ThinkCrow(Rider r, float dt)
        {
            int i = riders.IndexOf(r) - 1; r.atkT -= dt; float cap = CrowCap[di] + (r.atk > 0 ? Elan : 0);
            if (escaped || over) { r.atk = 0; r.want = Chase(r, me.d - 70, cap); r.steer = 0; return; }
            float far = me.d - r.d - 7; if (far > 0) cap += far * .45f; if (far > 13) r.d = me.d - 20;                       // jamais hors course : semés un instant, ils reviennent vite
            if (r.crash > 0) { r.atk = 0; r.atkT = Mathf.Max(r.atkT, Pause[di]); return; }
            float want;
            if (r.atk == 0)
            {
                want = me.d - (me.crash > 0 ? 1.4f : i == 2 ? 8.4f : 4.2f + i); r.tx = i == 2 ? me.x * .4f : me.x * .6f + (i * 2 - 1) * 2.1f; // jamais entre la caméra et le joueur
                foreach (var o in world.obs) { float dd = o.d - r.d; if (dd < 1 || dd > 16 || o.kind == ObKind.Ramp || o.kind == ObKind.Puddle) continue; if (Mathf.Abs(o.x - r.x) < o.r + .7f) { r.tx = o.x > 0 ? o.x - o.r - 1.4f : o.x + o.r + 1.4f; break; } }
                int busy = 0; foreach (var t in riders) if (t.crow && t.atk > 0) busy++; bool gate = world.gates.Exists(g => !g.done && g.d - me.d < 26 && g.d > me.d);
                if ((r.atkT <= 0 || quiet > Rhythm[di] * Tempo) && busy < (di == 2 ? 2 : 1) && me.crash <= 0 && me.inv <= 0 && !gate && me.d > 30 && me.d < world.track.Length - 120)
                { r.atk = 1; quiet = 0; r.atkT = 5; r.side = r.x < me.x ? -1 : 1; if (Mathf.Abs(me.x + r.side * 1.4f) > Track.MaxX) r.side = -r.side; }
            }
            else
            {
                want = me.d + .15f; if (Mathf.Abs(me.x + r.side * 1.4f) > Track.MaxX + .3f) r.side = -r.side; r.tx = me.x + r.side * 1.4f;
                if (r.atk == 1) { if (Mathf.Abs(r.d - me.d) < 1.1f && Mathf.Abs(r.x - me.x) < 1.9f) { r.atk = 2; r.atkT = Warning[di]; Sound("warn", 1); Flash(r.name + (r.side < 0 ? " à gauche !" : " à droite !"), new Color(1, .45f, .35f)); } else if (r.atkT <= 0) { r.atk = 0; r.atkT = 1.5f; } }
                else if (r.atkT <= 0)
                {
                    r.kickCd = 0; Kick(r, r.side < 0 ? 1 : -1); r.atk = 0; r.atkT = Pause[di] * Random.Range(.8f, 1.3f);
                    if (me.crash <= 0 && me.inv <= 0) { dodges++; slow = .28f; Score(200, 1, "Esquive !"); Sound("near", 1); }
                }
            }
            r.want = Chase(r, want, cap); r.steer = Mathf.Clamp((r.tx - r.x) / 1.1f, -1, 1);
        }
        /// <summary>Danger ressenti (0 à 1) et prise des Corbeaux sur le carnet : à 1, ils l'arrachent.</summary>
        void Pressure(float dt)
        {
            warn = 0; quiet += dt; if (escaped || me.finish > 0) { grip = Mathf.MoveTowards(grip, 0, dt); danger = Mathf.MoveTowards(danger, 0, dt); return; }
            if (over) return; int close = 0; float near = 0;
            foreach (var r in riders)
            {
                if (!r.crow || r.crash > 0) continue; float gap = Mathf.Abs(me.d - r.d); near = Mathf.Max(near, 1 - Mathf.Clamp01((gap - 1) / 9)); if (gap < 2.6f && Mathf.Abs(r.x - me.x) < 2.6f) close++; if (r.atk == 2) warn |= r.side < 0 ? 1 : 2;
            }
            grip = Mathf.Clamp01(grip + (close > 0 ? close * (me.crash > 0 ? .13f : .07f) * Hold[di] : -.06f) * dt); danger = Mathf.MoveTowards(danger, Mathf.Clamp01(near * .7f + grip * .6f), dt * 1.4f);
            if (me.d > world.track.Length - 62) Escape();              // tremplin manqué : la poursuite s'arrête quand même
            else if (grip >= 1) { over = true; endT = 1.7f; slow = .8f; Sound("bad", 1); Flash("Rex arrache le carnet !", new Color(1, .5f, .4f)); }
        }
        void Escape()
        {
            escaped = true; warn = 0; Sound("win", .5f); if (me.air) { hero = 1.9f; slow = 1.3f; Flash("ENVOLE-TOI !", new Color(1, .84f, .3f)); }
            foreach (var t in riders) if (t.crow) { Fall(t, t.x < 0 ? -1 : 1); t.crash = 3; Burst(world.track.At(t.x, t.d, 1), new Color(1, .8f, .4f), 14); } Sound("crash", .8f);
        }
        /// <summary>Pose tout le monde sans faire avancer la course, pour les scènes.</summary>
        public void Pose(float dt, string speaker)
        {
            foreach (var r in riders) { var t = r.view.transform; t.position = world.track.At(r.x, r.d); t.rotation = world.track.Rot(r.d); float look = r.name == speaker ? 0 : Mathf.Sin(time * .6f + r.x * 3) * 24; r.view.Tick(dt, 0, 0, 0, 0, false, 0, 1, look); }
            time += dt; world.Tick(me.d, me.x, time);
        }
        public Vector3 Book()
        {
            if (!book)
            {
                book = new GameObject("Carnet").transform; book.SetParent(transform, false); book.position = world.track.At(me.x + .75f, me.d + 1.3f, .03f); book.rotation = Quaternion.Euler(0, 24, 0);
                void Part(string mat, Vector3 p, Vector3 s) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(book, false); g.transform.localPosition = p; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = World.Mat(mat); }
                Part("Cartable8a4a2a", new Vector3(0, 0, 0), new Vector3(.23f, .012f, .31f)); Part("Menuiserie", new Vector3(.004f, .022f, 0), new Vector3(.21f, .034f, .29f)); Part("Cartable8a4a2a", new Vector3(0, .045f, 0), new Vector3(.23f, .012f, .31f)); Part("Cartable8a4a2a", new Vector3(-.112f, .022f, 0), new Vector3(.012f, .056f, .31f)); Part("Alu", new Vector3(.07f, .053f, 0), new Vector3(.03f, .006f, .05f)); Part("Sangle", new Vector3(.07f, .052f, 0), new Vector3(.016f, .004f, .31f));
            }
            return book.position;
        }
        public void HideBook() { if (book) book.gameObject.SetActive(false); }
    }

    // -------------------------------------------------------------------- scènes, tension et enchaînement
    public partial class Game
    {
        Stage stage; Line[] scene; int step, line, storyScore, storyKicks, storyDodges, storyPlace; float lineT, fade, beat, streak, goT; System.Action sceneDone; RectTransform box; Text whoT, sayT, moreT; Image veil, edgeL, edgeR, curtain, gripFill; RectTransform gripBar; ParticleSystem wind; Rider speaker;

        static Sprite Glow(bool side)
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = (x + .5f) / n, v = (y + .5f) / n, a = side ? (1 - u) * (1 - u) : Mathf.Clamp01((new Vector2(u - .5f, v - .5f).magnitude - .38f) / .36f); t.SetPixel(x, y, new Color(1, 1, 1, a)); }
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * .5f);
        }
        Image Overlay(string n, Transform p, Sprite s) { var r = Ui.Full(n, p); var i = r.gameObject.AddComponent<Image>(); i.sprite = s; i.raycastTarget = false; i.color = Color.clear; return i; }
        void BuildStoryUi()
        {
            var cv = safe.parent; veil = Overlay("Danger", cv, Glow(false)); veil.transform.SetAsFirstSibling(); var g = Glow(true);
            edgeL = Overlay("Alerte gauche", cv, g); edgeL.rectTransform.anchorMax = new Vector2(.34f, 1); edgeL.transform.SetSiblingIndex(1); edgeR = Overlay("Alerte droite", cv, g); edgeR.rectTransform.anchorMin = new Vector2(.66f, 0); edgeR.transform.localScale = new Vector3(-1, 1, 1); edgeR.transform.SetSiblingIndex(2);
            curtain = Overlay("Rideau", cv, null); Vector2 T = new Vector2(.5f, 1);
            gripBar = Ui.Rect("Prise", hud, T, T, new Vector2(-22, -26), new Vector2(330, 12)); Ui.Box(gripBar, new Color(0, 0, 0, .5f)); gripFill = Ui.Box(Ui.Rect("p", gripBar, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(0, 12)), new Color(.93f, .16f, .10f)); gripBar.gameObject.SetActive(false);
            wind = new GameObject("Filets de vitesse").AddComponent<ParticleSystem>(); wind.Stop(); var m = wind.main; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 80; var e = wind.emission; e.enabled = false; var r = wind.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 1; r.sharedMaterial = World.Mat("Particule");
        }
        void StoryButton()
        {
            int s = Mathf.Clamp(PlayerPrefs.GetInt("aventure"), 0, Stage.Chapter1.Length - 1); Vector2 a = low ? new Vector2(0, .5f) : new Vector2(.5f, 0), p = low ? new Vector2(194, -122) : new Vector2(0, 396);
            Ui.Btn(menu, s > 0 ? "Continuer l'aventure" : "Commencer l'aventure", a, p, new Vector2(low ? 330 : 396, 72), Ui.Orange, Color.white, 34, () => StartStory(s));
        }
        internal void StartStory(int s, bool retry = false)
        {
            if (s == 0) storyScore = storyKicks = storyDodges = 0; step = s; var st = Stage.Chapter1[s]; StartRace(0, st); fade = 1; PlayerPrefs.SetInt("aventure", s);
            var say = retry ? new[] { st.intro[st.intro.Length - 1] } : st.intro; if (!retry && s == 1 && storyPlace > 0) { say = new Line[st.intro.Length + 1]; st.intro.CopyTo(say, 1); say[0] = new Line("Lina", storyPlace == 1 ? "D'accord, tu m'as battue. Bien joué !" : "Encore raté ! Mais tu roules de mieux en mieux.", Shot.Face); storyPlace = 0; }
            Play(say, () => { race.HideBook(); hud.gameObject.SetActive(true); flashT.text = st.goal; flashT.color = Ui.Gold; flash = 2.4f; if (st.def.chase) { race.me.v = 9; race.lookBack = 1.15f; race.Sound("crash", .5f); } });
        }
        void Play(Line[] lines, System.Action done)
        {
            scene = lines; sceneDone = done; line = -1; hud.gameObject.SetActive(false); Paint(veil, Color.clear); Paint(edgeL, Color.clear); Paint(edgeR, Color.clear); SceneUi(); Next();
        }
        void SceneUi()
        {
            if (box) Destroy(box.gameObject); box = Ui.Full("Scène", safe); var tap = box.gameObject.AddComponent<Image>(); tap.color = Color.clear; var b = box.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(Tap);
            var card = Ui.Rect("Bulle", box, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, low ? 14 : 34), new Vector2(low ? 600 : 404, low ? 124 : 168)); Ui.Box(card, new Color(.05f, .07f, .16f, .90f)).raycastTarget = false;
            whoT = Ui.Txt(Ui.Rect("Nom", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(340, 32)), "", 27, Ui.Gold, TextAnchor.UpperLeft); sayT = Ui.Txt(Ui.Rect("Texte", card, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(low ? 560 : 364, 90)), "", 27, Color.white, TextAnchor.UpperLeft);
            moreT = Ui.Txt(Ui.Rect("Suite", card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 6), new Vector2(240, 24)), "Touche pour continuer", 17, new Color(1, 1, 1, .6f), TextAnchor.LowerRight);
            Ui.Btn(box, "Passer", Vector2.one, new Vector2(-54, -32), new Vector2(92, 46), new Color(.05f, .07f, .18f, .62f), Color.white, 20, EndScene); if (line >= 0) { whoT.text = scene[line].who; sayT.rectTransform.anchoredPosition = new Vector2(0, whoT.text == "" ? -24 : -44); }
        }
        void Tap() { if (scene == null) return; if (lineT * 42 < scene[line].text.Length) lineT = 99; else Next(); }
        void Next()
        {
            if (++line >= scene.Length) { EndScene(); return; } var l = scene[line]; lineT = 0; whoT.text = l.who; if (l.sound != null) sfx.Play(l.sound, .8f); var who = race.Named(l.who); sayT.rectTransform.anchoredPosition = new Vector2(0, l.who == "" ? -24 : -44); speaker = l.shot == Shot.Me ? race.me : who ?? race.me;
        }
        void StopScene() { scene = null; if (Fill) Fill.enabled = false; if (box) Destroy(box.gameObject); box = null; stage = null; if (veil) { Paint(veil, Color.clear); Paint(edgeL, Color.clear); Paint(edgeR, Color.clear); Paint(curtain, Color.clear); } if (gripBar) gripBar.gameObject.SetActive(false); if (sfx) sfx.chaseLevel = sfx.tension = 0; }
#if RECRE_BANC
        internal void Figer(int n) { if (scene == null) return; while (line < n && line < scene.Length - 1) Next(); lineT = Mathf.Min(Mathf.Max(lineT, 2.5f), 3); fade = 0; }
#endif
        internal void EndScene() { if (Fill) Fill.enabled = false; var done = sceneDone; scene = null; sceneDone = null; if (box) Destroy(box.gameObject); box = null; done?.Invoke(); }
        static Transform Head(Rider r) { foreach (var t in r.view.GetComponentsInChildren<Transform>()) if (t.name == "head") return t; return r.view.transform; }
        void SceneFrame(float dt)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { Tap(); if (scene == null) return; }
            var l = scene[line]; lineT += dt; int n = Mathf.Min(l.text.Length, (int)(lineT * 42)); if (sayT.text.Length != n || n == 0) sayT.text = l.text.Substring(0, n); moreT.enabled = n == l.text.Length; Curtain(dt);
            if (race.over) race.Tick(dt, 0, false); else race.Pose(dt, l.who); if (race == null || scene == null) return;
            sfx.Ride(race.over ? race.me.v : 0, false, false, race.over); sfx.chaseLevel = Mathf.MoveTowards(sfx.chaseLevel, 0, dt); var tr = race.world.track; var m = race.me; float t = Mathf.Min(lineT, 6), fov = 40; Vector3 at, look;
            switch (l.shot)
            {
                case Shot.Book: look = race.Book(); at = look + tr.Rot(m.d) * new Vector3(-.42f + t * .03f, .78f - t * .03f, -.62f); if (low) look -= tr.Rot(m.d) * new Vector3(0, 0, .16f); fov = low ? 46 : 36; break;
                case Shot.Crows: at = low ? tr.At(.9f - t * .08f, m.d - 4.1f - t * .12f, .62f) : tr.At(.5f - t * .05f, m.d - 2.2f - t * .12f, .7f); look = tr.At(0, m.d - 8.8f, low ? 1.22f : .75f); fov = low ? 44 : 47; break;
                case Shot.Wide: at = tr.At(5.3f, m.d + 7.5f - t * .25f, 2.5f); look = tr.At(-.4f, m.d + 1.5f, .9f); fov = 52; break;
                default: { var h = Head(speaker).position; var q = tr.Rot(speaker.d); look = h + Vector3.up * .02f - q * Vector3.right * .04f; at = h + q * new Vector3(.52f - t * .025f, .04f, 1.25f - t * .03f); break; }
            }
            LightFace(at, look, l.shot); cam.transform.position = camPos = at; camLook = look; cam.transform.rotation = Quaternion.LookRotation(look - at, Vector3.up); cam.fieldOfView = Screen.width > Screen.height ? fov * .8f : fov * 1.15f;
        }
        /// <summary>Lumière douce près de la caméra pendant les scènes : les visages restent lisibles à contre-jour.</summary>
        Light Fill; public static float FillPower = 1;
        void LightFace(Vector3 at, Vector3 look, Shot shot)
        {
            if (!Fill) { Fill = new GameObject("Lumière de scène").AddComponent<Light>(); Fill.type = LightType.Point; Fill.shadows = LightShadows.None; Fill.color = new Color(1, .90f, .78f); }
            float d = (look - at).magnitude; Fill.enabled = shot != Shot.Wide; Fill.range = d * 2.6f + 1.5f; Fill.intensity = FillPower * 1.6f * d * d; Fill.transform.position = at + Vector3.up * (d * .35f) + cam.transform.right * (d * .3f);
        }
        void Curtain(float dt) { fade = Mathf.MoveTowards(fade, 0, dt * 1.4f); Paint(curtain, new Color(0, 0, 0, fade)); }
        /// <summary>Un voile invisible n'est pas dessiné : cela compte sur un téléphone.</summary>
        static void Paint(Image i, Color c) { i.enabled = c.a > .004f; i.color = c; }

        /// <summary>Caméra d'action : regard en arrière au départ de la poursuite, vue de côté pendant le grand saut, secousse avec le danger.</summary>
        void StoryCam(Rider p, Track tr, ref Vector3 want, ref Vector3 look, float dt)
        {
            if (stage == null) return; race.lookBack -= dt; race.hero -= dt;
            if (race.lookBack > 0) { want = tr.At(p.x * .5f + 1.1f, p.d + 4.6f, 1.15f); look = tr.At(p.x * .5f, p.d - 3, 1.05f); camPos = want; camLook = look; if (race.lookBack - dt <= 0) { camPos = tr.At(p.x, p.d - 5, 2); camLook = tr.At(p.x, p.d + 6, 1); } }
            else if (race.hero > 0) { want = tr.At(p.x + (p.x > 0 ? -4.4f : 4.4f), p.d + 3.4f, 2.4f + p.y * .3f); look = tr.At(p.x, p.d - .4f, 1 + p.y); }
            else if (stage.def.chase) race.shake = Mathf.Max(race.shake, race.danger * .055f);
        }
        /// <summary>Cœur qui bat, bords rouges, alerte du côté de l'attaque et filets de vitesse.</summary>
        void Thrill(float dt)
        {
            Curtain(dt); var p = race.me; float fast = Mathf.Clamp01((p.v - 13.5f) / 7);
            if (fast > 0 && !p.air && race.lookBack <= 0 && race.hero <= 0) { streak += dt * fast * 55; while (streak > 1) { streak--; var c = cam.transform; float a = Random.value * 6.283f, q = Random.Range(1.6f, 3.4f); wind.Emit(new ParticleSystem.EmitParams { position = c.position + c.forward * 11 + (c.right * Mathf.Cos(a) + c.up * Mathf.Sin(a)) * q, velocity = -c.forward * 24, startLifetime = .34f, startSize = .022f, startColor = new Color(1, 1, 1, .20f + .2f * fast) }, 1); } }
            if (stage == null) return; bool chase = stage.def.chase; sfx.chaseLevel = Mathf.MoveTowards(sfx.chaseLevel, chase && !race.over && !race.escaped ? 1 : 0, dt * 1.5f); sfx.tension = race.danger;
            if (!chase || result) { Paint(veil, Color.clear); Paint(edgeL, Color.clear); Paint(edgeR, Color.clear); return; } beat -= dt * Mathf.Lerp(1.1f, 2.6f, race.danger); if (beat <= 0) { beat = 1; if (race.danger > .3f && !race.over) race.Sound("heart", .45f + .55f * race.danger); }
            Paint(veil, new Color(.80f, .04f, .02f, race.danger * (.10f + .30f * beat * beat))); float w = .45f + .4f * Mathf.Sin(Time.unscaledTime * 26); Paint(edgeL, new Color(1, .15f, .05f, (race.warn & 1) != 0 ? w : 0)); Paint(edgeR, new Color(1, .15f, .05f, (race.warn & 2) != 0 ? w : 0));
        }
        void StoryHud()
        {
            bool chase = stage != null && stage.def.chase; if (gripBar.gameObject.activeSelf != chase) gripBar.gameObject.SetActive(chase); rankT.rectTransform.sizeDelta = new Vector2(chase ? 260 : 140, 60); if (!chase) return;
            rankT.text = Mathf.Max(0, Mathf.CeilToInt(race.world.track.Length - race.me.d)) + " m"; gripFill.rectTransform.sizeDelta = new Vector2(330 * race.grip, 12); if (race.count > -.8f) countT.text = "";
        }
        void StageEnd(bool ok)
        {
            hud.gameObject.SetActive(false); Paint(veil, Color.clear); Paint(edgeL, Color.clear); Paint(edgeR, Color.clear); sfx.chaseLevel = 0; var st = stage;
            if (!ok) { showResult = () => StoryCard(st.lostTitle, st.lostText, "Réessayer", () => StartStory(step, true)); showResult(); return; }
            storyScore += race.score + race.me.hearts * 100; storyKicks += race.kicks; storyDodges += race.dodges; storyPlace = race.me.finish; race.Named("Lina").finish = Mathf.Max(1, race.Named("Lina").finish);
            if (step + 1 < Stage.Chapter1.Length) { StartStory(step + 1); return; }
            PlayerPrefs.SetInt("aventure", 0); PlayerPrefs.SetInt("chapitre1", 1); bool record = storyScore > PlayerPrefs.GetInt("chapitre1score"); if (record) PlayerPrefs.SetInt("chapitre1score", storyScore); PlayerPrefs.Save(); var L = race.Named("Lina"); L.d = race.me.d + .6f; L.x = race.me.x + (race.me.x > 0 ? -1.6f : 1.6f);
            Play(st.outro, () => { showResult = () => StoryCard("Chapitre 1 terminé", $"Score : {storyScore}{(record ? "  (record !)" : "")}\nRivaux renversés : {storyKicks}\nEsquives : {storyDodges}\n\nÀ suivre : Le marché", "Rejouer", () => StartStory(0)); showResult(); });
        }
        void StoryCard(string title, string text, string again, System.Action go)
        {
            if (result) Destroy(result.gameObject); result = Pane(title); Vector2 C = Vector2.one * .5f; var card = Ui.Rect("Bilan", result, C, C, low ? new Vector2(-170, -34) : new Vector2(0, 60), low ? new Vector2(340, 230) : new Vector2(380, 230)); Ui.Box(card, Ui.Paper); var t = Ui.Full("t", card); t.offsetMin = new Vector2(16, 8); t.offsetMax = new Vector2(-16, -8); Ui.Txt(t, text, 26, Ui.Ink);
            Ui.Btn(result, again, C, low ? new Vector2(170, 30) : new Vector2(-98, -110), new Vector2(low ? 300 : 184, 58), Ui.Gold, Ui.Ink, 28, go); Ui.Btn(result, "Menu", C, low ? new Vector2(170, -46) : new Vector2(98, -110), new Vector2(low ? 300 : 184, 58), Ui.Paper, Ui.Ink, 28, ShowMenu);
        }
    }
}
