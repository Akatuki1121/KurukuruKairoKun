using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// 仕様に対する自動デバッグ。印ファイル (kairo-debug-request.txt) が置かれた状態で
// Unity が読み込み直されると、静的チェック → 再生しながらの駆動テスト → 撮影 →
// レポート書き出し (Downloads/kairo-debug-report.txt) までを無人で回す。
// 進行状態は SessionState に持ち、再生モード入り直しでのドメイン再読み込みをまたぐ。
public static class KairoDebugCheck
{
    private const string TriggerPath = "Assets/Editor/kairo-debug-request.txt";
    private const string StageKey = "KairoDebug.Stage";
    private const string DeadlineKey = "KairoDebug.Deadline";
    private const string ReportKey = "KairoDebug.Report";
    private const string ReportPath = "C:/Users/sou/Downloads/kairo-debug-report.txt";
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [InitializeOnLoadMethod]
    private static void Init()
    {
        if (System.IO.File.Exists(TriggerPath))
        {
            System.IO.File.Delete(TriggerPath);
            SessionState.SetString(StageKey, "Static");
            SessionState.SetString(ReportKey, "");
            SetDeadline(60);
        }
        if (!string.IsNullOrEmpty(SessionState.GetString(StageKey, "")))
            EditorApplication.update += Tick;
    }

    private static string Stage => SessionState.GetString(StageKey, "");

    private static void SetDeadline(double seconds)
        => SessionState.SetString(DeadlineKey, (EditorApplication.timeSinceStartup + seconds).ToString("F1"));

    private static bool Expired
        => double.TryParse(SessionState.GetString(DeadlineKey, "0"), out double d) && EditorApplication.timeSinceStartup > d;

    private static void Add(string line)
    {
        SessionState.SetString(ReportKey, SessionState.GetString(ReportKey, "") + line + "\n");
        Debug.Log("デバッグ確認: " + line);
    }

    private static void Go(string stage, double seconds)
    {
        SessionState.SetString(StageKey, stage);
        SetDeadline(seconds);
    }

    private static void Tick()
    {
        try
        {
            switch (Stage)
            {
                case "Static":
                    StaticChecks();
                    Go("EnterPlay", 90);
                    EditorApplication.EnterPlaymode();
                    break;
                case "EnterPlay":
                    if (EditorApplication.isPlaying)
                    {
                        KairoGame game = UnityEngine.Object.FindAnyObjectByType<KairoGame>();
                        if (game != null && GetF<Transform>(game, "hara") != null)
                        {
                            Add("PASS 再生: シーンの束ねができている");
                            Go("Drive", 120);
                        }
                        else if (Expired)
                        {
                            Add("FAIL 再生: 時間内に束ねが終わらない (BindScene 失敗の可能性)");
                            Go("Finish", 30);
                            EditorApplication.ExitPlaymode();
                        }
                    }
                    else if (Expired)
                    {
                        Add("FAIL 再生: 再生モードへ入らなかった");
                        Finish();
                    }
                    break;
                case "Drive":
                    Drive();
                    Go("WaitAnim", 10);
                    break;
                case "WaitAnim":
                    if (Expired)
                    {
                        CapturePlay();
                        Go("FlowTitle", 25);
                        UnityEngine.SceneManagement.SceneManager.LoadScene("TitleScene");
                    }
                    break;
                case "FlowTitle":
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TitleScene")
                    {
                        TitleController title = UnityEngine.Object.FindAnyObjectByType<TitleController>();
                        if (title == null) { Add("FAIL フロー: TitleScene に TitleController が無い"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                        else { title.RequestStart(); Go("FlowGame", 25); }
                    }
                    else if (Expired) { Add("FAIL フロー: TitleScene へ移らなかった"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                    break;
                case "FlowGame":
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainScene")
                    {
                        Add("PASS フロー: タイトルからゲームへ進んだ");
                        UnityEngine.SceneManagement.SceneManager.LoadScene("ResultScene");
                        Go("FlowResult", 25);
                    }
                    else if (Expired) { Add("FAIL フロー: タイトルからゲームへ進まなかった"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                    break;
                case "FlowResult":
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "ResultScene")
                    {
                        // タイム表示は無い (2026-12-10 の本人の指示)。リザルトが開いて、
                        // 戻る操作を受け付ける状態かだけを確かめる。
                        ResultController result = UnityEngine.Object.FindAnyObjectByType<ResultController>();
                        Add(result != null ? "PASS フロー: リザルトが開いた" : "FAIL フロー: ResultScene に ResultController が無い");
                        if (result == null) { Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                        else { result.RequestTitle(); Go("FlowBack", 25); }
                    }
                    else if (Expired) { Add("FAIL フロー: ResultScene へ移らなかった"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                    break;
                case "FlowBack":
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TitleScene")
                    {
                        Add("PASS フロー: リザルトからタイトルへ戻った");
                        Go("Finish", 30);
                        EditorApplication.ExitPlaymode();
                    }
                    else if (Expired) { Add("FAIL フロー: リザルトからタイトルへ戻らなかった"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                    break;
                case "Finish":
                    if (!EditorApplication.isPlaying) Finish();
                    else if (Expired) Finish();
                    break;
            }
        }
        catch (Exception ex)
        {
            Add("FAIL 例外: " + ex.GetType().Name + " " + ex.Message);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            Go("Finish", 30);
        }
    }

    private static void Finish()
    {
        string report = SessionState.GetString(ReportKey, "");
        System.IO.File.WriteAllText(ReportPath, report);
        Debug.Log("デバッグ確認: レポートを書きました\n" + report);
        SessionState.SetString(StageKey, "");
        SessionState.SetString(ReportKey, "");
        EditorApplication.update -= Tick;
    }

    // ---- 静的チェック ----

    private static void StaticChecks()
    {
        // 機能テストは最小ステージ (TestScene) で回す。本番ステージは複雑で、
        // 失敗の原因が追いにくいため (2026-12-09 の本人の指摘)。
        // シーンは保存済みの物をそのまま使う。コードから組み立てるビルダー類は
        // 2026-12-10 の本人の指示で削除済みで、ここでも呼ばない。
        if (!System.IO.File.Exists("Assets/Scenes/TestScene.unity"))
        {
            Add("FAIL テストステージ: 保存済みの TestScene が無い");
            return;
        }
        EditorSceneManager.OpenScene("Assets/Scenes/TestScene.unity", OpenSceneMode.Single);
        Add("PASS テストステージ: 保存済みの TestScene を開いた");
        bool flowScenes = System.IO.File.Exists("Assets/Scenes/TitleScene.unity")
            && System.IO.File.Exists("Assets/Scenes/ResultScene.unity");
        Add(flowScenes
            ? "PASS シーンフロー: TitleScene と ResultScene がある"
            : "FAIL シーンフロー: TitleScene か ResultScene が無い");

        // 歩行クリップ (Starter Assets から借りた Humanoid クリップ) と Move 状態
        AnimationClip clip = null;
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(
            "Assets/Animation/Locomotion--Walk_N.anim.fbx"))
        {
            if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) clip = c;
        }
        Add(clip != null
            ? $"PASS クリップ: {clip.name} / 長さ {clip.length:0.00} 秒 / ループ {clip.isLooping}"
            : "FAIL クリップ: 歩行クリップ (Locomotion--Walk_N) が読めない");
        if (clip != null && !clip.isLooping) Add("FAIL クリップ: ループ指定が無い");

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
            "Assets/Animation/HarazemiChan.controller");
        if (controller == null) { Add("FAIL コントローラー: HarazemiChan.controller が読めない"); }
        else if (clip != null)
        {
            bool moveOk = false;
            foreach (var layer in controller.layers)
            foreach (var state in layer.stateMachine.states)
            {
                if (state.state.name == "Move") moveOk = state.state.motion == clip;
            }
            Add(moveOk ? "PASS コントローラー: Move 状態は歩行クリップ" : "FAIL コントローラー: Move 状態のモーションが歩行クリップと違う");
        }

        // シーン側の大きさと設定
        KairoGame game = UnityEngine.Object.FindAnyObjectByType<KairoGame>();
        GameObject haraGo = GameObject.Find("原ゼミちゃん");
        GameObject ballGo = GameObject.Find("かいろくん");
        if (haraGo != null) Add($"参考 大きさ: 原ゼミちゃん 高さ {Height(haraGo.transform):0.000} (目標 1.69)");
        if (ballGo != null) Add($"参考 大きさ: かいろくん 高さ {Height(ballGo.transform):0.000} (目標 0.84)");

        int beams = 0;
        GameObject stage = GameObject.Find("Stage");
        if (stage != null)
        {
            foreach (Transform t in stage.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Beam light")) beams++;
            Add(beams == 0 ? "PASS 装飾: Beam light は無い" : $"FAIL 装飾: Beam light が {beams} 件残っている");
            Add($"参考 階層: Stage 直下の子 {stage.transform.childCount} 件");
        }

        ControllerInput input = UnityEngine.Object.FindAnyObjectByType<ControllerInput>();
        if (input != null)
        {
            bool useSerial = GetF<bool>(input, "useSerialInput");
            string port = GetF<string>(input, "portName");
            Add(useSerial && port == "COM4"
                ? "PASS シリアル設定: 使用する / COM4"
                : $"FAIL シリアル設定: 使用 {useSerial} / ポート {port}");
        }
        else Add("FAIL シリアル設定: ControllerInput が見つからない");

        // 組み合わせ: どの台も逆向きから始まらないこと (本人の「逆ネジやだな」)
        bool reverseStart = false;
        foreach (var combo in GameTuning.NodeCombinations)
            if (combo.Length > 0 && combo[0].Direction < 0) reverseStart = true;
        Add(!reverseStart ? "PASS 組み合わせ: 逆向き開始の要素は無い" : "FAIL 組み合わせ: 逆向きから始まる台がある");
    }

    private static float Height(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b.size.y;
    }

    // ---- 再生中の駆動テスト ----

    private static KairoGame _game;
    private static Transform _hara;
    private static Transform _ball;

    private static void Drive()
    {
        _game = UnityEngine.Object.FindAnyObjectByType<KairoGame>();
        _hara = GetF<Transform>(_game, "hara");
        _ball = GetF<Transform>(_game, "ball");
        _game.enabled = false; // 自分の Update を止め、こちらから直接呼ぶ
        GameSession.AutoAdvanceToResult = false; // 駆動の途中でシーンが飛ばないように

        // 移動 4 方向
        SetF(_game, "charge", 0f);
        var dirs = new[]
        {
            (new Vector2(1, 0), "右 (+X)"), (new Vector2(-1, 0), "左 (-X)"),
            (new Vector2(0, 1), "奥 (+Z)"), (new Vector2(0, -1), "手前 (-Z)"),
        };
        foreach (var (dir, label) in dirs)
        {
            ResetAt(new Vector3(-13.5f, 0f, 7.6f));
            Vector3 start = _hara.position;
            var state = new ControllerState { Tilt = dir };
            for (int i = 0; i < 24; i++) Call(_game, "UpdateCarrying", state, 0.05f);
            Vector3 d = _hara.position - start;
            float main = dir.x != 0 ? d.x * Mathf.Sign(dir.x) : d.z * Mathf.Sign(dir.y);
            float cross = dir.x != 0 ? Mathf.Abs(d.z) : Mathf.Abs(d.x);
            Add(main > 0.6f && cross < main * 0.6f
                ? $"PASS 移動 {label}: {main:0.00} 進んだ"
                : $"FAIL 移動 {label}: 移動量 ({d.x:0.00}, {d.z:0.00})");
        }

        // ジャンプ (振り)
        ResetAt(new Vector3(-13.5f, 0f, 7.6f));
        Call(_game, "UpdateCarrying", new ControllerState { Shaken = true }, 0.05f);
        for (int i = 0; i < 3; i++) Call(_game, "UpdateCarrying", new ControllerState(), 0.05f);
        float jumpOffset = GetF<float>(_game, "jumpOffset");
        Add(jumpOffset > 0.05f ? $"PASS ジャンプ: 振りで跳ねた (高さ {jumpOffset:0.00})" : "FAIL ジャンプ: 振っても跳ねない");

        // チャージ
        SetF(_game, "charge", 0f);
        for (int i = 0; i < 600; i++) Call(_game, "UpdateCarrying", new ControllerState(), 0.05f);
        float charge = GetF<float>(_game, "charge");
        Add(charge > 0.5f ? $"PASS チャージ: 30 秒運搬で {charge:0.00}" : $"FAIL チャージ: 溜まりが {charge:0.00} しかない");

        CheckPickup();

        CheckBallRotation();

        // ノード 3 台を順に完了させる
        for (int node = 0; node < 3; node++)
        {
            SetPhase("Carrying");
            SetF(_game, "nodeIndex", node);
            Vector2 target2 = (Vector2)Call(_game, "ArrivalTarget");
            ResetAt(new Vector3(target2.x, 0f, target2.y));
            Call(_game, "UpdateCarrying", new ControllerState(), 0.05f);
            bool beganPlacing = PhaseName() == "Placing";
            for (int i = 0; i < 30 && PhaseName() == "Placing"; i++)
                Call(_game, "UpdatePlacing", new ControllerState(), 0.05f);
            if (node == 0)
                Add(beganPlacing && PhaseName() == "Spinning"
                    ? "PASS 置く: 近づいたら置きに行き、回す段階へ入った"
                    : $"FAIL 置く: 段階が {PhaseName()} で止まっている");
            if (PhaseName() != "Spinning")
            {
                Add($"FAIL 到達 {node + 1} 台目: ドックへ着いてもスピンが始まらない");
                continue;
            }
            Add($"PASS 到達 {node + 1} 台目: スピン開始");
            if (node == 0) CheckGuidanceNode();
            else if (node == 1) CheckWrongDirection();
            DriveSpinToComplete(node);
            bool done = GetF<bool[]>(_game, "nodeCompleted")[node];
            Add(done ? $"PASS 完了 {node + 1} 台目: ノード完了" : $"FAIL 完了 {node + 1} 台目: 完了にならない");
            Add(GetF<bool>(_game, "sleepEnabled") ? "PASS 眠り: スピン後に眠りが有効" : "FAIL 眠り: スピン後も眠りが有効にならない");
        }

        bool goalOpen = GetF<bool>(_game, "goalOpen");
        Add(goalOpen ? "PASS ゴール: 3 台完了で開いた" : "FAIL ゴール: 3 台完了でも開かない");
        if (goalOpen)
        {
            SetPhase("Carrying");
            ResetAt(new Vector3(GameTuning.GoalX, 0f, GameTuning.GoalZ));
            Call(_game, "UpdateCarrying", new ControllerState(), 0.05f);
            Add(PhaseName() == "Finished" ? "PASS ゴール到達: 終了へ移った" : "FAIL ゴール到達: 着いても終わらない");
        }

        // 抱え姿勢の準備 (撮影用): 運搬へ戻し、アニメーターを歩行へ
        SetPhase("Carrying");
        SetF(_game, "charge", 0f);
        SetF(_game, "sleepEnabled", false);
        ResetAt(new Vector3(-13.5f, 0f, 7.6f));
        var carryState = new ControllerState { Tilt = new Vector2(0.8f, 0f) };
        for (int i = 0; i < 20; i++)
        {
            Call(_game, "UpdateCarrying", carryState, 0.05f);
            Call(_game, "UpdateBall", carryState);
        }
        Animator anim = GetF<Animator>(_game, "haraAnimator");
        if (anim != null)
        {
            anim.SetFloat("Speed", 1f);
            anim.SetBool("IsCarrying", true);
        }
        Vector3 gap = _ball.position - (_hara.position + _hara.forward * GameTuning.BallCarryForward + Vector3.up * GameTuning.BallCarryHeight);
        Add(gap.magnitude < 0.35f ? $"PASS 抱え位置: 正面の胸の高さに収まる (差 {gap.magnitude:0.00})"
            : $"FAIL 抱え位置: 目標から {gap.magnitude:0.00} ずれている");
    }

    // 持ち上げ: 置かれた球から離れている間は近づく段階のままで、近くへ来たら
    // 持ち上げの遷移を経て運搬へ入ること。持ち上げ前は元気が進まないことも見る。
    private static void CheckPickup()
    {
        SetPhase("Approaching");
        SetF(_game, "charge", 0f);
        ResetAt(new Vector3(-13.5f, 0f, 7.6f));
        _ball.position = new Vector3(-11.5f, 0.9f, 7.6f);
        Call(_game, "UpdateApproaching", new ControllerState(), 0.05f);
        bool stayedApproaching = PhaseName() == "Approaching" && GetF<float>(_game, "charge") <= 0f;
        _ball.position = new Vector3(-12.9f, 0.9f, 7.6f);
        Call(_game, "UpdateApproaching", new ControllerState(), 0.05f);
        bool beganPickup = PhaseName() == "PickingUp";
        for (int i = 0; i < 20 && PhaseName() == "PickingUp"; i++)
            Call(_game, "UpdatePickingUp", new ControllerState(), 0.05f);
        Add(stayedApproaching && beganPickup && PhaseName() == "Carrying"
            ? "PASS 持ち上げ: 近づいて持ち上げ、運搬へ入った"
            : $"FAIL 持ち上げ: 段階が {PhaseName()} で止まっている");
    }

    private static void CheckWrongDirection()
    {
        int stepIndex = GetF<int>(_game, "spinStepIndex");
        object step = GetComboStep(GetF<int>(_game, "nodeIndex"), stepIndex);
        int direction = (int)step.GetType().GetField("Direction").GetValue(step);
        float before = GetF<float>(_game, "progress");
        var wrong = new ControllerState
        {
            RotationDeltaDegrees = -direction * 120f,
            RotationDirection = -direction,
            RotationSpeedDegreesPerSecond = 180f,
        };
        for (int i = 0; i < 4; i++) Call(_game, "UpdateSpinning", wrong, 0.1f);
        float progress = GetF<float>(_game, "progress");
        Add(Mathf.Abs(progress - before) <= 0.001f ? "PASS スピン: 逆向きでは進まない" : $"FAIL スピン: 逆向きでも進む ({progress:0.00})");
    }

    // 指示式 (1 台目): 指示に合わない入力では進まず、合う入力では進むこと。
    // 指示は最初の「速く」に固定して確かめる (切り替わりのタイマーは戻しておく)。
    private static void CheckGuidanceNode()
    {
        SetF(_game, "guidanceIndex", 0);
        SetF(_game, "guidanceTimer", 0f);
        float before = GetF<float>(_game, "progress");
        // 「速く」の指示に、ゆっくりした入力と逆向きの入力は合わない
        var slow = new ControllerState
        {
            RotationDeltaDegrees = 6f, RotationDirection = 1, RotationSpeedDegreesPerSecond = 60f,
        };
        var reverse = new ControllerState
        {
            RotationDeltaDegrees = -36f, RotationDirection = -1, RotationSpeedDegreesPerSecond = 180f,
        };
        for (int i = 0; i < 4; i++) Call(_game, "UpdateSpinning", slow, 0.1f);
        for (int i = 0; i < 4; i++) Call(_game, "UpdateSpinning", reverse, 0.1f);
        float afterMismatch = GetF<float>(_game, "progress");
        Add(Mathf.Abs(afterMismatch - before) <= 0.001f
            ? "PASS 指示式: 合わない入力では進まない"
            : $"FAIL 指示式: 合わない入力でも進む ({afterMismatch - before:0.00})");

        SetF(_game, "guidanceIndex", 0);
        SetF(_game, "guidanceTimer", 0f);
        var fast = new ControllerState
        {
            RotationDeltaDegrees = 36f, RotationDirection = 1, RotationSpeedDegreesPerSecond = 360f,
        };
        for (int i = 0; i < 4; i++) Call(_game, "UpdateSpinning", fast, 0.1f);
        float afterMatch = GetF<float>(_game, "progress");
        Add(afterMatch > afterMismatch + 100f
            ? $"PASS 指示式: 指示に合う入力で進む ({afterMatch - afterMismatch:0} 度分)"
            : $"FAIL 指示式: 指示に合う入力でも進まない ({afterMatch - afterMismatch:0.00})");
    }

    // かいろくんの回転: 運搬中に回転入力を与えると、球の回転が入力分に概ね一致して変わること。
    // 眠り有効 (揺れの傾きが重なる状態) で回して、傾きに回転が消されていないことも一緒に見る。
    private static void CheckBallRotation()
    {
        SetPhase("Carrying");
        SetF(_game, "sleepEnabled", true);
        ResetAt(new Vector3(-13.5f, 0f, 7.6f));
        Call(_game, "UpdateBall", new ControllerState()); // 回転の起点を引き継がせる
        Quaternion start = _ball.rotation;
        var spin = new ControllerState
        {
            RotationDeltaDegrees = 30f, RotationDirection = 1,
            RotationSpeedDegreesPerSecond = 180f, ShakeIntensity = 0.5f,
        };
        for (int i = 0; i < 4; i++)
        {
            Call(_game, "UpdateCarrying", spin, 0.05f);
            Call(_game, "UpdateBall", spin);
        }
        float angle = Quaternion.Angle(start, _ball.rotation);
        Add(Mathf.Abs(angle - 120f) <= 20f
            ? $"PASS 球の回転: 運搬中に 120 度の入力で {angle:0} 度回った"
            : $"FAIL 球の回転: 120 度の入力で {angle:0} 度しか回らない");
        SetF(_game, "sleepEnabled", false);
    }

    private static void DriveSpinToComplete(int node)
    {
        for (int guard = 0; guard < 240 && PhaseName() == "Spinning"; guard++)
        {
            if (node == 0)
            {
                // 指示式: 今の指示に合う入力を出す
                Call(_game, "UpdateSpinning", GuidanceInput(), 0.1f);
                continue;
            }
            int stepIndex = GetF<int>(_game, "spinStepIndex");
            object step = GetComboStep(node, stepIndex);
            int direction = (int)step.GetType().GetField("Direction").GetValue(step);
            float stepDegrees = (float)step.GetType().GetField("Degrees").GetValue(step);
            if (GetF<float>(_game, "spinStepDegrees") < stepDegrees - GameTuning.SpinStepToleranceDegrees)
            {
                var spin = new ControllerState
                {
                    RotationDeltaDegrees = direction * 36f,
                    RotationDirection = direction,
                    RotationSpeedDegreesPerSecond = 180f,
                };
                Call(_game, "UpdateSpinning", spin, 0.1f);
            }
            else
            {
                // 目標まで来たら止めて確定させる
                Call(_game, "UpdateSpinning", new ControllerState(), 0.1f);
            }
        }
        if (PhaseName() == "Spinning") Add($"FAIL スピン {node + 1} 台目: 手順を回しても完了しない");
    }

    // 今の指示 (GameTuning.GuidancePattern の巡回) に合う駆動入力を作る。
    private static ControllerState GuidanceInput()
    {
        int index = GetF<int>(_game, "guidanceIndex");
        GuidanceKind kind = GameTuning.GuidancePattern[index % GameTuning.GuidancePattern.Length];
        switch (kind)
        {
            case GuidanceKind.Fast:
                return new ControllerState
                {
                    RotationDeltaDegrees = 36f, RotationDirection = 1, RotationSpeedDegreesPerSecond = 360f,
                };
            case GuidanceKind.Slow:
                return new ControllerState
                {
                    RotationDeltaDegrees = 6f, RotationDirection = 1, RotationSpeedDegreesPerSecond = 60f,
                };
            default:
                return new ControllerState
                {
                    RotationDeltaDegrees = -36f, RotationDirection = -1, RotationSpeedDegreesPerSecond = 180f,
                };
        }
    }

    private static object GetComboStep(int node, int step)
    {
        var combos = (Array)typeof(GameTuning).GetField("NodeCombinations").GetValue(null);
        var combo = (Array)combos.GetValue(node);
        return combo.GetValue(step);
    }

    private static void CapturePlay()
    {
        if (_hara == null) return;
        Camera main = Camera.main;
        if (main != null)
            KairoStageCapture.Shoot(main.transform.position, main.transform.rotation, main.fieldOfView, "kairo-play-main.png");
        Vector3 pos = _hara.position + new Vector3(2.4f, 1.7f, -3.4f);
        Quaternion rot = Quaternion.LookRotation(_hara.position + Vector3.up * 0.9f - pos);
        KairoStageCapture.Shoot(pos, rot, 50f, "kairo-play-closeup.png");
        Add("参考 撮影: 再生中の画面を撮った");
    }

    // ---- 反射の道具 ----

    private static T GetF<T>(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, F);
        return f == null ? default : (T)f.GetValue(target);
    }

    private static void SetF(object target, string name, object value)
        => target.GetType().GetField(name, F)?.SetValue(target, value);

    private static object Call(object target, string name, params object[] args)
        => target.GetType().GetMethod(name, F)?.Invoke(target, args);

    private static string PhaseName() => GetF<object>(_game, "phase")?.ToString() ?? "?";

    private static void SetPhase(string name)
    {
        FieldInfo f = _game.GetType().GetField("phase", F);
        f.SetValue(_game, Enum.Parse(f.FieldType, name));
    }

    private static void ResetAt(Vector3 xz)
    {
        float y = (float)Call(_game, "GroundHeightAt", xz.x, xz.z);
        _hara.position = new Vector3(xz.x, y + 0.02f, xz.z);
        SetF(_game, "carryVelocity", Vector3.zero);
        SetF(_game, "jumpOffset", 0f);
        SetF(_game, "jumpVelocity", 0f);
    }
}

// 再読み込み用の更新印 2026-12-10

// 再読み込み用の更新印 2026-12-10 その2

// 再読み込み用の更新印 2026-12-10 その3

// 再読み込み用の更新印 2026-12-10 検証

// 再読み込み用の更新印 2026-12-15

// 再読み込み用の更新印 2026-12-17 ネジ角度
