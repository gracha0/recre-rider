using System.Collections.Generic;
using UnityEngine;

namespace RecreRider
{
    /// <summary>Anime l'enfant et son vélo par cinématique inverse : pédalage, guidon, coups de pied, chute.</summary>
    public class RiderView : MonoBehaviour
    {
        // Mesures du vélo (mètres), identiques à tools/art/bike.py
        const float WheelR = .255f, CrankR = .13f, PedalX = .112f;
        static readonly Vector3 Crank = new Vector3(0, .27f, -.06f), Seat = new Vector3(0, .85f, -.215f), Grip = new Vector3(.245f, .837f, .240f);

        Transform bike, crank, steer, wheelF, wheelR, pedalL, pedalR, kid;
        readonly Dictionary<string, Transform> b = new Dictionary<string, Transform>();
        readonly List<(Transform t, Vector3 p, Quaternion q)> bind = new List<(Transform, Vector3, Quaternion)>();
        Quaternion crank0, steer0, wf0, wr0, pl0, pr0; float angle, spin, lean, fall, hop; Vector3 footToBall;
        public Transform Lean { get; private set; }

        public static RiderView Create(string kidName, Color paint, Transform parent)
        {
            var root = new GameObject("Cycliste " + kidName); root.transform.SetParent(parent, false);
            var v = root.AddComponent<RiderView>(); v.Build(kidName, paint); return v;
        }
        void Build(string kidName, Color paint)
        {
            Lean = new GameObject("Appui").transform; Lean.SetParent(transform, false);
            bike = World.Model("Velo", Lean).transform;
            kid = World.Model("Enfant_" + kidName, Lean).transform;
            foreach (var r in bike.GetComponentsInChildren<Renderer>())
            {
                var m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++) if (m[i] && m[i].name.StartsWith("Cadre_")) { m[i] = new Material(m[i]); m[i].SetColor("_BaseColor", paint); }
                r.sharedMaterials = m;
            }
            crank = Find(bike, "Pedalier"); steer = Find(bike, "Direction"); wheelF = Find(bike, "RoueAV"); wheelR = Find(bike, "RoueAR"); pedalL = Find(bike, "PedaleG"); pedalR = Find(bike, "PedaleD");
            crank0 = crank.localRotation; steer0 = steer.localRotation; wf0 = wheelF.localRotation; wr0 = wheelR.localRotation; pl0 = pedalL.localRotation; pr0 = pedalR.localRotation;
            foreach (var t in kid.GetComponentsInChildren<Transform>()) { b[t.name] = t; bind.Add((t, t.localPosition, t.localRotation)); }
            foreach (var s in kid.GetComponentsInChildren<SkinnedMeshRenderer>()) { s.updateWhenOffscreen = false; var bo = s.localBounds; bo.Expand(1.2f); s.localBounds = bo; }
            angle = Random.value * 6.28f;
        }
        static Transform Find(Transform t, string n) { foreach (var c in t.GetComponentsInChildren<Transform>()) if (c.name == n) return c; Debug.LogError("Pièce absente : " + n); return t; }

        Vector3 W(Vector3 p) => Lean.TransformPoint(p);
        void Aim(string bone, Vector3 child, Vector3 worldDir) { var t = b[bone]; t.rotation = Quaternion.FromToRotation(child - t.position, worldDir) * t.rotation; }
        void Turn(string bone, float degX, float degY = 0) { var t = b[bone]; t.rotation = Quaternion.AngleAxis(degY, Lean.up) * Quaternion.AngleAxis(degX, Lean.right) * t.rotation; }
        /// <summary>Deux os : cuisse et mollet, ou bras et avant-bras.</summary>
        void TwoBone(string a, string m, string e, Vector3 target, Vector3 pole)
        {
            Vector3 A = b[a].position; float l1 = Vector3.Distance(b[m].position, A), l2 = Vector3.Distance(b[e].position, b[m].position);
            Vector3 d = target - A; float D = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + .002f, l1 + l2 - .002f); Vector3 n = d.normalized, p = Vector3.ProjectOnPlane(pole - A, n).normalized;
            float x = (l1 * l1 + D * D - l2 * l2) / (2 * D), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x)); Vector3 K = A + n * x + p * h;
            Aim(a, b[m].position, K - A); Aim(m, b[e].position, A + n * D - b[m].position);
        }

        /// <param name="effort">0 assis, 1 debout sur les pédales.</param>
        /// <param name="kick">0 au repos, 1 jambe tendue ; signe = côté.</param>
        public void Tick(float dt, float speed, float steering, float kick, float effort, bool airborne, float crash, int fallDir, float lookX)
        {
            spin += speed * dt / WheelR; effort = Mathf.SmoothStep(0, 1, effort); angle += Mathf.Min(speed * .85f, 16) * dt * /* environ 100 tours par minute assis, 140 en sprint */ (airborne || crash > 0 ? 0 : 1);
            lean = Mathf.Lerp(lean, Mathf.Clamp(-steering * Mathf.Lerp(8, 24, speed / 16f), -30, 30), 1 - Mathf.Exp(-10 * dt));
            fall = Mathf.MoveTowards(fall, crash > 0 ? 1 : 0, dt * (crash > 0 ? 3.5f : 2.2f)); hop = Mathf.Lerp(hop, airborne ? 1 : 0, 1 - Mathf.Exp(-9 * dt));
            float sway = -Mathf.Sin(angle) * Mathf.Lerp(1, 5.5f, effort);                // danseuse : le vélo penche à l'opposé du pied qui pousse
            Lean.localRotation = Quaternion.Euler(-hop * 13, 0, lean + sway * (1 - fall) - fallDir * 82 * Mathf.SmoothStep(0, 1, fall));
            Lean.localPosition = new Vector3(0, .16f * Mathf.SmoothStep(0, 1, fall), 0);

            crank.localRotation = crank0; crank.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Lean.right) * crank.rotation;
            pedalL.localRotation = pl0; pedalR.localRotation = pr0; pedalL.rotation = Quaternion.AngleAxis(-angle * Mathf.Rad2Deg, Lean.right) * pedalL.rotation; pedalR.rotation = Quaternion.AngleAxis(-angle * Mathf.Rad2Deg, Lean.right) * pedalR.rotation;
            steer.localRotation = steer0; steer.rotation = Quaternion.AngleAxis(steering * 11, Lean.up) * steer.rotation;
            wheelF.localRotation = wf0; wheelF.rotation = Quaternion.AngleAxis(spin * Mathf.Rad2Deg % 360, Quaternion.AngleAxis(steering * 11, Lean.up) * Lean.right) * wheelF.rotation;
            wheelR.localRotation = wr0; wheelR.rotation = Quaternion.AngleAxis(spin * Mathf.Rad2Deg % 360, Lean.right) * wheelR.rotation;

            foreach (var (t, p, q) in bind) { t.localPosition = p; t.localRotation = q; }
            float stand = Mathf.Max(effort, hop) * (1 - fall);
            var pel = b["pelvis"]; Vector3 hips = (b["thigh_l"].position + b["thigh_r"].position) / 2;
            pel.position += W(Seat + new Vector3(-Mathf.Sin(angle) * Mathf.Lerp(.010f, .045f, effort), stand * .10f - effort * .014f * Mathf.Cos(angle * 2), stand * .10f)) - hips; Turn("pelvis", 16);
            float breath = Mathf.Sin(Time.time * 5) * 1.2f; Turn("spine_01", 9 + stand * 6); Turn("spine_02", 11 + breath); Turn("spine_03", 9);
            float reach = (Vector3.Distance(b["upperarm_l"].position, b["lowerarm_l"].position) + Vector3.Distance(b["lowerarm_l"].position, b["hand_l"].position)) * .95f;
            for (int i = 0; i < 12 && Vector3.Distance(b["upperarm_l"].position, W(Hand(-1))) > reach; i++) Turn("spine_01", 3);
            // tête : garde l'horizon et regarde vers le virage ou le rival
            var head = b["head"]; float pitch = Vector3.SignedAngle(Lean.up, head.position - b["neck_01"].position, Lean.right); Turn("neck_01", -pitch * .45f, lookX * .4f); Turn("head", -Mathf.Clamp(pitch, 0, 60) * .5f - 4, lookX * .6f);
            foreach (int s in new[] { -1, 1 })
            {
                string e = s < 0 ? "_l" : "_r"; float a = angle + (s < 0 ? 0 : Mathf.PI); Vector3 ped = Crank + new Vector3(s * PedalX, Mathf.Cos(a) * CrankR, Mathf.Sin(a) * CrankR);
                Vector3 ankle = ped + new Vector3(0, .092f, -.085f), knee = new Vector3(s * .13f, 1.2f, 3), toe = new Vector3(0, -.072f, .105f);
                float k = Mathf.Sign(kick) == s ? Mathf.Abs(kick) : 0;
                if (k > 0) { ankle = Vector3.Lerp(ankle, new Vector3(s * .78f, .72f, .05f), k); knee = Vector3.Lerp(knee, new Vector3(s * 1.5f, 1.6f, 1.2f), k); toe = Vector3.Slerp(toe.normalized, new Vector3(s * .35f, .8f, .5f), k); }
                if (fall > 0) ankle = Vector3.Lerp(ankle, new Vector3(s * (.22f + .1f * s * fallDir), .25f, .22f - s * .2f), fall * .8f);
                TwoBone("thigh" + e, "calf" + e, "foot" + e, W(ankle), W(knee)); Aim("foot" + e, b["ball" + e].position, Lean.TransformDirection(toe));
                Vector3 h = Vector3.Lerp(Hand(s), new Vector3(s * .42f, .55f, .52f), fall * .9f); TwoBone("upperarm" + e, "lowerarm" + e, "hand" + e, W(h), W(new Vector3(s * 1.4f, .5f, -.5f)));
                Aim("hand" + e, b["middle_01" + e].position, Lean.TransformDirection(new Vector3(-s * .10f, .10f, 1)));
                if (fall < .5f) foreach (var f in new[] { "index", "middle", "ring", "pinky" })
                    { Aim(f + "_01" + e, b[f + "_02" + e].position, Lean.TransformDirection(0, -.35f, 1)); Aim(f + "_02" + e, b[f + "_03" + e].position, Lean.TransformDirection(0, -1, .15f)); }
            }
            Vector3 Hand(int s) { var g = Quaternion.AngleAxis(steering * 11, Vector3.up) * new Vector3(s * Grip.x, 0, Grip.z - .315f); return new Vector3(g.x, Grip.y, g.z + .315f); }
        }
    }
}
