using System;
using UnityEngine;

namespace RavenCouriers.Flight
{
    // Client-only raven audio helper. Uses Hugin's EffectList clips when available
    // and falls back to lightweight procedural clips so missing Hugin never errors.
    internal static class RavenAudio
    {
        private static AudioClip _launchClip;
        private static AudioClip _arrivalClip;
        private static AudioClip _returnClip;
        private static bool _cachedHuginClips;

        internal static void PlayLaunch(Vector3 position)
        {
            if (!CanPlay(position)) return;
            EnsureClips();
            PlayClip(_launchClip, position, 0.72f, 1.04f);
        }

        internal static void PlayArrival(Vector3 position)
        {
            if (!CanPlay(position)) return;
            EnsureClips();
            PlayClip(_arrivalClip, position, 0.80f, 1.0f);
        }

        internal static void PlayReturn(Vector3 position)
        {
            if (!CanPlay(position)) return;
            EnsureClips();
            PlayClip(_returnClip, position, 0.52f, 0.92f);
        }

        private static bool CanPlay(Vector3 position)
        {
            if (position == Vector3.zero) return false;
            if (ZNet.instance != null && ZNet.instance.IsDedicated()) return false;
            if (Plugin.EnableCourierSounds != null && !Plugin.EnableCourierSounds.Value) return false;
            return true;
        }

        private static void EnsureClips()
        {
            if (!_cachedHuginClips)
            {
                TryCacheHuginClips();
            }

            if (_launchClip == null) _launchClip = CreateFlapClip("RC_FallbackLaunch", 0.34f, 180f);
            if (_returnClip == null) _returnClip = CreateFlapClip("RC_FallbackReturn", 0.28f, 145f);
            if (_arrivalClip == null) _arrivalClip = CreateArrivalClip();
        }

        private static void TryCacheHuginClips()
        {
            global::Raven hugin = global::Raven.m_instance;
            if (hugin == null) return;

            _cachedHuginClips = true;
            try
            {
                AudioClip idle = FirstClipFromEffectList(hugin.m_idleEffect);
                AudioClip despawn = FirstClipFromEffectList(hugin.m_despawnEffect);

                if (despawn != null)
                {
                    _launchClip = despawn;
                    _returnClip = despawn;
                }
                if (idle != null) _arrivalClip = idle;
                else if (despawn != null) _arrivalClip = despawn;
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not cache Hugin audio clips: " + ex.Message);
            }
        }

        private static AudioClip FirstClipFromEffectList(EffectList list)
        {
            if (list == null || list.m_effectPrefabs == null) return null;
            foreach (EffectList.EffectData data in list.m_effectPrefabs)
            {
                if (data == null || !data.m_enabled || data.m_prefab == null) continue;
                ZSFX zsfx = data.m_prefab.GetComponentInChildren<ZSFX>(true);
                if (zsfx != null && zsfx.m_audioClips != null && zsfx.m_audioClips.Length > 0 && zsfx.m_audioClips[0] != null)
                {
                    return zsfx.m_audioClips[0];
                }
                AudioSource source = data.m_prefab.GetComponentInChildren<AudioSource>(true);
                if (source != null && source.clip != null) return source.clip;
            }
            return null;
        }

        private static void PlayClip(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            if (clip == null) return;

            var host = new GameObject("RC_AudioOneShot");
            host.transform.position = position;
            AudioSource source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = 0.85f;
            source.minDistance = 4f;
            source.maxDistance = 36f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.Play();
            UnityEngine.Object.Destroy(host, clip.length + 0.25f);
        }

        private static AudioClip CreateFlapClip(string name, float durationSeconds, float baseFreq)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * durationSeconds));
            var data = new float[samples];
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f;
                float tone = Mathf.Sin(2f * Mathf.PI * (baseFreq - t * 65f) * (i / (float)sampleRate)) * 0.14f;
                data[i] = (noise + tone) * env * 0.45f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }

        private static AudioClip CreateArrivalClip()
        {
            const int sampleRate = 22050;
            const float durationSeconds = 0.42f;
            int samples = Mathf.RoundToInt(sampleRate * durationSeconds);
            var data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)sampleRate;
                float t = i / (float)samples;
                float env = Mathf.Pow(1f - t, 1.4f);
                float note1 = Mathf.Sin(2f * Mathf.PI * 523.25f * sec);
                float note2 = sec > 0.10f ? Mathf.Sin(2f * Mathf.PI * 659.25f * sec) : 0f;
                data[i] = (note1 * 0.55f + note2 * 0.45f) * env * 0.28f;
            }

            AudioClip clip = AudioClip.Create("RC_FallbackArrival", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }
    }
}
