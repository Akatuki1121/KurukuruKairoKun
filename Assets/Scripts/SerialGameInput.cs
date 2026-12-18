using System;
using System.Globalization;
using System.IO.Ports;
using UnityEngine;

public sealed class SerialGameInput : IGameInput, IDisposable
{
    private const int BaudRate = 115200;
    private const int SerialReadTimeoutMilliseconds = 1;
    private const int SerialFieldCount = 6;
    private const string StartMarker = "S";
    private const string EndMarker = "E";
    // 接続できない間、開き直しを試みる間隔 (秒)。再生の開始時点で受け側が
    // まだ繋がっていなくても、後から繋がればそのまま使い始められるようにする。
    private const float ReconnectIntervalSeconds = 1f;
    private readonly string preferredPortName;
    private SerialPort port;
    private float reconnectTimer;
    private string pending = string.Empty;
    private ControllerState latest;
    private bool disposed;
    private Vector2 previousTilt;
    private bool hasPreviousTilt;
    private Vector2 neutralTilt;
    private bool hasNeutralTilt;
    private Vector2 smoothedStick;
    private bool hasSmoothedStick;
    private Vector2 stickTarget;
    private bool hasStickTarget;
    public bool IsAvailable => port != null && port.IsOpen && !disposed;

    public SerialGameInput(string portName)
    {
        preferredPortName = portName;
        if (!TryOpen())
            Debug.LogWarning("Serial input is not available yet. Will keep retrying.");
    }

    // 指定のポートをまず試し、無ければ今あるポートを順に試す。
    // USB の挿し直しでポート番号が変わっても (COM3 と COM4 のような入れ替わりでも)、
    // 受け側へ繋ぎ直せるようにするため。開けた時だけ true。
    private bool TryOpen()
    {
        if (disposed || string.IsNullOrWhiteSpace(preferredPortName)) return false;
        if (TryOpenPort(preferredPortName)) return true;
        string[] availablePorts;
        try { availablePorts = SerialPort.GetPortNames(); }
        catch (Exception) { return false; }
        foreach (string candidate in availablePorts)
        {
            if (candidate == preferredPortName) continue;
            if (TryOpenPort(candidate)) return true;
        }
        return false;
    }

    private bool TryOpenPort(string candidate)
    {
        SerialPort candidatePort = null;
        try
        {
            candidatePort = new SerialPort(candidate, BaudRate);
            candidatePort.ReadTimeout = SerialReadTimeoutMilliseconds;
            candidatePort.Open();
            port = candidatePort;
            pending = string.Empty;
            return true;
        }
        catch (Exception)
        {
            try { candidatePort?.Dispose(); } catch (Exception) { }
            return false;
        }
    }

    private void ClosePort()
    {
        if (port == null) return;
        try { if (port.IsOpen) port.Close(); } catch (Exception) { }
        try { port.Dispose(); } catch (Exception) { }
        port = null;
    }

    public ControllerState Read(float deltaTime)
    {
        if (disposed) return default;
        if (port == null || !port.IsOpen)
        {
            // 繋がっていない間は、間隔を空けて開き直しを試み続ける。
            reconnectTimer += deltaTime;
            if (reconnectTimer >= ReconnectIntervalSeconds)
            {
                reconnectTimer = 0f;
                TryOpen();
            }
            return default;
        }
        try
        {
            pending += port.ReadExisting();
            int start;
            while ((start = pending.IndexOf(StartMarker, StringComparison.Ordinal)) >= 0)
            {
                int end = pending.IndexOf(EndMarker, start + 1, StringComparison.Ordinal);
                if (end < 0)
                {
                    if (start > 0) pending = pending.Substring(start);
                    break;
                }

                Parse(pending.Substring(start + 1, end - start - 1), deltaTime);
                pending = pending.Substring(end + 1);
            }
            if (pending.IndexOf(StartMarker, StringComparison.Ordinal) < 0) pending = string.Empty;
        }
        catch (Exception exception)
        {
            // 読み取りで落ちた時は、そのポートは閉じて開き直しの対象にする。
            // 落ちたまま毎フレーム読み続けると、警告だけが積み上がって直らないため。
            Debug.LogWarning("Serial read failed: " + exception.Message);
            ClosePort();
            return default;
        }

        // 傾きの指数平滑はフレームに 1 回だけ。パケットが来ないフレームでも
        // 直前の傾きを保ち続ける (0 へ戻すと移動が止まっては進む段差になる)。
        if (hasStickTarget)
        {
            if (!hasSmoothedStick)
            {
                smoothedStick = stickTarget;
                hasSmoothedStick = true;
            }
            else
            {
                float blend = deltaTime > 0f
                    ? 1f - Mathf.Exp(-GameTuning.SerialTiltSmoothingResponse * deltaTime)
                    : 1f;
                smoothedStick = Vector2.Lerp(smoothedStick, stickTarget, blend);
            }
            latest.Tilt = smoothedStick;
        }

        ControllerState result = latest;
        // 回転量や振りのような出来事の分だけを消し、傾きは次のフレームへ残す。
        latest.RotationDeltaDegrees = 0f;
        latest.RotationSpeedDegreesPerSecond = 0f;
        latest.RotationDirection = 0;
        latest.Shaken = false;
        latest.ShakeIntensity = 0f;
        return result;
    }

    private void Parse(string payload, float deltaTime)
    {
        // S,deltaDegrees,speedDegreesPerSecond,direction,tiltX,tiltY,shake,E
        string[] fields = payload.Split(',');
        // フレームは E の直前に区切りのカンマが入るため、末尾の空の要素はフィールドとして数えない。
        int fieldCount = fields.Length;
        while (fieldCount > 0 && fields[fieldCount - 1].Length == 0) fieldCount--;
        if (fieldCount != SerialFieldCount) return;
        if (!float.TryParse(fields[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float delta) ||
            !float.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float speed) ||
            !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int direction) ||
            !float.TryParse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float tiltX) ||
            !float.TryParse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float tiltY) ||
            !int.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int shake)) return;

        latest.RotationDeltaDegrees += delta;
        latest.Shaken |= shake != 0;
        float tiltChangeRate = hasPreviousTilt && deltaTime > 0f
            ? (new Vector2(tiltX, tiltY) - previousTilt).magnitude / deltaTime
            : 0f;
        float derivedShake = Mathf.Clamp01(tiltChangeRate / GameTuning.SerialTiltChangeNormalization);
        latest.ShakeIntensity = Mathf.Max(latest.ShakeIntensity, derivedShake,
            shake != 0 ? GameTuning.SerialShakeFlagIntensity : 0f);
        previousTilt = new Vector2(tiltX, tiltY);
        hasPreviousTilt = true;
        if (delta != 0f)
        {
            latest.RotationSpeedDegreesPerSecond = Mathf.Max(latest.RotationSpeedDegreesPerSecond, speed);
            latest.RotationDirection = Mathf.Clamp(direction, -1, 1);
        }
        // 実機の傾きは角度（度）で届き、平らな姿勢でも取り付け向きの分だけずれている。
        // ゲーム側は -1〜1 のスティックとして読むため、最初の姿勢を基準に引き、
        // 基準からの傾きを倒し具合へ割り直してから渡す。
        // 届く 2 つの角度は、コントローラー側で atan2 へ直した物 (2026-12-09 の直し):
        // tiltX 欄 = 前後の傾き atan2(gy, gx)、tiltY 欄 = 左右の傾き atan2(gz, gx)。
        // 以前の atan2(gx, sqrt(gy^2+gz^2)) は静止姿勢で 80 度付近に張り付き、
        // 左右の片側がほとんど動かず、もう片側の符号も取れなかった。
        // スティックの x は左右 (tiltY 欄)、y は前後 (tiltX 欄) へ割り当てる。
        // 左右の符号は実機の結果が基準: 2026-12-15 の実機確認で
        // 「右に倒したら左へ行った」ため、x は tiltY 欄をそのまま入れる形へ戻した。
        // 前後の符号も実機の結果が基準: 2026-12-19 の実機確認で
        // 「移動上下だけ逆」のため、y は tiltX 欄の符号を反転して入れる。
        Vector2 rawTilt = new Vector2(tiltY, -tiltX);
        if (!hasNeutralTilt)
        {
            neutralTilt = rawTilt;
            hasNeutralTilt = true;
        }
        Vector2 stickTilt = (rawTilt - neutralTilt) / GameTuning.SerialTiltFullDeflectionDegrees;
        if (stickTilt.magnitude > 1f) stickTilt = stickTilt.normalized;
        // 平滑化はここ (パケットごと) ではしない。1 フレームに複数パケットが
        // 溜まると平滑化が重なって傾きが一気に跳び、位置の段差になるため
        // (2026-12-15 実機確認「ワープしてたような」)。目標だけを残し、
        // 平滑化は Read でフレームに 1 回だけ行う。
        stickTarget = stickTilt;
        hasStickTarget = true;
    }

    // コントローラー側への合図を 1 行送る。受け側がまだ繋がっていない時は送らない。
    public void SendLine(string line)
    {
        if (disposed || port == null || !port.IsOpen || string.IsNullOrEmpty(line)) return;
        try { port.Write(line + "\n"); }
        catch (Exception) { ClosePort(); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        ClosePort();
    }
}
