using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// リザルトシーン。クリアタイムを示し、ひと押しでタイトルへ戻る。
// ゲームを経ずにこのシーンから再生した時は、記録なしの表示で確認できる。
public sealed class ResultController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private float shownAt;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        shownAt = Time.time;
        foreach (TextMeshProUGUI label in FindObjectsOfType<TextMeshProUGUI>())
        {
            if (label.name == "ResultTime")
                label.text = GameSession.HasResult
                    ? "タイム " + GameSession.FormatTime(GameSession.ClearSeconds)
                    : "タイム --:-- （記録なし）";
        }
    }

    private void Update()
    {
        if (Time.time - shownAt < 0.75f) return; // 前のシーンの入力の持ち越しを避ける
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        bool anyInput = Mathf.Abs(input.Tilt.x) >= GameTuning.TiltDeadZone ||
                        Mathf.Abs(input.Tilt.y) >= GameTuning.TiltDeadZone || input.Shaken ||
                        Mathf.Abs(input.RotationDeltaDegrees) > GameTuning.InputDeadZone ||
                        (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                        (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame ||
                                                    Mouse.current.rightButton.wasPressedThisFrame));
        if (anyInput) RequestTitle();
    }

    public void RequestTitle()
    {
        SceneManager.LoadScene("TitleScene");
    }
}
