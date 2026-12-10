using UnityEngine;

// シーンをまたいで残す、その回の状態。タイトル → ゲーム → リザルトの流れで使う。
// クリアタイムの記録と表示はしない (タイムアタックの意図は無いため、2026-12-10 の本人の指示)。
public static class GameSession
{
    // 終了後にリザルトシーンへ自動で進むか。デバッグ確認の駆動中は切る。
    public static bool AutoAdvanceToResult = true;
}
