using UnityEngine;

// BGM の常駐再生。タイトルからゲーム中、リザルトまでシーン遷移で途切れず、
// 頭に戻らないよう DontDestroyOnLoad で1つだけ置く。
// 音源はコードで合成した穏やかなループ (Assets/Resources/Audio/BgmLoop.wav)。
// ライセンスの心配が無く、継ぎ目が目立たない形にしてある。
public static class BgmPlayer
{
    private static AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartBgm()
    {
        if (source != null) return;

        var clip = Resources.Load<AudioClip>("Audio/BgmLoop");
        if (clip == null)
        {
            Debug.LogWarning("BGM のクリップが読み込めていません (Assets/Resources/Audio/BgmLoop)。");
            return;
        }

        var host = new GameObject("BGM");
        Object.DontDestroyOnLoad(host);
        source = host.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = GameTuning.BgmVolume;
        source.Play();
        Debug.Log($"BGM再生開始: {clip.name} / 長さ {clip.length:0.0}秒 / 音量 {GameTuning.BgmVolume}");
    }
}
