using UnityEngine;

public sealed partial class KairoGame
{

    private void CompleteNode()
    {
        NotifyController("C");
        flashUntil = Time.time + GameTuning.BallFlashDuration;
        nodeCompleted[nodeIndex] = true;
        sleepEnabled = true;
        sleepDepth = Mathf.Clamp01(GameTuning.NodeTotalDegrees(nodeIndex) / GameTuning.SleepInitialReferenceDegrees) * GameTuning.SleepMaximum;
        awake = false;
        // 貯金はこのネジの開始で使い切る分として、運搬のたびに溜め直す。
        // 完了の瞬間の閃光は flashUntil 側で出す。
        charge = 0f;
        spinStepIndex = 0;
        spinStepDegrees = 0f;
        spinStopTimer = 0f;
        SetRouteColor(nodeIndex, GameTuning.RouteCompletedColor);
        SetDockContactConnected(nodeIndex);
        if (nodeIndex == GameTuning.SpinNodeCount - 1)
        {
            // 回路が全部つながった。ドックの上のかいろくんを持ち上げて、ゴールの LED まで運ぶ。
            goalOpen = true;
            progress = 0f;
            BeginApproach();
            return;
        }
        nodeIndex++;
        SetDockContactActive(nodeIndex, true);
        progress = 0f;
        // 球はドックの上に置かれた状態から、近づいて持ち上げ直す。
        BeginApproach();
    }

    private static bool SceneExists(string sceneName)
    {
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName) return true;
        }
        return false;
    }

    private void FinishGame()
    {
        if (phase == Phase.Finished) return;
        NotifyController("F");
        phase = Phase.Finished;
        finishedAt = Time.time;
        if (haraAnimator != null) haraAnimator.SetTrigger("Celebrate");
        // 開いたドア全部を明るく光らせる (ドアの素材は共通)。
        Renderer doorRenderer = doors[0].GetComponent<Renderer>();
        if (doorRenderer != null && doorRenderer.material.HasProperty("_EmissionColor"))
        {
            doorRenderer.material.EnableKeyword("_EMISSION");
            doorRenderer.material.SetColor("_EmissionColor", GameTuning.DoorGoalGlowColor);
        }
        SetInstruction("ゴール！");
    }

    private void SetCarryingInstruction()
    {
        // 一文に一つのことだけを置く。眠っている間は、そっと運ぶことを伝える。
        SetInstruction(sleepEnabled && !awake ? "そっと運ぼう" : "傾けて運ぼう");
    }
}
