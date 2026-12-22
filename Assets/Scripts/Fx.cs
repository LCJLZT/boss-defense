using UnityEngine;

public enum SfxId
{
    Place = 0,
    Kill = 1,
    NestHit = 2,
    WaveStart = 3,
    Win = 4,
    Lose = 5,
    MinionDie = 6,

    // 彩蛋魔王对决
    DuelSlash = 7,
    DuelFire = 8,
    DuelWind = 9,
    DuelRoar = 10,
    DuelShield = 11,
    DuelCombo = 12,
    DuelTaunt = 13,
    NailongSay = 14,
    DogSay = 15,
    NailongWin = 16
}

/// <summary>
/// 表现层小工具：飘字、屏幕震动、程序化音效。
/// 全部懒加载，场景里不用挂任何组件，也不依赖音频或字体资源。
/// </summary>
public static class Fx
{
    static readonly int SfxCount = System.Enum.GetValues(typeof(SfxId)).Length;

    static FxOverlay overlay;
    static AudioSource audioSource;
    static AudioClip[] clips;
    static CameraShake shake;

    // ------------------------------------------------------------ 飘字

    /// <summary>在世界坐标处弹一个伤害数字（自动带负号）。</summary>
    public static void Damage(Vector3 worldPos, float amount, Color color)
    {
        Text(worldPos, "-" + Mathf.RoundToInt(amount), color, 15f, 0.7f);
    }

    public static void Text(Vector3 worldPos, string text, Color color, float size = 16f, float life = 1.1f)
    {
        EnsureOverlay();
        if (overlay != null) overlay.Push(worldPos, text, color, size, life);
    }

    static void EnsureOverlay()
    {
        if (overlay != null) return;
        overlay = new GameObject("[FxOverlay]").AddComponent<FxOverlay>();
    }

    // ------------------------------------------------------------ 震动

    public static void Shake(float amplitude, float duration)
    {
        if (shake == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            shake = cam.GetComponent<CameraShake>();
            if (shake == null) shake = cam.gameObject.AddComponent<CameraShake>();
        }

        if (shake != null) shake.Play(amplitude, duration);
    }

    // ------------------------------------------------------------ 音效

    public static void Play(SfxId id)
    {
        EnsureAudio();
        if (audioSource == null || clips == null) return;

        int index = (int)id;
        if (index < 0 || index >= clips.Length) return;

        AudioClip clip = clips[index];
        if (clip != null) audioSource.PlayOneShot(clip, 0.75f);
    }

    static void EnsureAudio()
    {
        if (audioSource != null) return;

        var go = new GameObject("[Sfx]");
        audioSource = go.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.7f;

        if (clips == null || clips.Length != SfxCount)
            clips = BuildClips();
    }

    static AudioClip[] BuildClips()
    {
        var arr = new AudioClip[SfxCount];
        arr[(int)SfxId.Place] = MakeTone("fx_place", 0.14f, 900f, 520f, 0.30f, 0f);
        arr[(int)SfxId.Kill] = MakeTone("fx_kill", 0.12f, 1300f, 800f, 0.20f, 0.35f);
        arr[(int)SfxId.NestHit] = MakeTone("fx_nest", 0.32f, 180f, 70f, 0.45f, 0.20f);
        arr[(int)SfxId.WaveStart] = MakeTone("fx_wave", 0.38f, 320f, 640f, 0.26f, 0.40f);
        arr[(int)SfxId.Win] = MakeChord("fx_win", 0.65f, new[] { 523f, 659f, 784f }, 0.20f);
        arr[(int)SfxId.Lose] = MakeTone("fx_lose", 0.65f, 320f, 85f, 0.30f, 0.10f);
        arr[(int)SfxId.MinionDie] = MakeTone("fx_miniondie", 0.24f, 440f, 120f, 0.30f, 0.15f);

        // 彩蛋魔王对决的音效
        arr[(int)SfxId.DuelSlash] = MakeTone("fx_duel_slash", 0.16f, 1500f, 500f, 0.36f, 0.40f);
        arr[(int)SfxId.DuelFire] = MakeTone("fx_duel_fire", 0.50f, 220f, 80f, 0.42f, 0.50f);
        arr[(int)SfxId.DuelWind] = MakeTone("fx_duel_wind", 0.55f, 180f, 720f, 0.32f, 0.32f);
        arr[(int)SfxId.DuelRoar] = MakeTone("fx_duel_roar", 0.60f, 150f, 70f, 0.46f, 0.60f);
        arr[(int)SfxId.DuelShield] = MakeTone("fx_duel_shield", 0.18f, 2200f, 1400f, 0.30f, 0.50f);
        arr[(int)SfxId.DuelCombo] = MakeTone("fx_duel_combo", 0.20f, 900f, 300f, 0.30f, 0.36f);
        arr[(int)SfxId.DuelTaunt] = MakeTone("fx_duel_taunt", 0.45f, 300f, 900f, 0.30f, 0.40f);

        // 语音（Resources/Audio 下的 wav）
        arr[(int)SfxId.NailongSay] = Resources.Load<AudioClip>("Audio/nailong_say");
        arr[(int)SfxId.DogSay] = Resources.Load<AudioClip>("Audio/dog_say");
        arr[(int)SfxId.NailongWin] = Resources.Load<AudioClip>("Audio/nailong_win");

        return arr;
    }

    /// <summary>一段频率滑动的正弦音，harm2 给第二谐波，越大越"亮"。</summary>
    static AudioClip MakeTone(string name, float duration, float fromHz, float toHz, float volume, float harm2)
    {
        const int rate = 44100;
        int n = Mathf.Max(8, Mathf.RoundToInt(rate * duration));
        var data = new float[n];
        float phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            float f = Mathf.Lerp(fromHz, toHz, k * k);
            phase += 2f * Mathf.PI * f / rate;

            float v = Mathf.Sin(phase) + harm2 * Mathf.Sin(phase * 2f);
            float attack = Mathf.Min(1f, k * 30f);
            data[i] = v * attack * Mathf.Pow(1f - k, 2.2f) * volume;
        }

        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeChord(string name, float duration, float[] freqs, float volume)
    {
        const int rate = 44100;
        int n = Mathf.Max(8, Mathf.RoundToInt(rate * duration));
        var data = new float[n];
        var phases = new float[freqs.Length];

        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            float v = 0f;

            for (int j = 0; j < freqs.Length; j++)
            {
                float f = freqs[j] * Mathf.Lerp(0.985f, 1.015f, k);
                phases[j] += 2f * Mathf.PI * f / rate;
                v += Mathf.Sin(phases[j]) / freqs.Length;
            }

            float attack = Mathf.Min(1f, k * 20f);
            data[i] = v * attack * Mathf.Pow(1f - k, 1.6f) * volume;
        }

        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
