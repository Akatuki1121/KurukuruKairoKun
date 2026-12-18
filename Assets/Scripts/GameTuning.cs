using UnityEngine;

// 金庫式スピンの組み合わせの 1 要素: プレイヤーが入力する向きと、その向きに回す目標量。
public readonly struct SpinStep
{
    public readonly int Direction;
    public readonly float Degrees;
    public SpinStep(int direction, float degrees)
    {
        Direction = direction;
        Degrees = degrees;
    }
}

// 指示式スピン (1 台目) の指示の種類。回している間に切り替わり、合っている間だけ進む。
public enum GuidanceKind { Fast, Slow, Reverse }

public static class GameTuning
{
    public const int SpinNodeCount = 3;
    public const float CharacterMoveSpeed = 3.2f;
    public const float CharacterGroundHeight = 0.2f;
    public const float JumpVelocity = 4.2f;
    public const float Gravity = 12f;
    public const float NodeArrivalDistance = 0.12f;
    public const float TiltDeadZone = 0.12f;
    public const float InputDeadZone = 0.001f;

    // 傾け歩行
    public const float CarryMaximumSpeed = 2.0f;
    public const float CarryMaximumTilt = 1.0f;
    public const float CarryLeanDegrees = 10f;
    public const float CarryLeanResponse = 10f;
    // 傾きへの応答の曲線: デッドゾーンを超えた分をこの指数で曲げる。
    // 小さい傾きでは細かく、大きく傾けた時にしっかり進む (1 で直線)。
    public const float CarryResponseExponent = 1.4f;
    // 速度の付き方: 目標速度へ近づく加速度と、止まる時の減速度 (どちらも毎秒)。
    // 減速度を加速度より強くして、ドックの前での収まりを良くする。
    public const float CarryAcceleration = 10f;
    public const float CarryDeceleration = 14f;
    // 足元の段差へ体が追いつく速さ (指数平滑の応答)。
    public const float CarryGroundFollowRate = 12f;
    // ドックの到着点へ近づいたら、目標速度を落として止まりやすくする。
    // 落とし始める距離と、間際での速度の割合の下限。
    public const float CarryDockApproachRadius = 0.7f;
    public const float CarryDockApproachMinScale = 0.35f;
    // 持ち上げ: 置かれたかいろくんへ近づいて、抱える位置まで上げる段階。
    // 判定は平面距離で、開始時の初期距離 (約 0.88) とネジ完了後のドックからの距離 (約 0.85) より
    // 狭くして、置かれた状態から近づく一手が要る形にする。点合わせにはならない広さ。
    public const float PickupDistance = 0.75f;
    // 持ち上げの遷移にかける時間 (秒)。短く、でも上がる動きが見える長さ。
    public const float PickupDurationSeconds = 0.45f;
    // 置く: ドックへ近づいたら、原ゼミちゃんが自分で置きに行く段階。
    // 置くボタンは無いので、判定は点合わせにならない広さで取る。
    public const float PlaceTriggerDistance = 0.95f;
    // 置く遷移にかける時間 (秒)。ドックの前まで寄って、球を下ろす動きが見える長さ。
    public const float PlaceDurationSeconds = 0.7f;
    // 持ち上げと置くの屈み: 体を前へ倒す角度と、体の高さの下がり幅。
    // 専用クリップが無い分、球の上下と同期させて動きを読めるようにする。
    public const float LiftBendDegrees = 14f;
    public const float LiftBendDip = 0.09f;
    // 置く直前の合図: この距離まで近づいたら、ドック接点の明滅を強くする。
    public const float PlaceHintDistance = 1.7f;
    public const float DockPulseNormal = 1.6f;
    public const float DockPulseHint = 3.2f;
    public const float BallCarryForward = 0.58f;
    public const float BallCarryHeight = 1.0f;
    public const float BallCarryFollowRate = 14f;
    public const float BallSleepBobFrequency = 2.2f;
    public const float BallSleepBobAmplitude = 0.035f;
    public const float BallShakeVisualDegrees = 8f;
    public const float BallShakeVisualResponse = 16f;
    public const float DockArrivalOffsetX = 0.85f;
    public const float GoalArrivalDistance = 0.75f;
    public const float DoorOpenHeight = 2.3f;

    // 眠り
    public const float SleepMaximum = 100f;
    // 回し終えたら、ネジの総回転量によらず3か所とも同じ深さで眠る。
    public const float SleepInitialDepth = 70f;
    // 揺れで眠りが浅くなる速さ。そっと運べば眠ったまま着けて、
    // 荒く揺らすと早く目覚める程度に抑える。
    public const float SleepLossRate = 6f;
    // 眠ったままドックへ着けた時の元気ボーナス。1回の運搬で増える量の上限で、
    // 元気そのものの上限 (1.0) も超えない。持ち越しはネジ総量の25%まで効くため、
    // ボーナスだけで先行分が際限なく増えることはない。
    public const float QuietCarryBonusChargeMax = 0.25f;
    public const float SleepRecoveryRate = 12f;
    public const float SleepWakeThreshold = 0f;
    public const float SleepReentryDepth = 15f;
    public const float SleepQuietTiltThreshold = 0.1f;
    public const float SleepQuietShakeThreshold = 0.08f;
    public static readonly float SleepTimeDecayRate = 0f; // const だと到達不能警告になるため readonly
    public const int SleepZMinCount = 1;
    public const int SleepZMaxCount = 3;
    public const float SleepZShallowInterval = 1.6f;
    public const float SleepZDeepInterval = 3.2f;
    public const float SleepZMinAlpha = 0.55f;
    public const float SleepZShallowFontSize = 18f;
    public const float SleepZDeepFontSize = 28f;

    // 揺れ
    public const float ShakeSpeedNormalization = 2.0f;
    public const float ShakeSpeedCoefficient = 0.65f;
    public const float ShakeNormalMultiplier = 1.0f;
    public const float ShakeRoughnessMultiplier = 2.0f;
    public const float ShakeInputCoefficient = 0.15f;
    public const float ShakeSliderImpact = 0.5f;
    public const float SliderImpactHalfX = 1.0f;
    public const float SliderImpactHalfZ = 1.0f;
    public static readonly Vector4[] RoughnessAreas =
    {
        // 通路A横の途中にある短い予告区間。部屋2に近い側にだけ置く。
        new Vector4(-3.2f, -2.9f, 0.65f, 0.65f),
        // 通路B中央の本番区間 (仮置き)。通路B後半の歩行幅いっぱいに置き、まっすぐ抜けると必ず通る。
        new Vector4(11.4f, -0.7f, 1.6f, 1.0f)
    };

    // 元気の持ち越し: 貯金をネジの進みへ換える割合。
    public const float ChargeCarryConversion = 0.25f;
    public const float DebugMouseShakePixelsPerSecond = 900f;
    public const float SerialTiltChangeNormalization = 3.0f;
    public const float SerialShakeFlagIntensity = 0.9f;
    public const float SerialTiltFullDeflectionDegrees = 30.0f;
    // シリアル傾きの平滑化 (指数平滑の応答、毎秒)。手の小さい震えでキャラが震えないようにし、
    // 倒す・戻すの動きには遅れが目立たない所に置く。中立の取り方は変えない。
    public const float SerialTiltSmoothingResponse = 12f;

    // 元気 (貯金) の溜まり方: 抱えている間の基本の速さと、拍に合った揺れの打点ごとの増え方。
    // 打点の間隔が BeatIntervalSeconds の前後 BeatWindowSeconds に収まると、拍に合ったものとして数える。
    public const float ChargeRate = 0.025f;
    public const float BeatIntervalSeconds = 0.8f;
    public const float BeatWindowSeconds = 0.16f;
    public const float BeatChargeRate = 0.18f;
    // 揺れの打点とみなす、入力の揺れの強さのしきい値 (上向きに越えた所を 1 打とする)。
    public const float ChargeSwayThreshold = 0.5f;
    // ガタつきの扱い: 合成した揺れの強さがこのしきい値を超えている間は、
    // 基本の溜まり方が ChargeJoltRateScale の割合に落ちる (減ることはない)。
    public const float ChargeJoltThreshold = 0.8f;
    public const float ChargeJoltRateScale = 0.5f;
    public const float ChargePerParticle = 0.12f;
    public const float ParticlePickupRadius = 0.34f;

    // キーボード回転: 通常は指示式の「速く」の境目 (240 度/秒) を余裕で超える 360、
    // Shift 併用は「遅く」の境目 (120 度/秒) を下回る 60。ホイールは微調整用に 15 度/ノッチ。
    public const float DebugRotationSpeed = 360f;
    public const float DebugSlowRotationSpeed = 60f;
    public const float MouseWheelDegreesPerNotch = 15f;
    // 金庫式の要素の完了: 目標量から許容幅以内まで回した状態で、止まること。
    public const float SpinStepToleranceDegrees = 30f;
    // 止まることの判定: 回転速度がこのしきい値未満の状態が、この時間続いたこと。
    // しきい値はデバッグのゆっくり回転 (60度/秒) より小さくしてある。
    public const float SpinStopSpeedThreshold = 30f;
    public const float SpinStopHoldSeconds = 0.25f;
    // 回転数の表示 (度→回転) の換算。
    public const float DegreesPerRotation = 360f;
    // 回転している感の演出 (弧状の軌跡線): 弧が回転量へ追従する割合と、
    // 濃さが最大になる回転速度、濃さの上限と追従の速さ。
    // 運搬中の回転とドックでのスピンの両方で、回している実感が出る所に置く
    // (2026-12-16 本人の希望)。
    public const float SpinArcFollowRatio = 0.85f;
    public const float SpinArcFullSpeedDegrees = 420f;
    public const float SpinArcMaxIntensity = 1.0f;
    public const float SpinArcIntensityResponse = 10f;

    // 指示式スピン (1 台目): 指示が切り替わる間隔と、「速く」「遅く」の速さの境目 (度/秒)。
    // 速くは境目以上、遅くは境目以下で、どちらも基本の向き (+1 時計回り) が前提。
    // 逆向きは速さを問わない。指示の並びは固定の巡回で、切り替わりが読める形にする。
    public const float GuidanceSwitchSeconds = 4f;
    public const float GuidanceFastMinSpeed = 240f;
    public const float GuidanceSlowMaxSpeed = 120f;
    public static readonly GuidanceKind[] GuidancePattern =
    {
        GuidanceKind.Fast, GuidanceKind.Slow, GuidanceKind.Reverse,
        GuidanceKind.Fast, GuidanceKind.Reverse, GuidanceKind.Slow
    };
    // 指示式の必要回転量の合計 (金庫式の組み合わせとは別に持つ)。
    // 1つの指示で1回転で終わらないよう、指示に合わせて回し続ける時間が取れる量にする
    // (2026-12-19 本人の希望で720度から1440度へ)。
    public const float GuidanceTotalDegrees = 1440f;

    public const float BallRadius = 0.42f;
    public const float BallBaseEmission = 0.08f;
    public const float BallChargeEmission = 1.8f;
    public const float BallFullChargeFlashEmission = 4.5f;
    public const float BallFlashDuration = 0.12f;
    // ドックの上で回る時の、かいろくんの浮き上がりと追従の速さ。
    public const float BallDockHeight = 0.48f;
    public const float BallDockFollowRate = 12f;
    // そっと運べている判定: 合成した揺れの強さがこの値以下なら「そっと運べている」と出す。
    // 歩行の速さ由来の揺れ (最大で ShakeSpeedCoefficient) の半分弱に置き、
    // ゆっくり運んでいる間は届き、速く運ぶ・でこぼこ区間・衝突では外れる値にする。
    public const float CarryGentleShakeThreshold = 0.35f;
    // タイトルの球の回転: タイトル画面で「回すものだ」と伝わるための、ゆっくりした回転 (度/秒)。
    public const float TitleBallRotationSpeed = 45f;
    // シーン遷移の傾き入力: 説明しながらコントローラーを持っている間の誤開始・誤戻りを
    // 避けるため、傾きははっきり倒した時 (スティックの大きさ) だけ遷移に使う (2026-12-16)。
    public const float SceneTransitionTiltMagnitude = 0.6f;
    // タイトル開始: かいろくんを時計回りでも反時計回りでも一回転 (正味の回転量) 回したら開始する
    // (2026-12-16 本人の希望)。傾き・振りでは開始しない。
    public const float TitleStartRotationDegrees = 360f;
    // リザルト表示のガード: クリア表示を見せる間を確保してから、戻る入力を受け付ける (秒)。
    public const float ResultReturnGuardSeconds = 2.75f;
    // リザルト終了: コントローラーのかいろくんを時計回りでも反時計回りでも
    // 2回転 (正味の回転量) 回したら終了する (2026-12-19 本人の希望)。
    public const float ResultEndRotationDegrees = 720f;
    // リザルトのかいろくん: 音無しで、3回転くるくる回る動きと小さく跳ねる
    // 動きを繰り返す (2026-12-19 本人の希望)。回転は垂直軸。
    public const float ResultBallSpinDegrees = 1080f;
    public const float ResultBallSpinSeconds = 2.4f;
    public const float ResultBallHopSeconds = 0.7f;
    public const float ResultBallHopHeight = 0.35f;
    // 回転音: 速さで変わるピッチと音量、音の出し直しの間隔。
    public const float SpinSoundBasePitch = 0.7f;
    public const float SpinSoundPitchRange = 1.1f;
    public const float SpinSoundPitchSpeed = 480f;
    public const float SpinSoundPitchResponse = 8f;
    // 音量の並びは、音源自体の大きさ (RMS) を測った実効値で揃えてある
    // (2026-12-17)。基準はPCスピーカー音量20で、発表時に本人が変える分は
    // 全体の大きさとして効き、相対の並びは保たれる。実効RMSの目安は
    // BGM -35dB < 足音 -34 < 指示tick -32.5 < ジャンプ・置く・持ち上げ
    // -29前後 < 目覚める -26 < 扉 -25 < 回転音 -25 (鳴っている間の平均)
    // < タイトル開始 -24 < 完了P -23 < 完了C -22.2 < ゴールF -19.7。
    // 回転音は実効 (音量 × トーン振幅 0.35) が 0.175 になる値で、
    // 回している間はっきり聞こえ、完了音の下に収まる。
    public const float SpinSoundVolume = 0.5f;
    public const float SpinSoundUpdateInterval = 0.18f;
    // 完了音 (Unity 側): DFPlayer が鳴らないため 2026-12-15 に Unity 側で受ける形へ寄せた。
    // 音源自体の大きさが P は大きく C・F は小さいため、設定値の並びとは逆に
    // P を下げ、C・F を上げて、実効で要素 < ネジ < ゴールの順にした。
    public const float ElementCompleteVolume = 0.28f;
    public const float ScrewCompleteVolume = 0.85f;
    public const float GoalVolume = 0.95f;
    // 振りジャンプの音量。音源が小さいため設定値は上げ、実効は中ほどより下。
    public const float JumpShakeVolume = 0.48f;
    // BGM の音量。音源自体が大きいため設定値は小さく、実効では一番下に置く。
    // 発表で説明しながら遊ぶ場面でも声と効果音の邪魔にならない大きさ。
    public const float BgmVolume = 0.1f;
    // 場面の効果音 (2026-12-17 追加)。音源は Kenney の CC0 パック
    // (interface / impact / digital) から選んだ分。設定値は音源ごとの
    // 大きさの違いを吸収する値で、実効の並びは上の目安のとおり。
    public const float PickupVolume = 0.55f;
    public const float PlaceVolume = 0.48f;
    public const float DoorOpenVolume = 0.4f;
    public const float WakeVolume = 0.37f;
    public const float GuidanceMatchVolume = 0.45f;
    // 足音は歩く間ずっと鳴るため、実効ではBGMのすぐ上に控えめに置く。
    public const float FootstepVolume = 0.33f;
    public const float TitleStartVolume = 0.5f;
    // 生成トーン: 回転中の音・要素完了の手応え・ネジ完了の成功音。
    public const float SpinToneFrequency = 220f;
    public const float SpinToneDuration = 0.11f;
    // 生成トーンの音量。
    public const float ToneAmplitude = 0.35f;
    // カメラの追従: 原ゼミちゃんの位置に対する画面の寄せ方と、動ける範囲。
    public const float CameraFollowXFactor = 0.92f;
    public const float CameraMinX = -13.5f;
    public const float CameraMaxX = 13.5f;
    public const float CameraFollowZFactor = 0.88f;
    public const float CameraZOffset = -8.2f;
    public const float CameraMinZ = -13.0f;
    public const float CameraMaxZ = -4.6f;
    // 運搬の加速度 (10/秒) よりは緩やかに、追随の遅れが目立たない所まで上げた値。
    public const float CameraFollowResponse = 4.5f;
    // 2人が主役に見えるよう、カメラは低く寄せて画角も狭める (2026-12-13 本人指摘)。
    // 回転と揺れは入れないまま、距離と画角だけで大きく見せる。
    // ネジの軸の下側が見えるよう、さらに低くして少し引いた (2026-12-17 本人指摘)。
    // 壁の半透明はやめ、カメラ側の壁を低くして見通しを確保する (2026-12-17 本人指定)。
    public const float CameraHeight = 5.9f;
    public const float CameraPitchDegrees = 27f;
    public const float CameraFieldOfView = 28f;
    // 置く・回す場面では、視点をドックとネジの中点へこの割合だけ寄せて、
    // ネジが画面の端へ逃げないようにする。端では遠近でネジが傾いて見えるため、
    // 中点へ強く寄せ、画角を狭めて少し引いて遠近の傾き自体も弱める (2026-12-17 本人指摘)。
    public const float SpinCameraFocusBlend = 1f;
    // カメラの先読み: 進んでいる先を少しだけ早く映して、追随の遅れを目立たなくする。
    public const float CameraLookAheadTime = 0.3f;
    // 回路とドアの色: つながった回路の色、ゴール時のドアの光。
    public static readonly Color RouteCompletedColor = new Color(0.0061f, 0.0356f, 0.0176f); // 深緑 #123524 (リニア値)
    // 次の回路の誘導: 未完了で次に進む先のレグを、この色へ向けて明滅させる。
    // 明滅の速さ (ラジアン/秒) と、地の色から誘導色へ寄せる割合の最大値。
    public static readonly Color RoutePulseColor = new Color(0.2122f, 0.6867f, 0.402f); // 明るい緑 #7FD8A8 (リニア値)
    public const float RoutePulseSpeed = 3.2f;
    public const float RoutePulseStrength = 0.6f;
    // 床の波の光: 次のネジへ向かって光の山が進むよう、部品ごとに
    // ドックまでの距離で位相をずらす (ラジアン/メートル)。
    // 開始時は1台目、1台目クリア後は2台目、2台目クリア後は3台目へ波が向かう。
    public const float RouteWavePhasePerMeter = 1.1f;
    // 現在地マーカーの明滅: 大きさの振れ幅の割合。
    public const float MarkerPulseScale = 0.18f;
    public static readonly Color DoorGoalGlowColor = new Color(0.0137f, 0.1946f, 0.0742f); // 緑 #1F7A4D (リニア値)
    public static readonly Color BallChargeColor = new Color(0.05f, 0.42f, 0.95f);
    public static readonly Color BallFullChargeColor = new Color(0.35f, 0.9f, 1f);
    // スピン (金庫式) の組み合わせ: 入力する向き (+1 時計回り / -1 反時計回り) と目標回転量 (度) の並び。
    // 金庫式は 2・3 台目が担う (1 台目は指示式)。どの台も逆向きから始まる組み合わせは使わない
    // (2026-12-09 に本人が「逆ネジやだな」と明言)。
    // 回転させる量は全体的に多めにする (2026-12-19 本人の希望で各要素を2倍)。
    // 2 台目: 時計回り720 → 反時計回り720 → 時計回り360 → 反時計回り360 (合計2160度)。
    // 3 台目は組み合わせの長さで段階を付ける:
    // 時計回り720 → 反時計回り720 → 時計回り720 → 反時計回り360 → 時計回り360 (合計2880度)。
    public static readonly SpinStep[][] NodeCombinations =
    {
        new[] { new SpinStep(1, 720f), new SpinStep(-1, 360f), new SpinStep(1, 360f) },
        new[] { new SpinStep(1, 720f), new SpinStep(-1, 720f), new SpinStep(1, 360f), new SpinStep(-1, 360f) },
        new[] { new SpinStep(1, 720f), new SpinStep(-1, 720f), new SpinStep(1, 720f), new SpinStep(-1, 360f), new SpinStep(1, 360f) }
    };
    // ネジの必要回転量の合計。1 台目は指示式の合計、それ以外は組み合わせの合計から出す (二重管理しない)。
    public static float NodeTotalDegrees(int nodeIndex)
    {
        if (nodeIndex == 0) return GuidanceTotalDegrees;
        float total = 0f;
        foreach (SpinStep step in NodeCombinations[nodeIndex]) total += step.Degrees;
        return total;
    }
    // ネジごとの挙動: 上がる高さ。開始時は頭の座面が台座 (インサートナット) の上面に
    // 着いて止まっている状態 (シーンのネジ位置 y=-0.72、座面は上面 y=0.455 に一致)。
    // クリア時はネジの根元 (先端 y=-0.30) が台座上面より上へ来る高さまで上がる
    // (-0.72 + 1.55 - 0.30 = 0.53 で、上面 0.455 より少し上)。浮いて見える高さにはしない。
    public static readonly float[] NodeMaxScrewRise = { 1.55f, 1.55f, 1.55f };
    public static readonly float[] ArrivalSide = { 1f, 1f, 1f };
    // 舞台は回路図の形: 部品 (ネジ部屋) を配線 (通路) でつなぐ。
    // 歩ける範囲は、部屋 4 つ (3 部屋とゴールの小部屋) と通路の矩形。
    // 並び: 0-3 部屋1・部屋2・部屋3・ゴール小部屋、4-5 通路Aの縦・横、
    // 6-7 通路Bの横・縦、8 通路C (部屋3とゴールの小部屋の間)。
    // 通路は斜めの切り取りではなく、壁に沿って直角に曲がる形で部屋同士を結ぶ
    // (2026-12-17 本人の指示「通路繋ぎ直してよ」で、斜め道と通路Bの迂回路をやめて
    // 繋ぎ直した)。通路Aは扉1から南へ下り、東へ曲がって部屋2の西の入口へ入る。
    // 通路Bは扉2から東へ進み、北へ曲がって部屋3の南の入口へ入る。
    // InsideWalkArea は各矩形を四方 0.3 ずつ狭めて判定するため、端が接するだけの矩形同士は
    // 0.6 の隙間ができて通れなくなる。通路側の矩形は部屋側へ 0.7 だけ食い込ませてあり、
    // 狭めた後も 0.1 重なる (2026-11-27 の検証で、食い込ませ前は部屋1を出られなかった)。
    public static readonly float[] WalkAreaX = { -11.5f, 3.4f, 12.2f, 17.1f, -8f, -4.4f, 9.95f, 11.4f, 16.2f };
    public static readonly float[] WalkAreaZ = { 4.8f, -5.4f, 5.6f, 5.6f, -1.35f, -2.9f, -3.4f, -0.35f, 5.6f };
    public static readonly float[] WalkAreaHalfX = { 4.5f, 4.2f, 4f, 0.9f, 1.3f, 4.3f, 3.05f, 1.6f, 0.7f };
    public static readonly float[] WalkAreaHalfZ = { 4f, 3.8f, 3.6f, 1.3f, 2.85f, 1.3f, 1.6f, 3.05f, 1.3f };
    // ドア (各部屋の出口)。中心と、抜ける向き (ドアはその向きを塞ぐ)。
    // 当たり判定: 原ゼミちゃんの体の半径、ドアの厚みと幅の半分。
    public const float CharacterRadius = 0.38f;
    // アニメーターの Speed へ渡す時の、なめらかにする時間。
    public const float AnimatorDampTime = 0.1f;
    // 歩ける範囲の判定: 各矩形を四方この分だけ狭めて判定する。
    public const float WalkAreaInset = 0.3f;
    public const float DoorHalfThickness = 0.28f;
    public const float DoorHalfWidth = 1.05f;
    public static readonly float[] DoorCenterX = { -8f, 7.6f, 16.2f };
    public static readonly float[] DoorCenterZ = { 0.8f, -3.4f, 5.6f };
    public static readonly float[] DoorDirX = { 0f, 1f, 1f };
    public static readonly float[] DoorDirZ = { -1f, 0f, 0f };
    // 動かない障害物: 天蓋の柱 12 本と、部屋の隅の背の高い部品 3 つ。
    // 部屋2の柱は、ネジ台を部屋の北西へ寄せた分だけ一緒に移してある (2026-12-16)。
    public static readonly float[] BlockerX = { -14.45f, -14.45f, -10.35f, -10.35f, -0.45f, -0.45f, 3.65f, 3.65f, 9.75f, 9.75f, 13.85f, 13.85f, -7.9f, -0.1f, 8.9f };
    public static readonly float[] BlockerZ = { 2.75f, 6.85f, 2.75f, 6.85f, -5.85f, -1.75f, -5.85f, -1.75f, 3.55f, 7.65f, 3.55f, 7.65f, 8f, -8.5f, 8.5f };
    public static readonly float[] BlockerHalf = { 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.14f, 0.42f, 0.42f, 0.42f };
    // ネジ台 (上に乗れる低い台)。1台目は出口寄り、2台目は部屋の北西へ寄せて
    // 運搬距離を短くしてある (2026-12-16)。
    public static readonly float[] PlatformX = { -11.6f, 1.6f, 11.8f };
    public static readonly float[] PlatformZ = { 3.8f, -3.8f, 5.6f };
    public static readonly float[] PlatformHalfX = { 2.3f, 2.3f, 2.3f };
    public static readonly float[] PlatformHalfZ = { 2.3f, 2.3f, 2.3f };
    public static readonly float[] PlatformTop = { 0.38f, 0.38f, 0.38f };
    // 配線 2 の上を横切る往復部品 (コンデンサ)。通路B後半の南側、でこぼこ地帯の手前 (部屋2側) に置く。
    // 手前で待つ場所: 通路B前半の西側 (9, -3.4) あたりと、通路B前半の南縁 (11.4, -4.6) あたりは、
    // コンデンサの往復範囲と衝突範囲に常時入らない。
    public const float SliderCenterX = 11.4f;
    public const float SliderCenterZ = -2.5f;
    public const float SliderDirX = 1f;
    public const float SliderDirZ = 0f;
    public const float SliderRange = 1.0f;
    public const float SliderSpeed = 0.9f;
    public const float SliderHalf = 0.55f;
    // ゴールの小部屋の中心 (LED の場所)。
    public const float GoalX = 17.1f;
    public const float GoalZ = 5.6f;
    // 現在地マーカーの高さ: ドックの上と、ゴールの LED の上。
    public const float CurrentMarkerDockOffset = 0.04f;
    public const float GoalMarkerHeight = -0.08f;
    // 粒の数えに使う配列 (長さが粒の総数)。
    public static readonly float[] ChargeParticlePositions = { -8f, -7.4f, -5.8f, -3f, 0.2f, 6.8f, 9.5f, 10.6f, 12.2f, 9.4f, 13.4f, 15f, -15f, -8.2f, 17f, 17.3f };
}
