using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// タイトルシーン。かいろくんを時計回りでも反時計回りでも一回転回したらゲームへ進む
// (2026-12-16 本人の希望)。傾き・振りでは開始しない。キー・マウスは予備。
// このシーン単体で再生しても、そのまま確認できる。
public sealed class TitleController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private Transform titleBall;
    private Transform hara;
    private Animator haraAnimator;
    private Vector3 titleBallBasePosition;
    private float startRotationDegrees;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        ApplyReadablePanels();
        // タイトルの球 (TitleBall) があれば、ゆっくり回し続けて「回すものだ」と伝える。
        GameObject ball = GameObject.Find("TitleBall");
        if (ball != null)
        {
            titleBall = ball.transform;
            titleBallBasePosition = titleBall.position;
        }
        // 原ゼミちゃんがかいろくんを抱えて歩く姿をタイトルにする (2026-12-16 本人の希望)。
        // 歩行クリップの足音イベントの受け口も付けて、警告が出ない形にする。
        GameObject haraObject = GameObject.Find("原ゼミちゃん");
        if (haraObject != null)
        {
            hara = haraObject.transform;
            if (haraObject.GetComponent<FootstepEventReceiver>() == null)
                haraObject.AddComponent<FootstepEventReceiver>();
            haraAnimator = haraObject.GetComponent<Animator>();
            if (haraAnimator != null)
            {
                haraAnimator.SetBool("IsCarrying", true);
                haraAnimator.SetFloat("Speed", 0.8f);
            }
        }
    }

    private void Update()
    {
        if (titleBall != null)
        {
            titleBall.Rotate(Vector3.up, GameTuning.TitleBallRotationSpeed * Time.deltaTime, Space.World);
            // 歩くリズムに合わせて、抱えた球がわずかに上下する。
            float bob = Mathf.Sin(Time.time * Mathf.PI * 2f * 1.65f) * 0.015f;
            titleBall.position = titleBallBasePosition + Vector3.up * bob;
        }

        ControllerState input = controllerInput != null ? controllerInput.State : default;
        // 一回転の積み上げ: 逆向きに回した分は差し引く (正味の回転量)。
        startRotationDegrees += input.RotationDeltaDegrees;
        bool rotatedFullTurn = Mathf.Abs(startRotationDegrees) >= GameTuning.TitleStartRotationDegrees;
        bool fallbackInput = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                             (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame ||
                                                         Mouse.current.rightButton.wasPressedThisFrame));
        if (rotatedFullTurn || fallbackInput) RequestStart();
    }

    // 歩行クリップの腕振りの上へ、かいろくんを支える腕の形を重ねる。
    private void LateUpdate()
    {
        CarryArmPose.Apply(haraAnimator, hara, 1f);
    }

    private bool startRequested;

    public void RequestStart()
    {
        if (startRequested) return;
        startRequested = true;
        PlayTitleStartSound();
        SceneManager.LoadScene("MainScene");
    }

    // 開始の合図。シーン遷移で途切れないよう、常駐の受け口で鳴らしてから移る。
    // 音源は Kenney の CC0 パック interface/confirmation_002 (2026-12-17 追加)。
    private static void PlayTitleStartSound()
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/TitleStart");
        if (clip == null)
        {
            Debug.LogWarning("タイトル開始音のクリップが読み込めていません (Assets/Resources/Audio/TitleStart)。");
            return;
        }
        var host = new GameObject("TitleStartSound");
        DontDestroyOnLoad(host);
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.PlayOneShot(clip, GameTuning.TitleStartVolume);
        Debug.Log($"効果音: タイトル開始 ({clip.name}) を再生");
        Object.Destroy(host, clip.length + 0.1f);
    }

    // 文字が背景に沈まないよう、半透明の白い帯を文字の後ろへ置く (2026-12-13 本人指摘)。
    private static void ApplyReadablePanels()
    {
        foreach (TextMeshProUGUI label in FindObjectsByType<TextMeshProUGUI>())
        {
            label.color = new Color(0.0061f, 0.0356f, 0.0176f);
            Transform parent = label.transform.parent;
            if (parent == null || parent.Find(label.name + "Panel") != null) continue;
            var go = new GameObject(label.name + "Panel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            var labelRect = (RectTransform)label.transform;
            rect.anchorMin = labelRect.anchorMin;
            rect.anchorMax = labelRect.anchorMax;
            rect.pivot = labelRect.pivot;
            rect.anchoredPosition = labelRect.anchoredPosition;
            rect.sizeDelta = labelRect.sizeDelta + new Vector2(60f, 24f);
            var image = go.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.78f);
            image.raycastTarget = false;
            go.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
        }
    }
}
