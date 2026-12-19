using UnityEngine;
using UnityEngine.InputSystem;

public struct ControllerState
{
    public float RotationDeltaDegrees;
    public float RotationSpeedDegreesPerSecond;
    public int RotationDirection;
    public Vector2 Tilt;
    public bool Shaken;
    public float ShakeIntensity;
}

public interface IGameInput
{
    ControllerState Read(float deltaTime);
}

public sealed class DebugGameInput : IGameInput
{
    public ControllerState Read(float deltaTime)
    {
        Keyboard keyboard = Keyboard.current;
        // 実機と同じく、時計回りは負の回転量として出す。D と右ボタンが時計回り。
        float direction = 0f;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed) direction += 1f;
            if (keyboard.dKey.isPressed) direction -= 1f;
        }

        float wheelDelta = 0f;
        float mouseShakeIntensity = 0f;
        if (Mouse.current != null)
        {
            if (Mouse.current.leftButton.isPressed) direction += 1f;
            if (Mouse.current.rightButton.isPressed) direction -= 1f;
            wheelDelta = Mouse.current.scroll.ReadValue().y * GameTuning.MouseWheelDegreesPerNotch;
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            float mouseSpeed = deltaTime > 0f ? mouseDelta.magnitude / deltaTime : 0f;
            mouseShakeIntensity = Mathf.Clamp01(mouseSpeed / GameTuning.DebugMouseShakePixelsPerSecond);
        }

        bool shaken = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        bool slowRotation = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float debugSpeed = slowRotation ? GameTuning.DebugSlowRotationSpeed : GameTuning.DebugRotationSpeed;
        float keyboardSpeed = Mathf.Abs(direction) * debugSpeed;
        float delta = direction * keyboardSpeed * deltaTime + wheelDelta;
        float wheelSpeed = deltaTime > 0f ? Mathf.Abs(wheelDelta) / deltaTime : 0f;
        Vector2 tilt = Vector2.zero;
        if (keyboard != null)
        {
            tilt.x = (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f);
            tilt.y = (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f);
        }
        return new ControllerState
        {
            RotationDeltaDegrees = delta,
            RotationSpeedDegreesPerSecond = Mathf.Max(keyboardSpeed, wheelSpeed),
            RotationDirection = delta < 0f ? 1 : delta > 0f ? -1 : 0,
            Tilt = tilt,
            Shaken = shaken,
            ShakeIntensity = shaken ? 1f : mouseShakeIntensity
        };
    }
}

public sealed class ControllerInput : MonoBehaviour
{
    [SerializeField] private bool useSerialInput;
    [SerializeField] private string portName = "COM3";
    private DebugGameInput debugInput;
    private SerialGameInput serialInput;
    public ControllerState State { get; private set; }

    private void Awake()
    {
        // Escape提示はタイトルでも本編でも同じ形で出す。
        if (GetComponent<EscapeMenu>() == null) gameObject.AddComponent<EscapeMenu>();
        debugInput = new DebugGameInput();
        serialInput = useSerialInput ? new SerialGameInput(portName) : null;
        if (useSerialInput && (serialInput == null || !serialInput.IsAvailable))
            Debug.LogWarning("Serial input is not available yet. Debug input works and serial keeps retrying.");
    }

    private void Update()
    {
        // シリアルとデバッグ入力は片方だけを選ばず、両方を読んで合成する。
        // コントローラーが繋がっている時でも、キーボードとマウスで操作できる。
        // Escape提示で時間を止めている間も回転を読めるよう、実時間で読む。
        ControllerState state = debugInput.Read(Time.unscaledDeltaTime);
        if (serialInput != null) state = Merge(state, serialInput.Read(Time.unscaledDeltaTime));
        State = state;
    }

    // 傾きはより大きく倒れている方を採り、回転は両方の変化量を足す。
    // 振りはどちらかで起きていれば成立として、強さは大きい方を残す。
    private static ControllerState Merge(ControllerState debug, ControllerState serial)
    {
        float rotationDelta = debug.RotationDeltaDegrees + serial.RotationDeltaDegrees;
        // 実機では時計回りの回転が負の回転量で届く (2026-12-19 発表当日の実機確認)。
        // 向きの判定は +1 を時計回りとして、回転量の符号を反転して決める。
        // 回転量そのものは見た目の回転にそのまま使うため、符号は変えない。
        int rotationDirection = rotationDelta < 0f ? 1 : rotationDelta > 0f ? -1
            : debug.RotationDirection != 0 ? debug.RotationDirection : -serial.RotationDirection;
        return new ControllerState
        {
            RotationDeltaDegrees = rotationDelta,
            RotationSpeedDegreesPerSecond = Mathf.Max(debug.RotationSpeedDegreesPerSecond,
                serial.RotationSpeedDegreesPerSecond),
            RotationDirection = rotationDirection,
            Tilt = serial.Tilt.magnitude > debug.Tilt.magnitude ? serial.Tilt : debug.Tilt,
            Shaken = debug.Shaken || serial.Shaken,
            ShakeIntensity = Mathf.Max(debug.ShakeIntensity, serial.ShakeIntensity)
        };
    }

    // ゲーム側からコントローラー側への合図 (完了音の DFPlayer 側への受け渡し用)。
    public void SendSerialLine(string line)
    {
        serialInput?.SendLine(line);
    }

    private void OnDestroy() { serialInput?.Dispose(); }
}

