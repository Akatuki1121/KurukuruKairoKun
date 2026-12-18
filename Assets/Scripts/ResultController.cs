using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// リザルトシーン。クリアを示し、ひと押しでタイトルへ戻る。タイム表示はしない。
// クリア表示を見せる間はガードで確保し、戻る入力は意図のあるもの
// (しっかり傾ける・振る・Enterキー) に限る。Escapeやクリックでは戻らない。
public sealed class ResultController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private float shownAt;
    // リザルトの動き: 題は跳ねて出て小さく上下し、案内はゆっくり明滅する。
    private RectTransform titleRect;
    private Vector2 titleBasePosition;
    private Vector3 titleBaseScale;
    private TextMeshProUGUI hintLabel;
    private Color hintBaseColor;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        ApplyReadablePanels();
        CacheResultMotionTargets();
        shownAt = Time.time;
    }

    private void Update()
    {
        UpdateResultMotion();
        if (EscapeMenu.IsOpen) return;
        if (Time.time - shownAt < GameTuning.ResultReturnGuardSeconds) return; // クリア表示を見せる間と、前のシーンの入力の持ち越しを避ける
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        bool anyInput = input.Tilt.magnitude >= GameTuning.SceneTransitionTiltMagnitude || input.Shaken ||
                        (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame);
        if (anyInput) RequestTitle();
    }

    private void CacheResultMotionTargets()
    {
        foreach (TextMeshProUGUI label in FindObjectsByType<TextMeshProUGUI>())
        {
            if (label.name == "ResultTitle")
            {
                titleRect = (RectTransform)label.transform;
                titleBasePosition = titleRect.anchoredPosition;
                titleBaseScale = titleRect.localScale;
            }
            else if (label.name == "ResultHint")
            {
                hintLabel = label;
                hintBaseColor = label.color;
            }
        }
    }

    private void UpdateResultMotion()
    {
        float elapsed = Time.time - shownAt;
        if (titleRect != null)
        {
            // 出た直後は少し跳ねて収まり、その後は小さく上下する。
            float pop = Mathf.Clamp01(elapsed / 0.45f);
            float eased = 1f - Mathf.Pow(1f - pop, 3f);
            float overshoot = Mathf.Sin(pop * Mathf.PI) * 0.08f;
            titleRect.localScale = titleBaseScale * (0.85f + 0.15f * eased + overshoot);
            float bob = elapsed > 0.45f ? Mathf.Sin((elapsed - 0.45f) * 2.2f) * 6f : 0f;
            titleRect.anchoredPosition = titleBasePosition + new Vector2(0f, bob);
        }
        if (hintLabel != null)
        {
            // 戻れるようになる頃から、案内をゆっくり明滅させて気づける形にする。
            float fade = Mathf.Clamp01((elapsed - GameTuning.ResultReturnGuardSeconds) / 0.6f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(elapsed * 2.6f);
            Color color = hintBaseColor;
            color.a = hintBaseColor.a * fade * pulse;
            hintLabel.color = color;
        }
    }

    public void RequestTitle()
    {
        SceneManager.LoadScene("TitleScene");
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
