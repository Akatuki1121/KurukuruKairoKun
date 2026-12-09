using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 機能テスト用の最小ステージ (TestScene) を組み立てる。
// 遊びの判定はすべて GameTuning の数値が持っているため、見た目はその数値から起こした
// 箱と板で足りる。位置が要る物 (ネジ・ドア・ドック・キャラ) は MainScene の実物の座標を写す。
// 装飾やモジュールの山が無い分、失敗した時に原因が追いやすい。
public static class KairoTestStageBuilder
{
    private const string MainScenePath = "Assets/Scenes/MainScene.unity";
    private const string TestScenePath = "Assets/Scenes/TestScene.unity";
    private const string HaraFbxPath = "Assets/model/HARAゼミちゃん/1105HARAzemityan_T.fbx";
    private const string BallFbxPath = "Assets/model/HARAゼミちゃん/0804_Ball.fbx";
    private const string ControllerPath = "Assets/Animation/HarazemiChan.controller";

    [MenuItem("Kairo/機能テスト用ステージを作る")]
    public static bool Build()
    {
        // MainScene の実物から座標を記録する
        Scene active = EditorSceneManager.GetActiveScene();
        if (active.path != MainScenePath)
        {
            if (active.isDirty) EditorSceneManager.SaveScene(active);
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }
        GameObject stageGo = GameObject.Find("Stage");
        if (stageGo == null) { Debug.LogError("テストステージ: MainScene に Stage がありません"); return false; }
        Transform root = stageGo.transform;

        Vector3 haraPos = Find(root, "原ゼミちゃん").position;
        Vector3 haraScale = Find(root, "原ゼミちゃん").localScale;
        Vector3 ballPos = Find(root, "かいろくん").position;
        Vector3 ballScale = Find(root, "かいろくん").localScale;
        var screwPos = new Vector3[3]; var doorPos = new Vector3[3]; var dockPos = new Vector3[3];
        for (int i = 0; i < 3; i++)
        {
            screwPos[i] = Find(root, "Spin screw " + (i + 1)).position;
            doorPos[i] = Find(root, "Door " + (i + 1)).position;
            dockPos[i] = Find(root, "Ball dock " + (i + 1)).position;
        }
        Transform slider = Find(root, "Slider block");
        Vector3 sliderPos = slider != null ? slider.position : Vector3.zero;
        Camera mainCam = Camera.main;
        Vector3 camPos = mainCam != null ? mainCam.transform.position : new Vector3(0, 9, -16);
        Quaternion camRot = mainCam != null ? mainCam.transform.rotation : Quaternion.Euler(28, 0, 0);
        float camFov = mainCam != null ? mainCam.fieldOfView : 60f;

        // 新しい空のシーンへ組み立てる
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var stage = new GameObject("Stage");
        // 本番ステージと同じ基板色の地にする (白地に白文字で読めなかった分の直し)。
        // 既存のマテリアル資産が明るい色で作られていたら、色だけ基板色へ寄せ直す。
        Material floorMat = GetMaterial("TestFloor", new Color(0.09f, 0.10f, 0.11f));
        Material platformMat = GetMaterial("TestPlatform", new Color(0.23f, 0.25f, 0.29f));
        Material blockerMat = GetMaterial("TestBlocker", new Color(0.6f, 0.3f, 0.26f));
        Material doorMat = GetMaterial("TestDoor", new Color(0.62f, 0.22f, 0.18f));
        Material circuitMat = GetMaterial("TestCircuit", new Color(0.55f, 0.42f, 0.12f));
        Material dockMat = GetMaterial("TestDock", new Color(0.2f, 0.45f, 0.5f));

        // 歩ける範囲と段と障害物は、判定の数値そのままの形で置く
        for (int i = 0; i < GameTuning.WalkAreaX.Length; i++)
        {
            Box(stage.transform, $"Test walk {i + 1}",
                new Vector3(GameTuning.WalkAreaX[i], -0.01f, GameTuning.WalkAreaZ[i]),
                new Vector3(GameTuning.WalkAreaHalfX[i] * 2f, 0.02f, GameTuning.WalkAreaHalfZ[i] * 2f), floorMat);
        }
        for (int i = 0; i < GameTuning.PlatformX.Length; i++)
        {
            if (GameTuning.PlatformTop[i] <= 0f) continue;
            Box(stage.transform, $"Test platform {i + 1}",
                new Vector3(GameTuning.PlatformX[i], GameTuning.PlatformTop[i] / 2f, GameTuning.PlatformZ[i]),
                new Vector3(GameTuning.PlatformHalfX[i] * 2f, GameTuning.PlatformTop[i], GameTuning.PlatformHalfZ[i] * 2f), platformMat);
        }
        for (int i = 0; i < GameTuning.BlockerX.Length; i++)
        {
            Box(stage.transform, $"Test blocker {i + 1}",
                new Vector3(GameTuning.BlockerX[i], 0.4f, GameTuning.BlockerZ[i]),
                new Vector3(GameTuning.BlockerHalf[i] * 2f, 0.8f, GameTuning.BlockerHalf[i] * 2f), blockerMat);
        }

        // キャラは実物のモデルを、記録した座標と大きさで
        var haraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HaraFbxPath);
        var hara = (GameObject)PrefabUtility.InstantiatePrefab(haraPrefab, stage.transform);
        hara.name = "原ゼミちゃん";
        hara.transform.position = haraPos;
        hara.transform.localScale = haraScale;
        Animator animator = hara.GetComponent<Animator>();
        if (animator == null) animator = hara.AddComponent<Animator>();
        animator.runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);

        var ballPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BallFbxPath);
        var ball = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab, stage.transform);
        ball.name = "かいろくん";
        ball.transform.position = ballPos;
        ball.transform.localScale = ballScale;

        // ネジ・ドア・ドック・回路・マーカー
        for (int i = 0; i < 3; i++)
        {
            var screw = new GameObject("Spin screw " + (i + 1));
            screw.transform.SetParent(stage.transform);
            screw.transform.position = screwPos[i];
            Cylinder(screw.transform, "shaft", new Vector3(0, 0.35f, 0), new Vector3(0.09f, 0.35f, 0.09f), dockMat);
            Box(screw.transform, "head", new Vector3(0, 0.75f, 0), new Vector3(0.34f, 0.1f, 0.34f), blockerMat);

            var door = new GameObject("Door " + (i + 1));
            door.transform.SetParent(stage.transform);
            door.transform.position = doorPos[i];
            Box(door.transform, "panel", new Vector3(0, 0.95f, 0), new Vector3(1.8f, 1.9f, 0.15f), doorMat);

            Cylinder(stage.transform, "Ball dock " + (i + 1), dockPos[i] + Vector3.up * 0.06f,
                new Vector3(0.55f, 0.06f, 0.55f), dockMat);

            Vector3 mid = (dockPos[i] + doorPos[i]) / 2f;
            Vector3 delta = doorPos[i] - dockPos[i]; delta.y = 0;
            var leg = Box(stage.transform, $"Circuit {i + 1} part 1", new Vector3(mid.x, 0.03f, mid.z),
                new Vector3(Mathf.Max(0.18f, Mathf.Abs(delta.x)), 0.02f, Mathf.Max(0.18f, Mathf.Abs(delta.z))), circuitMat);
            leg.transform.position = new Vector3(mid.x, 0.03f, mid.z);
        }
        var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "Current marker";
        marker.transform.SetParent(stage.transform);
        marker.transform.position = dockPos[0] + Vector3.up * 1.4f;
        marker.transform.localScale = Vector3.one * 0.22f;

        if (slider != null)
            Box(stage.transform, "Slider block", sliderPos, Vector3.one * GameTuning.SliderHalf * 2f, blockerMat);

        var sleepTextGo = new GameObject("SleepText");
        sleepTextGo.transform.SetParent(stage.transform);
        sleepTextGo.AddComponent<TextMeshProUGUI>();

        // ゴールの目印 (判定は数値側にあるため、見た目だけ)
        Box(stage.transform, "Test goal post L", new Vector3(GameTuning.GoalX - 0.8f, 1f, GameTuning.GoalZ), new Vector3(0.15f, 2f, 0.15f), dockMat);
        Box(stage.transform, "Test goal post R", new Vector3(GameTuning.GoalX + 0.8f, 1f, GameTuning.GoalZ), new Vector3(0.15f, 2f, 0.15f), dockMat);
        Box(stage.transform, "Test goal bar", new Vector3(GameTuning.GoalX, 2f, GameTuning.GoalZ), new Vector3(1.75f, 0.15f, 0.15f), dockMat);

        BuildHud();
        BuildGameObject();
        BuildCameraAndLight(camPos, camRot, camFov);

        EditorSceneManager.SaveScene(scene, TestScenePath);
        AddToBuildSettings(TestScenePath);
        Debug.Log("テストステージ: TestScene を組み立てました");
        return true;
    }

    private static Transform Find(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }

    private static Material GetMaterial(string name, Color color)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Cylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static void BuildHud()
    {
        var hud = new GameObject("HUD");
        Canvas canvas = hud.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hud.AddComponent<CanvasScaler>();
        hud.AddComponent<GraphicRaycaster>();

        TMP_FontAsset font = null;
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font != null) break;
        }
        TextMeshProUGUI MakeLabel(string name, Vector2 anchor, Vector2 pos, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(hud.transform);
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size;
            label.text = name;
            var rt = label.rectTransform;
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(900, 60);
            return label;
        }
        Image MakeBar(string name, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(hud.transform);
            var image = go.AddComponent<Image>();
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.color = new Color(0.4f, 0.8f, 0.9f);
            var rt = image.rectTransform;
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(300, 18);
            return image;
        }
        MakeLabel("Instruction", new Vector2(0.5f, 1f), new Vector2(0, -40), 30);
        MakeLabel("Progress", new Vector2(0f, 1f), new Vector2(460, -40), 24);
        MakeBar("ChargeBar", new Vector2(0f, 1f), new Vector2(160, -80));
        MakeBar("SleepBar", new Vector2(0f, 1f), new Vector2(160, -105));
        MakeBar("SpinBarBG", new Vector2(0.5f, 0f), new Vector2(0, 60));
        MakeBar("SpinBar", new Vector2(0.5f, 0f), new Vector2(0, 60));
    }

    private static void BuildGameObject()
    {
        var go = new GameObject("Kairo Game");
        go.AddComponent<KairoGame>();
        go.AddComponent<ControllerInput>();
        var so = new SerializedObject(go.GetComponent<ControllerInput>());
        var useSerial = so.FindProperty("useSerialInput");
        if (useSerial != null) useSerial.boolValue = true;
        var port = so.FindProperty("portName");
        if (port != null) port.stringValue = "COM4";
        so.ApplyModifiedProperties();
    }

    private static void BuildCameraAndLight(Vector3 pos, Quaternion rot, float fov)
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.07f);
        cam.transform.position = pos;
        cam.transform.rotation = rot;
        cam.fieldOfView = fov;

        var lightGo = new GameObject("Test Light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
    }

    private static void AddToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
