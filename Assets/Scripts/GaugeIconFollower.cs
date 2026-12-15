using UnityEngine;

// ゲージの印を、名前の表示・非表示に合わせる。
public sealed class GaugeIconFollower : MonoBehaviour
{
    public GameObject target;
    private UnityEngine.UI.Image image;
    private void Awake() => image = GetComponent<UnityEngine.UI.Image>();
    private void LateUpdate()
    {
        if (image != null && target != null) image.enabled = target.activeSelf;
    }
}
