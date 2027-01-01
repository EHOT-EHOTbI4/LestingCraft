using System;
using System.Collections.Generic;
using UnityEngine;

namespace LestingCraft
{
    // Small procedural sound bank. It keeps the project asset-free while each
    // gameplay action still has a distinct, material-aware sound.
    public class GameAudio : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> _sources = new List<AudioSource>();
        int _nextSource;

        void Awake()
        {
            BuildClips();
            for (int i = 0; i < 10; i++)
            {
                var go = new GameObject("AudioSource_" + i);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _sources.Add(source);
            }
        }

        public void Play(string clipName, float volume = 1f, float pitch = 1f)
        {
            if (_sources.Count == 0 || !_clips.TryGetValue(clipName, out var clip)) return;
            try
            {
                var source = _sources[_nextSource];
                _nextSource = (_nextSource + 1) % _sources.Count;
                source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
                source.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
            catch (Exception e) { Debug.LogWarning("[LestingCraft] Audio unavailable: " + e.Message); }
        }

        public void PlayBlock(BlockMaterial material, bool placing = false)
        {
            if (placing) { Play("place", 0.65f, UnityEngine.Random.Range(0.92f, 1.08f)); return; }
            string name = "dig_" + material.ToString().ToLowerInvariant();
            if (!_clips.ContainsKey(name)) name = "dig_other";
            Play(name, 0.55f, UnityEngine.Random.Range(0.90f, 1.10f));
        }

        public void PlayUI(string action)
        {
            Play(action == "open" ? "ui_open" : action == "close" ? "ui_close" : "ui_move", 0.35f);
        }

        void BuildClips()
        {
            AddClip("dig_soil", 0.16f, 130f, 0.75f, 18f);
            AddClip("dig_stone", 0.12f, 420f, 0.45f, 30f);
            AddClip("dig_wood", 0.15f, 210f, 0.55f, 22f);
            AddClip("dig_sand", 0.20f, 90f, 0.85f, 12f);
            AddClip("dig_plant", 0.13f, 330f, 0.35f, 25f);
            AddClip("dig_ice", 0.18f, 720f, 0.25f, 35f);
            AddClip("dig_other", 0.14f, 180f, 0.60f, 20f);
            AddClip("place", 0.12f, 180f, 0.35f, 28f);
            AddClip("pickup", 0.10f, 620f, 0.10f, 35f);
            AddClip("ui_open", 0.12f, 440f, 0.05f, 24f);
            AddClip("ui_close", 0.10f, 300f, 0.05f, 28f);
            AddClip("ui_move", 0.07f, 520f, 0.03f, 40f);
            AddClip("hurt", 0.24f, 110f, 0.65f, 12f);
            AddClip("step", 0.09f, 95f, 0.75f, 28f);
            AddClip("jump", 0.13f, 260f, 0.20f, 22f);
            AddClip("land", 0.15f, 75f, 0.80f, 18f);
            AddClip("eat", 0.18f, 180f, 0.40f, 16f);
            AddClip("craft", 0.22f, 520f, 0.15f, 18f);
            AddClip("break_tool", 0.20f, 240f, 0.50f, 18f);
        }

        void AddClip(string name, float duration, float frequency, float noiseAmount, float decay)
        {
            try
            {
                int sampleCount = Math.Max(1, Mathf.RoundToInt(duration * 22050f));
                var data = new float[sampleCount];
                var random = new System.Random(name.GetHashCode());
                for (int i = 0; i < sampleCount; i++)
                {
                    float t = i / 22050f;
                    float envelope = Mathf.Exp(-decay * t);
                    float tone = Mathf.Sin(2f * Mathf.PI * frequency * t);
                    float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                    data[i] = envelope * (tone * (1f - noiseAmount) + noise * noiseAmount) * 0.35f;
                }
                var clip = AudioClip.Create(name, sampleCount, 1, 22050, false);
                clip.SetData(data, 0);
                _clips[name] = clip;
            }
            catch (Exception e) { Debug.LogWarning("[LestingCraft] Could not create sound " + name + ": " + e.Message); }
        }
    }
}
