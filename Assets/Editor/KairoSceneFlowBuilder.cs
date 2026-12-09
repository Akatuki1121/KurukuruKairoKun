using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// タイトルとリザルトを独立シーンにする。どのシーンから再生しても確認できる形:
// TitleScene はひと押しでゲームへ、MainScene はタイトル表示なしで運搬から始まり、
// ResultScene は記録が無ければ「記録なし」で出し、ひと押しでタイトルへ戻る。
public static class KairoSceneFlowBuilder
{
    private const string MainScenePath = "Assets/Scenes/MainScene.unity";
    private const string TitleScenePath = "Assets/Scenes/TitleScene.unity";
    private const string ResultScenePath = "Assets/Scenes/ResultScene.unity";

    [MenuItem("Kairo/タイトルとリザルトのシーンを作る")]
    public static bool Build()
    {
        TMP_FontAsset font = FindFont();

        BuildTitleScene(font);
        BuildResultScene(font);
        RemoveTitleFromMainScene();
        AddToBuildSettings(TitleScenePath);
        AddToBuildSettings(ResultScenePath);
        Debug.Log("シーンフロー: TitleScene と ResultScene を用意しました");
        return true;
    }

    private static TMP_FontAsset FindFont()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font != null) return font;
        }
        return null;
    }

    private static void BuildTitleScene(TMP_FontAsset font)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Camera cam = MakeCamera(new Color(0.10f, 0.16f, 0.24f));
        cam.transform.position = new Vector3(0, 2.2f, -6);
        // 床とボールの目印だけ置く (タイトルの確認に要る分だけ)
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.position = new Vector3(0, -0.05f, 0);
        floor.transform.localScale = new Vector3(14, 0.1f, 8);
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "TitleBall";
        ball.transform.position = new Vector3(0, 0.45f, 0);
        ball.transform.localScale = Vector3.one * 0.84f;

        GameObject canvas = MakeCanvas();
        MakeLabel(canvas, "TitleText", "くるくる かいろくん", 96, new Vector2(0, 90), font);
        MakeLabel(canvas, "StartHint", "傾ける・振る・回す・キー入力でスタート", 32, new Vector2(0, -60), font);

        var controller = new GameObject("Title Controller");
        controller.AddComponent<TitleController>();
        AddControllerInput(controller);

        var light = new GameObject("Light");
        Light l = light.AddComponent<Light>();
        l.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientLight = new Color(0.5f, 0.53f, 0.58f);

        EditorSceneManager.SaveScene(scene, TitleScenePath);
    }

    private static void BuildResultScene(TMP_FontAsset font)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeCamera(new Color(0.12f, 0.20f, 0.16f));

        GameObject canvas = MakeCanvas();
        MakeLabel(canvas, "ResultTitle", "クリア！", 80, new Vector2(0, 110), font);
        MakeLabel(canvas, "ResultTime", "タイム --:--", 44, new Vector2(0, 10), font);
        MakeLabel(canvas, "ResultHint", "傾ける・振る・回す・キー入力でタイトルへ", 28, new Vector2(0, -80), font);

        var controller = new GameObject("Result Controller");
        controller.AddComponent<ResultController>();
        AddControllerInput(controller);

        EditorSceneManager.SaveScene(scene, ResultScenePath);
    }

    private static void RemoveTitleFromMainScene()
    {
        Scene active = EditorSceneManager.GetActiveScene();
        if (active.path != MainScenePath)
        {
            if (active.isDirty) EditorSceneManager.SaveScene(active);
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }
        GameObject title = GameObject.Find("Title");
        if (title != null)
        {
            Object.DestroyImmediate(title);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("シーンフロー: MainScene から Title を外しました");
        }
    }

    private static Camera MakeCamera(Color background)
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        go.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        return cam;
    }

    private static GameObject MakeCanvas()
    {
        var canvas = new GameObject("HUD");
        Canvas c = canvas.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.AddComponent<CanvasScaler>();
        canvas.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static void MakeLabel(GameObject canvas, string name, string text, float size, Vector2 pos, TMP_FontAsset font)
    {
        var go = new GameObject(name);
        go.transform.SetParent(canvas.transform);
        var label = go.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = Color.white;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        label.alignment = TextAlignmentOptions.Center;
        var rt = label.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(1400, 140);
    }

    private static void AddControllerInput(GameObject go)
    {
        go.AddComponent<ControllerInput>();
        var so = new SerializedObject(go.GetComponent<ControllerInput>());
        var useSerial = so.FindProperty("useSerialInput");
        if (useSerial != null) useSerial.boolValue = true;
        var port = so.FindProperty("portName");
        if (port != null) port.stringValue = "COM4";
        so.ApplyModifiedProperties();
    }

    private static void AddToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
