using UnityEngine;

namespace CheeseStorm
{
    public sealed class StormSound : MonoBehaviour
    {
        AudioSource effects, bed, bells;
        AudioClip scrape, click, unlock, chime, ambience;
        public float Fx { get; private set; } = .72f;
        public float Music { get; private set; } = .45f;

        public void Init()
        {
            effects = gameObject.AddComponent<AudioSource>();
            bed = gameObject.AddComponent<AudioSource>();
            bells = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = bed.playOnAwake = bells.playOnAwake = false;
            scrape = Make("Scoop", .12f, 0);
            click = Make("Latch", .065f, 1);
            unlock = Make("Delivery", .53f, 2);
            chime = Make("Park bells", .7f, 3);
            ambience = Make("Morning promenade", 16, 4);
            bed.clip = ambience;
            bed.loop = true;
            Gain(Fx, Music);
            bed.Play();
        }

        public void Gain(float fx, float music)
        {
            bells.volume = effects.volume = Fx = Mathf.Clamp01(fx);
            Music = Mathf.Clamp01(music);
            bed.volume = Music * .38f;
        }

        public void Click() => effects.PlayOneShot(click, .33f);
        public void Scoop() => effects.PlayOneShot(scrape, .25f);
        public void Unlock() => effects.PlayOneShot(unlock, .58f);
        public void Restored(int bench)
        {
            bells.pitch = Mathf.Pow(2, Mathf.Clamp((bench - 1) / 2, 0, 4) * 2 / 12f);
            bells.PlayOneShot(chime, .55f);
        }

        static AudioClip Make(string title, float duration, int kind)
        {
            const int hz = 24000;
            var random = new System.Random(137);
            float[] samples = new float[(int)(hz * duration)];
            int[] melody = { 0, 4, 7, 11, 9, 7, 4, 2, -3, 0, 4, 7, 9, 4, 2, -1,
                0, 2, 4, 7, 12, 11, 7, 4, 5, 9, 7, 4, 2, -1, 0, -5 };
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float noise = 0;
            for (int i = 0; i < samples.Length; ++i)
            {
                float t = i / (float)hz;
                float tone;
                noise = noise * .78f + ((float)random.NextDouble() - .5f) * .44f;
                if (kind == 0)
                    tone = (.5f * noise + .24f * Mathf.Sin(6.283f * t * (350 + t * 1350))) * Mathf.Exp(-22 * t);
                else if (kind == 1)
                    tone = (noise + .4f * Mathf.Sin(t * 3840)) * Mathf.Exp(-59 * t);
                else if (kind == 4)
                {
                    int beat = (int)(t * 2);
                    float local = t - beat * .5f;
                    float pitch = 261.63f * Mathf.Pow(2, melody[beat] / 12f);
                    tone = Bell(local, pitch, 5) * (.22f + .025f * (beat % 4));
                    int root = beat / 8;
                    tone += Bell(t % 2, root == 1 ? 110f : root == 3 ? 87.31f : 130.81f, 2.6f) * .19f;
                }
                else
                {
                    tone = 0;
                    for (int n = 0; n < (kind == 2 ? 3 : 4); n++)
                        if (t > n * .108f) tone += Bell(t - n * .108f, notes[n], 9.8f) * .33f;
                }
                samples[i] = tone * Mathf.Clamp01(Mathf.Min(t, duration - t) * 200);
            }
            var clip = AudioClip.Create(title, samples.Length, 1, hz, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static float Bell(float t, float pitch, float decay)
        {
            float phase = t * pitch * 2 * Mathf.PI;
            return (Mathf.Sin(phase) + .23f * Mathf.Sin(phase * 2.01f)) *
                Mathf.Min(1, t * 110) * Mathf.Exp(-decay * t);
        }

        void OnDestroy()
        {
            foreach (var clip in new[] { scrape, click, unlock, chime, ambience })
                if (clip != null) Destroy(clip);
        }
    }
}
