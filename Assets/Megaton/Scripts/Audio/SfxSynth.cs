using System;
using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 모든 효과음과 배경음을 런타임에 합성한다 (외부 음원 없음, 라이선스 걱정 없음).
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx inst;
        const int SR = 44100;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip[]> variants = new Dictionary<string, AudioClip[]>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        int next;
        AudioSource music, shieldLoop;
        static System.Random rng = new System.Random(7);

        public static void Init(Transform parent)
        {
            if (inst) return;
            var go = new GameObject("Sfx");
            go.transform.SetParent(parent, false);
            inst = go.AddComponent<Sfx>();
            inst.Build();
        }

        void Build()
        {
            for (int i = 0; i < 28; i++)
            {
                var g = new GameObject("src" + i);
                g.transform.SetParent(transform, false);
                var s = g.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0.85f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f; s.maxDistance = 45f;
                s.dopplerLevel = 0f;
                pool.Add(s);
            }
            clips["punch"] = Make(0.35f, (t, d) => Sine(t, Mathf.Lerp(140f, 38f, d)) * Env(d, 0.005f, 6f) * 0.9f + Noise() * Env(d, 0.001f, 25f) * 0.6f);
            clips["fire"] = Make(0.55f, Lowpassed((t, d) => Noise() * Env(d, 0.05f, 4f) * 0.7f + Sine(t, 180f + 300f * d) * 0.15f * (1 - d), 0.25f));
            clips["fire_boom"] = Make(0.7f, Lowpassed((t, d) => Noise() * Env(d, 0.002f, 5f) + Sine(t, Mathf.Lerp(90f, 30f, d)) * Env(d, 0.002f, 4f) * 0.8f, 0.12f));
            clips["thunder"] = Make(0.16f, (t, d) => (rng.NextDouble() < 0.08 ? (float)(rng.NextDouble() * 2 - 1) : Noise() * 0.35f) * Env(d, 0.001f, 9f) + Square(t, 1800f - 900f * d) * 0.08f * (1 - d));
            clips["shield"] = Make(1f, (t, d) => (Sine(t, 110f) * 0.5f + Sine(t, 220f) * 0.3f + Sine(t, 331f) * 0.15f) * (0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2 * 4f)) * 0.5f);
            // 패링: 금속성 '챙' 소리 + 높은 배음
            clips["parry"] = Make(0.6f, (t, d) => (Sine(t, 1760f) * 0.45f + Sine(t, 2637f) * 0.3f + Sine(t, 3520f) * 0.15f + Sine(t, 880f) * 0.3f) * Env(d, 0.001f, 6f) + Noise() * Env(d, 0.001f, 40f) * 0.5f);
            clips["shield_hit"] =Make(0.25f, (t, d) => (Sine(t, 880f) * 0.5f + Sine(t, 1320f) * 0.3f) * Env(d, 0.002f, 8f));
            clips["blast"] = Make(2.2f, Lowpassed((t, d) => Noise() * Env(d, 0.01f, 2.2f) + Sine(t, Mathf.Lerp(70f, 25f, d)) * Env(d, 0.005f, 1.8f) * 1.2f, 0.08f));
            clips["blast_charge"] = Make(0.5f, (t, d) => Sine(t, 200f + 900f * d * d) * 0.4f * d);
            clips["hit"] = Make(0.08f, (t, d) => (Noise() * 0.6f + Square(t, 420f) * 0.3f) * Env(d, 0.001f, 12f));
            clips["crit"] = Make(0.18f, (t, d) => (Sine(t, 1500f) * 0.4f + Noise() * 0.4f) * Env(d, 0.001f, 9f));
            clips["death"] = Make(0.45f, Lowpassed((t, d) => Noise() * Env(d, 0.002f, 6f) * 0.8f + Square(t, Mathf.Lerp(500f, 80f, d)) * 0.2f * (1 - d), 0.3f));
            clips["levelup"] = Make(0.9f, (t, d) => Arp(t, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.12f) * Env(d, 0.01f, 2.5f) * 0.45f);
            clips["click"] = Make(0.06f, (t, d) => Sine(t, 1200f) * Env(d, 0.001f, 10f) * 0.5f);
            clips["portal"] = Make(0.8f, Lowpassed((t, d) => Noise() * Mathf.Sin(d * Mathf.PI) * 0.5f + Sine(t, 150f + 400f * d) * 0.2f * Mathf.Sin(d * Mathf.PI), 0.2f));
            clips["hurt"] = Make(0.3f, (t, d) => (Square(t, 90f) * 0.4f + Noise() * 0.4f) * Env(d, 0.002f, 6f));
            clips["roar"] = Make(1.8f, Lowpassed((t, d) => (Noise() * 0.7f + Square(t, 60f + 10f * Mathf.Sin(t * 30f)) * 0.4f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, d * 1.4f)), 0.15f));
            clips["enemy_shot"] = Make(0.25f, (t, d) => Square(t, Mathf.Lerp(900f, 300f, d)) * 0.25f * Env(d, 0.002f, 6f));
            clips["slam"] = Make(1f, Lowpassed((t, d) => Noise() * Env(d, 0.002f, 4f) + Sine(t, 45f) * Env(d, 0.002f, 3f), 0.1f));
            clips["wave"] = Make(1.2f, (t, d) => Arp(t, new[] { 220f, 261.63f, 329.63f, 440f }, 0.18f) * Env(d, 0.01f, 2f) * 0.4f + Sine(t, 55f) * Env(d, 0.01f, 2f) * 0.4f);
            clips["victory"] = Make(2.2f, (t, d) => Arp(t, new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f, 1318.5f }, 0.16f) * Env(d, 0.01f, 1.4f) * 0.45f);
            clips["defeat"] = Make(2f, (t, d) => Arp(t, new[] { 392f, 349.23f, 311.13f, 261.63f }, 0.35f) * Env(d, 0.01f, 1.2f) * 0.45f);

            // 실제 녹음 효과음 (Kenney CC0): Resources/Megaton/Sfx/<이름>/ 폴더에 파일이 있으면 합성음 대신 사용.
            // 한 폴더에 여러 개가 있으면 재생할 때마다 무작위로 골라 같은 소리 반복을 줄인다.
            foreach (var key in new List<string>(clips.Keys))
            {
                var real = Resources.LoadAll<AudioClip>("Megaton/Sfx/" + key);
                if (real != null && real.Length > 0) variants[key] = real;
            }

            music = gameObject.AddComponent<AudioSource>();
            music.clip = MakeMusic();
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0.32f;
            music.Play();

            var sg = new GameObject("shieldLoop");
            sg.transform.SetParent(transform, false);
            shieldLoop = sg.AddComponent<AudioSource>();
            shieldLoop.clip = clips["shield"];
            shieldLoop.loop = true;
            shieldLoop.spatialBlend = 0f;
            shieldLoop.volume = 0f;
            shieldLoop.Play();
        }

        // ---------- 공개 API ----------
        /// <summary>실제 음원이 있으면 그중 하나를 무작위로, 없으면 합성음.</summary>
        static bool TryClip(string name, out AudioClip c)
        {
            c = null;
            if (!inst) return false;
            if (inst.variants.TryGetValue(name, out var arr)) { c = arr[UnityEngine.Random.Range(0, arr.Length)]; return c; }
            return inst.clips.TryGetValue(name, out c);
        }

        /// <summary>이 효과음이 실제 녹음 파일을 쓰는지 (테스트용).</summary>
        public static bool UsesRecorded(string name) => inst && inst.variants.ContainsKey(name);

        public static void Play(string name, Vector3 pos, float vol = 1f, float pitchVar = 0.08f)
        {
            if (!TryClip(name, out var c)) return;
            var s = inst.pool[inst.next = (inst.next + 1) % inst.pool.Count];
            s.transform.position = pos;
            s.spatialBlend = 0.85f;
            s.pitch = 1f + UnityEngine.Random.Range(-pitchVar, pitchVar);
            s.PlayOneShot(c, vol);
        }

        public static void Play2D(string name, float vol = 1f)
        {
            if (!TryClip(name, out var c)) return;
            var s = inst.pool[inst.next = (inst.next + 1) % inst.pool.Count];
            s.spatialBlend = 0f;
            s.pitch = 1f;
            s.PlayOneShot(c, vol);
        }

        public static void SetShield(bool on)
        {
            if (!inst) return;
            inst.shieldLoop.volume = Mathf.MoveTowards(inst.shieldLoop.volume, on ? 0.35f : 0f, Time.unscaledDeltaTime * 3f);
        }

        public static void SetMusicIntensity(float v)
        {
            if (inst && inst.music) inst.music.volume = Mathf.Lerp(0.22f, 0.4f, v);
        }

        public static void SetVolume(float v) => AudioListener.volume = v;

        // ---------- 합성 도구 ----------
        static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.7f + Sine(t, f) * 0.3f;
        static float Noise() => (float)(rng.NextDouble() * 2 - 1);
        static float Env(float d, float attack, float decay)
        {
            float a = attack > 0 ? Mathf.Clamp01(d / attack) : 1f;
            return a * Mathf.Exp(-d * decay);
        }
        static float Arp(float t, float[] notes, float step)
        {
            int i = Mathf.Min(notes.Length - 1, (int)(t / step));
            float local = t - i * step;
            return (Sine(t, notes[i]) * 0.6f + Sine(t, notes[i] * 2f) * 0.2f) * Mathf.Exp(-local * 6f);
        }

        static Func<float, float, float> Lowpassed(Func<float, float, float> f, float k)
        {
            float y = 0f;
            return (t, d) => { y += k * (f(t, d) - y); return y * 1.6f; };
        }

        static AudioClip Make(float seconds, Func<float, float, float> fn)
        {
            int n = Mathf.CeilToInt(seconds * SR);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                data[i] = Mathf.Clamp(fn(t, t / seconds), -1f, 1f);
            }
            // 끝부분 페이드로 클릭 잡음 제거
            int fade = Mathf.Min(256, n);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;
            var c = AudioClip.Create("sfx", n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>A단조 110BPM, 16마디 루프 신스 배경음.</summary>
        static AudioClip MakeMusic()
        {
            const int sr = 22050;
            const float bpm = 110f;
            float beat = 60f / bpm;
            int bars = 16;
            float len = bars * 4 * beat;
            int n = Mathf.CeilToInt(len * sr);
            var data = new float[n];
            // 화음 진행: Am - F - C - G (마디당 1개, 4번 반복)
            float[][] chords =
            {
                new[] { 110f, 220f, 261.63f, 329.63f },
                new[] { 87.31f, 174.61f, 220f, 261.63f },
                new[] { 130.81f, 261.63f, 329.63f, 392f },
                new[] { 98f, 196f, 246.94f, 293.66f },
            };
            float lp = 0f;
            var r = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                int bar = (int)(t / (4 * beat)) % bars;
                var ch = chords[bar % 4];
                float inBeat = (t % beat) / beat;
                float sixteenth = (t % (beat / 4f)) / (beat / 4f);
                int step = (int)(t / (beat / 4f)) % 16;

                // 베이스 (8분음표 펄스)
                float eighth = (t % (beat / 2f)) / (beat / 2f);
                float bass = Square(t, ch[0] * 0.5f) * Mathf.Exp(-eighth * 3f) * 0.22f;
                // 패드
                float pad = (Sine(t, ch[1]) + Sine(t, ch[2]) * 0.8f + Sine(t, ch[3]) * 0.6f) * 0.06f;
                // 아르페지오 (16분음표)
                float note = ch[1 + step % 3] * (step % 8 < 4 ? 2f : 4f);
                float arp = (Sine(t, note) * 0.7f + Square(t, note) * 0.1f) * Mathf.Exp(-sixteenth * 5f) * (bar >= 4 ? 0.09f : 0.05f);
                // 킥/하이햇 (5마디부터)
                float kick = 0f, hat = 0f;
                if (bar >= 4)
                {
                    kick = Sine(t, 50f + 80f * Mathf.Exp(-inBeat * 30f)) * Mathf.Exp(-inBeat * 10f) * 0.35f;
                    if (step % 2 == 1) hat = (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-sixteenth * 20f) * 0.05f;
                }
                float s = bass + pad + arp + kick + hat;
                lp += 0.35f * (s - lp);
                data[i] = Mathf.Clamp(lp, -1f, 1f);
            }
            var c = AudioClip.Create("music", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
