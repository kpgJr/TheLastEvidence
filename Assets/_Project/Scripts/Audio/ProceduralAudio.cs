using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Génère les sons du prototype par synthèse (aucune ressource externe ni musique protégée).
    /// Les clips peuvent être remplacés par de vrais enregistrements dans l'AudioManager.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 22050;

        private delegate float SampleFunc(float t, int i, System.Random rng);

        private static AudioClip Make(string name, float duration, SampleFunc func, int seed = 1)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(duration * SampleRate));
            var data = new float[count];
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(func((float)i / SampleRate, i, rng), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
        private static float Sine(float freq, float t) => Mathf.Sin(2f * Mathf.PI * freq * t);

        public static AudioClip Create(SfxType type)
        {
            switch (type)
            {
                case SfxType.Click:
                    return Make("click", 0.03f, (t, i, r) => Sine(1800, t) * Mathf.Exp(-t * 200) * 0.5f);
                case SfxType.KeypadBeep:
                    return Make("beep", 0.09f, (t, i, r) => Sine(1250, t) * 0.35f * (t < 0.08f ? 1 : 0));
                case SfxType.Success:
                    return Make("success", 0.6f, (t, i, r) =>
                    {
                        float f = t < 0.15f ? 660 : t < 0.3f ? 880 : 1320;
                        return Sine(f, t) * 0.35f * Mathf.Exp(-(t % 0.15f) * 6f);
                    });
                case SfxType.Error:
                    return Make("error", 0.35f, (t, i, r) => Mathf.Sign(Sine(110, t)) * 0.18f * (1 - t / 0.35f));
                case SfxType.Locked:
                    return Make("locked", 0.25f, (t, i, r) =>
                        (Noise(r) * 0.3f + Sine(180, t) * 0.4f) * Mathf.Exp(-t * 25f) +
                        (t > 0.1f ? (Noise(r) * 0.3f + Sine(160, t) * 0.4f) * Mathf.Exp(-(t - 0.1f) * 25f) : 0));
                case SfxType.Pickup:
                    return Make("pickup", 0.35f, (t, i, r) =>
                    {
                        float a = Mathf.Exp(-(t % 0.08f) * 60f);
                        return (Sine(2400 + 300 * Mathf.Floor(t / 0.08f), t) * 0.25f + Noise(r) * 0.08f) * a;
                    }, 3);
                case SfxType.Evidence:
                    return Make("evidence", 1.2f, (t, i, r) =>
                        (Sine(523, t) + Sine(784, t) * 0.6f + Sine(1046, t) * 0.3f) * 0.2f * Mathf.Exp(-t * 3f));
                case SfxType.DoorOpen:
                case SfxType.DoorClose:
                {
                    bool open = type == SfxType.DoorOpen;
                    float prevLp = 0;
                    return Make(open ? "door_open" : "door_close", open ? 0.9f : 0.45f, (t, i, r) =>
                    {
                        float creak = open ? Mathf.Sign(Sine(90 + 40 * Mathf.Sin(t * 9f) + t * 60, t)) * 0.08f * Mathf.Sin(Mathf.PI * t / 0.9f) : 0;
                        prevLp += (Noise(r) - prevLp) * 0.08f;
                        float thud = !open ? prevLp * 2.5f * Mathf.Exp(-t * 14f) + Sine(70, t) * 0.5f * Mathf.Exp(-t * 18f) : prevLp * 0.6f;
                        return creak + thud;
                    }, 5);
                }
                case SfxType.Drawer:
                {
                    float lp = 0;
                    return Make("drawer", 0.45f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.15f;
                        return lp * 1.4f * Mathf.Sin(Mathf.PI * t / 0.45f) + (t > 0.38f ? Sine(120, t) * 0.4f * Mathf.Exp(-(t - 0.38f) * 40) : 0);
                    }, 7);
                }
                case SfxType.Switch:
                    return Make("switch", 0.06f, (t, i, r) => (Noise(r) * 0.5f + Sine(900, t) * 0.3f) * Mathf.Exp(-t * 120f));
                case SfxType.Footstep:
                {
                    float lp = 0;
                    return Make("footstep", 0.16f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.12f;
                        return (lp * 2.2f + Sine(85, t) * 0.4f) * Mathf.Exp(-t * 30f);
                    }, 11);
                }
                case SfxType.Paper:
                {
                    float prev = 0;
                    return Make("paper", 0.3f, (t, i, r) =>
                    {
                        float n = Noise(r);
                        float hp = n - prev; prev = n;
                        return hp * 0.25f * Mathf.Sin(Mathf.PI * t / 0.3f) * (0.6f + 0.4f * Mathf.Sin(t * 70));
                    }, 13);
                }
                case SfxType.Computer:
                    return Make("computer", 0.4f, (t, i, r) => Sine(t < 0.2f ? 980 : 1470, t) * 0.25f * (t % 0.2f < 0.15f ? 1 : 0));
                case SfxType.Electric:
                    return Make("electric", 0.8f, (t, i, r) =>
                        (Mathf.Sign(Sine(50, t)) * 0.15f + Noise(r) * 0.25f * (r.NextDouble() < 0.02 ? 1 : 0.15f)) * Mathf.Exp(-t * 2.5f), 17);
                case SfxType.Thunder:
                {
                    float brown = 0, lp = 0;
                    return Make("thunder", 4.5f, (t, i, r) =>
                    {
                        brown = Mathf.Clamp(brown + Noise(r) * 0.05f, -1f, 1f) * 0.997f;
                        lp += (Noise(r) - lp) * 0.25f;
                        float attack = Mathf.Clamp01(t / 0.06f);
                        float rumble = brown * 2.2f * attack * Mathf.Exp(-t * 0.75f) *
                                       (0.65f + 0.35f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.7f + 1f));
                        return rumble + lp * 0.9f * Mathf.Exp(-t * 9f);
                    }, 31);
                }
                case SfxType.PhoneRing:
                    // Sonnerie de téléphone fixe : deux salves de 0,4 s puis silence (boucle de 3 s).
                    return Make("phone_ring", 3f, (t, i, r) =>
                    {
                        bool on = t < 0.4f || (t > 0.6f && t < 1.0f);
                        if (!on) return 0f;
                        float tremolo = Sine(20, t) > 0 ? 1f : 0.35f;
                        return (Sine(440, t) + Sine(480, t)) * 0.22f * tremolo;
                    });
                case SfxType.PhonePickup:
                {
                    float lp = 0;
                    return Make("phone_pickup", 0.35f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.2f;
                        return lp * 1.5f * Mathf.Exp(-t * 30f) + Sine(1400, t) * 0.2f * Mathf.Exp(-t * 120f) +
                               (t > 0.12f ? lp * 1.2f * Mathf.Exp(-(t - 0.12f) * 35f) : 0f);
                    }, 37);
                }
                case SfxType.RadioSquelch:
                {
                    float prev = 0;
                    return Make("radio_squelch", 0.45f, (t, i, r) =>
                    {
                        float n = Noise(r);
                        float hp = n - prev * 0.6f;
                        prev = n;
                        float burst = t < 0.28f ? hp * 0.32f * (1f - t / 0.28f * 0.4f) : 0f;
                        float beep = t > 0.3f && t < 0.4f ? Sine(1050, t) * 0.2f : 0f;
                        return burst + beep;
                    }, 41);
                }
                case SfxType.DoorSlam:
                {
                    float lp = 0;
                    return Make("door_slam", 1.4f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.06f;
                        return lp * 3.2f * Mathf.Exp(-t * 9f) + Sine(55, t) * 0.7f * Mathf.Exp(-t * 10f) +
                               Noise(r) * 0.05f * Mathf.Exp(-t * 3f);
                    }, 43);
                }
                case SfxType.LockClick:
                    return Make("lock_click", 0.35f, (t, i, r) =>
                    {
                        float a = Mathf.Exp(-t * 90f);
                        float b = t > 0.14f ? Mathf.Exp(-(t - 0.14f) * 70f) : 0f;
                        return (Sine(3100, t) * 0.3f + Noise(r) * 0.35f) * a + (Sine(2300, t) * 0.35f + Noise(r) * 0.4f) * b;
                    }, 47);
                case SfxType.Keys:
                {
                    float[] offsets = { 0f, 0.06f, 0.13f, 0.21f, 0.3f };
                    float[] freqs = { 3200f, 4100f, 3600f, 4700f, 3900f };
                    return Make("keys", 0.7f, (t, i, r) =>
                    {
                        float s = 0;
                        for (int k = 0; k < offsets.Length; k++)
                            if (t >= offsets[k]) s += Sine(freqs[k], t) * 0.12f * Mathf.Exp(-(t - offsets[k]) * 28f);
                        return s + Noise(r) * 0.04f * Mathf.Exp(-t * 10f);
                    }, 53);
                }
                case SfxType.GlassBreak:
                {
                    // Impact sec puis tintements aigus irréguliers (éclats qui retombent).
                    float[] offsets = { 0f, 0.03f, 0.07f, 0.12f, 0.19f, 0.26f, 0.35f, 0.47f };
                    float[] freqs = { 5200f, 6900f, 4300f, 7600f, 5800f, 8300f, 6400f, 4900f };
                    return Make("glass_break", 0.9f, (t, i, r) =>
                    {
                        float s = Noise(r) * 0.8f * Mathf.Exp(-t * 45f);
                        for (int k = 0; k < offsets.Length; k++)
                            if (t >= offsets[k]) s += Sine(freqs[k], t) * 0.13f * Mathf.Exp(-(t - offsets[k]) * 22f);
                        return s;
                    }, 61);
                }
                case SfxType.CeramicBreak:
                {
                    // Choc mat (céramique épaisse) puis morceaux qui roulent : plus grave et plus sec que le verre.
                    float[] offsets = { 0f, 0.05f, 0.11f, 0.18f, 0.27f, 0.36f, 0.5f };
                    float[] freqs = { 2300f, 3100f, 1900f, 2700f, 3500f, 2100f, 2900f };
                    float lp = 0;
                    return Make("ceramic_break", 0.8f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.35f;
                        float s = lp * 1.6f * Mathf.Exp(-t * 30f);
                        for (int k = 0; k < offsets.Length; k++)
                            if (t >= offsets[k]) s += (Sine(freqs[k], t) * 0.12f + Noise(r) * 0.06f) * Mathf.Exp(-(t - offsets[k]) * 35f);
                        return s;
                    }, 67);
                }
                case SfxType.ImpactWood:
                {
                    float lp = 0;
                    return Make("impact_wood", 0.18f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.25f;
                        return (lp * 1.2f + Sine(180, t) * 0.5f + Sine(410, t) * 0.25f) * Mathf.Exp(-t * 32f);
                    }, 71);
                }
                case SfxType.ImpactMetal:
                    return Make("impact_metal", 0.5f, (t, i, r) =>
                        (Sine(1320, t) * 0.35f + Sine(2210, t) * 0.25f + Sine(3470, t) * 0.12f) * Mathf.Exp(-t * 9f) + Noise(r) * 0.3f * Mathf.Exp(-t * 80f), 73);
                case SfxType.ImpactSoft:
                {
                    float lp = 0;
                    return Make("impact_soft", 0.16f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.06f;
                        return (lp * 2.5f + Sine(70, t) * 0.4f) * Mathf.Exp(-t * 28f);
                    }, 79);
                }
                case SfxType.ImpactCeramic:
                    return Make("impact_ceramic", 0.3f, (t, i, r) =>
                        (Sine(1850, t) * 0.3f + Sine(2950, t) * 0.18f) * Mathf.Exp(-t * 18f) + Noise(r) * 0.35f * Mathf.Exp(-t * 90f), 83);
                case SfxType.RemoteClick:
                    return Make("remote_click", 0.05f, (t, i, r) => (Noise(r) * 0.4f + Sine(2400, t) * 0.2f) * Mathf.Exp(-t * 150f), 89);
                default:
                    return Make("silence", 0.05f, (t, i, r) => 0);
            }
        }

        public static AudioClip CreateAmbience(AmbienceType type)
        {
            switch (type)
            {
                case AmbienceType.Rain:
                {
                    float lp = 0;
                    return Make("rain", 6f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.3f;
                        float drop = r.NextDouble() < 0.0015 ? Noise(r) * 0.6f : 0f;
                        return lp * 0.35f + drop;
                    }, 21);
                }
                case AmbienceType.Wind:
                {
                    float brown = 0;
                    return Make("wind", 8f, (t, i, r) =>
                    {
                        brown = Mathf.Clamp(brown + Noise(r) * 0.02f, -1, 1) * 0.998f;
                        // Modulation périodique pour boucler sans rupture audible.
                        return brown * 0.6f * (0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * t / 8f));
                    }, 23);
                }
                case AmbienceType.Clock:
                    return Make("clock", 2f, (t, i, r) =>
                    {
                        float local = t % 1f;
                        float f = t < 1f ? 2600 : 2100;
                        return (Sine(f, t) * 0.5f + Noise(r) * 0.3f) * Mathf.Exp(-local * 180f);
                    }, 29);
                case AmbienceType.Hum:
                    return Make("hum", 1f, (t, i, r) => (Sine(50, t) * 0.5f + Sine(100, t) * 0.3f + Sine(150, t) * 0.12f) * 0.3f);
                case AmbienceType.Music:
                    return Make("music", 16f, (t, i, r) =>
                    {
                        // Nappe sombre : accord de ré mineur lentement modulé.
                        float lfo = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * t / 16f);
                        float chord = Sine(73.4f, t) * 0.5f + Sine(110f, t) * 0.3f * lfo + Sine(146.8f, t) * 0.2f
                                      + Sine(174.6f, t) * 0.15f * (1 - lfo);
                        return chord * 0.22f;
                    });
                case AmbienceType.Engine:
                {
                    float brown = 0;
                    return Make("engine", 4f, (t, i, r) =>
                    {
                        brown = Mathf.Clamp(brown + Noise(r) * 0.03f, -1, 1) * 0.996f;
                        float wobble = 0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * t / 4f);
                        return (Sine(38, t) * 0.32f + Sine(76, t) * 0.18f + Sine(114, t) * 0.06f + brown * 0.35f) * wobble;
                    }, 59);
                }
                case AmbienceType.RadioStatic:
                {
                    float prev = 0;
                    return Make("radio_static", 3f, (t, i, r) =>
                    {
                        float n = Noise(r);
                        float hp = n - prev * 0.8f;
                        prev = n;
                        float crackle = r.NextDouble() < 0.0008 ? Noise(r) * 0.5f : 0f;
                        return hp * 0.1f + crackle;
                    }, 61);
                }
                case AmbienceType.Tension:
                    return Make("tension", 16f, (t, i, r) =>
                    {
                        // Nappe grave légèrement dissonante et battement de cœur lent (boucle de 16 s).
                        float lfo = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * t / 16f);
                        float drone = Sine(55f, t) * 0.28f + Sine(58.25f, t) * 0.06f + Sine(82.5f, t) * 0.12f * lfo
                                      + Sine(110f, t) * 0.05f * (1 - lfo);
                        float local = t % 1.6f;
                        float pulse = Mathf.Exp(-local * 22f) + (local > 0.28f ? 0.7f * Mathf.Exp(-(local - 0.28f) * 22f) : 0f);
                        return (drone + Sine(48f, t) * pulse * 0.5f) * 0.6f;
                    });
                case AmbienceType.Wipers:
                {
                    float lp = 0;
                    return Make("wipers", 1.6f, (t, i, r) =>
                    {
                        // Un aller-retour complet en 1,6 s (synchronisé avec WiperSwing).
                        lp += (Noise(r) - lp) * 0.35f;
                        float env = Mathf.Abs(Mathf.Sin(2 * Mathf.PI * t / 1.6f));
                        float thunk = Mathf.Exp(-(t % 0.8f) * 60f) * Sine(90, t) * 0.2f;
                        return lp * 0.25f * env * env + thunk;
                    }, 67);
                }
                case AmbienceType.Scrape:
                {
                    // Frottement d'un pied de meuble sur le parquet : bruit filtré granuleux (boucle, volume réglé par la vitesse).
                    float lp = 0, lp2 = 0;
                    return Make("scrape", 2f, (t, i, r) =>
                    {
                        lp += (Noise(r) - lp) * 0.22f;
                        lp2 += (lp - lp2) * 0.5f;
                        float grain = 0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * 23f * t) * Mathf.Sin(2 * Mathf.PI * 3f * t);
                        float chatter = r.NextDouble() < 0.004 ? Noise(r) * 0.4f : 0f;
                        return (lp2 * 0.9f * grain + chatter) * 0.8f;
                    }, 97);
                }
                case AmbienceType.MouseSteps:
                    // Petites pattes sur le parquet : clics secs et rapides, irréguliers (boucle de 1 s).
                    return Make("mouse_steps", 1f, (t, i, r) =>
                    {
                        float pas = (t * 22f) % 1f;            // ~22 appuis par seconde (4 pattes)
                        float jitter = (float)(r.NextDouble() * 0.15);
                        float clic = Mathf.Exp(-Mathf.Max(0f, pas - jitter) * 90f);
                        return (Noise(r) * 0.5f + Sine(3200, t) * 0.2f) * clic * 0.6f;
                    }, 101);
                case AmbienceType.Servo:
                    // Moteur de caméra de surveillance : bourdonnement aigu légèrement modulé.
                    return Make("servo", 1f, (t, i, r) =>
                        (Sine(410, t) * 0.18f + Sine(820, t) * 0.08f + Mathf.Sign(Sine(205, t)) * 0.04f + Noise(r) * 0.03f)
                        * (0.85f + 0.15f * Sine(6f, t)), 103);
                default:
                    return Make("silence", 1f, (t, i, r) => 0);
            }
        }
    }
}
