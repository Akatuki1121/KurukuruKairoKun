using UnityEngine;

public sealed partial class KairoGame
{

    // 完了の合図をコントローラー側へ送り、対応する音を Unity 側でも鳴らす。
    // 当初は DFPlayer 側で鳴らす分担 (2026-12-07) だったが、DFPlayer が鳴らないため
    // 2026-12-15 に Unity 側で受ける形へ寄せた。シリアルへの合図送信は残してあるので、
    // DFPlayer が直った時はコントローラー側と Unity 側の両方で鳴る形になる。
    // P = 金庫式の要素が 1 つ完了、C = ネジが 1 本完了、F = ゴール。
    private void NotifyController(string marker)
    {
        if (controllerInput != null) controllerInput.SendSerialLine(marker);
        PlayCompletionSound(marker);
    }
}
