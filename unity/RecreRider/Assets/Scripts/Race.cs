using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RecreRider
{
    public class Rider
    {
        public string name; public bool ai; public RiderView view; public Color color;
        public float x, d, y, vy, v, steer, steerV, crash, inv, kick, kickDir, kickCd, boost, wobble, think, tx, basis, aggr, draft; public int fallDir = 1, finish, hearts = 3, gate = -1, lane, atk; public string model; public bool air, sprint, tired, crow, pal; public float want, atkT, side; public float energy = .6f, effort; // effort : 0 assis, 1 en danseuse, toujours progressif
    }
    [System.Serializable] public class Difficulty
    {
        public string name; public float min, max, aggr, brain; public bool punish;
        public static readonly Difficulty[] All = { new Difficulty { name = "Facile", min = 10.4f, max = 11.6f, aggr = .25f, brain = .45f }, new Difficulty { name = "Normal", min = 11.4f, max = 12.8f, aggr = .5f, brain = .62f }, new Difficulty { name = "Cerveau en feu", min = 12.3f, max = 13.8f, aggr = .85f, brain = .82f, punish = true } };
    }

    /// <summary>Règles de la course. Portage des réglages de la version web, plus l'aspiration, le bond et le compte juste.</summary>
    public partial class Race : MonoBehaviour
    {
        public World world; public Rider me; public readonly List<Rider> riders = new List<Rider>(); public Difficulty diff; public LevelDef level;
        public float count = 3.4f, time, comboT; public int score, combo, bestCombo, kicks, falls, good, rank = 6; public bool over, won; public Gate quiz, memo; public float memoT;
        public System.Action<string, Color> Flash; public System.Action<bool> Ended; public System.Action<string, float> Sound; public System.Action<Vector3, Color, int> Burst;
        public float shake, slow; int order; float endT = -1, hopCharge;
        public static readonly (string n, Color c)[] Kids = { ("Lina", new Color(.91f, .36f, .10f)), ("Tom", new Color(.18f, .55f, .68f)), ("Sami", new Color(.40f, .68f, .06f)), ("Jade", new Color(.55f, .18f, .64f)), ("Noe", new Color(.93f, .62f, .08f)) };
        public static int Seed;     // 0 : parcours différent à chaque course
        public Stage stage; public int di, dodges, warn; public float grip, danger, hero, lookBack; public bool escaped;
        float Mult => 1 + Mathf.Min(3, combo / 3 * .5f);

        public void Begin(int li, int di, Stage st = null)
        {
            stage = st; this.di = di; level = st != null ? st.def : LevelDef.All[li]; diff = Difficulty.All[di]; world = new GameObject("Monde").AddComponent<World>(); world.transform.SetParent(transform, false); world.Build(level, di, Seed != 0 ? Seed : System.Environment.TickCount); if (Seed != 0) Random.InitState(Seed);
            if (st != null && st.def.chase) Cast(); else for (int i = 0; i < Kids.Length; i++) riders.Add(new Rider { name = Kids[i].n, color = Kids[i].c, ai = true, x = -3.4f + i % 3 * 3.4f + i / 3 * 1.7f, d = -6 - i / 3 * 3.2f, basis = Random.Range(diff.min, diff.max), aggr = diff.aggr * Random.Range(.7f, 1.3f), kickCd = Random.Range(1f, 2f) });
            me = new Rider { name = "Toi", color = new Color(1, .30f, .08f), x = 0, d = -12.5f }; riders.Add(me);
            foreach (var r in riders) { r.tx = r.x; r.view = RiderView.Create(r.model ?? r.name, r.color, transform); if (r.crow) Darken(r); }
            if (st != null && st.def.chase) { me.d = -4; count = .01f; }
        }
        public void Kick(Rider r, int dir)
        {
            if (r.kick > 0 || r.kickCd > 0 || r.crash > 0 || r.finish > 0 || count > 0 || r.air) return;
            r.kick = .34f; r.kickDir = dir; r.kickCd = r.ai ? Random.Range(1.1f, 2.2f) : .45f; if (r == me) Sound("kick", 1);
            foreach (var t in riders)
            {
                float dx = (t.x - r.x) * dir; if (t == r || t.pal || r.crow && t.crow || t.crash > 0 || t.inv > 0 || t.finish > 0 || t.air || dx < .3f || dx > 1.9f || Mathf.Abs(t.d - r.d) > 1.5f) continue;
                Fall(t, dir); t.x += dir * .5f; Burst(world.track.At(t.x, t.d, 1), new Color(1, .85f, .5f), 18);
                if (r == me) { kicks++; grip = Mathf.Max(0, grip - .25f); Score(150, 1, "Bam ! " + t.name + " au tapis"); Sound("hit", 1); shake = .3f; slow = .55f; } else if (t == me) Hurt(r.name + " t'a fait tomber !"); break;
            }
        }
        public void Hop() { if (me.air || me.crash > 0 || count > 0 || me.energy < .12f) return; me.energy -= .12f; me.air = true; me.vy = 5.1f; Sound("jump", .7f); }
        void Fall(Rider r, int dir) { r.crash = 1.5f; r.inv = 2.9f; r.fallDir = dir == 0 ? 1 : dir; r.boost = 0; r.air = false; r.y = 0; }
        void Hurt(string msg) { me.hearts--; falls++; combo = 0; shake = .5f; Sound("crash", 1); Flash(msg, new Color(1, .7f, .62f)); if (me.hearts <= 0) { over = true; endT = 1.6f; } }
        void Score(int n, int c, string label) { score += Mathf.RoundToInt(n * Mult); if (c > 0) { combo += c; comboT = 5; bestCombo = Mathf.Max(bestCombo, combo); } if (label != null) Flash(label, Color.white); }

        /// <param name="steer">-1 à 1.</param>
        public void Tick(float dt, float steer, bool sprint)
        {
            time += dt; int before = Mathf.CeilToInt(count); if (count > -1) { count -= dt; if (Mathf.CeilToInt(count) != before && before > 0) Sound(before > 1 ? "tick" : "bell", 1); }
            bool go = count <= 0; me.steer = go ? steer : 0; if (me.energy <= .001f) me.tired = true; else if (!sprint || me.energy > .25f) me.tired = me.tired && me.energy < .08f; me.sprint = go && sprint && !me.tired && me.crash <= 0 && me.finish == 0; me.energy = Mathf.Clamp01(me.energy + (me.sprint ? -.30f : .035f + .22f * me.draft) * dt);
            if (go) { foreach (var r in riders) if (r.ai) Think(r, dt); }
            foreach (var r in riders) Move(r, dt, go);
            if (go && stage != null && stage.def.chase) Pressure(dt); if (go) { Contacts(); Obstacles(dt); Gates(dt); Pickups(); }
            if (comboT > 0 && (comboT -= dt) <= 0) combo = 0;
            rank = 1; foreach (var r in riders) if (r != me && (r.finish > 0 && (me.finish == 0 || r.finish < me.finish) || r.finish == 0 && me.finish == 0 && r.d > me.d)) rank++;
            world.Tick(me.d, me.x, time); if (endT > 0 && (endT -= dt) <= 0) Ended(won);
        }
        void Think(Rider r, float dt)
        {
            r.kickCd -= dt; r.think -= dt; if (r.crow) { ThinkCrow(r, dt); return; } if (r.pal) r.want = Chase(r, me.d + 7, 19); if (r.think <= 0) { r.tx = Random.Range(-4.6f, 4.6f); r.think = Random.Range(1f, 2.5f); }
            int gi = world.gates.FindIndex(g => g.d > r.d && g.d - r.d < 70 && g.p.kind != PuzzleKind.ExactSum);
            if (gi >= 0) { if (r.gate != gi) { r.gate = gi; r.lane = Random.value < diff.brain ? world.gates[gi].p.correct : Random.Range(0, 3); } r.tx = World.Lanes[r.lane] + Mathf.Sin(r.basis * 40) * .7f; r.think = .3f; }
            else
            {
                foreach (var o in world.obs) { float dd = o.d - r.d; if (dd < 1.5f || dd > 24 || o.kind == ObKind.Ramp) continue; if (Mathf.Abs(o.x - r.x) < o.r + .8f) { r.tx = o.x > 0 ? o.x - o.r - 1.5f : o.x + o.r + 1.5f; r.think = .5f; break; } }
                foreach (var t in riders)
                {
                    if (t == r || r.pal || t.crash > 0 || t.finish > 0) continue; float dx = t.x - r.x, dd = Mathf.Abs(t.d - r.d), want = t == me ? r.aggr : r.aggr * .3f;
                    if (dd < 6 && Mathf.Abs(dx) < 5 && Random.value < want * dt * 2) { r.tx = t.x - Mathf.Sign(dx) * 1.3f; r.think = .5f; }
                    if (dd < 1.4f && Mathf.Abs(dx) > .5f && Mathf.Abs(dx) < 1.8f && r.kickCd <= 0 && Random.value < want * dt * 6) { Kick(r, (int)Mathf.Sign(dx)); break; }
                }
            }
            r.steer = Mathf.Clamp((r.tx - r.x) / 1.2f, -1, 1);
        }
        void Move(Rider r, float dt, bool go)
        {
            r.kick = Mathf.Max(0, r.kick - dt); r.inv = Mathf.Max(0, r.inv - dt); r.wobble = Mathf.Max(0, r.wobble - dt); r.boost = Mathf.Max(0, r.boost - dt); if (!r.ai) r.kickCd -= dt;
            // aspiration : rouler juste derrière un autre recharge le sprint et fait gagner un peu de vitesse
            bool drafting = false; Rider near = null; float nd = 4; foreach (var o in riders) { if (o == r) continue; float dd = o.d - r.d; if (o.crash <= 0 && dd > 1.6f && dd < 6 && Mathf.Abs(o.x - r.x) < .8f) drafting = true; if (Mathf.Abs(dd) < nd) { nd = Mathf.Abs(dd); near = o; } }
            r.draft = Mathf.MoveTowards(r.draft, go && drafting ? 1 : 0, dt * 2);
            // on se lève et on se rassied en douceur ; quand l'énergie s'épuise, l'effort retombe avant la fin
            float want = !go || r.crash > 0 ? 0 : r.ai ? Mathf.InverseLerp(13.4f, 15.6f, r.v) : r.sprint ? Mathf.Clamp01(.35f + r.energy / .18f * .65f) : 0; r.effort = Mathf.MoveTowards(r.effort, want, dt / (want > r.effort ? .6f : .9f));
            float gap = r.d - me.d, target = !go ? 0 : r.finish > 0 ? 4 : r.crow || r.pal ? r.want : r.ai ? r.basis * (gap > 40 ? .9f : gap < -40 ? 1.13f : 1) : Mathf.Lerp(12.6f, 17.5f, Mathf.SmoothStep(0, 1, r.effort)); target = target * (1 - world.track.Slope(r.d) * 1.6f) + r.draft * (r.ai ? .4f : 1.3f) + (r.boost > 0 ? 5 * Mathf.Min(1, r.boost) : 0); if (r.wobble > 0) target *= .72f;
            if (r.crash > 0) { r.crash -= dt; r.v = Mathf.Max(0, r.v - 14 * dt); r.steerV = 0; }
            else { r.v += Mathf.Clamp(target - r.v, -(r.ai || r.wobble > 0 || r.finish > 0 ? 9 : 3.2f) * dt, (r.boost > 0 || r.crow || r.pal ? 9 : 4.5f) * dt); float st = r.steer + (r.wobble > 0 ? Mathf.Sin(time * 16 + r.d) * 1.1f : 0); r.steerV = Mathf.Lerp(r.steerV, st, 1 - Mathf.Exp(-(r.ai ? 6 : 9) * dt)); r.x += r.steerV * 5.8f * Mathf.Clamp01(r.v / 6) * dt; }
            r.x = Mathf.Clamp(r.x, -Track.MaxX, Track.MaxX); r.d += r.v * dt;
            if (r.air) { r.vy -= 17 * dt; r.y += r.vy * dt; if (r == me) hopCharge += dt; if (r.y <= 0) { r.y = 0; r.air = false; if (r == me) { Sound("land", .8f); shake = .14f; if (hopCharge > .85f) Score(Mathf.RoundToInt(hopCharge * 200), 1, $"Saut de {hopCharge:0.0} s !"); hopCharge = 0; } } }
            if (r.finish == 0 && r.d >= world.track.Length) { r.finish = ++order; if (r == me && !over) { over = won = true; endT = 2.2f; Sound("win", 1); Burst(world.track.At(me.x, me.d, 2), new Color(1, .8f, .25f), 60); } }
            var t = r.view.transform; t.position = world.track.At(r.x, r.d, r.y); var fwd = world.track.Rot(r.d) * Quaternion.Euler(0, r.steerV * 9, 0); t.rotation = fwd;
            float look = r.steerV * 14 + (near != null ? Mathf.Clamp((near.x - r.x) * 11, -45, 45) * (Mathf.Sin(time * .9f + r.basis) > .2f ? 1 : 0) : 0);
            r.view.Tick(dt, r.v, r.steerV, r.kick > 0 ? r.kickDir * Mathf.Sin((1 - r.kick / .34f) * Mathf.PI) : 0, r.effort, r.air, r.crash, r.fallDir, look);
        }
        void Contacts()
        {
            for (int i = 0; i < riders.Count; i++) for (int j = i + 1; j < riders.Count; j++)
            { var a = riders[i]; var b = riders[j]; float dx = b.x - a.x; if (Mathf.Abs(dx) < .72f && Mathf.Abs(b.d - a.d) < 1.5f && Mathf.Abs(a.y - b.y) < .8f) { float p = (.72f - Mathf.Abs(dx)) / 2 * (dx < 0 ? -1 : 1); a.x -= p; b.x += p; if (b.d > a.d) a.v *= .985f; else b.v *= .985f; } }
        }
        void Obstacles(float dt)
        {
            foreach (var o in world.obs)
            {
                float rel = o.d - me.d; bool vis = rel > -20 && rel < 200; if (o.t.gameObject.activeSelf != vis) o.t.gameObject.SetActive(vis); if (!vis) continue;
                bool mover = o.kind == ObKind.Dog || o.kind == ObKind.Ball || o.kind == ObKind.Car;
                if (mover && !o.on && rel > 0 && rel < (o.kind == ObKind.Car ? 62 : 38)) { o.on = true; o.vx = -Mathf.Sign(o.x) * (o.kind == ObKind.Car ? 9.5f : o.kind == ObKind.Dog ? 3.4f : 4.4f); Sound(o.kind == ObKind.Car ? "horn" : o.kind == ObKind.Dog ? "bark" : "kick", .7f); }
                if (mover) { if (o.on) o.x += o.vx * dt; float hop = o.kind == ObKind.Dog && o.on ? Mathf.Abs(Mathf.Sin(time * 13)) * .07f : o.kind == ObKind.Ball && o.on ? Mathf.Abs(Mathf.Sin(time * 6)) * .25f : 0; world.Place(o.t, o.x, o.d, hop, o.vx >= 0 ? 90 : -90); if (o.kind == ObKind.Ball && o.on) o.t.rotation *= Quaternion.Euler(time * 900, 0, 0); }
                foreach (var r in riders)
                {
                    if (r.crash > 0 || r.inv > 0 && !o.big || r.finish > 0) continue; float dx = Mathf.Abs(r.x - o.x), dd = Mathf.Abs(r.d - o.d);
                    if (o.kind == ObKind.Ramp) { if (!r.air && dx < 1.25f && r.d > o.d - .1f && r.d < o.d + 1.5f) { r.air = true; r.vy = o.big ? 9.5f : 6f + r.v * .13f; if (o.big) r.v = Mathf.Max(r.v, 13); if (r == me) { Sound("jump", 1); if (o.big && !escaped) Escape(); } } continue; }
                    if (r.y > (o.kind == ObKind.Bin ? .75f : o.kind == ObKind.Car ? 1.25f : .4f) || dx > (o.kind == ObKind.Car ? 2.2f : o.r + .24f) || dd > (o.kind == ObKind.Car ? 1.25f : o.r * .8f + .55f)) continue;
                    if (o.kind == ObKind.Puddle) { if (r.wobble <= 0) { r.wobble = 1; Burst(world.track.At(r.x, r.d, .2f), new Color(.7f, .82f, .95f), 20); if (r == me) { Sound("splash", 1); Flash("Ça glisse !", Color.white); } } continue; }
                    Fall(r, r.x < o.x ? -1 : 1); if (r == me) { o.hit = true; Hurt("Aïe, " + (o.kind switch { ObKind.Cone => "un cône", ObKind.Bin => "une poubelle", ObKind.Dog => "un chien", ObKind.Ball => "un ballon", _ => "une voiture" }) + " !"); }
                }
                if (!o.passed && rel < -1 && o.kind != ObKind.Ramp && o.kind != ObKind.Puddle) { o.passed = true; float m = Mathf.Abs(me.x - o.x) - (o.kind == ObKind.Car ? 2.2f : o.r + .24f); if (!o.hit && !escaped && me.crash <= 0 && m < .8f && (o.kind != ObKind.Car || o.on)) { Score(60, 1, "Frôlé !"); Sound("near", .8f); if (stage != null) slow = Mathf.Max(slow, .16f); } }
            }
        }
        static int LaneOf(float x) => x < -1.8f ? 0 : x > 1.8f ? 2 : 1;
        void Gates(float dt)
        {
            if (memo != null && (memoT -= dt) <= 0) memo = null;
            for (int gi = 0; gi < world.gates.Count; gi++)
            {
                var g = world.gates[gi]; float rel = g.d - me.d; if (g.p.kind == PuzzleKind.Memory && !g.memoShown && me.d > g.boardD - 30) { g.memoShown = true; memo = g; memoT = 3.6f; Sound("memo", 1); }
                if (!g.shown && rel > 0 && rel < g.revealD) { g.shown = true; quiz = g; }
                foreach (var r in riders) if (r.ai && r.gate == gi && r.d >= g.d) { r.gate = -2; if (r.lane == g.p.correct) r.boost = 2.2f; else { r.v *= .62f; r.wobble = 1; } }
                if (g.done || me.d < g.d) continue; g.done = true; if (quiz == g) quiz = null; bool sum = g.p.kind == PuzzleKind.ExactSum; int lane = LaneOf(me.x); bool ok = sum ? g.sum == g.p.target : lane == g.p.correct;
                for (int i = 0; i < 3; i++) if (g.labels[i]) g.labels[i].color = i == g.p.correct && !sum || sum && ok ? new Color(.05f, .5f, .18f) : new Color(.7f, .1f, .08f);
                if (ok) { good++; me.boost = 2.8f; me.energy = Mathf.Min(1, me.energy + .5f); Score(sum ? 450 : 300, 2, sum ? "Compte juste ! Turbo" : "Bonne réponse ! Turbo"); Sound("good", 1); Burst(world.track.At(me.x, me.d, 1.2f), new Color(.35f, .9f, .5f), 34); }
                else { me.v *= .55f; me.wobble = 1.2f; combo = 0; Sound("bad", 1); Flash(sum ? $"Raté : {g.sum} au lieu de {g.p.target}" : "Raté ! C'était " + g.p.answers[g.p.correct], new Color(1, .7f, .62f)); if (diff.punish) { Fall(me, 1); Hurt("Mauvaise réponse !"); } }
            }
        }
        void Pickups()
        {
            foreach (var k in world.picks)
            {
                if (k.got || Mathf.Abs(k.d - me.d) > 1 || Mathf.Abs(k.x - me.x) > .85f || me.crash > 0 || Mathf.Abs(k.t.position.y - me.view.transform.position.y - 1) > 1.1f) continue; k.got = true;
                if (k.kind == 0) { score += 10; me.energy = Mathf.Min(1, me.energy + .035f); Sound("candy", .5f); }
                else if (k.kind == 1) { me.energy = 1; Sound("power", 1); Flash("Sprint plein !", new Color(1, .84f, .3f)); }
                else if (k.kind == 2) { me.hearts = Mathf.Min(3, me.hearts + 1); Sound("power", 1); Flash("Pansement +1", new Color(1, .85f, .7f)); }
                else { var g = world.gates.First(q => q.p == k.owner); g.sum += k.value; Sound(g.sum > g.p.target ? "bad" : "candy", 1); if (g.sum == g.p.target) Flash("Pile " + g.sum + " ! N'en prends plus", new Color(.6f, 1, .7f)); else if (g.sum > g.p.target) Flash("Trop ! " + g.sum, new Color(1, .7f, .62f)); }
                Burst(k.t.position, new Color(1, .85f, .4f), 8);
            }
        }
    }
}
