using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// タイトルシーン。最初のひと押し (傾け・振り・回転・キー・マウス) でゲームへ進む。
// このシーン単体で再生しても、そのまま確認できる。
public sealed class TitleController : MonoBehaviour
{
    private ControllerInput controllerInput;
    private Transform titleBall;

    private void Start()
    {
        controllerInput = GetComponent<ControllerInput>();
        // タイトルの球 (TitleBall) があれば、ゆっくり回し続けて「回すものだ」と伝える。
        GameObject ball = GameObject.Find("TitleBall");
        if (ball != null) titleBall = ball.transform;
    }

    private void Update()
    {
        if (titleBall != null)
            titleBall.Rotate(Vector3.up, GameTuning.TitleBallRotationSpeed * Time.deltaTime, Space.World);

        ControllerState input = controllerInput != null ? controllerInput.State : default;
        bool anyInput = Mathf.Abs(input.Tilt.x) >= GameTuning.TiltDeadZone ||
                        Mathf.Abs(input.Tilt.y) >= GameTuning.TiltDeadZone || input.Shaken ||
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
}
