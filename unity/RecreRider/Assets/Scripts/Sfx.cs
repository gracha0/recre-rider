using System.Collections.Generic;
using UnityEngine;

namespace RecreRider
{
    /// <summary>Sons enregistrés dans Resources/Audio (générés par tools/art/sounds.py), plus les boucles vent, pneus et roue libre.</summary>
    public class Sfx : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); AudioSource one, wind, tyre, wheel, music, chase; public bool on = true; /// <summary>0 : musique normale, 1 : poursuite. La tension accélère le morceau.</summary>
        public float chaseLevel, tension;
        AudioSource Loop(string n) { var s = gameObject.AddComponent<AudioSource>(); s.clip = Resources.Load<AudioClip>("Audio/" + n); s.loop = true; s.volume = 0; s.Play(); return s; }
        void Awake() { one = gameObject.AddComponent<AudioSource>(); wind = Loop("wind"); tyre = Loop("tyre"); wheel = Loop("wheel"); music = Loop("music"); chase = Loop("chase"); }
        public void Play(string n, float v = 1) { if (!on) return; if (!clips.TryGetValue(n, out var c)) clips[n] = c = Resources.Load<AudioClip>("Audio/" + n); if (c) { one.pitch = Random.Range(.96f, 1.04f); one.PlayOneShot(c, v); } }
        public void Ride(float speed, bool air, bool pedalling, bool playing)
        {
            float k = on ? 1 : 0, s = playing ? Mathf.Clamp01(speed / 17) : 0; wind.volume = k * s * s * .55f; wind.pitch = .8f + s * .5f; tyre.volume = k * (air ? 0 : s * .5f); tyre.pitch = .6f + s * .7f; wheel.volume = k * (pedalling ? s * .06f : s * .3f); wheel.pitch = .5f + s; music.volume = k * (playing ? .20f : .32f) * (1 - chaseLevel); chase.volume = k * chaseLevel * (.30f + .16f * tension); chase.pitch = 1 + .07f * tension;
        }
    }
}
