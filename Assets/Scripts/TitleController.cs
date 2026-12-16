using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// タイトルシーン。最初のひと押し (しっかり傾ける・振る・回す・キー・マウス) でゲームへ進む。
// 傾きは、説明中にコントローラーを持っている間の誤開始を避けるため、
// はっきり倒した時だけ開始に使う。このシーン単体で再生しても、そのまま確認できる。
public sealed class TitleController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private Transform titleBall;
    private Vector3 titleBallBasePosition;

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
        GameObject hara = GameObject.Find("原ゼミちゃん");
        if (hara != null)
        {
            if (hara.GetComponent<FootstepEventReceiver>() == null)
                hara.AddComponent<FootstepEventReceiver>();
            Animator animator = hara.GetComponent<Animator>();
            if (animator != null)
            {
                animator.SetBool("IsCarrying", true);
                animator.SetFloat("Speed", 0.8f);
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
        bool anyInput = input.Tilt.magnitude >= GameTuning.SceneTransitionTiltMagnitude || input.Shaken ||
                        Mathf.Abs(input.RotationDeltaDegrees) > GameTuning.InputDeadZone ||
                        (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                        (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame ||
                                                    Mouse.current.rightButton.wasPressedThisFrame));
        if (anyInput) RequestStart();
    }

    public void RequestStart()
    {
        SceneManager.LoadScene("MainScene");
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
