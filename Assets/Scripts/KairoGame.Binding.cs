using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class KairoGame
{

    // シーンに配置済みの実物を名前で探して束ねる。欠けがあれば false。
    private bool BindScene()
    {
        GameObject stage = GameObject.Find(StageRootName);
        if (stage == null) { Debug.LogError("束ね失敗: Stage が見つかりません"); return false; }
        Transform root = stage.transform;

        hara = FindChild(root, "原ゼミちゃん");
        if (hara != null) haraAnimator = hara.GetComponent<Animator>();
        ball = FindChild(root, "かいろくん");
        if (hara == null || ball == null) { Debug.LogError("束ね失敗: 原ゼミちゃん / かいろくん が見つかりません"); return false; }

        screws = new Transform[GameTuning.SpinNodeCount];
        screwBasePositions = new Vector3[GameTuning.SpinNodeCount];
        doors = new Transform[GameTuning.SpinNodeCount];
        doorBasePositions = new Vector3[GameTuning.SpinNodeCount];
        docks = new Transform[GameTuning.SpinNodeCount];
        for (int i = 0; i < screws.Length; i++)
        {
            screws[i] = FindChild(root, "Spin screw " + (i + 1));
            doors[i] = FindChild(root, "Door " + (i + 1));
            docks[i] = FindChild(root, "Ball dock " + (i + 1));
            if (screws[i] == null || doors[i] == null || docks[i] == null) { Debug.LogError($"束ね失敗: セット {i + 1} のネジ・ドア・ドックが見つかりません"); return false; }
            screwBasePositions[i] = screws[i].position;
            doorBasePositions[i] = doors[i].position;
        }

        circuitLegs = new System.Collections.Generic.List<Transform>[GameTuning.SpinNodeCount];
        for (int i = 0; i < circuitLegs.Length; i++)
        {
            circuitLegs[i] = new System.Collections.Generic.List<Transform>();
            for (int k = 1; ; k++)
            {
                Transform part = FindChild(root, $"Circuit {i + 1} part {k}");
                if (part == null) break;
                circuitLegs[i].Add(part);
            }
            if (circuitLegs[i].Count == 0) { Debug.LogError($"束ね失敗: Circuit {i + 1} が見つかりません"); return false; }
        }

        // ドック下の金の接点。回路の接続点として置かれた物で、完了で光る。
        // 置かれていないシーン (TestScene) でも進めるよう、無ければ null のままにする。
        dockContacts = new Transform[GameTuning.SpinNodeCount];
        dockContactMaterials = new Material[GameTuning.SpinNodeCount];
        for (int i = 0; i < dockContacts.Length; i++)
        {
            dockContacts[i] = FindChild(root, "Dock contact " + (i + 1));
            // 接点ごとに _Connected / _Active を切り替えるため、素材は複製して持つ。
            Renderer contactRenderer = dockContacts[i]?.GetComponent<Renderer>();
            if (contactRenderer != null) dockContactMaterials[i] = contactRenderer.material;
        }

        currentMarker = FindChild(root, "Current marker");
        sleepText = FindChild(root, "SleepText")?.GetComponent<TextMeshProUGUI>();
        if (sleepText == null)
            sleepText = GameObject.Find("SleepText")?.GetComponent<TextMeshProUGUI>();
        if (sleepText != null) ApplyReadableStyle(sleepText);
        sliderBlock = FindChild(root, "Slider block");
        // タイトルのテロップ (シーンの Title) は、始まったら消す。無くても進める。
        titleObject = GameObject.Find("Title");
        roughnessMarkers = new Transform[GameTuning.RoughnessAreas.Length];
        for (int i = 0; i < roughnessMarkers.Length; i++)
            roughnessMarkers[i] = FindChild(root, "Roughness marker " + (i + 1));
        LayoutRoughnessMarkers();
        ballRenderer = ball.GetComponentInChildren<Renderer>();
        if (ballRenderer != null)
        {
            ballMaterial = ballRenderer.material;
            ballMaterial.EnableKeyword("_EMISSION");
        }

        if (!BindHud()) { Debug.LogError("束ね失敗: HUD のラベルが見つかりません"); return false; }
        if (controllerInput == null) controllerInput = GetComponent<ControllerInput>();
        if (controllerInput == null) Debug.LogError("束ね失敗: ControllerInput がありません");
        return controllerInput != null;
    }

    private static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }
        return null;
    }

    // でこぼこ区間の予告表示の受け口。シーンに "Roughness marker N" があれば、
    // 対応する区間の中心と半幅に合わせて置き直す。マーカーが無くても動く (null 許容)。
    // マーカーは X・Z が 1 単位の平らな物として置く想定で、半幅の 2 倍を大きさにする。高さはシーン側の置き方を残す。
    private void LayoutRoughnessMarkers()
    {
        if (roughnessMarkers == null) return;
        for (int i = 0; i < roughnessMarkers.Length && i < GameTuning.RoughnessAreas.Length; i++)
        {
            Transform marker = roughnessMarkers[i];
            if (marker == null) continue;
            Vector4 area = GameTuning.RoughnessAreas[i];
            Vector3 position = marker.position;
            position.x = area.x;
            position.z = area.y;
            marker.position = position;
            Vector3 scale = marker.localScale;
            scale.x = area.z * 2f;
            scale.z = area.w * 2f;
            marker.localScale = scale;
        }
    }

    private bool BindHud()
    {
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return false;
        foreach (TextMeshProUGUI label in hud.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            ApplyReadableStyle(label);
            if (label.name == "Instruction") instruction = label;
            else if (label.name == "Progress") status = label;
        }
        foreach (Image image in hud.GetComponentsInChildren<Image>(true))
        {
            if (image.name == "ChargeBar") chargeBar = image;
            else if (image.name == "SleepBar") sleepBar = image;
            else if (image.name == "SpinBar") spinBar = image;
            else if (image.name == "SpinBarBG") spinBarRoot = image.gameObject;
        }
        SetSpinBarVisible(false);
        return instruction != null && status != null;
    }

    // ステージが白背景・緑アクセントになったため、文字は深緑 #123524 で固定し、
    // 白い影を付けて緑の配線の上に乗っても読める形にする (白地に白文字を繰り返さない)。
    private static void ApplyReadableStyle(TextMeshProUGUI label)
    {
        label.color = new Color(0.0061f, 0.0356f, 0.0176f);
        Shadow shadow = label.GetComponent<Shadow>();
        if (shadow == null) shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(1f, 1f, 1f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        shadow.useGraphicAlpha = true;
    }
}
