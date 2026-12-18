using UnityEngine;

public sealed partial class KairoGame
{
    // 指示式スピン (1 台目) の状態: 今の指示と、切り替わりまでの残り時間、
    // 直近の入力が指示に合っていたかどうか (案内文に出す)。
    private int guidanceIndex;
    private float guidanceTimer;
    private bool guidanceMatching;

    private void BeginSpinning()
    {
        phase = Phase.Spinning;
        carryVelocity = Vector3.zero;
        carrySpeedRatio = 0f;
        float completion = GameTuning.NodeTotalDegrees(nodeIndex);
        // 貯金の持ち越し: 抱えている間に溜まった元気の分だけ、最初の要素の積算が進んだ状態で始める。
        spinStepIndex = 0;
        spinStepDegrees = completion * charge * GameTuning.ChargeCarryConversion;
        spinStopTimer = 0f;
        guidanceIndex = 0;
        guidanceTimer = 0f;
        guidanceMatching = false;
        doorOpenSoundPlayed = false;
        // 先行分だけで最初の要素が完了の範囲に達する場合は、その要素は完了した状態で始める。
        // 指示式 (1 台目) は要素の区切りが無いため、この寄せは金庫式だけに当てる。
        if (nodeIndex != 0) CompleteCarriedSteps();
        RefreshSpinProgress();
        ApplySpinProgressVisuals();
        if (spinStepIndex >= GameTuning.NodeCombinations[nodeIndex].Length)
        {
            // 先行分だけで組み合わせをすべて満たした場合は、そのままネジ完了へ。
            CompleteNode();
            return;
        }
        UpdateSpinInstruction();
    }

    // 元気の持ち越しで要素が完了の範囲に達していたら、その要素を完了した状態にする。
    // 余りは次の要素へは持ち越さない (先行分は、その要素の積算に充てる分まで)。
    private void CompleteCarriedSteps()
    {
        SpinStep[] combination = GameTuning.NodeCombinations[nodeIndex];
        while (spinStepIndex < combination.Length &&
               spinStepDegrees >= combination[spinStepIndex].Degrees - GameTuning.SpinStepToleranceDegrees)
        {
            spinStepIndex++;
            spinStepDegrees = 0f;
        }
    }

    // ネジ全体の進捗と元気を、組み合わせの進み具合から出し直す。
    // 元気は進捗率と一致する (完了時に最大)。
    private void RefreshSpinProgress()
    {
        float completion = GameTuning.NodeTotalDegrees(nodeIndex);
        progress = Mathf.Clamp(CompletedCombinationDegrees() + spinStepDegrees, 0f, completion);
        charge = Mathf.Clamp01(progress / completion);
    }

    // 完了した要素の合計量。
    private float CompletedCombinationDegrees()
    {
        float total = 0f;
        SpinStep[] combination = GameTuning.NodeCombinations[nodeIndex];
        for (int i = 0; i < spinStepIndex && i < combination.Length; i++)
            total += combination[i].Degrees;
        return total;
    }

    private void ApplySpinProgressVisuals()
    {
        float completion = GameTuning.NodeTotalDegrees(nodeIndex);
        float ratio = Mathf.Clamp01(progress / completion);
        Transform screw = screws[nodeIndex];
        Vector3 screwBase = screwBasePositions[nodeIndex];
        screw.position = new Vector3(screwBase.x,
            screwBase.y + ratio * GameTuning.NodeMaxScrewRise[nodeIndex], screwBase.z);
        Transform door = doors[nodeIndex];
        Vector3 doorBase = doorBasePositions[nodeIndex];
        door.position = new Vector3(doorBase.x, doorBase.y + ratio * GameTuning.DoorOpenHeight, doorBase.z);
        // 扉が上がり始めた合図はネジごとに1回だけ。完了音 (C) とは重ねない。
        if (phase == Phase.Spinning && ratio >= 0.03f && !doorOpenSoundPlayed)
        {
            doorOpenSoundPlayed = true;
            PlayDoorOpenSound();
        }
    }

    private void UpdateSpinning(ControllerState input, float deltaTime)
    {
        // かいろくんは置き場所 (ドック) の上で回る。
        Vector3 dockTarget = docks[nodeIndex].position + Vector3.up * GameTuning.BallDockHeight;
        ball.position = Vector3.Lerp(ball.position, dockTarget, 1f - Mathf.Exp(-GameTuning.BallDockFollowRate * deltaTime));

        // 回す＝回る: ネジの見た目は、進捗の成否に関わらず、入力の回転量そのままで回す。
        // 手で回した分だけネジも回ることが、この遊びの芯として常に見える形にする。
        // 逆ネジ式の反転はしない (2026-12-09 に本人が逆ネジを外すと決めた)。
        if (Mathf.Abs(input.RotationDeltaDegrees) > GameTuning.InputDeadZone)
            screws[nodeIndex].Rotate(Vector3.up, input.RotationDeltaDegrees, Space.World);

        // 1 台目は指示式、それ以外は金庫式。ネジごとに遊び方を変える。
        if (nodeIndex == 0)
        {
            UpdateGuidanceSpinning(input, deltaTime);
            return;
        }

        SpinStep step = GameTuning.NodeCombinations[nodeIndex][spinStepIndex];

        // 今の要素の向きに回した量だけを積算する。逆向きは積算しない。
        // 積算は目標量＋許容幅で止める。行き過ぎても、溜めた進みが失われることはない。
        // ネジの見た目の回転は UpdateSpinning の頭で入力そのままに済ませてあるため、
        // ここでは上がり方とドアだけを進み具合へ合わせる。
        if (input.RotationDirection == step.Direction)
        {
            spinStepDegrees = Mathf.Min(spinStepDegrees + Mathf.Abs(input.RotationDeltaDegrees),
                step.Degrees + GameTuning.SpinStepToleranceDegrees);
            RefreshSpinProgress();
            ApplySpinProgressVisuals();
        }

        // 目標量から許容幅以内まで回した状態で止まったら、その要素は完了。
        if (spinStepDegrees >= step.Degrees - GameTuning.SpinStepToleranceDegrees)
        {
            if (input.RotationSpeedDegreesPerSecond < GameTuning.SpinStopSpeedThreshold)
                spinStopTimer += deltaTime;
            else
                spinStopTimer = 0f;
            if (spinStopTimer >= GameTuning.SpinStopHoldSeconds)
            {
                CompleteSpinStep();
                if (phase != Phase.Spinning) return;
            }
        }
        else
        {
            spinStopTimer = 0f;
        }

        UpdateSpinInstruction(input);
    }

    // 指示式スピン (1 台目): 指示は一定時間ごとに切り替わり、合っている間だけ進捗が進む。
    // 合っていない回転でも、ネジの見た目は入力そのままに回る (UpdateSpinning の頭)。
    // 溜めた進みは、指示が切り替わっても失われない。
    private void UpdateGuidanceSpinning(ControllerState input, float deltaTime)
    {
        guidanceTimer += deltaTime;
        if (guidanceTimer >= GameTuning.GuidanceSwitchSeconds)
        {
            guidanceTimer = 0f;
            guidanceIndex = (guidanceIndex + 1) % GameTuning.GuidancePattern.Length;
        }

        bool wasMatching = guidanceMatching;
        guidanceMatching = GuidanceMatches(input);
        if (guidanceMatching && !wasMatching) PlayGuidanceMatchSound();
        if (guidanceMatching)
        {
            float total = GameTuning.NodeTotalDegrees(nodeIndex);
            spinStepDegrees = Mathf.Min(spinStepDegrees + Mathf.Abs(input.RotationDeltaDegrees), total);
            RefreshSpinProgress();
            ApplySpinProgressVisuals();
            if (spinStepDegrees >= total)
            {
                CompleteNode();
                return;
            }
        }

        UpdateSpinInstruction(input);
    }

    // 今の指示に、直近の入力が合っているか。
    // 速く・遅くは基本の向き (+1 時計回り) と速さの両方、反時計回りは向きだけで見る。
    private bool GuidanceMatches(ControllerState input)
    {
        if (input.RotationDirection == 0) return false;
        switch (CurrentGuidance)
        {
            case GuidanceKind.Fast:
                return input.RotationDirection > 0 &&
                    input.RotationSpeedDegreesPerSecond >= GameTuning.GuidanceFastMinSpeed;
            case GuidanceKind.Slow:
                return input.RotationDirection > 0 &&
                    input.RotationSpeedDegreesPerSecond <= GameTuning.GuidanceSlowMaxSpeed;
            case GuidanceKind.Reverse:
                return input.RotationDirection < 0;
            default:
                return false;
        }
    }

    private GuidanceKind CurrentGuidance =>
        GameTuning.GuidancePattern[guidanceIndex % GameTuning.GuidancePattern.Length];

    private static string GuidanceLabel(GuidanceKind guidance)
    {
        switch (guidance)
        {
            case GuidanceKind.Fast: return "手元のかいろくんを時計回りにもっと速く回そう";
            case GuidanceKind.Slow: return "手元のかいろくんを時計回りにもっとゆっくり回そう";
            case GuidanceKind.Reverse: return "手元のかいろくんを反時計回りに回そう";
            default: return "回そう";
        }
    }

    // 今の要素が完了した。次の要素へ進み、最後の要素ならネジの完了へつなぐ。
    private void CompleteSpinStep()
    {
        NotifyController("P");
        spinStepIndex++;
        spinStepDegrees = 0f;
        spinStopTimer = 0f;
        RefreshSpinProgress();
        if (spinStepIndex >= GameTuning.NodeCombinations[nodeIndex].Length)
            CompleteNode();
    }

    // 次に回す向きと残り回数、組み合わせ全体のうち何番目の要素かを、常に見える形にする。
    // 逆の向きに回した時の注意も、ここで出す。
    private void UpdateSpinInstruction(ControllerState input = default)
    {
        if (nodeIndex == 0)
        {
            // 指示式: 今の指示と、合っているかどうかと、残りの回転数を見せる。
            float remainingGuidance = Mathf.Max(0f,
                GameTuning.NodeTotalDegrees(nodeIndex) - spinStepDegrees) / GameTuning.DegreesPerRotation;
            SetInstruction($"{GuidanceLabel(CurrentGuidance)}。あと {remainingGuidance:0.0} 回転");
            return;
        }

        SpinStep step = GameTuning.NodeCombinations[nodeIndex][spinStepIndex];
        float remainingRotations = Mathf.Max(0f, step.Degrees - spinStepDegrees) / GameTuning.DegreesPerRotation;
        string prefix;
        if (input.RotationDirection != 0 && input.RotationDirection != step.Direction)
            prefix = $"逆の向きだよ。手元のかいろくんを{DirectionLabel(step.Direction)}に回そう";
        else if (spinStepDegrees >= step.Degrees - GameTuning.SpinStepToleranceDegrees)
            prefix = "ちょっと回すのを止めてね";
        else
            prefix = $"手元のかいろくんを{DirectionLabel(step.Direction)}に回そう";
        SetInstruction(prefix == "ちょっと回すのを止めてね" || prefix.StartsWith("逆の向きだよ")
            ? prefix
            : $"{prefix}。あと {remainingRotations:0.0} 回転");
    }

    private static string DirectionLabel(int direction) => direction > 0 ? "時計回り" : "反時計回り";
}
