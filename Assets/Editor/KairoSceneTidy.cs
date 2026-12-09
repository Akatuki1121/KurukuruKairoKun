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
        // 整えは本番シーン (MainScene) 専用。テストシーン等が開いている時に
        // そちらへ走ってしまう事故があったため、対象を開き直してから進める。
        const string mainScenePath = "Assets/Scenes/MainScene.unity";
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != mainScenePath)
        {
            if (activeScene.isDirty) EditorSceneManager.SaveScene(activeScene);
            EditorSceneManager.OpenScene(mainScenePath, OpenSceneMode.Single);
        }
        GameObject stage = GameObject.Find("Stage");
        if (stage == null)
        {
            Debug.LogError("シーン整え失敗: Stage が見つかりません");
            return;
        }
        Transform root = stage.transform;

        // 霧が薄い色 (0.85, 0.9, 0.9) で 20〜65 の距離に掛かっていて、
        // 盤面全体が白く霞んでいたため切る (撮影と実機の両方で確認)。
        RenderSettings.fog = false;
        DeclutterRoute(root);
        RescaleToOld(root, "原ゼミちゃん", OldHaraPath);
        RescaleToHeight(root, "かいろくん", GameTuning.BallRadius * 2f);
        RemoveBeamLights(root);
        Regroup(root);
        FixWalkAnimation();
        ApplyMateStyle(root);
        BuildMateDetails(root);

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

    // 歩行クリップ割り当て待ちの印。1 段階目 (テイク指定と再取り込み) の後、
    // 取り込みは非同期で終わるため、2 段階目 (Move 状態への割り当て) は
    // この印を見張る側 (PollWalkFix) が、クリップの生成を確認してから行う。
    private const string WalkFixPendingPath = "Assets/Editor/kairo-walkfix-pending.txt";
    private static double walkFixNextPoll;

    [InitializeOnLoadMethod]
    private static void WatchWalkFix()
    {
        EditorApplication.update -= PollWalkFix;
        EditorApplication.update += PollWalkFix;
    }

    private static void PollWalkFix()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!System.IO.File.Exists(WalkFixPendingPath)) return;
        if (EditorApplication.timeSinceStartup < walkFixNextPoll) return;
        walkFixNextPoll = EditorApplication.timeSinceStartup + 0.5;

        AnimationClip walkClip = FindClip();
        if (walkClip != null)
        {
            System.IO.File.Delete(WalkFixPendingPath);
            Debug.Log($"歩行クリップ: 生成を確認しました {walkClip.name} / 長さ {walkClip.length:0.000} 秒 / ループ {walkClip.isLooping}");
            AssignWalkClip(walkClip);
            return;
        }
        // 印を置いてから長く生成されない時は、診断を出して印を消す (見張りの無限継続を防ぐ)。
        string stamp = System.IO.File.ReadAllText(WalkFixPendingPath).Trim();
        if (long.TryParse(stamp, out long ticks) &&
            (System.DateTime.UtcNow - new System.DateTime(ticks, System.DateTimeKind.Utc)).TotalSeconds > 180)
        {
            System.IO.File.Delete(WalkFixPendingPath);
            Debug.LogError("歩行クリップ: 再取り込み後もクリップが生成されませんでした。診断を出します");
            var importer = AssetImporter.GetAtPath(NewHaraPath) as ModelImporter;
            if (importer != null) LogImporterDiagnostics(importer, "時間切れ");
        }
    }

    // 取り込み設定と FBX の中身を、原因の切り分け用にログへ出す。
    private static void LogImporterDiagnostics(ModelImporter importer, string context)
    {
        var defaults = importer.defaultClipAnimations;
        Debug.Log($"歩行クリップ診断 ({context}): defaultClipAnimations {defaults.Length} 件");
        foreach (var clip in defaults)
            Debug.Log($"歩行クリップ診断: 既定クリップ {clip.name} / テイク {clip.takeName} / {clip.firstFrame}〜{clip.lastFrame} フレーム");
        var settings = importer.clipAnimations;
        Debug.Log($"歩行クリップ診断: clipAnimations {settings.Length} 件 / importAnimation {importer.importAnimation} / animationType {importer.animationType}");
        foreach (var setting in settings)
            Debug.Log($"歩行クリップ診断: 設定クリップ {setting.name} / テイク {setting.takeName} / {setting.firstFrame}〜{setting.lastFrame} フレーム / ループ {setting.loopTime}");
        string errors = null;
        var importerSo = new SerializedObject(importer);
        var errorsProp = importerSo.FindProperty("animations.animationImportErrors")
            ?? importerSo.FindProperty("m_Animations.animationImportErrors");
        if (errorsProp != null) errors = errorsProp.stringValue;
        Debug.Log("歩行クリップ診断: animationImportErrors = " + (string.IsNullOrEmpty(errors) ? "(なし)" : errors));
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(NewHaraPath))
            Debug.Log($"歩行クリップ診断: サブアセット {asset.GetType().Name} / {asset.name}");
    }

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
        if (walkClip != null)
        {
            AssignWalkClip(walkClip);
            return;
        }

        LogImporterDiagnostics(importer, "クリップ生成前");
        // 既にテイク指定が入っていて割り当て待ちの間は、指定し直さない
        // (SaveAndReimport を繰り返すと、取り込みがいつまでも終わらないため)。
        bool alreadySet = false;
        foreach (var setting in importer.clipAnimations)
            if (setting.takeName == "Take 001") alreadySet = true;
        if (alreadySet && System.IO.File.Exists(WalkFixPendingPath))
        {
            Debug.Log("歩行クリップ: テイク指定済みで、生成待ちです (2 段階目が見張っています)");
            return;
        }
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
        System.IO.File.WriteAllText(WalkFixPendingPath, System.DateTime.UtcNow.Ticks.ToString());
        AssetDatabase.Refresh();
        Debug.Log("歩行クリップ: テイクを指定して再取り込みを始めました。割り当ては生成の確認後 (2 段階目) に行います");
    }

    private static void AssignWalkClip(AnimationClip walkClip)
    {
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

    // ルート (歩ける範囲) の上に乗っている装飾だけを落とす。
    // 基板の意匠そのものは残し、道の読みにくさの原因になっている分だけを対象にする。
    // 遊びに使う物 (回路・ドック・ネジ・扉・マーカー・スライダー・ゴール) は名前が違うため当たらない。
    private static readonly string[] RouteDecorPrefixes =
    {
        "Circuit via", "Wire edge", "Wire plate", "Resistor zigzag", "Capacitor plate",
        "Charge particle", "Gold particle", "Gold strip", "BoostStrip", "Chevron",
    };

    private static void DeclutterRoute(Transform root)
    {
        var targets = new List<Transform>();
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child == root) continue;
            bool isDecor = false;
            foreach (string prefix in RouteDecorPrefixes)
            {
                if (child.name.StartsWith(prefix)) { isDecor = true; break; }
            }
            if (!isDecor) continue;
            Vector3 p = child.position;
            for (int i = 0; i < GameTuning.WalkAreaX.Length; i++)
            {
                bool insideX = Mathf.Abs(p.x - GameTuning.WalkAreaX[i]) <= GameTuning.WalkAreaHalfX[i] + 0.25f;
                bool insideZ = Mathf.Abs(p.z - GameTuning.WalkAreaZ[i]) <= GameTuning.WalkAreaHalfZ[i] + 0.25f;
                if (insideX && insideZ) { targets.Add(child); break; }
            }
        }
        foreach (Transform target in targets) Undo.DestroyObjectImmediate(target.gameObject);
        if (targets.Count > 0) Debug.Log($"シーン整え: ルート上の装飾を {targets.Count} 件外しました");
    }

    // ステージの見た目を M5Stamp C3 Mate の実物へ寄せる。
    // 実物の要点: 黒い基板、金の端子と配線、銀のシールドと USB コネクタ、
    // 白のシルク印刷、黄色いアンテナ部、橙のロゴの差し色。
    // 白い壁と白い床で文字も道も読めなかった分を、濃い基板色の地へ変える。
    private static void ApplyMateStyle(Transform root)
    {
        Material pcb = MateMaterial("MatePcb", new Color(0.055f, 0.06f, 0.07f), null);
        Material housing = MateMaterial("MateHousing", new Color(0.13f, 0.135f, 0.15f), null);
        Material chip = MateMaterial("MateChip", new Color(0.03f, 0.03f, 0.035f), null);
        Material trace = MateMaterial("MateTrace", new Color(0.5f, 0.38f, 0.1f), new Color(0.2f, 0.14f, 0.02f));
        Material silver = MateMaterial("MateSilver", new Color(0.72f, 0.74f, 0.78f), null);
        Material antenna = MateMaterial("MateAntenna", new Color(0.8f, 0.6f, 0.15f), null);
        Material copper = MateMaterial("MateCopper", new Color(0.72f, 0.4f, 0.25f), null);
        Material capacitor = MateMaterial("MateCapacitor", new Color(0.12f, 0.3f, 0.48f), null);
        Material gold = MateMaterial("MateGold", new Color(0.85f, 0.62f, 0.15f), new Color(0.2f, 0.13f, 0.01f));
        Material led = MateMaterial("MateLed", new Color(0.25f, 0.05f, 0.03f), new Color(1f, 0.25f, 0.05f));

        Transform hara = FindChild(root, "原ゼミちゃん");
        Transform ball = FindChild(root, "かいろくん");

        int changed = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (hara != null && renderer.transform.IsChildOf(hara)) continue;
            if (ball != null && renderer.transform.IsChildOf(ball)) continue;
            string name = renderer.gameObject.name;
            Material target = null;
            if (name.StartsWith("Circuit via")) target = gold;
            else if (name.StartsWith("Circuit ")) target = trace;
            else if (name.StartsWith("Wire") || name.StartsWith("Resistor")) target = trace;
            else if (name.StartsWith("Mount ring")) target = silver;
            else if (name.StartsWith("Mount hole")) target = chip;
            else if (name.StartsWith("Module LED")) target = led;
            else if (name.StartsWith("Module button")) target = chip;
            else if (name.StartsWith("Gold")) target = gold;
            else if (name == "Floor" || name == "Stage Ground" || name == "Board base" || name == "Corridor Plate") target = pcb;
            else if (name.IndexOf("wall", System.StringComparison.OrdinalIgnoreCase) >= 0) target = housing;
            else if (name.StartsWith("Chip")) target = chip;
            else if (name.StartsWith("USB") || name.StartsWith("Silver") || name.StartsWith("Steel")) target = silver;
            else if (name.StartsWith("Ceramic antenna")) target = antenna;
            else if (name.StartsWith("Copper")) target = copper;
            else if (name.StartsWith("Capacitor")) target = capacitor;
            else if (name.StartsWith("Socket") || name.StartsWith("Pin header")) target = housing;
            if (target != null && renderer.sharedMaterial != target)
            {
                renderer.sharedMaterial = target;
                changed++;
            }
        }

        // 空の地の色も基板側へ寄せる (白い余白が残ると、画面の縁で文字が読めなくなるため)。
        Material skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GameSkybox.mat");
        if (skybox != null)
        {
            if (skybox.HasProperty("_GroundColor")) skybox.SetColor("_GroundColor", new Color(0.05f, 0.06f, 0.07f));
            if (skybox.HasProperty("_SkyTint")) skybox.SetColor("_SkyTint", new Color(0.3f, 0.38f, 0.46f));
            EditorUtility.SetDirty(skybox);
        }
        Debug.Log($"シーン整え: Mate 寄せの色を {changed} 件へ当てました");
    }

    private static Material MateMaterial(string name, Color color, Color? emission)
    {
        const string folder = "Assets/Materials/Mate";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/Materials", "Mate");
        }
        string path = folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (name == "MatePcb")
        {
            // 実物の基板は、黒い地の全面に細い銀の配線と金のビアが走っている。
            // その密度をオブジェクトで足すと道が埋まるため、床のテクスチャで持つ。
            Texture2D tex = EnsurePcbTexture();
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                color = Color.white;
            }
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // M5Stamp C3 Mate の意匠を、基板の縁に沿って足し直す。
    // 以前の装飾整理でピンヘッダーの金の端子まで落ちて「Mate 感が無い」状態になっていた分。
    // 置き場所はルートの外 (基板の縁とピンヘッダー台の上) だけにし、道の読みやすさと両立させる。
    // 座標の根拠はシーン実物: Board base 36.8×21.8、Floor の上面 y=-0.35、
    // Pin header base は z=±10.05 に長さ 34 で2本、上面 y=-0.20。
    private static void BuildMateDetails(Transform root)
    {
        Transform existing = FindChild(root, "Mate details");
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var group = new GameObject("Mate details");
        group.transform.SetParent(root, false);

        Material gold = MateMaterial("MateGold", new Color(0.85f, 0.62f, 0.15f), new Color(0.2f, 0.13f, 0.01f));
        Material silk = MateMaterial("MateSilk", new Color(0.9f, 0.92f, 0.94f), null);

        // ピンヘッダーの金の端子: 台の上に等間隔で並べる (実物の両長辺の端子列)
        foreach (float z in new[] { -10.05f, 10.05f })
        {
            for (float x = -16.2f; x <= 16.21f; x += 0.81f)
            {
                AddDetailCube(group.transform, "Mate pin pad",
                    new Vector3(x, -0.17f, z), new Vector3(0.55f, 0.05f, 0.5f), gold);
            }
        }
        // 白シルクの枠線: 基板の縁取り (実物のシルク印刷)
        AddDetailCube(group.transform, "Mate silk line", new Vector3(0f, -0.325f, 10.45f), new Vector3(35.4f, 0.025f, 0.1f), silk);
        AddDetailCube(group.transform, "Mate silk line", new Vector3(0f, -0.325f, -10.45f), new Vector3(35.4f, 0.025f, 0.1f), silk);
        AddDetailCube(group.transform, "Mate silk line", new Vector3(17.65f, -0.325f, 0f), new Vector3(0.1f, 0.025f, 21.0f), silk);
        AddDetailCube(group.transform, "Mate silk line", new Vector3(-17.65f, -0.325f, 0f), new Vector3(0.1f, 0.025f, 21.0f), silk);

        // 部品の集まり (チップとコンデンサ) を、ルートの外の3か所へ。
        // 実物の基板は部品が面のあちこちに集まって載っているため、縁だけでは密度が足りない。
        Material chipMat = MateMaterial("MateChip", new Color(0.03f, 0.03f, 0.035f), null);
        Material capMat = MateMaterial("MateCapacitor", new Color(0.12f, 0.3f, 0.48f), null);
        foreach (Vector2 spot in new[] { new Vector2(-16.9f, 9.2f), new Vector2(16.9f, 9.3f), new Vector2(0f, -9.45f) })
        {
            AddDetailCube(group.transform, "Mate chip",
                new Vector3(spot.x, -0.22f, spot.y), new Vector3(1.7f, 0.26f, 1.15f), chipMat);
            AddDetailCube(group.transform, "Mate chip shield",
                new Vector3(spot.x, -0.075f, spot.y), new Vector3(1.5f, 0.03f, 0.28f),
                MateMaterial("MateSilver", new Color(0.72f, 0.74f, 0.78f), null));
            AddDetailCylinder(group.transform, "Mate capacitor",
                new Vector3(spot.x + 1.25f, -0.2f, spot.y + 0.3f), new Vector3(0.32f, 0.3f, 0.32f), capMat);
            AddDetailCylinder(group.transform, "Mate capacitor",
                new Vector3(spot.x + 1.25f, -0.2f, spot.y - 0.35f), new Vector3(0.32f, 0.3f, 0.32f), capMat);
        }
        Debug.Log("シーン整え: Mate の意匠 (金の端子列とシルク枠、部品の集まり) を基板へ置きました");
    }

    private static void AddDetailCylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static void AddDetailCube(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
    }

    // 基板のテクスチャを1枚生成して資産として持つ (生成済みなら再利用)。
    // 黒い地に、銀の配線 (横→斜め→横の折れ線)、金のビアと端子、白シルクの枠と部品の輪郭。
    private static Texture2D EnsurePcbTexture()
    {
        const string path = "Assets/Materials/Mate/MatePcbTexture_v2.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        const int w = 1024, h = 600;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var px = new Color32[w * h];
        var bg = new Color32(16, 17, 20, 255);
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        var trace = new Color32(105, 115, 125, 255);
        var gold = new Color32(190, 150, 55, 255);
        var silk = new Color32(195, 200, 205, 255);

        void SetPx(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            px[y * w + x] = c;
        }
        void Line(int x0, int y0, int x1, int y1, int width, Color32 c)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
            for (int s = 0; s <= steps; s++)
            {
                int x = x0 + (x1 - x0) * s / steps;
                int y = y0 + (y1 - y0) * s / steps;
                for (int dx = -width; dx <= width; dx++)
                    for (int dy = -width; dy <= width; dy++) SetPx(x + dx, y + dy, c);
            }
        }
        void Rect(int x, int y, int rw, int rh, Color32 c)
        {
            for (int yy = y; yy < y + rh; yy++)
                for (int xx = x; xx < x + rw; xx++) SetPx(xx, yy, c);
        }

        var rng = new System.Random(20261209);
        // 配線: 横に走って、斜めに折れて、また横に走る折れ線を全面へ
        for (int i = 0; i < 26; i++)
        {
            int y = rng.Next(20, h - 20);
            int x = rng.Next(0, w - 320);
            int len1 = rng.Next(60, 200);
            int jog = rng.Next(-70, 71);
            int len2 = rng.Next(40, 140);
            Line(x, y, x + len1, y, 2, trace);
            Line(x + len1, y, x + len1 + Mathf.Abs(jog), y + jog, 2, trace);
            Line(x + len1 + Mathf.Abs(jog), y + jog, x + len1 + Mathf.Abs(jog) + len2, y + jog, 2, trace);
            Rect(x + len1 - 4, y - 4, 9, 9, gold);
        }
        // 縦方向の短い配線
        for (int i = 0; i < 12; i++)
        {
            int x = rng.Next(20, w - 20);
            int y = rng.Next(0, h - 160);
            int len = rng.Next(40, 150);
            Line(x, y, x, y + len, 2, trace);
            Rect(x - 4, y + len - 4, 9, 9, gold);
        }
        // ビア (小さい金の点) を格子気味に散らす
        for (int i = 0; i < 40; i++)
        {
            int x = rng.Next(8, w - 8);
            int y = rng.Next(8, h - 8);
            Rect(x - 4, y - 4, 9, 9, gold);
        }
        // シルクの部品輪郭 (白い枠) をいくつか
        for (int i = 0; i < 6; i++)
        {
            int x = rng.Next(30, w - 130);
            int y = rng.Next(30, h - 90);
            int rw = rng.Next(36, 110);
            int rh = rng.Next(24, 70);
            Line(x, y, x + rw, y, 0, silk);
            Line(x, y + rh, x + rw, y + rh, 0, silk);
            Line(x, y, x, y + rh, 0, silk);
            Line(x + rw, y, x + rw, y + rh, 0, silk);
        }
        // 長辺の端子列は立体の端子 (Mate pin pad) が担うため、テクスチャには入れない。
        // 部品の足の列: 小さい銀と金の長方形を、数か所に集めて置く (実物の部品の密集の単位)。
        for (int cluster = 0; cluster < 5; cluster++)
        {
            int cx = rng.Next(60, w - 200);
            int cy = rng.Next(60, h - 120);
            for (int k = 0; k < 8; k++)
            {
                Rect(cx + (k % 4) * 22, cy + (k / 4) * 20, 14, 7, k % 3 == 0 ? gold : trace);
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Mate"))
            AssetDatabase.CreateFolder("Assets/Materials", "Mate");
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.SaveAndReimport();
        }
        Object.DestroyImmediate(tex);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
