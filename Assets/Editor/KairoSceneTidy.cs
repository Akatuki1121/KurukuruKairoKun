using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// くるくる かいろくん のシーン整え (大きさと親子関係)。
// 大きさ: 原ゼミちゃんとかいろくんを、ゲームの調整が合っていた 025 モデルの実寸へ戻す。
//   今のシーンの実寸と 025 資産の実寸をどちらも測り、比率が 3% 以上ずれている時だけ倍率を掛ける。
// 親子関係: Stage 直下に平らに並んだ子を、役割ごとの親 (Base / Module parts / Walls /
//   Gameplay / Circuit / Characters) へ入れ直す。名前で束ねる作りは階層の深さに依らないため、
//   移動しても KairoGame の束ねはそのまま通る。何度実行しても安全 (処理済みの子は動かさない)。
public static class KairoSceneTidy
{
    private const string OldHaraPath = "Assets/harazemi_chan/harazemi_chan025_chara.fbx";
    private const string OldBallPath = "Assets/harazemi_chan/harazemi_chan025_kyuu.fbx";

    // リロード式の受け口: Assets/Editor/kairo-tidy-request.txt が置かれた状態で
    // Unity が読み込み直されると、整えを 1 回だけ自動で実行して印のファイルを消す。
    // 整え自体が何度走っても安全な作りのため、途中で止まっても次回に続きから効く。
    [InitializeOnLoadMethod]
    private static void RunRequestedTidy()
    {
        const string triggerPath = "Assets/Editor/kairo-tidy-request.txt";
        if (!System.IO.File.Exists(triggerPath)) return;
        System.IO.File.Delete(triggerPath);
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlaying) Tidy();
        };
    }

    [MenuItem("Kairo/大きさと階層を整える")]
    public static void Tidy()
    {
        GameObject stage = GameObject.Find("Stage");
        if (stage == null)
        {
            Debug.LogError("シーン整え失敗: Stage が見つかりません");
            return;
        }
        Transform root = stage.transform;

        RescaleToOld(root, "原ゼミちゃん", OldHaraPath);
        RescaleToHeight(root, "かいろくん", GameTuning.BallRadius * 2f);
        RemoveBeamLights(root);
        Regroup(root);
        FixWalkAnimation();

        EditorSceneManager.MarkSceneDirty(stage.scene);
        EditorSceneManager.SaveScene(stage.scene);
        Debug.Log("シーン整え: 完了しました");
    }

    // Beam light は天井の梁ではなく、ステージ全体を斜めに横切る青い帯として見え、
    // 道も装飾も読みにくくしていたため外す (2026-12-09 の撮影で確認)。
    private static void RemoveBeamLights(Transform root)
    {
        var targets = new List<Transform>();
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith("Beam light")) targets.Add(child);
        }
        foreach (Transform target in targets)
        {
            Undo.DestroyObjectImmediate(target.gameObject);
        }
        if (targets.Count > 0) Debug.Log($"シーン整え: Beam light を {targets.Count} 件外しました");
    }

    // シーン内の対象の縦の実寸を、指定の高さへ合わせる。
    private static void RescaleToHeight(Transform root, string targetName, float targetHeight)
    {
        Transform target = FindChild(root, targetName);
        if (target == null)
        {
            Debug.LogError("シーン整え: " + targetName + " が見つかりません");
            return;
        }
        float currentHeight = WorldHeight(target);
        ApplyHeight(target, targetName, currentHeight, targetHeight);
    }

    // シーン内の対象の縦の実寸を、旧モデルの実寸へ合わせる。
    private static void RescaleToOld(Transform root, string targetName, string oldAssetPath)
    {
        Transform target = FindChild(root, targetName);
        if (target == null)
        {
            Debug.LogError("シーン整え: " + targetName + " が見つかりません");
            return;
        }
        float currentHeight = WorldHeight(target);
        float oldHeight = AssetHeight(oldAssetPath);
        ApplyHeight(target, targetName, currentHeight, oldHeight);
    }

    private static void ApplyHeight(Transform target, string targetName, float currentHeight, float oldHeight)
    {
        if (currentHeight <= 0f || oldHeight <= 0f)
        {
            Debug.LogError($"シーン整え: {targetName} の実寸が測れません (今 {currentHeight}, 旧 {oldHeight})");
            return;
        }
        float factor = oldHeight / currentHeight;
        Debug.Log($"シーン整え: {targetName} の高さ 今 {currentHeight:0.000} / 旧 {oldHeight:0.000} / 比率 {factor:0.000}");
        if (Mathf.Abs(factor - 1f) <= 0.03f)
        {
            Debug.Log("シーン整え: " + targetName + " はほぼ同じ大きさのため、そのままにします");
            return;
        }
        Undo.RecordObject(target, "シーン整え 大きさ");
        target.localScale = target.localScale * factor;
        Debug.Log($"シーン整え: {targetName} の倍率を {factor:0.000} 倍にしました");
    }

    // 資産を一時的に置いて縦の実寸を測る。
    private static float AssetHeight(string assetPath)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (asset == null) return 0f;
        GameObject instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
        if (instance == null) instance = Object.Instantiate(asset);
        instance.transform.position = Vector3.zero;
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        float height = WorldHeight(instance.transform);
        Object.DestroyImmediate(instance);
        return height;
    }

    private static float WorldHeight(Transform target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds.size.y;
    }

    private static readonly (string Group, System.Func<string, bool> Match)[] Groups =
    {
        ("Base", n => n == "Floor" || n == "Board base" || n == "Pin header base" ||
                      n == "Start pad" || n.StartsWith("Roughness marker")),
        ("Module parts", n => n == "Ceramic antenna" || n == "USB connector" ||
                      n == "Module button" || n == "Module button top" || n == "Module LED" ||
                      n == "Mount ring" || n == "Mount hole"),
        ("Walls", n => n.StartsWith("Room wall") || n.StartsWith("Enclosure wall") ||
                      n.StartsWith("Beam light") || n.StartsWith("RoomWallX") || n.StartsWith("RoomKit")),
        ("Gameplay", n => n.StartsWith("Ball dock") || n.StartsWith("Spin screw") ||
                      n.StartsWith("Door ") || n == "Slider block" || n == "Current marker" ||
                      n.StartsWith("Dock rim") || n.StartsWith("Dock socket") ||
                      n.StartsWith("Podium step") || n.StartsWith("Slider ") || n == "Goal pole"),
        ("Circuit", n => n.StartsWith("Circuit ") || n == "Wire plate" || n == "Wire edge" ||
                      n == "Resistor zigzag" || n.StartsWith("Capacitor") || n == "Resistor" ||
                      n == "TallCaps" || n == "Junction"),
        ("Characters", n => n == "原ゼミちゃん" || n == "かいろくん"),
    };

    // Stage 直下の子を役割ごとの親へ入れ直す。親は Stage の直下に作る (原点・無回転・倍率 1)。
    private static void Regroup(Transform root)
    {
        var parents = new Dictionary<string, Transform>();
        foreach (var (group, _) in Groups)
        {
            Transform existing = DirectChild(root, group);
            if (existing == null)
            {
                var go = new GameObject(group);
                Undo.RegisterCreatedObjectUndo(go, "シーン整え 階層");
                go.transform.SetParent(root, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                existing = go.transform;
            }
            parents[group] = existing;
        }

        var children = new List<Transform>();
        for (int i = 0; i < root.childCount; i++) children.Add(root.GetChild(i));
        int moved = 0;
        var leftovers = new List<string>();
        foreach (Transform child in children)
        {
            if (parents.ContainsValue(child)) continue;
            bool placed = false;
            foreach (var (group, match) in Groups)
            {
                if (match(child.name))
                {
                    Undo.SetTransformParent(child, parents[group], "シーン整え 階層");
                    child.SetParent(parents[group], true);
                    moved++;
                    placed = true;
                    break;
                }
            }
            if (!placed) leftovers.Add(child.name);
        }
        Debug.Log($"シーン整え: 階層の移動 {moved} 件、Stage 直下に残った子 {leftovers.Count} 件: {string.Join(", ", leftovers)}");
    }

    private static AnimationClip FindClip()
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(NewHaraPath))
        {
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    private const string NewHaraPath = "Assets/model/HARAゼミちゃん/1105HARAzemityan_T.fbx";
    private const string ControllerPath = "Assets/Animation/HarazemiChan.controller";

    // 歩行アニメーションの直し。025 のクリップは約396秒の静止画のような物で、
    // どの状態でも足が動かなかった。2026 モデル自身のクリップ (約0.58秒) を
    // ループにして、コントローラーの Move 状態へ割り当てる。Idle は静止のままでよい。
    private static void FixWalkAnimation()
    {
        var importer = AssetImporter.GetAtPath(NewHaraPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("シーン整え: 2026 モデルの取り込み設定が取れません");
            return;
        }
        // この FBX は取り込み設定の clipAnimations が空で、クリップ実物が生成されていない。
        // テイク (Take 001、実測で約0.58秒) を名前で指定して、ループ付きで取り込み直す。
        AnimationClip walkClip = FindClip();
        if (walkClip == null)
        {
            var clipSetting = new ModelImporterClipAnimation
            {
                name = "Take 001",
                takeName = "Take 001",
                firstFrame = 0f,
                lastFrame = 19f,
                loopTime = true,
                keepOriginalPositionY = true,
            };
            importer.clipAnimations = new[] { clipSetting };
            importer.SaveAndReimport();
            AssetDatabase.Refresh(); // 取り込みは非同期のため、その場で完了まで進める
            walkClip = FindClip();
            if (walkClip == null)
            {
                Debug.LogError("シーン整え: テイク指定でもクリップが生成されませんでした");
                return;
            }
            Debug.Log($"シーン整え: クリップを生成しました {walkClip.name} / 長さ {walkClip.length:0.000} 秒 / ループ {walkClip.isLooping}");
        }

        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError("シーン整え: コントローラーが見つかりません");
            return;
        }
        bool changed = false;
        foreach (var layer in controller.layers)
        {
            foreach (var childState in layer.stateMachine.states)
            {
                if (childState.state.name == "Move" && childState.state.motion != walkClip)
                {
                    childState.state.motion = walkClip;
                    changed = true;
                }
            }
        }
        if (changed)
        {
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("シーン整え: Move 状態へ 2026 モデルのクリップ (" + walkClip.name + ") を割り当てました");
        }
        else
        {
            Debug.Log("シーン整え: Move 状態は既に 2026 モデルのクリップです");
        }
    }

    private static Transform DirectChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            if (parent.GetChild(i).name == name) return parent.GetChild(i);
        }
        return null;
    }

    private static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }
        return null;
    }
}
