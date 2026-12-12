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
            // 回路が全部つながった。あとはゴールの LED まで運ぶだけ。
            goalOpen = true;
            phase = Phase.Carrying;
            progress = 0f;
            SetInstruction("回路がつながった！ ゴールの LED まで運ぼう");
            return;
        }
        nodeIndex++;
        SetDockContactActive(nodeIndex, true);
        phase = Phase.Carrying;
        progress = 0f;
        SetCarryingInstruction();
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
        SetInstruction("ゴール！ クリア！  •  R で最初から");
    }

    private void SetCarryingInstruction()
    {
        SetInstruction("傾けてそっと運ぶ  •  振るとジャンプ  •  矢印キー / 傾け  •  A / D・マウスでネジ回転");
    }
}
