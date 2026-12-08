using UnityEngine;

public sealed partial class KairoGame
{

    private void UpdateCarrying(ControllerState input, float deltaTime)
    {
        if (sliderBlock != null)
        {
            Vector3 sp = sliderBlock.position;
            float slide = Mathf.Sin(Time.time * GameTuning.SliderSpeed) * GameTuning.SliderRange;
            sp.x = GameTuning.SliderCenterX + GameTuning.SliderDirX * slide;
            sp.z = GameTuning.SliderCenterZ + GameTuning.SliderDirZ * slide;
            sliderBlock.position = sp;
        }

        Vector2 tilt = input.Tilt;
        float tiltMagnitude = tilt.magnitude;
        Vector2 moveDirection = tiltMagnitude > GameTuning.TiltDeadZone ? tilt.normalized : Vector2.zero;
        float tiltRatio = tiltMagnitude <= GameTuning.TiltDeadZone
            ? 0f
            : Mathf.Clamp01((tiltMagnitude - GameTuning.TiltDeadZone) /
                (GameTuning.CarryMaximumTilt - GameTuning.TiltDeadZone));
        float moveScale = Mathf.Pow(tiltRatio, GameTuning.CarryResponseExponent);

        // ドックの到着点が近い時は、目標速度を落として止まりやすくする。
        if (!goalOpen && !nodeCompleted[nodeIndex])
        {
            float arrivalDistance = Vector2.Distance(
                new Vector2(hara.position.x, hara.position.z), ArrivalTarget());
            if (arrivalDistance < GameTuning.CarryDockApproachRadius)
            {
                moveScale *= Mathf.Lerp(GameTuning.CarryDockApproachMinScale, 1f,
                    arrivalDistance / GameTuning.CarryDockApproachRadius);
            }
        }

        // 速度を持たせて、発進と停止がなめらかにつながるようにする。
        Vector3 targetVelocity = new Vector3(moveDirection.x, 0f, moveDirection.y) *
            (GameTuning.CarryMaximumSpeed * moveScale);
        float velocityRate = targetVelocity.sqrMagnitude > carryVelocity.sqrMagnitude
            ? GameTuning.CarryAcceleration
            : GameTuning.CarryDeceleration;
        carryVelocity = Vector3.MoveTowards(carryVelocity, targetVelocity, velocityRate * deltaTime);
        carrySpeedRatio = carryVelocity.magnitude / GameTuning.CarryMaximumSpeed;

        Vector3 position = hara.position;
        Vector3 beforeMove = position;
        position += carryVelocity * deltaTime;
        if (!InsideWalkArea(position))
        {
            Vector3 tryX = beforeMove;
            tryX.x = position.x;
            if (InsideWalkArea(tryX))
            {
                position = tryX;
                carryVelocity.z = 0f;
            }
            else
            {
                Vector3 tryZ = beforeMove;
                tryZ.z = position.z;
                if (InsideWalkArea(tryZ))
                {
                    position = tryZ;
                    carryVelocity.x = 0f;
                }
                else
                {
                    position = beforeMove;
                    carryVelocity = Vector3.zero;
                }
            }
        }
        ResolveObstacles(ref position);

        // 振りで跳ぶ (2026-11-12 の決定: 移動は傾け、ジャンプは振る、ボタンは使わない)。
        // 地面にいる時だけ跳び始め、跳んでいる間は重力で落ちて地面へ戻る。
        if (input.Shaken && jumpOffset <= 0f) jumpVelocity = GameTuning.JumpVelocity;
        if (jumpOffset > 0f || jumpVelocity > 0f)
        {
            jumpVelocity -= GameTuning.Gravity * deltaTime;
            jumpOffset = Mathf.Max(0f, jumpOffset + jumpVelocity * deltaTime);
            if (jumpOffset <= 0f) jumpVelocity = 0f;
        }

        float groundY = GroundHeightAt(position.x, position.z);
        position.y = Mathf.Lerp(position.y, groundY,
            1f - Mathf.Exp(-GameTuning.CarryGroundFollowRate * deltaTime)) + jumpOffset;
        hara.position = position;
        Quaternion leanTarget = Quaternion.Euler(
            carryVelocity.z / GameTuning.CarryMaximumSpeed * GameTuning.CarryLeanDegrees,
            0f, -carryVelocity.x / GameTuning.CarryMaximumSpeed * GameTuning.CarryLeanDegrees);
        hara.rotation = Quaternion.Slerp(hara.rotation, leanTarget,
            1f - Mathf.Exp(-GameTuning.CarryLeanResponse * deltaTime));

        shakeIntensity = CalculateShakeIntensity(carryVelocity.magnitude, position, input);
        float sleepRatio = sleepEnabled && !awake ? sleepDepth / GameTuning.SleepMaximum : 0f;
        Vector3 carryTarget = hara.position + Vector3.right * GameTuning.BallCarryOffsetX +
            Vector3.up * (GameTuning.BallCarryOffsetY + Mathf.Sin(Time.time * GameTuning.BallSleepBobFrequency) *
                GameTuning.BallSleepBobAmplitude * sleepRatio);
        ball.position = Vector3.Lerp(ball.position, carryTarget,
            1f - Mathf.Exp(-GameTuning.BallCarryFollowRate * deltaTime));
        if (sleepEnabled)
        {
            float wobble = shakeIntensity * GameTuning.BallShakeVisualDegrees;
            ball.rotation = Quaternion.Slerp(ball.rotation,
                Quaternion.Euler(wobble, 0f, wobble), 1f - Mathf.Exp(-GameTuning.BallShakeVisualResponse * deltaTime));
        }

        UpdateCharge(input, deltaTime);
        UpdateSleep(input, deltaTime, shakeIntensity);

        // 加速帯は撤去済み (調整値は削除、シーンの金の帯は残置)。粒の調整値は帯電には使わない。

        if (goalOpen)
        {
            Vector2 goalDelta = new Vector2(GameTuning.GoalX - position.x, GameTuning.GoalZ - position.z);
            if (goalDelta.magnitude <= GameTuning.GoalArrivalDistance) FinishGame();
            return;
        }

        Vector2 target = ArrivalTarget();
        Vector2 flat = new Vector2(hara.position.x, hara.position.z);
        if (!nodeCompleted[nodeIndex] && Vector2.Distance(flat, target) <= GameTuning.NodeArrivalDistance)
            BeginSpinning();
    }

    // ドックの前で止まる位置 (ドックの脇の、到着判定の中心)。
    private Vector2 ArrivalTarget()
    {
        return new Vector2(docks[nodeIndex].position.x + GameTuning.DockArrivalOffsetX * GameTuning.ArrivalSide[nodeIndex],
            docks[nodeIndex].position.z);
    }

    private float CalculateShakeIntensity(float speed, Vector3 position, ControllerState input)
    {
        float speedContribution = Mathf.Clamp01(speed / GameTuning.ShakeSpeedNormalization) *
            GameTuning.ShakeSpeedCoefficient;
        float roughnessMultiplier = GameTuning.ShakeNormalMultiplier;
        for (int i = 0; i < GameTuning.RoughnessAreas.Length; i++)
        {
            Vector4 area = GameTuning.RoughnessAreas[i];
            if (Mathf.Abs(position.x - area.x) <= area.z && Mathf.Abs(position.z - area.y) <= area.w)
            {
                roughnessMultiplier = GameTuning.ShakeRoughnessMultiplier;
                break;
            }
        }
        float inputContribution = Mathf.Clamp01(input.ShakeIntensity) * GameTuning.ShakeInputCoefficient;
        float impactContribution = 0f;
        if (sliderBlock != null)
        {
            Vector3 sliderPosition = sliderBlock.position;
            if (Mathf.Abs(position.x - sliderPosition.x) <= GameTuning.SliderImpactHalfX &&
                Mathf.Abs(position.z - sliderPosition.z) <= GameTuning.SliderImpactHalfZ)
                impactContribution = GameTuning.ShakeSliderImpact;
        }
        return Mathf.Clamp01(speedContribution * roughnessMultiplier + inputContribution + impactContribution);
    }

    // 帯電 (貯金): 抱えている間、少しずつ溜まる。
    // 揺れの打点が一定の間隔 (拍) に合うと速く溜まり、ガタついている間は溜まりが遅くなる。
    // 拍に合わなくても、溜まった分が減ることはない。
    private void UpdateCharge(ControllerState input, float deltaTime)
    {
        float rateScale = shakeIntensity > GameTuning.ChargeJoltThreshold
            ? GameTuning.ChargeJoltRateScale
            : 1f;
        charge = Mathf.Clamp01(charge + GameTuning.ChargeRate * rateScale * deltaTime);

        // 揺れの打点: 入力の揺れの強さがしきい値を上向きに越えた所を 1 打とする。
        bool swayHigh = input.ShakeIntensity >= GameTuning.ChargeSwayThreshold;
        if (swayHigh && !chargeSwayHigh)
        {
            if (chargeLastSwayTime >= 0f)
            {
                float interval = Time.time - chargeLastSwayTime;
                if (Mathf.Abs(interval - GameTuning.BeatIntervalSeconds) <= GameTuning.BeatWindowSeconds)
                    charge = Mathf.Clamp01(charge + GameTuning.BeatChargeRate);
            }
            chargeLastSwayTime = Time.time;
        }
        chargeSwayHigh = swayHigh;
    }

    private void UpdateSleep(ControllerState input, float deltaTime, float currentShake)
    {
        if (!sleepEnabled) return;
        bool quiet = input.Tilt.magnitude < GameTuning.SleepQuietTiltThreshold &&
            currentShake < GameTuning.SleepQuietShakeThreshold;
        if (awake)
        {
            if (quiet)
            {
                sleepDepth = Mathf.Min(GameTuning.SleepMaximum,
                    sleepDepth + GameTuning.SleepRecoveryRate * deltaTime);
                if (sleepDepth >= GameTuning.SleepReentryDepth) awake = false;
            }
            return;
        }

        if (quiet)
            sleepDepth = Mathf.Min(GameTuning.SleepMaximum,
                sleepDepth + GameTuning.SleepRecoveryRate * deltaTime);
        else
            sleepDepth = Mathf.Max(0f, sleepDepth - currentShake * GameTuning.SleepLossRate * deltaTime);
        if (GameTuning.SleepTimeDecayRate > 0f)
            sleepDepth = Mathf.Max(0f, sleepDepth - GameTuning.SleepTimeDecayRate * deltaTime);
        // 眠りが尽きて目覚めても、止められることはなく、帯電がこぼれることもない。
        if (sleepDepth <= GameTuning.SleepWakeThreshold)
            awake = true;
    }
}
