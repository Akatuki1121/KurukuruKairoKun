using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Escapeを押した時の提示 (2026-12-19 本人の希望)。
// かいろくんを時計回りに回したら再開、反時計回りに回したら終了。
// タイトルでも本編でも同じ形で、提示中は時間を止めて誤って
// 始まったり終わったりしないようにする。
public sealed class EscapeMenu : MonoBehaviour
{
    // 誤って決まらないよう、半回転の正味の回転で決める。
    private const float DecideRotationDegrees = 180f;

    public static bool IsOpen { get; private set; }

    private ControllerInput controllerInput;
    private GameObject overlay;
    private float rotationDegrees;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        controllerInput = GetComponent<ControllerInput>();
    }

    private void LateUpdate()
    {
        Keyboard keyboard = Keyboard.current;
        if (!IsOpen)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Open();
            return;
        }

        // 提示中は回転だけを読む。逆向きに戻した分は差し引く。
        // 実機では時計回りの回転が負の回転量で届く (2026-12-19 発表当日の実機確認で
        // 表示と実態が逆だったため)。符号を反転して、正を時計回りとして数える。
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        rotationDegrees -= input.RotationDeltaDegrees;
        if (rotationDegrees >= DecideRotationDegrees) Close();
        else if (rotationDegrees <= -DecideRotationDegrees) Quit();
        else if (keyboard != null &&
                 (keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
            Close();
    }

    private void Open()
    {
        IsOpen = true;
        rotationDegrees = 0f;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        if (overlay == null) overlay = BuildOverlay();
        overlay.SetActive(true);
        Debug.Log("Escape提示: 時計回りで再開、反時計回りで終了");
    }

    private void Close()
    {
        IsOpen = false;
        rotationDegrees = 0f;
        Time.timeScale = previousTimeScale;
        if (overlay != null) overlay.SetActive(false);
        Debug.Log("Escape提示: 再開");
    }

    private void Quit()
    {
        Debug.Log("Escape提示: 終了");
        IsOpen = false;
        Time.timeScale = previousTimeScale;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        if (IsOpen)
        {
            IsOpen = false;
            Time.timeScale = previousTimeScale;
        }
    }

    // 画面中央に、半透明の白い板と案内文を出す。
    // フォントはシーンにある文字から借りて、文字化けを避ける。
    private GameObject BuildOverlay()
    {
        var canvasObject = new GameObject("EscapeMenuCanvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("EscapeMenuPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        var panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(1100f, 340f);
        panel.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.92f);

        var labelObject = new GameObject("EscapeMenuLabel", typeof(RectTransform),
            typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(panel.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(40f, 30f);
        labelRect.offsetMax = new Vector2(-40f, -30f);
        var label = labelObject.GetComponent<TextMeshProUGUI>();
        // 自分自身を拾うと日本語フォントが付かず文字化けするため、
        // シーンにある別の文字からフォントを借りる。
        foreach (TextMeshProUGUI sceneLabel in
                 FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
        {
            if (sceneLabel == label || sceneLabel.font == null) continue;
            label.font = sceneLabel.font;
            label.fontSharedMaterial = sceneLabel.fontSharedMaterial;
            break;
        }
        label.text = "かいろくんを時計回りに回すと再開\n反時計回りに回すと終了";
        label.fontSize = 56f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.0061f, 0.0356f, 0.0176f);
        label.raycastTarget = false;

        canvasObject.SetActive(false);
        return canvasObject;
    }
}
