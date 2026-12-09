using UnityEngine;

public sealed partial class KairoGame
{

    // 完了の合図をコントローラー側へ送る。受け側が DFPlayer の効果音へつなぐ前提で、
    // ゲーム側は合図を出す所まで (2026-12-07 の音の出し先の決定に合わせた分担)。
    // P = 金庫式の要素が 1 つ完了、C = ネジが 1 本完了、F = ゴール。
    private void NotifyController(string marker)
    {
        if (controllerInput != null) controllerInput.SendSerialLine(marker);
    }
}
