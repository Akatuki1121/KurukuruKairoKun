using UnityEngine;

public sealed partial class KairoGame
{

    // 元気 (貯金): 抱えている間、少しずつ溜まる。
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
        // 眠りが尽きて目覚めても、止められることはなく、元気がこぼれることもない。
        if (sleepDepth <= GameTuning.SleepWakeThreshold)
        {
            awake = true;
            wokeDuringCarry = true;
            PlayWakeSound();
        }
    }

    // 眠ったままドックへ着けた時のボーナス。目覚めた運搬では入らず、罰も無い。
    // 増える量は1回の運搬の上限と元気の上限の両方で頭打ちにする。
    private float ApplyQuietCarryBonus()
    {
        if (!sleepEnabled || awake || wokeDuringCarry) return 0f;
        float bonus = Mathf.Min(GameTuning.QuietCarryBonusChargeMax, 1f - charge);
        if (bonus <= 0f) return 0f;
        charge = Mathf.Clamp01(charge + bonus);
        flashUntil = Time.time + GameTuning.BallFlashDuration;
        PlaySe(pickupClip, GameTuning.PickupVolume, "静かな運搬ボーナス");
        Debug.Log($"静かな運搬ボーナス: 元気 +{bonus:0.00} (元気 {charge:0.00})");
        return bonus;
    }
}
