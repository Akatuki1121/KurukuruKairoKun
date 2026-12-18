using UnityEngine;

public sealed partial class KairoGame
{
    // 進行方向へ向き直る速さ (度/秒)。抱えて歩く動きなので急には回さない。
    private const float CarryTurnDegreesPerSecond = 270f;


    // 置かれたかいろくんへ近づく段階へ入る。開始時と、各ネジの完了後 (ゴールへ運ぶ前も含む) に通る。
    // 球は置かれた位置に留まり、帯電と眠りは持ち上げて運び始めるまで進めない。
    private void BeginApproach()
    {
        phase = Phase.Approaching;
        carryVelocity = Vector3.zero;
        carrySpeedRatio = 0f;
        if (hara != null) carryYaw = hara.rotation.eulerAngles.y;
        pickupTimer = 0f;
        SetInstruction("かいろくんの近くへ行こう");
    }

    // 近づく段階: 傾きで歩いて、球の近くへ来たら持ち上げへ移る。球は置かれたまま動かない。
    private void UpdateApproaching(ControllerState input, float deltaTime)
    {
        MoveHara(input, deltaTime, carrying: false);
        float distance = Vector2.Distance(
            new Vector2(hara.position.x, hara.position.z),
            new Vector2(ball.position.x, ball.position.z));
        if (distance <= GameTuning.PickupDistance) BeginPickup();
    }

    private void BeginPickup()
    {
        wokeDuringCarry = false;
        phase = Phase.PickingUp;
        pickupTimer = 0f;
        pickupStartPosition = ball.position;
        pickupStartHaraPosition = hara.position;
        pickupStartHaraRotation = hara.rotation;
        carryVelocity = Vector3.zero;
        carrySpeedRatio = 0f;
        SetInstruction("持ち上げている…");
    }

    // 持ち上げる遷移: 球を置かれた位置から抱える位置まで、短い時間でなめらかに上げる。
    // この間、原ゼミちゃんは止まって待つ。帯電と眠りはまだ進めない。
    private void UpdatePickingUp(ControllerState input, float deltaTime)
    {
        UpdateSliderBlock();
        pickupTimer += deltaTime;
        float ratio = Mathf.Clamp01(pickupTimer / GameTuning.PickupDurationSeconds);
        float eased = ratio * ratio * (3f - 2f * ratio);
        ball.position = Vector3.Lerp(pickupStartPosition, CarryTargetPosition(), eased);
        ApplyLiftBend(pickupStartHaraPosition, pickupStartHaraRotation, ratio);
        if (ratio < 1f) return;
        hara.position = pickupStartHaraPosition;
        hara.rotation = pickupStartHaraRotation;

        phase = Phase.Carrying;
        PlayPickupSound();
        if (goalOpen) SetInstruction("ゴールの LED まで運ぼう");
        else SetCarryingInstruction();
    }

    // 持ち上げと置くの屈み。専用クリップが無いので、球の上下に合わせて
    // 体を前へ倒して少し沈める。始まりと終わりでは元の姿勢へ戻る。
    private void ApplyLiftBend(Vector3 basePosition, Quaternion baseRotation, float ratio)
    {
        float bend = Mathf.Sin(ratio * Mathf.PI);
        hara.position = basePosition + Vector3.down * (GameTuning.LiftBendDip * bend);
        hara.rotation = baseRotation * Quaternion.Euler(GameTuning.LiftBendDegrees * bend, 0f, 0f);
    }

    // 置く段階へ入る。置くボタンは無いので、ドックへ近づいたら原ゼミちゃんが
    // 自分でドックの前まで寄って、かいろくんをドックの上へ置きに行く。
    private void BeginPlacing()
    {
        phase = Phase.Placing;
        placeTimer = 0f;
        placeStartBallPosition = ball.position;
        placeStartHaraPosition = hara.position;
        placeStartHaraRotation = hara.rotation;
        carryVelocity = Vector3.zero;
        carrySpeedRatio = 0f;
        float bonus = ApplyQuietCarryBonus();
        SetInstruction(bonus > 0f ? "そっと運べた！帯電ボーナス" : "ドックへ置きに行こう");
    }

    // 置く遷移: ドックの前まで寄りながら屈んで、球をドックの上へ下ろす。
    // この間、帯電と眠りは進めない。置き終わったら回す段階へ入る。
    private void UpdatePlacing(ControllerState input, float deltaTime)
    {
        UpdateSliderBlock();
        placeTimer += deltaTime;
        float ratio = Mathf.Clamp01(placeTimer / GameTuning.PlaceDurationSeconds);
        float eased = ratio * ratio * (3f - 2f * ratio);
        Vector2 target = ArrivalTarget();
        Vector3 haraTarget = new Vector3(target.x, placeStartHaraPosition.y, target.y);
        Vector3 haraBase = Vector3.Lerp(placeStartHaraPosition, haraTarget, eased);
        ApplyLiftBend(haraBase, placeStartHaraRotation, ratio);
        Vector3 dockTarget = docks[nodeIndex].position + Vector3.up * GameTuning.BallDockHeight;
        ball.position = Vector3.Lerp(placeStartBallPosition, dockTarget, eased);
        if (ratio < 1f) return;

        hara.position = haraTarget;
        hara.rotation = placeStartHaraRotation;
        ball.position = dockTarget;
        PlayPlaceSound();
        BeginSpinning();
    }

    // 抱える位置: 体の正面 (原ゼミちゃんの向き) の胸の高さ。眠っている間は小さく上下する。
    private Vector3 CarryTargetPosition()
    {
        float sleepRatio = sleepEnabled && !awake ? sleepDepth / GameTuning.SleepMaximum : 0f;
        return hara.position + hara.forward * GameTuning.BallCarryForward +
            Vector3.up * (GameTuning.BallCarryHeight + Mathf.Sin(Time.time * GameTuning.BallSleepBobFrequency) *
                GameTuning.BallSleepBobAmplitude * sleepRatio);
    }

    private void UpdateSliderBlock()
    {
        if (sliderBlock == null) return;
        Vector3 sp = sliderBlock.position;
        float slide = Mathf.Sin(Time.time * GameTuning.SliderSpeed) * GameTuning.SliderRange;
        sp.x = GameTuning.SliderCenterX + GameTuning.SliderDirX * slide;
        sp.z = GameTuning.SliderCenterZ + GameTuning.SliderDirZ * slide;
        sliderBlock.position = sp;
    }

    private void UpdateCarrying(ControllerState input, float deltaTime)
    {
        Vector3 position = MoveHara(input, deltaTime, carrying: true);

        // 抱える位置は、体の正面 (原ゼミちゃんの向き) の胸の高さ。横に固定すると、
        // ボールが大きい時に体の脇に浮いて見えるため、向きに追従させる。
        ball.position = Vector3.Lerp(ball.position, CarryTargetPosition(),
            1f - Mathf.Exp(-GameTuning.BallCarryFollowRate * deltaTime));
        if (sleepEnabled)
        {
            // 揺れは傾きとしてだけ持たせる。ball.rotation へ直接書くと、
            // エンコーダーで溜まった球の回転 (UpdateBall 側の所有) が消えてしまうため、
            // 傾きの受け口 (ballWobbleRotation) へ寄せ、重ね合わせは UpdateBall に任せる。
            float wobble = shakeIntensity * GameTuning.BallShakeVisualDegrees;
            ballWobbleRotation = Quaternion.Slerp(ballWobbleRotation,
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
        float dockDistance = Vector2.Distance(flat, target);
        if (!nodeCompleted[nodeIndex])
            SetDockContactHint(dockDistance <= GameTuning.PlaceHintDistance);
        if (!nodeCompleted[nodeIndex] && dockDistance <= GameTuning.PlaceTriggerDistance)
            BeginPlacing();
    }

    // 傾きで歩く動きそのもの。運搬中と、置かれた球へ近づく段階で共有する。
    // carrying が偽の間は、ドック前での減速も、帯電・眠りの更新もしない (球の追従も呼び手側)。
    private Vector3 MoveHara(ControllerState input, float deltaTime, bool carrying)
    {
        UpdateSliderBlock();

        Vector2 tilt = input.Tilt;
        float tiltMagnitude = tilt.magnitude;
        Vector2 moveDirection = tiltMagnitude > GameTuning.TiltDeadZone ? tilt.normalized : Vector2.zero;
        float tiltRatio = tiltMagnitude <= GameTuning.TiltDeadZone
            ? 0f
            : Mathf.Clamp01((tiltMagnitude - GameTuning.TiltDeadZone) /
                (GameTuning.CarryMaximumTilt - GameTuning.TiltDeadZone));
        float moveScale = Mathf.Pow(tiltRatio, GameTuning.CarryResponseExponent);

        // ドックの到着点が近い時は、目標速度を落として止まりやすくする。
        if (carrying && !goalOpen && !nodeCompleted[nodeIndex])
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
        if (input.Shaken && jumpOffset <= 0f)
        {
            jumpVelocity = GameTuning.JumpVelocity;
            PlayJumpSound();
        }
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
        // 身体の向きは進行方向へ向ける。以前は傾き (リーン) だけを回転へ入れて
        // いたため、どの向きへ歩いても身体は正面 (+Z) のままだった
        // (2026-12-15 実機確認)。止まっている間は最後の向きを保つ。
        if (carryVelocity.sqrMagnitude > 0.01f)
        {
            float targetYaw = Mathf.Atan2(carryVelocity.x, carryVelocity.z) * Mathf.Rad2Deg;
            carryYaw = Mathf.MoveTowardsAngle(carryYaw, targetYaw,
                CarryTurnDegreesPerSecond * deltaTime);
        }
        // リーンは進行方向への前傾として、向きの上に重ねる。
        Quaternion leanLocal = Quaternion.Euler(
            carrySpeedRatio * GameTuning.CarryLeanDegrees, 0f, 0f);
        Quaternion rotationTarget = Quaternion.Euler(0f, carryYaw, 0f) * leanLocal;
        hara.rotation = Quaternion.Slerp(hara.rotation, rotationTarget,
            1f - Mathf.Exp(-GameTuning.CarryLeanResponse * deltaTime));

        shakeIntensity = CalculateShakeIntensity(carryVelocity.magnitude, position, input);
        return position;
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
}
