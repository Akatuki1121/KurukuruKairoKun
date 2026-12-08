using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 配置の3メニューを、決まった順にまとめて実行する。
// 順序 (2026-12-08 に確定): Finish Missing Scene Objects → ステージ見た目を整える
// → 原ゼミちゃん2026へ入れ替え。「ステージ見た目を整える」の中では、先に装飾を
// 落としてから囲い壁とドックの枠が入る。
// Unity を閉じた状態からコマンドラインで呼ぶための受け口も兼ねる:
//   Unity.exe -batchmode -quit -projectPath <プロジェクト> -executeMethod KairoApplyAll.ApplyAll
public static class KairoApplyAll
{
    private static readonly string[] MenuPaths =
    {
        "Kairo/Finish Missing Scene Objects",
        "Kairo/ステージ見た目を整える",
        "Kairo/原ゼミちゃん2026へ入れ替え"
    };

    [MenuItem("Kairo/全部まとめて配置")]
    public static void ApplyAll()
    {
        foreach (string menuPath in MenuPaths)
        {
            if (!EditorApplication.ExecuteMenuItem(menuPath))
            {
                Debug.LogError("配置に失敗しました: メニューを実行できませんでした: " + menuPath);
                return;
            }
            Debug.Log("配置を実行しました: " + menuPath);
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("配置がすべて終わりました");
    }
}
