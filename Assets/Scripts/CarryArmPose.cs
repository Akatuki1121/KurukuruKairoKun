using UnityEngine;

// かいろくんを抱える腕の形を、アニメーターの後に重ねて付ける。
// 歩行クリップは腕を振る形で、IsCarrying でも腕のポーズは変わらないため、
// そのままではかいろくんが身体の横に浮いて見える (2026-12-16 本人指摘「持ててないような」)。
// 肘と手の目標位置へ骨を向けて、両腕が横から回って側面を持つ形にする
// (2026-12-16 本人「もうちょいこう…横から持てない？」。下から支える形からの寄せ)。
public static class CarryArmPose
{
    // 目標位置は原ゼミちゃんの足元原点からの相対 (右・上・前)。
    // かいろくんの中心は前0.58・高さ1.0、半径0.42 が基準。
    // 手は中心より少し下寄りの側面、肘は外側・下・後ろ寄りに置き、
    // 前腕が横から回り込む形にする。
    private static readonly Vector3 ElbowOffset = new Vector3(0.50f, 0.72f, 0.18f);
    private static readonly Vector3 HandOffset = new Vector3(0.44f, 0.90f, 0.60f);

    public static void Apply(Animator animator, Transform character, float weight)
    {
        if (animator == null || character == null || weight <= 0.001f) return;
        ApplyArm(animator, character, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand, -1f, weight);
        ApplyArm(animator, character, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand, 1f, weight);
    }

    private static void ApplyArm(Animator animator, Transform character,
        HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone,
        float side, float weight)
    {
        Transform upper = animator.GetBoneTransform(upperBone);
        Transform lower = animator.GetBoneTransform(lowerBone);
        Transform hand = animator.GetBoneTransform(handBone);
        if (upper == null || lower == null || hand == null) return;

        Vector3 elbowTarget = ToWorld(character, ElbowOffset, side);
        Vector3 handTarget = ToWorld(character, HandOffset, side);
        AimBone(upper, lower.position, elbowTarget, weight);
        AimBone(lower, hand.position, handTarget, weight);
    }

    private static Vector3 ToWorld(Transform character, Vector3 offset, float side)
    {
        return character.position
            + character.right * (offset.x * side)
            + Vector3.up * offset.y
            + character.forward * offset.z;
    }

    // 骨の先 (childPosition) が目標へ向くよう、骨を世界空間で回す。
    private static void AimBone(Transform bone, Vector3 childPosition, Vector3 target, float weight)
    {
        Vector3 currentDirection = childPosition - bone.position;
        Vector3 targetDirection = target - bone.position;
        if (currentDirection.sqrMagnitude < 0.0001f || targetDirection.sqrMagnitude < 0.0001f) return;
        Quaternion rotation = Quaternion.FromToRotation(currentDirection, targetDirection);
        Quaternion aimed = rotation * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, aimed, weight);
    }
}
