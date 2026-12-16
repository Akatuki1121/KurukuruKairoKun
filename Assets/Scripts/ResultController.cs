using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// リザルトシーン。クリアを示し、ひと押しでタイトルへ戻る。タイム表示はしない。
// クリア表示を見せる間はガードで確保し、戻る入力は意図のあるもの
// (しっかり傾ける・振る・キー・マウス) に限る。回転の継続だけでは戻らない。
public sealed class ResultController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private float shownAt;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        ApplyReadablePanels();
        shownAt = Time.time;
    }

    private void Update()
    {
        if (Time.time - shownAt < GameTuning.ResultReturnGuardSeconds) return; // クリア表示を見せる間と、前のシーンの入力の持ち越しを避ける
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        bool anyInput = input.Tilt.magnitude >= GameTuning.SceneTransitionTiltMagnitude || input.Shaken ||
                        (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                        (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame ||
                                                    Mouse.current.rightButton.wasPressedThisFrame));
        if (anyInput) RequestTitle();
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
