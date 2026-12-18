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
        if (hara != null)
        {
            haraAnimator = hara.GetComponent<Animator>();
            // 歩行クリップの OnFootstep イベントの受け口 (警告と停止の防止)。
            // 本編では足音もここから鳴らす (タイトル側は受け口だけで無音)。
            FootstepEventReceiver footstepReceiver = hara.GetComponent<FootstepEventReceiver>();
            if (footstepReceiver == null)
                footstepReceiver = hara.gameObject.AddComponent<FootstepEventReceiver>();
            footstepReceiver.FootstepCallback = PlayFootstepSound;
        }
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

        // 床の波 (Shader Graph 素材)。区間ごとに _WaveFrom / _WaveTo を渡すため複製して持つ。
        waveStartPosition = ball.position;
        var waveMaterials = new System.Collections.Generic.List<Material>();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material shared = renderer.sharedMaterial;
            if (shared != null && shared.HasProperty("_WaveFrom"))
                waveMaterials.Add(renderer.material);
        }
        floorWaveMaterials = waveMaterials.ToArray();

        AdjustWallTextureScale(root);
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
            else if (image.name == "SleepBarBG") sleepBarBackground = image.gameObject;
        }
        // ゲージの棒は絵が無いと fillAmount が見た目へ出ず、常に満タンに見える。
        // 白い絵を付けて、値の分だけ伸びる形にする。
        foreach (Image bar in new[] { chargeBar, sleepBar, spinBar })
        {
            if (bar == null) continue;
            if (bar.sprite == null)
            {
                var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                texture.SetPixel(0, 0, Color.white);
                texture.Apply();
                bar.sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            }
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = 0;
        }
        BuildHudPanelsAndLabels(hud);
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
    // ゲージの意味と文字の読みやすさ (2026-12-13 本人指摘):
    // バーだけでは何のゲージか分からないため名前を付け、文字は半透明の白い帯の上に置く。
    private void BuildHudPanelsAndLabels(GameObject hud)
    {
        // 原神の配置の物差し: 目的の文は左上に置き、画面の上の中央を空ける。
        LayoutHudText(instruction, -24f, 36f);
        LayoutHudText(status, -92f, 25f);
        instructionPanel = AddHudPanel(hud, "InstructionPanel", -18f, 60f);
        statusPanel = AddHudPanel(hud, "StatusPanel", -88f, 42f);
        LayoutGauge(hud, "SleepBarBG", sleepBar, 108f);
        LayoutGauge(hud, "ChargeBarBG", chargeBar, 76f);
        LayoutGauge(hud, "SpinBarBG", spinBar, 44f);
        AddHudPanel(hud, "GaugePanel", new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(700f, 112f));
        sleepBarLabel = AddGaugeLabel(hud, "SleepBarLabel", "眠り", 108f, GaugeIconKind.Moon, new Color(0.35f, 0.75f, 0.95f, 1f));
        AddGaugeLabel(hud, "ChargeBarLabel", "元気", 76f, GaugeIconKind.Sun, new Color(0.31f, 0.69f, 0.50f, 1f));
        spinBarLabel = AddGaugeLabel(hud, "SpinBarLabel", "ネジ", 44f, GaugeIconKind.Screw, new Color(0.85f, 0.62f, 0.15f, 1f));
        if (sleepText != null) sleepText.gameObject.SetActive(false);
        // 色は画面の中の物と結び付ける。眠りは水色、元気は接点の明滅と同じ緑、ネジは金。
        if (sleepBar != null) sleepBar.color = new Color(0.35f, 0.75f, 0.95f, 1f);
        if (chargeBar != null) chargeBar.color = new Color(0.31f, 0.69f, 0.50f, 1f);
        if (spinBar != null) spinBar.color = new Color(0.85f, 0.62f, 0.15f, 1f);
        RefreshHudPanels();
    }

    private enum GaugeIconKind { Moon, Sun, Screw }

    private static void LayoutHudText(TextMeshProUGUI label, float top, float fontSize)
    {
        if (label == null) return;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(36f, top);
        rect.sizeDelta = new Vector2(1100f, fontSize + 14f);
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Left;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // 板は文の長さに合わせて縮める。文が変わるたびに呼び直す。
    private void RefreshHudPanels()
    {
        ResizeHudPanel(instruction, instructionPanel, 60f);
        ResizeHudPanel(status, statusPanel, 42f);
    }

    private static void ResizeHudPanel(TextMeshProUGUI label, RectTransform panel, float height)
    {
        if (label == null || panel == null) return;
        float width = Mathf.Clamp(label.preferredWidth + 40f, 180f, 1180f);
        panel.sizeDelta = new Vector2(width, height);
        panel.gameObject.SetActive(label.text.Length > 0);
    }

    private static void LayoutGauge(GameObject hud, string backgroundName, Image fill, float y)
    {
        Transform background = hud.transform.Find(backgroundName);
        if (background is RectTransform backgroundRect)
            backgroundRect.anchoredPosition = new Vector2(20f, y);
        if (fill != null) fill.rectTransform.anchoredPosition = new Vector2(20f, y);
    }

    private static RectTransform AddHudPanel(GameObject hud, string name, float top, float height)
    {
        Transform existing = hud.transform.Find(name);
        if (existing != null)
        {
            var existingRect = (RectTransform)existing;
            existingRect.anchorMin = new Vector2(0f, 1f);
            existingRect.anchorMax = new Vector2(0f, 1f);
            existingRect.pivot = new Vector2(0f, 1f);
            existingRect.anchoredPosition = new Vector2(18f, top);
            existingRect.sizeDelta = new Vector2(420f, height);
            return existingRect;
        }
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        go.transform.SetParent(hud.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(18f, top);
        rect.sizeDelta = new Vector2(420f, height);
        var image = go.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.82f);
        image.raycastTarget = false;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.31f, 0.69f, 0.50f, 0.65f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        go.transform.SetAsFirstSibling();
        return rect;
    }

    private static void AddHudPanel(GameObject hud, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        if (hud.transform.Find(name) != null) return;
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        go.transform.SetParent(hud.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.82f);
        image.raycastTarget = false;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.31f, 0.69f, 0.50f, 0.65f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        go.transform.SetAsFirstSibling();
    }

    private GameObject AddGaugeLabel(GameObject hud, string name, string text, float y, GaugeIconKind iconKind, Color iconColor)
    {
        Transform existing = hud.transform.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
        if (existing == null) go.transform.SetParent(hud.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-262f, y);
        rect.sizeDelta = new Vector2(110f, 28f);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (label == null) label = go.AddComponent<TextMeshProUGUI>();
        if (instruction != null) label.font = instruction.font;
        label.text = text;
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.Right;
        label.raycastTarget = false;
        ApplyReadableStyle(label);
        AddGaugeIcon(hud, name + "Icon", iconKind, iconColor, y, go);
        return go;
    }

    // 印はコードで描く。小さい形でも月・稲妻・ねじの頭として読める輪郭にする。
    private static void AddGaugeIcon(GameObject hud, string name, GaugeIconKind kind, Color color, float y, GameObject labelObject)
    {
        Transform existing = hud.transform.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
        if (existing == null) go.transform.SetParent(hud.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-330f, y);
        rect.sizeDelta = new Vector2(26f, 26f);
        var image = go.GetComponent<Image>();
        image.sprite = CreateGaugeIconSprite(kind);
        image.color = color;
        image.raycastTarget = false;
        // 名前の表示・非表示と対にする。親は名前側にせず、同じ切り替えを受ける受け口として残す。
        var follower = go.GetComponent<GaugeIconFollower>();
        if (follower == null) follower = go.AddComponent<GaugeIconFollower>();
        follower.target = labelObject;
    }

    private static Sprite CreateGaugeIconSprite(GaugeIconKind kind)
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            float x = (px + 0.5f) / size * 2f - 1f;
            float y = (py + 0.5f) / size * 2f - 1f;
            bool filled = kind switch
            {
                GaugeIconKind.Moon => x * x + y * y < 0.72f && (x - 0.38f) * (x - 0.38f) + (y - 0.22f) * (y - 0.22f) > 0.42f,
                GaugeIconKind.Sun => x * x + y * y < 0.20f || (x * x + y * y > 0.32f && x * x + y * y < 0.78f && Mathf.Abs(Mathf.Sin(4f * Mathf.Atan2(y, x))) > 0.88f),
                _ => x * x + y * y < 0.72f && !(Mathf.Abs(x) < 0.13f && Mathf.Abs(y) < 0.58f) && !(Mathf.Abs(y) < 0.13f && Mathf.Abs(x) < 0.58f),
            };
            texture.SetPixel(px, py, filled ? Color.white : Color.clear);
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    // 壁の模様は面の大きさへ合わせて繰り返す。同じ繰り返しを長い壁へ当てると模様が横へ伸びる。
    // 壁は不透明のまま描く。半透明で奥を見せる形にはしない (2026-12-17 本人指定)。
    private void AdjustWallTextureScale(Transform root)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.gameObject.name.ToLowerInvariant().Contains("wall")) continue;
            Material material = renderer.material;
            Vector3 bounds = renderer.bounds.size;
            float length = Mathf.Max(bounds.x, bounds.z);
            float height = Mathf.Max(bounds.y, 0.5f);
            material.mainTextureScale = new Vector2(Mathf.Max(1f, length / 4.5f), Mathf.Max(1f, height / 4.5f));
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 1f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            string prop = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
            Color color = material.GetColor(prop);
            color.a = 1f;
            material.SetColor(prop, color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }
    }
}
