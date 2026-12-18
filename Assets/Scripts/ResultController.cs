using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// リザルトシーン。クリアを示し、かいろくんが音無しで3回転くるくる回る
// 動きと小さく跳ねる動きを繰り返す。タイム表示はしない。
// 終了はコントローラーのかいろくんを2回転させた時 (2026-12-19 本人の希望)。
// 予備はEnterキーだけにし、クリックや傾き・振りでは終わらない。
public sealed class ResultController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private float shownAt;
    private Transform resultBall;
    private Vector3 resultBallBasePosition;
    private float endRotationDegrees;
    private bool titleRequested;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        ApplyReadablePanels();
        shownAt = Time.time;
        GameObject ball = GameObject.Find("ResultBall");
        if (ball != null)
        {
            resultBall = ball.transform;
            resultBallBasePosition = resultBall.position;
        }
    }

    private void Update()
    {
        UpdateResultBall();
        if (EscapeMenu.IsOpen) return;
        if (Time.time - shownAt < GameTuning.ResultReturnGuardSeconds) return; // クリア表示を見せる間と、前のシーンの入力の持ち越しを避ける
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        // 2回転の積み上げ: 逆向きに回した分は差し引く (正味の回転量)。
        endRotationDegrees += input.RotationDeltaDegrees;
        bool rotatedTwoTurns = Mathf.Abs(endRotationDegrees) >= GameTuning.ResultEndRotationDegrees;
        bool fallbackInput = Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;
        if (rotatedTwoTurns || fallbackInput) RequestTitle();
    }

    // 音無しで、3回転くるくる回る動きと小さく跳ねる動きを繰り返す。
    // 回転はベイブレードのように垂直軸で回す。
    private void UpdateResultBall()
    {
        if (resultBall == null) return;
        float cycle = GameTuning.ResultBallSpinSeconds + GameTuning.ResultBallHopSeconds;
        float t = Mathf.Repeat(Time.time - shownAt, cycle);
        if (t < GameTuning.ResultBallSpinSeconds)
        {
            float speed = GameTuning.ResultBallSpinDegrees / GameTuning.ResultBallSpinSeconds;
            resultBall.Rotate(Vector3.up, speed * Time.deltaTime, Space.World);
            resultBall.position = resultBallBasePosition;
        }
        else
        {
            float ratio = (t - GameTuning.ResultBallSpinSeconds) / GameTuning.ResultBallHopSeconds;
            float hop = Mathf.Sin(ratio * Mathf.PI) * GameTuning.ResultBallHopHeight;
            resultBall.position = resultBallBasePosition + Vector3.up * hop;
        }
    }

    public void RequestTitle()
    {
        if (titleRequested) return;
        titleRequested = true;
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
