using UnityEngine;

// 歩行クリップ (Walk_N) のアニメーションイベントの受け口。
// Starter Assets のクリップは足音用に OnFootstep イベントを持っており、
// 受け取るメソッドが無いと再生のたびに警告が出て、エラーで止まる設定では
// 再生自体が止まってしまう (2026-12-15 実機確認)。
// 本編では FootstepCallback 経由で足音を鳴らし (2026-12-17 追加)、
// タイトル側はコールバックを付けず無音のままにする。
public sealed class FootstepEventReceiver : MonoBehaviour
{
    public System.Action FootstepCallback;

    public void OnFootstep() => FootstepCallback?.Invoke();
    public void OnLand() { }
}
