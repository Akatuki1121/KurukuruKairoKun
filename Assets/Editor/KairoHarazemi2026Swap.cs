using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// くるくる かいろくん の原ゼミちゃんを、2026 年版のモデルへ入れ替えるエディタ用スクリプト。
// シーン内の「原ゼミちゃん」を探し、Transform と Animator の Controller を引き継いで、
// 新しい FBX を同じ場所・同じ名前で置き、古い方を取り除く。
// 既に新しいモデルへ入れ替わっている場合は何もしない (何度実行しても安全)。
// 025 の FBX 自体は消さない (HarazemiChan.controller の動きのクリップがその中にあるため)。
public static class KairoHarazemi2026Swap
{
    // 入れ替え対象の名前。ゲーム側 (KairoGame) がこの名前で探して束ねる。
    private const string TargetName = "原ゼミちゃん";
    // 2026 年版モデルの置き場所 (Ugoku!!!Harazemityan!! の中身)。
    private const string NewModelPath = "Assets/model/HARAゼミちゃん/1105HARAzemityan_T.fbx";
    // Controller の控え。今の原ゼミちゃんから読み取れない場合に使う。
    private const string ControllerPath = "Assets/Animation/HarazemiChan.controller";

    [MenuItem("Kairo/原ゼミちゃん2026へ入れ替え")]
    public static void SwapTo2026()
    {
        GameObject current = FindInActiveScene(TargetName);
        if (current == null)
        {
            Debug.LogError("原ゼミちゃんの入れ替え失敗: シーン内に「" + TargetName + "」が見つかりません");
            return;
        }
        if (IsAlreadySwapped(current))
        {
            Debug.Log("原ゼミちゃんの入れ替え: 既に 2026 年版のモデルになっています。何もしません。");
            return;
        }

        // 引き継ぐ分を先に控える。
        Transform oldTransform = current.transform;
        Transform parent = oldTransform.parent;
        int siblingIndex = oldTransform.GetSiblingIndex();
        Vector3 localPosition = oldTransform.localPosition;
        Quaternion localRotation = oldTransform.localRotation;
        Vector3 localScale = oldTransform.localScale;
        int layer = current.layer;

        Animator oldAnimator = current.GetComponent<Animator>();
        RuntimeAnimatorController controller = oldAnimator != null ? oldAnimator.runtimeAnimatorController : null;
        if (controller == null)
        {
            controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        }
        if (controller == null)
        {
            Debug.LogError("原ゼミちゃんの入れ替え失敗: Controller が見つかりません (" + ControllerPath + ")");
            return;
        }

        GameObject modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(NewModelPath);
        if (modelRoot == null)
        {
            Debug.LogError("原ゼミちゃんの入れ替え失敗: 新しいモデルが見つかりません (" + NewModelPath + ")");
            return;
        }
        Avatar newAvatar = LoadAvatar(NewModelPath);
        if (newAvatar == null)
        {
            Debug.LogError("原ゼミちゃんの入れ替え失敗: 新しいモデルの Avatar が見つかりません (" + NewModelPath + ")");
            return;
        }

        Undo.SetCurrentGroupName("原ゼミちゃん2026へ入れ替え");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject instance = PrefabUtility.InstantiatePrefab(modelRoot) as GameObject;
        if (instance == null)
        {
            Debug.LogError("原ゼミちゃんの入れ替え失敗: 新しいモデルをシーンへ置けませんでした");
            return;
        }
        Undo.RegisterCreatedObjectUndo(instance, "原ゼミちゃん2026へ入れ替え");

        Transform newTransform = instance.transform;
        if (parent != null)
        {
            newTransform.SetParent(parent, false);
        }
        newTransform.localPosition = localPosition;
        newTransform.localRotation = localRotation;
        newTransform.localScale = localScale;
        newTransform.SetSiblingIndex(siblingIndex);
        instance.name = TargetName;
        instance.layer = layer;

        Animator animator = instance.GetComponent<Animator>();
        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(instance);
        }
        animator.runtimeAnimatorController = controller;
        animator.avatar = newAvatar;
        if (oldAnimator != null)
        {
            animator.applyRootMotion = oldAnimator.applyRootMotion;
            animator.updateMode = oldAnimator.updateMode;
            animator.cullingMode = oldAnimator.cullingMode;
        }

        Undo.DestroyObjectImmediate(current);

        EditorSceneManager.MarkSceneDirty(instance.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log("原ゼミちゃんの入れ替え: 2026 年版のモデルへ入れ替えました。シーンを保存してください。");
    }

    // 既に新しいモデルへ入れ替わっているかの判定。
    // 置かれた元の資産が新しい FBX の場合と、Avatar が新しい FBX の物の場合は入れ替え済み。
    private static bool IsAlreadySwapped(GameObject target)
    {
        Object source = PrefabUtility.GetCorrespondingObjectFromSource(target);
        if (source != null && AssetDatabase.GetAssetPath(source) == NewModelPath)
        {
            return true;
        }
        Animator animator = target.GetComponent<Animator>();
        if (animator != null && animator.avatar != null &&
            AssetDatabase.GetAssetPath(animator.avatar) == NewModelPath)
        {
            return true;
        }
        return false;
    }

    // FBX の中から Avatar を取り出す。
    private static Avatar LoadAvatar(string modelPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
        foreach (Object asset in assets)
        {
            Avatar avatar = asset as Avatar;
            if (avatar != null)
            {
                return avatar;
            }
        }
        return null;
    }

    // アクティブなシーンの中から、名前が一致する物を最初に見つける (非表示の物も含む)。
    private static GameObject FindInActiveScene(string targetName)
    {
        var scene = EditorSceneManager.GetActiveScene();
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            GameObject found = FindByNameRecursive(root.transform, targetName);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    private static GameObject FindByNameRecursive(Transform node, string targetName)
    {
        if (node.name == targetName)
        {
            return node.gameObject;
        }
        for (int i = 0; i < node.childCount; i++)
        {
            GameObject found = FindByNameRecursive(node.GetChild(i), targetName);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
