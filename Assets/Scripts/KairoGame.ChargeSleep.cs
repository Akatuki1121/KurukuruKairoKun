using UnityEngine;

public sealed partial class KairoGame
{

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
        {
            awake = true;
            PlayWakeSound();
        }
    }
}
