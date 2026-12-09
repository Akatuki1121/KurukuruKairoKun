using UnityEngine;

// シーンをまたいで残す、その回の結果。タイトル → ゲーム → リザルトの流れで使う。
// どのシーンから再生を始めても壊れないよう、記録が無い時は「記録なし」で表示する。
public static class GameSession
{
    public static bool HasResult;
    public static float ClearSeconds;

    // 終了後にリザルトシーンへ自動で進むか。デバッグ確認の駆動中は切る。
    public static bool AutoAdvanceToResult = true;

    public static void RecordClear(float seconds)
    {
        HasResult = true;
        ClearSeconds = seconds;
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{total / 60}:{total % 60:00}";
    }
}
