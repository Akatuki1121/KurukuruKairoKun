using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ステージの見た目を画像で確かめるための撮影用スクリプト。
// Assets/Editor/kairo-capture-request.txt が置かれた状態で Unity が読み込み直されると、
// 3 つの視点から撮影して Downloads へ PNG を出し、印のファイルを消す。
public static class KairoStageCapture
{
    private const string TriggerPath = "Assets/Editor/kairo-capture-request.txt";
    private const string OutputDir = "C:/Users/sou/Downloads/";

    [InitializeOnLoadMethod]
    private static void RunRequestedCapture()
    {
        if (!System.IO.File.Exists(TriggerPath)) return;
        System.IO.File.Delete(TriggerPath);
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlaying) Capture();
        };
    }

    public static void Capture()
    {
        // 撮影も本番シーン (MainScene) 専用。開いているシーンが違う時は開き直す。
        const string mainScenePath = "Assets/Scenes/MainScene.unity";
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != mainScenePath)
        {
            if (activeScene.isDirty) EditorSceneManager.SaveScene(activeScene);
            EditorSceneManager.OpenScene(mainScenePath, OpenSceneMode.Single);
        }
        Camera main = Camera.main;
        if (main != null)
            Shoot(main.transform.position, main.transform.rotation, main.fieldOfView, "kairo-view-main.png");

        // 真上からの全体 (道の形を見る用)
        Shoot(new Vector3(0f, 36f, 0.8f), Quaternion.Euler(90f, 0f, 0f), 50f, "kairo-view-top.png");
        // 斜めの広い視点 (装飾と立体の見え方を見る用)
        var widePos = new Vector3(-6f, 15f, -19f);
        var wideRot = Quaternion.LookRotation(new Vector3(2f, 0f, 2f) - widePos);
        Shoot(widePos, wideRot, 55f, "kairo-view-wide.png");
        Debug.Log("ステージ撮影: 完了しました");
    }

    internal static void Shoot(Vector3 position, Quaternion rotation, float fov, string fileName)
    {
        var go = new GameObject("CaptureCamera");
        Camera cam = go.AddComponent<Camera>();
        cam.transform.position = position;
        cam.transform.rotation = rotation;
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var rt = new RenderTexture(1600, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(OutputDir + fileName, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}

// 再読み込み用の更新印 2026-12-10 緑化撮影
// reload 2026-12-12 basecolor
