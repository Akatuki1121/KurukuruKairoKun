using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class KairoGame
{
    // 回路の誘導 (明滅) の状態: 今明滅させているレグと、その地の色の控え。
    // 明滅を外す時は控えの色へ戻す。マーカーの地の大きさもここで控える。
    private int pulseLegIndex = -1;
    private readonly System.Collections.Generic.Dictionary<Renderer, Color> routeBaseColors =
        new System.Collections.Generic.Dictionary<Renderer, Color>();
    private Vector3 markerBaseScale;
    private bool markerScaleCached;

    private void SetupAudio()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        // 速さでピッチが変わる回転音は Unity 側 (2026-12-07 の決定)。
        spinTone = CreateTone(GameTuning.SpinToneFrequency, GameTuning.SpinToneDuration);
        // 完了音は当初 DFPlayer 側の分担だったが、DFPlayer が鳴らないため
        // 2026-12-15 に Unity 側で受ける形へ寄せた。音源は Kenney の CC0 パックから
        // 用意した分 (P=0003 / C=0004 / F=0005、振りは folder03 の 002)。
        // シーンへ割り当てず Resources から読む形にして、MainScene と TestScene の
        // どちらから始めても同じ音が鳴るようにする。
        seAudioSource = gameObject.AddComponent<AudioSource>();
        seAudioSource.playOnAwake = false;
        seAudioSource.loop = false;
        elementCompleteClip = Resources.Load<AudioClip>("Audio/ElementComplete_P");
        screwCompleteClip = Resources.Load<AudioClip>("Audio/ScrewComplete_C");
        goalClip = Resources.Load<AudioClip>("Audio/Goal_F");
        jumpShakeClip = Resources.Load<AudioClip>("Audio/JumpShake");
        // 場面の効果音 (2026-12-17 追加)。音源は Kenney の CC0 パックから:
        // Pickup=interface/pluck_001、Place=interface/drop_001、DoorOpen=interface/open_001、
        // Wake=jingles/Pizzicato jingles/jingles_PIZZI10 の1音目と4音目を繋いだ
        // 2音の上昇音 (2026-12-17 差し替え。4音は多いという本人の希望で2音へ)、
        // GuidanceMatch=interface/tick_001、
        // Footstep=impact/footstep_carpet_000 (タイトル開始音は TitleController 側)。
        pickupClip = Resources.Load<AudioClip>("Audio/Pickup");
        placeClip = Resources.Load<AudioClip>("Audio/Place");
        doorOpenClip = Resources.Load<AudioClip>("Audio/DoorOpen");
        wakeClip = Resources.Load<AudioClip>("Audio/Wake");
        guidanceMatchClip = Resources.Load<AudioClip>("Audio/GuidanceMatch");
        footstepClip = Resources.Load<AudioClip>("Audio/Footstep");
        if (elementCompleteClip == null || screwCompleteClip == null || goalClip == null || jumpShakeClip == null ||
            pickupClip == null || placeClip == null || doorOpenClip == null || wakeClip == null ||
            guidanceMatchClip == null || footstepClip == null)
            Debug.LogWarning("効果音のクリップが読み込めていません (Assets/Resources/Audio)。");
        else
            Debug.Log("効果音: 場面の音 6件 (Pickup/Place/DoorOpen/Wake/GuidanceMatch/Footstep) を読み込み");
    }

    // 完了の合図 (P / C / F) に対応する音を Unity 側で鳴らす。
    // 合図の発生位置は既存の呼び出しのままで、再生だけをここが担う。
    private void PlayCompletionSound(string marker)
    {
        if (seAudioSource == null) return;
        AudioClip clip = marker == "P" ? elementCompleteClip
            : marker == "C" ? screwCompleteClip
            : marker == "F" ? goalClip
            : null;
        float volume = marker == "P" ? GameTuning.ElementCompleteVolume
            : marker == "C" ? GameTuning.ScrewCompleteVolume
            : GameTuning.GoalVolume;
        if (clip == null) return;
        seAudioSource.PlayOneShot(clip, volume);
        Debug.Log($"効果音: {marker} ({clip.name}) を再生");
    }

    // 振りジャンプの音。跳び始めの瞬間にだけ鳴らす。
    private void PlayJumpSound()
    {
        if (seAudioSource == null || jumpShakeClip == null) return;
        seAudioSource.PlayOneShot(jumpShakeClip, GameTuning.JumpShakeVolume);
        Debug.Log($"効果音: ジャンプ ({jumpShakeClip.name}) を再生");
    }

    // 場面の効果音の共通の鳴らし方。完了音と同じ受け口で重ねて鳴らす。
    private void PlaySe(AudioClip clip, float volume, string label)
    {
        if (seAudioSource == null || clip == null) return;
        seAudioSource.PlayOneShot(clip, volume);
        Debug.Log($"効果音: {label} ({clip.name}) を再生");
    }

    private void PlayPickupSound() => PlaySe(pickupClip, GameTuning.PickupVolume, "持ち上げ");
    private void PlayPlaceSound() => PlaySe(placeClip, GameTuning.PlaceVolume, "置く");

    // 扉が上がり始めた合図。ネジごとに1回だけ鳴らす (呼び出し側で印を持つ)。
    private void PlayDoorOpenSound() => PlaySe(doorOpenClip, GameTuning.DoorOpenVolume, "扉が開く");

    // 目覚めた合図。揺れが続いて目覚め直しが重なっても鳴り続けないよう間引く。
    private void PlayWakeSound()
    {
        if (Time.time - lastWakeSoundTime < 3f) return;
        lastWakeSoundTime = Time.time;
        PlaySe(wakeClip, GameTuning.WakeVolume, "目覚める");
    }

    // 指示に合った手応え。合っている間ずっとではなく、合った瞬間にだけ鳴らす。
    private void PlayGuidanceMatchSound()
    {
        if (Time.time - lastGuidanceMatchSoundTime < 0.6f) return;
        lastGuidanceMatchSoundTime = Time.time;
        PlaySe(guidanceMatchClip, GameTuning.GuidanceMatchVolume, "指示に合った");
    }

    // 足音。歩行クリップの OnFootstep から呼ばれる。止まっている間と、
    // 短い間隔で重なる分は鳴らさない。
    private void PlayFootstepSound()
    {
        if (carrySpeedRatio <= 0.05f) return;
        if (Time.time - lastFootstepSoundTime < 0.2f) return;
        lastFootstepSoundTime = Time.time;
        if (seAudioSource == null || footstepClip == null) return;
        seAudioSource.PlayOneShot(footstepClip, GameTuning.FootstepVolume);
    }

    // カメラは原ゼミちゃんの動きに少しだけついていく。
    private void UpdateCamera(float deltaTime)
    {
        if (cameraTransform == null || hara == null) return;
        Vector3 position = cameraTransform.position;
        // 置く・回す場面はドックとネジも主役なので、視点をそちらへ寄せる。
        Vector3 focus = hara.position;
        bool spinScene = (phase == Phase.Placing || phase == Phase.Spinning)
            && screws != null && docks != null
            && screws[nodeIndex] != null && docks[nodeIndex] != null;
        float targetX;
        float targetZ;
        if (spinScene)
        {
            // 置く・回す場面は、ドックとネジの中点を画面の真ん中に置く。
            // 端へ寄ると遠近でネジが傾いて曲がって見える (2026-12-17 本人指摘)。
            // 追尾の倍率も掛けず、ネジとドックが左右対称に収まる位置へ寄せる。
            Vector3 screwFocus = (screws[nodeIndex].position + docks[nodeIndex].position) * 0.5f;
            focus = Vector3.Lerp(focus, screwFocus, GameTuning.SpinCameraFocusBlend);
            targetX = Mathf.Clamp(focus.x, GameTuning.CameraMinX, GameTuning.CameraMaxX);
            targetZ = Mathf.Clamp(focus.z + GameTuning.CameraZOffset, GameTuning.CameraMinZ, GameTuning.CameraMaxZ);
        }
        else
        {
            targetX = Mathf.Clamp((focus.x + carryVelocity.x * GameTuning.CameraLookAheadTime) * GameTuning.CameraFollowXFactor, GameTuning.CameraMinX, GameTuning.CameraMaxX);
            targetZ = Mathf.Clamp((focus.z + carryVelocity.z * GameTuning.CameraLookAheadTime) * GameTuning.CameraFollowZFactor + GameTuning.CameraZOffset, GameTuning.CameraMinZ, GameTuning.CameraMaxZ);
        }
        float blend = 1f - Mathf.Exp(-GameTuning.CameraFollowResponse * deltaTime);
        position.x = Mathf.Lerp(position.x, targetX, blend);
        position.z = Mathf.Lerp(position.z, targetZ, blend);
        cameraTransform.position = position;
    }

    // 原ゼミちゃんのアニメーターへ、進行と入力の状態を渡す。
    private void UpdateAnimator(ControllerState input)
    {
        if (haraAnimator == null) return;
        float moveAmount = phase == Phase.Carrying || phase == Phase.Approaching ? carrySpeedRatio : 0f;
        // Move 状態は Speed を歩行クリップの再生速度そのものに使う作り。
        // 速度の比率 (0〜1) をそのまま渡すと、緩い傾きでは再生が止まったように
        // 見えて滑って移動する形になる (2026-12-15 実機確認)。
        // 歩いている間は再生速度が 0.55〜1.1 の範囲に収まるよう割り直し、
        // 止まった時だけ 0 へ落として Idle への遷移に任せる。
        float animatorSpeed = moveAmount <= 0.02f
            ? 0f
            : Mathf.Lerp(0.55f, 1.1f, Mathf.Clamp01(moveAmount));
        haraAnimator.SetFloat("Speed", animatorSpeed, GameTuning.AnimatorDampTime, Time.deltaTime);
        haraAnimator.SetBool("IsCarrying", phase == Phase.Carrying || phase == Phase.PickingUp || phase == Phase.Placing);
        haraAnimator.SetBool("IsSpinning", phase == Phase.Spinning);
    }

    // 抱えている間は、歩行クリップの腕振りの上へ支える腕の形を重ねる。
    // 持ち上げ・置く段階で急に切り替わらないよう、重みを滑らかに寄せる。
    private float carryArmPoseWeight;

    private void LateUpdate()
    {
        bool carrying = phase == Phase.Carrying || phase == Phase.PickingUp || phase == Phase.Placing;
        float target = carrying ? 1f : 0f;
        carryArmPoseWeight = Mathf.MoveTowards(carryArmPoseWeight, target, Time.deltaTime * 4f);
        CarryArmPose.Apply(haraAnimator, hara, carryArmPoseWeight);
    }

    // かいろくんの回転の所有はここ。スピンの回転 (エンコーダーの入力分) と、
    // 運搬の揺れの傾きを別々に持ち、最後に重ねて ball へ出す。
    // 揺れ側が ball.rotation を絶対値で上書きすると、溜まった回転が消えてしまうため、
    // 運搬側は ballWobbleRotation へだけ書き、回転そのものはここ以外では触らない。
    private Quaternion ballSpinRotation = Quaternion.identity;
    private Quaternion ballWobbleRotation = Quaternion.identity;
    private bool ballSpinInitialized;

    private void UpdateBall(ControllerState input)
    {
        if (ball == null) return;
        if (!ballSpinInitialized)
        {
            // 最初の 1 回は、シーンに置かれた向きを回転の起点として引き継ぐ。
            ballSpinRotation = ball.rotation;
            ballSpinInitialized = true;
        }
        // 回す＝回る: フェーズに関わらず常時、エンコーダーの回転量そのままを球へ足す。
        // 球はテクスチャ付きのモデルのため、回れば模様が動いて見える前提が成り立つ
        // (地の色を塗り替えない扱いは UpdateBallChargeVisual 側のコメントどおり)。
        // 回転軸は垂直軸 (ワールドの上方向)。手元のかいろくんもネジも
        // 垂直軸で回るため、ネジ側の Rotate(Vector3.up, ...) と同じ軸・同じ向きに揃える。
        if (Mathf.Abs(input.RotationDeltaDegrees) > GameTuning.InputDeadZone)
            ballSpinRotation = Quaternion.AngleAxis(input.RotationDeltaDegrees, Vector3.up) * ballSpinRotation;
        // 揺れの傾きは、運搬中で眠りが有効な間だけ運搬側が持たせる。それ以外は素へ戻す。
        if (phase != Phase.Carrying || !sleepEnabled)
            ballWobbleRotation = Quaternion.Slerp(ballWobbleRotation, Quaternion.identity,
                1f - Mathf.Exp(-GameTuning.BallShakeVisualResponse * Time.deltaTime));
        ball.rotation = ballWobbleRotation * ballSpinRotation;
    }

    // 回転している感の演出: かいろくんの周りの弧と、スピン中のネジの周りの弧。
    // 素材は Shader Graph (Kairo/SpinArc) で、Resources から読んで複製して使う
    // (濃さを別々に変えるため)。MainScene と TestScene のどちらでも同じ形になる。
    private SpinArcEffect ballArcs;
    private SpinArcEffect screwArcs;

    private void SetupSpinArcs()
    {
        Material source = Resources.Load<Material>("Materials/SpinArc");
        if (source == null)
        {
            Debug.LogWarning("回転の弧の素材が読み込めていません (Assets/Resources/Materials/SpinArc)。");
            return;
        }
        ballArcs = SpinArcEffect.Create(new Material(source),
            GameTuning.BallRadius + 0.09f, GameTuning.BallRadius + 0.27f, false);
        screwArcs = SpinArcEffect.Create(new Material(source), 0.7f, 0.87f, true);
    }

    private void UpdateSpinArcs(ControllerState input)
    {
        float deltaTime = Time.deltaTime;
        if (ballArcs != null && ball != null)
            ballArcs.UpdateEffect(ball.position, input.RotationDeltaDegrees,
                input.RotationSpeedDegreesPerSecond, deltaTime);
        if (screwArcs != null)
        {
            bool spinning = phase == Phase.Spinning && screws != null && screws[nodeIndex] != null;
            Vector3 center = spinning
                ? screws[nodeIndex].position + Vector3.up * 0.42f
                : Vector3.zero;
            screwArcs.UpdateEffect(center,
                spinning ? input.RotationDeltaDegrees : 0f,
                spinning ? input.RotationSpeedDegreesPerSecond : 0f, deltaTime);
        }
    }

    private void UpdateSound(ControllerState input)
    {
        if (audioSource == null) return;
        bool turning = input.RotationDirection != 0;
        audioSource.pitch = Mathf.Lerp(audioSource.pitch,
            GameTuning.SpinSoundBasePitch + Mathf.Clamp01(input.RotationSpeedDegreesPerSecond / GameTuning.SpinSoundPitchSpeed) * GameTuning.SpinSoundPitchRange, Time.deltaTime * GameTuning.SpinSoundPitchResponse);
        audioSource.volume = turning ? GameTuning.SpinSoundVolume : 0f;
        if (Time.time >= lastPitchUpdate && turning)
        {
            if (!audioSource.isPlaying) audioSource.PlayOneShot(spinTone);
            lastPitchUpdate = Time.time + GameTuning.SpinSoundUpdateInterval;
        }
    }

    private void UpdateBallChargeVisual()
    {
        if (ballMaterial == null) return;
        // 完了直後の閃光の間は、元気を使い切った後でも満ちた色で光らせる。
        bool fullyCharged = charge >= 1f || Time.time < flashUntil;
        Color color = fullyCharged ? GameTuning.BallFullChargeColor : GameTuning.BallChargeColor;
        float emission = GameTuning.BallBaseEmission + charge * GameTuning.BallChargeEmission;
        if (fullyCharged && Time.time < flashUntil) emission = GameTuning.BallFullChargeFlashEmission;
        // テクスチャのあるモデル (球の FBX) では地の色を塗り替えない。
        // 光り方は発光の強さと、満ちたときの発光色の切り替わりで出す。
        bool ballHasTexture = ballMaterial.mainTexture != null;
        if (!ballHasTexture)
        {
            ballMaterial.color = color;
            if (ballMaterial.HasProperty("_BaseColor")) ballMaterial.SetColor("_BaseColor", color);
        }
        if (ballMaterial.HasProperty("_EmissionColor"))
        {
            ballMaterial.EnableKeyword("_EMISSION");
            ballMaterial.SetColor("_EmissionColor", color * emission);
        }
    }

    private void UpdateSleepVisual()
    {
        if (sleepText == null) return;
        if (!sleepEnabled || phase != Phase.Carrying)
        {
            sleepText.enabled = false;
            sleepText.text = string.Empty;
            return;
        }
        // HUD 組み立て時に無効化されたままなので、出す時はオブジェクト自体を有効へ戻す。
        if (!sleepText.gameObject.activeSelf) sleepText.gameObject.SetActive(true);
        if (awake)
        {
            sleepText.enabled = true;
            SetSleepTextAlpha(1f);
            sleepText.text = "◎";
            return;
        }
        float depthRatio = Mathf.Clamp01(sleepDepth / GameTuning.SleepMaximum);
        int count = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(GameTuning.SleepZMinCount,
            GameTuning.SleepZMaxCount, depthRatio)), GameTuning.SleepZMinCount, GameTuning.SleepZMaxCount);
        // 点滅に見えないよう、表示は切らずに濃さだけをゆっくり往復させる。
        float interval = Mathf.Lerp(GameTuning.SleepZShallowInterval, GameTuning.SleepZDeepInterval, depthRatio);
        float breath = 0.5f - 0.5f * Mathf.Cos(Time.time / interval * Mathf.PI * 2f);
        sleepText.enabled = true;
        SetSleepTextAlpha(Mathf.Lerp(GameTuning.SleepZMinAlpha, 1f, breath));
        sleepText.fontSize = Mathf.Lerp(GameTuning.SleepZShallowFontSize, GameTuning.SleepZDeepFontSize, depthRatio);
        string sleepGlyph = count == 1 ? "Z" : count == 2 ? "Zzz" : "Zzzz";
        sleepText.text = sleepGlyph + (shakeIntensity > GameTuning.SleepQuietShakeThreshold ? "…" : "");
    }

    private void SetSleepTextAlpha(float alpha)
    {
        Color color = sleepText.color;
        color.a = alpha;
        sleepText.color = color;
    }

    private void SetSpinBarVisible(bool visible)
    {
        if (spinBarRoot != null) spinBarRoot.SetActive(visible);
        if (spinBar != null) spinBar.gameObject.SetActive(visible);
        if (spinBarLabel != null) spinBarLabel.SetActive(visible);
    }

    private void UpdateStatus()
    {
        if (chargeBar != null) chargeBar.fillAmount = charge;
        if (sleepBar != null)
        {
            bool showSleepBar = sleepEnabled && (phase == Phase.Approaching || phase == Phase.PickingUp || phase == Phase.Carrying || phase == Phase.Placing);
            sleepBar.gameObject.SetActive(showSleepBar);
            if (sleepBarBackground != null) sleepBarBackground.SetActive(showSleepBar);
            if (sleepBarLabel != null) sleepBarLabel.SetActive(showSleepBar);
            sleepBar.fillAmount = showSleepBar ? sleepDepth / GameTuning.SleepMaximum : 0f;
        }
        if (spinBar != null) spinBar.fillAmount = progress / GameTuning.NodeTotalDegrees(nodeIndex);
        SetSpinBarVisible(phase == Phase.Spinning);
        UpdateRoutePulse();
        if (status == null) return;
        // 今の段階で要る数字だけを出す。操作の予備はここへ置かない。
        if (phase == Phase.Approaching || phase == Phase.PickingUp)
            status.text = $"スピン地点 {nodeIndex + 1}/{GameTuning.SpinNodeCount}";
        else if (phase == Phase.Carrying)
        {
            string gentleLabel = shakeIntensity >= GameTuning.ChargeJoltThreshold ? "揺れている"
                : shakeIntensity <= GameTuning.CarryGentleShakeThreshold ? "そっと運べている"
                : "運んでいる";
            status.text = gentleLabel;
        }
        else if (phase == Phase.Placing)
            status.text = "置きに行っている";
        else if (phase == Phase.Spinning)
            status.text = $"ネジ {progress / GameTuning.NodeTotalDegrees(nodeIndex):P0}";
        else
            status.text = "CLEAR";
        RefreshHudPanels();
    }

    private void SetInstruction(string text)
    {
        if (instruction != null) { instruction.text = text; RefreshHudPanels(); }
    }

    private void SetRouteColor(int legIndex, Color color)
    {
        // 完了色で塗るレグは明滅の対象から外す。以後の復元で地の色へ戻らないようにする。
        if (legIndex == pulseLegIndex)
        {
            foreach (Transform part in circuitLegs[legIndex])
            {
                Renderer renderer = part.GetComponent<Renderer>();
                if (renderer != null) routeBaseColors.Remove(renderer);
            }
            pulseLegIndex = -1;
        }
        // URP Lit の色は _BaseColor 側にあるので、そちらを変える
        // (material.color は _Color しか触らず、見た目が変わらなかった)。
        foreach (Transform part in circuitLegs[legIndex])
        {
            Material material = part.GetComponent<Renderer>().material;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }
    }

    // 床の波の光: 今進んでいる区間 (開始→1、1クリア→2、2クリア→3、最後はゴール) を
    // 始点から終点へ波が進む形で光らせる。区間が変わった時だけ素材へ渡す。
    private void UpdateFloorWave()
    {
        if (floorWaveMaterials == null || floorWaveMaterials.Length == 0 || docks == null) return;
        int segment = goalOpen ? GameTuning.SpinNodeCount : nodeIndex;
        if (segment == waveSegmentIndex) return;
        waveSegmentIndex = segment;
        Vector3 from = segment == 0 ? waveStartPosition : docks[segment - 1].position;
        Vector3 to = goalOpen
            ? new Vector3(GameTuning.GoalX, 0f, GameTuning.GoalZ)
            : docks[segment].position;
        Vector2 delta = new Vector2(to.x - from.x, to.z - from.z);
        float length = Mathf.Max(delta.magnitude, 0.001f);
        Vector2 dir = delta / length;
        var waveFrom = new Vector4(from.x, from.z, dir.x, dir.y);
        var waveTo = new Vector4(to.x, to.z, length, 1f / length);
        foreach (Material material in floorWaveMaterials)
        {
            if (material == null) continue;
            material.SetVector("_WaveFrom", waveFrom);
            material.SetVector("_WaveTo", waveTo);
        }
    }

    // ドック下の接点 (Shader Graph 素材) の状態を切り替える。
    // 現在のノードでは _Active で柔らかく明滅し、完了で _Connected の光の輪に変わる。
    // 接点が置かれていないシーンでは何もしない。
    private void SetDockContactActive(int nodeIndex, bool active)
        => SetDockContactFloat(nodeIndex, "_Active", active ? 1f : 0f);

    private void SetDockContactConnected(int nodeIndex)
    {
        SetDockContactFloat(nodeIndex, "_Active", 0f);
        SetDockContactFloat(nodeIndex, "_Connected", 1f);
        SetDockContactFloat(nodeIndex, "_PulseStrength", GameTuning.DockPulseNormal);
    }

    // 置く直前の合図: ドックへ近づいたら接点の明滅を強くして、
    // 近づいたことで置かれることが分かるようにする。
    private void SetDockContactHint(bool near)
        => SetDockContactFloat(nodeIndex, "_PulseStrength",
            near ? GameTuning.DockPulseHint : GameTuning.DockPulseNormal);

    private void SetDockContactFloat(int nodeIndex, string propertyName, float value)
    {
        if (dockContactMaterials == null || nodeIndex < 0 || nodeIndex >= dockContactMaterials.Length) return;
        Material material = dockContactMaterials[nodeIndex];
        if (material != null && material.HasProperty(propertyName))
            material.SetFloat(propertyName, value);
    }

    // 回路がつながっていく: 次に進む先 (未完了で現在のレグ) の床を、
    // 次のネジへ向かう波の光で誘導する。
    // 完了したレグの色 (RouteCompletedColor) には触らない。対象が移ったら、
    // 前のレグは地の色へ戻してから新しいレグを明滅させる。
    // 現在地マーカーも、大きさの明滅で一緒に誘導する (位置は KairoGame 側が毎フレーム置く)。
    private void UpdateRoutePulse()
    {
        int targetLeg = -1;
        if (circuitLegs != null && !goalOpen && phase != Phase.Finished &&
            nodeIndex >= 0 && nodeIndex < circuitLegs.Length && !nodeCompleted[nodeIndex])
            targetLeg = nodeIndex;

        if (targetLeg != pulseLegIndex)
        {
            RestorePulseLeg();
            pulseLegIndex = targetLeg;
            if (pulseLegIndex >= 0)
            {
                foreach (Transform part in circuitLegs[pulseLegIndex])
                {
                    Renderer renderer = part.GetComponent<Renderer>();
                    if (renderer == null) continue;
                    Material material = renderer.material;
                    if (material.HasProperty("_BaseColor"))
                        routeBaseColors[renderer] = material.GetColor("_BaseColor");
                    else if (material.HasProperty("_Color"))
                        routeBaseColors[renderer] = material.GetColor("_Color");
                }
            }
        }

        if (pulseLegIndex >= 0)
        {
            // 床の波の光: 部品ごとにドックまでの距離で位相をずらし、
            // 光の山が次のネジへ向かって進む形にする。対象のレグは
            // 現在のノードなので、開始時は1台目、クリアのたびに次へ移る。
            Vector3 waveTarget = docks != null && pulseLegIndex < docks.Length && docks[pulseLegIndex] != null
                ? docks[pulseLegIndex].position
                : Vector3.zero;
            foreach (Transform part in circuitLegs[pulseLegIndex])
            {
                Renderer renderer = part.GetComponent<Renderer>();
                if (renderer == null || !routeBaseColors.TryGetValue(renderer, out Color baseColor)) continue;
                float distanceToDock = Vector3.Distance(part.position, waveTarget);
                float pulse = 0.5f + 0.5f * Mathf.Sin(
                    Time.time * GameTuning.RoutePulseSpeed +
                    distanceToDock * GameTuning.RouteWavePhasePerMeter);
                float blend = pulse * GameTuning.RoutePulseStrength;
                Material material = renderer.material;
                Color color = Color.Lerp(baseColor, GameTuning.RoutePulseColor, blend);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            }
        }

        if (currentMarker != null && currentMarker.gameObject.activeSelf)
        {
            if (!markerScaleCached)
            {
                markerBaseScale = currentMarker.localScale;
                markerScaleCached = true;
            }
            float markerPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * GameTuning.RoutePulseSpeed);
            currentMarker.localScale = markerBaseScale * (1f + markerPulse * GameTuning.MarkerPulseScale);
        }
    }

    // 明滅を外す: 控えておいた地の色へ戻す。
    private void RestorePulseLeg()
    {
        if (pulseLegIndex < 0 || circuitLegs == null || pulseLegIndex >= circuitLegs.Length) return;
        foreach (Transform part in circuitLegs[pulseLegIndex])
        {
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer == null || !routeBaseColors.TryGetValue(renderer, out Color baseColor)) continue;
            Material material = renderer.material;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", baseColor);
        }
        routeBaseColors.Clear();
    }

    private static AudioClip CreateTone(float frequency, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        AudioClip clip = AudioClip.Create("Generated tone", sampleCount, 1, sampleRate, false);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / sampleRate) *
                (1f - i / (float)sampleCount) * GameTuning.ToneAmplitude;
        }
        clip.SetData(samples, 0);
        return clip;
    }
}
