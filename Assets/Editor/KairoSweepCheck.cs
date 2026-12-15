using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// パラメータ振りの計測専用ツール。本番コード (GameTuning 等) は書き換えず、
// 自動駆動の入力側 (回転速度) だけを振って、ノード完了の可否と所要時間を測る。
// シーンの組み立て直しはしない: 保存済みの TestScene をそのまま開いて駆動する。
// Assets/Editor/kairo-sweep-request.txt が置かれた状態で Unity が読み込み直されると走り、
// 結果を Downloads/kairo-sweep-report.txt へ出す。役目を終えたら消す。
public static class KairoSweepCheck
{
    private const string TriggerPath = "Assets/Editor/kairo-sweep-request.txt";
    private const string StageKey = "KairoSweep.Stage";
    private const string DeadlineKey = "KairoSweep.Deadline";
    private const string ReportKey = "KairoSweep.Report";
    private const string ReportPath = "C:/Users/sou/Downloads/kairo-sweep-report.txt";
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly float[] Speeds = { 180f, 240f, 360f, 480f };

    [InitializeOnLoadMethod]
    private static void Init()
    {
        if (System.IO.File.Exists(TriggerPath))
        {
            System.IO.File.Delete(TriggerPath);
            SessionState.SetString(StageKey, "Static");
            SessionState.SetString(ReportKey, "");
            SetDeadline(120);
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
        Debug.Log("パラメータ振り: " + line);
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
                            Go("Drive", 300);
                        }
                        else if (Expired) { Add("FAIL 再生: 時間内に束ねが終わらない"); Go("Finish", 30); EditorApplication.ExitPlaymode(); }
                    }
                    else if (Expired) { Add("FAIL 再生: 再生モードへ入らなかった"); Finish(); }
                    break;
                case "Drive":
                    DriveSweep();
                    PrepareWalk();
                    Go("WalkShot1", 0.5);
                    break;
                case "WalkShot1":
                    if (Expired)
                    {
                        ShootWalk("kairo-walk-1.png");
                        Go("WalkShot2", 0.45);
                    }
                    break;
                case "WalkShot2":
                    if (Expired)
                    {
                        ShootWalk("kairo-walk-2.png");
                        Go("Finish", 30);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
                case "Finish":
                    if (!EditorApplication.isPlaying || Expired) Finish();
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
        Debug.Log("パラメータ振り: レポートを書きました\n" + report);
        SessionState.SetString(StageKey, "");
        SessionState.SetString(ReportKey, "");
        EditorApplication.update -= Tick;
    }

    // ---- 読み取りだけの静的チェック (ビルダー・整えは呼ばない) ----

    private static void StaticChecks()
    {
        AnimationClip walk = FindClipAt("Assets/Animation/Locomotion--Walk_N.anim.fbx");
        AnimationClip idle = FindClipAt("Assets/Animation/Stand--Idle.anim.fbx");
        Add(walk != null
            ? $"PASS クリップ: {walk.name} / 長さ {walk.length:0.00} 秒 / ループ {walk.isLooping}"
            : "FAIL クリップ: 歩行クリップ (Locomotion--Walk_N) が読めない");
        if (walk != null && !walk.isLooping) Add("FAIL クリップ: ループ指定が無い");

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/HarazemiChan.controller");
        if (controller == null) { Add("FAIL コントローラー: HarazemiChan.controller が読めない"); }
        else if (walk != null && idle != null)
        {
            string moveName = null, idleName = null, spinName = null, goalName = null;
            foreach (var layer in controller.layers)
            foreach (var s in layer.stateMachine.states)
            {
                if (s.state.name == "Move") moveName = s.state.motion != null ? s.state.motion.name : "(なし)";
                if (s.state.name == "Idle") idleName = s.state.motion != null ? s.state.motion.name : "(なし)";
                if (s.state.name == "Spin") spinName = s.state.motion != null ? s.state.motion.name : "(なし)";
                if (s.state.name == "Goal") goalName = s.state.motion != null ? s.state.motion.name : "(なし)";
            }
            Add(moveName == walk.name
                ? "PASS コントローラー: Move 状態は歩行クリップ"
                : $"FAIL コントローラー: Move 状態のモーションが '{moveName}'");
            Add(idleName == idle.name && spinName == idle.name && goalName == idle.name
                ? "PASS コントローラー: Idle・Spin・Goal は待機クリップ"
                : $"FAIL コントローラー: Idle '{idleName}' / Spin '{spinName}' / Goal '{goalName}'");
        }

        // 保存済みの TestScene をそのまま開く (組み立て直しはしない)
        EditorSceneManager.OpenScene("Assets/Scenes/TestScene.unity", OpenSceneMode.Single);
        Add("参考 テストシーン: 保存済みの TestScene を開いた (組み立て直しはしていない)");
    }

    private static AnimationClip FindClipAt(string path)
    {
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
        }
        return null;
    }

    // ---- パラメータ振りの駆動 ----

    private static KairoGame _game;
    private static Transform _hara;
    private static Transform _ball;

    private static void DriveSweep()
    {
        _game = UnityEngine.Object.FindAnyObjectByType<KairoGame>();
        _hara = GetF<Transform>(_game, "hara");
        _ball = GetF<Transform>(_game, "ball");
        _game.enabled = false;
        GameSession.AutoAdvanceToResult = false;

        foreach (float speed in Speeds) SweepNode(0, speed);
        foreach (float speed in Speeds) SweepNode(1, speed);
    }

    private static void SweepNode(int node, float speed)
    {
        // ノードの状態を入口から作り直す (駆動側だけの操作で、本番値は変えない)
        SetPhase("Carrying");
        SetF(_game, "nodeIndex", node);
        bool[] completed = GetF<bool[]>(_game, "nodeCompleted");
        bool keep0 = completed[0], keep1 = completed[1], keep2 = completed[2];
        completed[node] = false;
        SetF(_game, "sleepEnabled", false);
        SetF(_game, "charge", 0f);
        Vector2 target = (Vector2)Call(_game, "ArrivalTarget");
        ResetAt(new Vector3(target.x, 0f, target.y));
        Call(_game, "UpdateCarrying", new ControllerState(), 0.05f);
        if (PhaseName() != "Spinning")
        {
            Add($"振り ノード{node + 1} 速度 {speed:0}: FAIL ドックへ着いてもスピンが始まらない");
            completed[0] = keep0; completed[1] = keep1; completed[2] = keep2;
            return;
        }

        float sim = 0f;
        float matchFast = 0f, matchSlow = 0f, matchReverse = 0f;
        const float dt = 0.1f;
        for (int guard = 0; guard < 3000 && PhaseName() == "Spinning"; guard++)
        {
            if (node == 0)
            {
                int index = GetF<int>(_game, "guidanceIndex");
                GuidanceKind kind = GameTuning.GuidancePattern[index % GameTuning.GuidancePattern.Length];
                var input = new ControllerState
                {
                    RotationDeltaDegrees = (kind == GuidanceKind.Reverse ? -1f : 1f) * speed * dt,
                    RotationDirection = kind == GuidanceKind.Reverse ? -1 : 1,
                    RotationSpeedDegreesPerSecond = speed,
                };
                Call(_game, "UpdateSpinning", input, dt);
                if (GetF<bool>(_game, "guidanceMatching"))
                {
                    if (kind == GuidanceKind.Fast) matchFast += dt;
                    else if (kind == GuidanceKind.Slow) matchSlow += dt;
                    else matchReverse += dt;
                }
            }
            else
            {
                int stepIndex = GetF<int>(_game, "spinStepIndex");
                object step = GetComboStep(node, stepIndex);
                int direction = (int)step.GetType().GetField("Direction").GetValue(step);
                float stepDegrees = (float)step.GetType().GetField("Degrees").GetValue(step);
                if (GetF<float>(_game, "spinStepDegrees") < stepDegrees - GameTuning.SpinStepToleranceDegrees)
                {
                    var spin = new ControllerState
                    {
                        RotationDeltaDegrees = direction * speed * dt,
                        RotationDirection = direction,
                        RotationSpeedDegreesPerSecond = speed,
                    };
                    Call(_game, "UpdateSpinning", spin, dt);
                }
                else
                {
                    Call(_game, "UpdateSpinning", new ControllerState(), dt);
                }
            }
            sim += dt;
        }

        bool done = GetF<bool[]>(_game, "nodeCompleted")[node];
        if (node == 0)
        {
            Add($"振り ノード1 (指示式) 速度 {speed:0}: {(done ? "完了" : "未完了")} / 所要 {sim:0.0} 秒 (駆動時間) / 合致した時間 速く {matchFast:0.0} 秒・遅く {matchSlow:0.0} 秒・逆向き {matchReverse:0.0} 秒");
        }
        else
        {
            Add($"振り ノード2 (金庫式) 速度 {speed:0}: {(done ? "完了" : "未完了")} / 所要 {sim:0.0} 秒 (駆動時間)");
        }
        completed[0] = keep0; completed[1] = keep1; completed[2] = keep2;
    }

    // ---- 歩行の見た目: 歩行状態にして、時間をずらして 2 枚撮る ----

    private static void PrepareWalk()
    {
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
        Add("参考 歩行撮影: 歩行状態にして近距離を 2 回撮る");
    }

    private static void ShootWalk(string fileName)
    {
        if (_hara == null) return;
        Vector3 pos = _hara.position + new Vector3(2.4f, 1.7f, -3.4f);
        Quaternion rot = Quaternion.LookRotation(_hara.position + Vector3.up * 0.9f - pos);
        KairoStageCapture.Shoot(pos, rot, 50f, fileName);
    }

    // ---- 反射の道具 (KairoDebugCheck と同じ形) ----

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

    private static object GetComboStep(int node, int step)
    {
        var combos = (Array)typeof(GameTuning).GetField("NodeCombinations").GetValue(null);
        var combo = (Array)combos.GetValue(node);
        return combo.GetValue(step);
    }
}
