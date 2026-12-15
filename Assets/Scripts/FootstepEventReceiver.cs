using UnityEngine;

// 歩行クリップ (Walk_N) のアニメーションイベントの受け口。
// Starter Assets のクリップは足音用に OnFootstep イベントを持っており、
// 受け取るメソッドが無いと再生のたびに警告が出て、エラーで止まる設定では
// 再生自体が止まってしまう (2026-12-15 実機確認)。足音は鳴らさない方針
// なので、ここでは何もしない受け口だけを用意する。
public sealed class FootstepEventReceiver : MonoBehaviour
{
    public void OnFootstep() { }
    public void OnLand() { }
}
