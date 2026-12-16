using UnityEngine;

// 回転している感の演出: かいろくん (とスピン中のネジ) の周りに、回転の向きへ
// 流れる弧状の軌跡線を出す (2026-12-16 本人の希望「回転してる感ほしいな」)。
// 弧は3本で、頭が濃く尾へ向けて薄れる形は Shader Graph (Kairo/SpinArc) が担い、
// ここでは弧の形 (環状の帯) と、速さに応じた濃さ・回転の追従だけを持つ。
// ステージの物ではなく演出の部品なので、シーンへは置かず実行時に作る。
public sealed class SpinArcEffect : MonoBehaviour
{
    private const int ArcCount = 3;
    private const int ArcSegments = 18;
    private const float ArcDegrees = 82f;

    private Material arcMaterial;
    private MeshFilter[] arcFilters;
    private float innerRadius;
    private float outerRadius;
    private bool horizontalPlane;
    private int direction = 1;
    private float angleDegrees;
    private float intensity;

    // 弧の一式を作る。horizontalPlane はネジ用 (XZ平面)、それ以外はかいろくん用 (XY平面)。
    public static SpinArcEffect Create(Material material, float inner, float outer, bool horizontal)
    {
        var go = new GameObject(horizontal ? "Spin arcs (screw)" : "Spin arcs (ball)");
        var effect = go.AddComponent<SpinArcEffect>();
        effect.arcMaterial = material;
        effect.innerRadius = inner;
        effect.outerRadius = outer;
        effect.horizontalPlane = horizontal;
        effect.arcFilters = new MeshFilter[ArcCount];
        for (int i = 0; i < ArcCount; i++)
        {
            var arc = new GameObject("Arc " + (i + 1));
            arc.transform.SetParent(go.transform, false);
            var filter = arc.AddComponent<MeshFilter>();
            var renderer = arc.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            effect.arcFilters[i] = filter;
        }
        effect.RebuildMeshes();
        go.SetActive(false);
        return effect;
    }

    // 毎フレームの更新: 中心位置へ寄せ、回転量の分だけ弧を回し、
    // 速さに応じて濃さ (_Intensity) を滑らかに変える。止まれば消える。
    public void UpdateEffect(Vector3 center, float rotationDeltaDegrees, float speedDegreesPerSecond, float deltaTime)
    {
        if (Mathf.Abs(rotationDeltaDegrees) > GameTuning.InputDeadZone)
        {
            int sign = rotationDeltaDegrees > 0f ? 1 : -1;
            if (sign != direction)
            {
                direction = sign;
                RebuildMeshes();
            }
            // 弧は回転そのものより少し遅れて追いかける形にして、流れが見えるようにする。
            angleDegrees += rotationDeltaDegrees * GameTuning.SpinArcFollowRatio;
        }
        float target = Mathf.Clamp01(speedDegreesPerSecond / GameTuning.SpinArcFullSpeedDegrees);
        float blend = 1f - Mathf.Exp(-GameTuning.SpinArcIntensityResponse * deltaTime);
        intensity = Mathf.Lerp(intensity, target, blend);
        bool visible = intensity > 0.02f;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (!visible) return;
        transform.position = center;
        transform.rotation = horizontalPlane
            ? Quaternion.Euler(0f, angleDegrees, 0f)
            : Quaternion.Euler(0f, 0f, angleDegrees);
        if (arcMaterial != null && arcMaterial.HasProperty("_Intensity"))
            arcMaterial.SetFloat("_Intensity", intensity * GameTuning.SpinArcMaxIntensity);
    }

    // 弧の帯を作り直す。回転の向きが変わった時だけ呼ぶ。
    // UV.x は頭 (0) から尾 (1) で、シェーダー側が尾へ向けて薄くする。
    private void RebuildMeshes()
    {
        for (int i = 0; i < ArcCount; i++)
        {
            float offset = i * (360f / ArcCount);
            arcFilters[i].sharedMesh = BuildArcMesh(offset);
        }
    }

    private Mesh BuildArcMesh(float offsetDegrees)
    {
        var vertices = new Vector3[(ArcSegments + 1) * 2];
        var uvs = new Vector2[vertices.Length];
        var triangles = new int[ArcSegments * 6];
        for (int s = 0; s <= ArcSegments; s++)
        {
            float ratio = s / (float)ArcSegments;
            // 頭を回転の進む側に置き、尾は後ろへ伸ばす。
            float angle = (offsetDegrees - direction * ArcDegrees * ratio) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            // かいろくんはカメラ向きの軸で回るため弧はXY平面、ネジは縦軸のためXZ平面。
            // ネジ側は上から見た回転の向きに合わせ、sin の符号を反転させる。
            vertices[s * 2] = horizontalPlane
                ? new Vector3(cos * innerRadius, 0f, -sin * innerRadius)
                : new Vector3(cos * innerRadius, sin * innerRadius, 0f);
            vertices[s * 2 + 1] = horizontalPlane
                ? new Vector3(cos * outerRadius, 0f, -sin * outerRadius)
                : new Vector3(cos * outerRadius, sin * outerRadius, 0f);
            uvs[s * 2] = new Vector2(ratio, 0f);
            uvs[s * 2 + 1] = new Vector2(ratio, 1f);
            if (s < ArcSegments)
            {
                int v = s * 2;
                int t = s * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
        }
        var mesh = new Mesh { name = "Spin arc" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        // 法線が無いと光の当たり方が壊れて色が抜けるため、面の向きを明示する。
        var normals = new Vector3[vertices.Length];
        Vector3 normal = horizontalPlane ? Vector3.up : Vector3.back;
        for (int i = 0; i < normals.Length; i++) normals[i] = normal;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
