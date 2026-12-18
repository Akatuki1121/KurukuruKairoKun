using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// くるくる かいろくん の進行役。
// ステージのオブジェクトはすべてシーンの中に実物として配置されている前提で、
// ここでは生成も初期配置もせず、シーンの実物を名前で束ねて動かすだけにする。
public sealed partial class KairoGame : MonoBehaviour
{
    // Approaching は置かれたかいろくんへ近づく段階、PickingUp は抱える位置まで上げる短い遷移。
    private enum Phase { Title, Approaching, PickingUp, Carrying, Placing, Spinning, Finished }

    [SerializeField] private ControllerInput controllerInput;

    private const string StageRootName = "Stage";
    private Transform hara;
    private Animator haraAnimator;
    private Transform ball;
    private Transform[] screws;
    private Vector3[] screwBasePositions;
    private Transform[] doors;
    private Vector3[] doorBasePositions;
    private Transform[] docks;
    private System.Collections.Generic.List<Transform>[] circuitLegs;
    private Transform[] dockContacts;
    private Material[] dockContactMaterials;
    private Material[] floorWaveMaterials;
    private Vector3 waveStartPosition;
    private int waveSegmentIndex = -1;
    private readonly bool[] nodeCompleted = new bool[GameTuning.SpinNodeCount];
    private bool goalOpen;
    private Renderer ballRenderer;
    private Material ballMaterial;
    private TextMeshProUGUI instruction;
    private TextMeshProUGUI status;
    private Image chargeBar;
    private Image sleepBar;
    private TextMeshProUGUI sleepText;
    private Image spinBar;
    private GameObject spinBarRoot;
    private GameObject sleepBarLabel;
    private GameObject sleepBarBackground;
    private GameObject spinBarLabel;
    private RectTransform instructionPanel;
    private RectTransform statusPanel;
    private GameObject titleObject;
    private Transform cameraTransform;
    private Transform currentMarker;
    private Transform[] roughnessMarkers;
    private Transform sliderBlock;
    private Vector3 carryVelocity;
    private float carryYaw;
    private float carrySpeedRatio;
    private float jumpOffset;
    private float jumpVelocity;
    private AudioSource audioSource;
    private AudioClip spinTone;
    // 完了音とジャンプ音は回転音とは別の受け口で鳴らす。
    // 回転音側は音量を毎フレーム書き換えるため、同じ受け口だと完了音まで消えてしまう。
    private AudioSource seAudioSource;
    private AudioClip elementCompleteClip;
    private AudioClip screwCompleteClip;
    private AudioClip goalClip;
    private AudioClip jumpShakeClip;
    private AudioClip pickupClip;
    private AudioClip placeClip;
    private AudioClip doorOpenClip;
    private AudioClip wakeClip;
    private AudioClip guidanceMatchClip;
    private AudioClip footstepClip;
    // 同じ音が短時間に重なって鳴り続けないための間引き (最後に鳴らした時刻)。
    private float lastFootstepSoundTime = -10f;
    private float lastWakeSoundTime = -10f;
    private float lastGuidanceMatchSoundTime = -10f;
    private bool doorOpenSoundPlayed;
    private Phase phase = Phase.Title;
    private float titleStartRotationDegrees;
    private float finishedAt;
    private int nodeIndex;
    private int spinStepIndex;
    private float spinStepDegrees;
    private float spinStopTimer;
    private float progress;
    private float charge;
    private float chargeLastSwayTime = -1f;
    private bool chargeSwayHigh;
    private float sleepDepth;
    private bool sleepEnabled;
    private bool awake;
    // 今の運搬で一度でも目覚めたかどうか。静かな運搬ボーナスの判定に使う。
    private bool wokeDuringCarry;
    private float shakeIntensity;
    private float flashUntil;
    private float lastPitchUpdate;
    private float pickupTimer;
    private Vector3 pickupStartPosition;
    private Vector3 pickupStartHaraPosition;
    private Quaternion pickupStartHaraRotation;
    private float placeTimer;
    private Vector3 placeStartBallPosition;
    private Vector3 placeStartHaraPosition;
    private Quaternion placeStartHaraRotation;


    private void Start()
    {
        if (!BindScene())
        {
            Debug.LogError("シーンに Stage のオブジェクトが配置されていません。KairoGame は無効になります。");
            enabled = false;
            return;
        }
        SetDockContactActive(0, true);
        SetupAudio();
        SetupSpinArcs();
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
            Camera.main.fieldOfView = GameTuning.CameraFieldOfView;
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.937f, 0.965f, 0.945f, 1f);
            Vector3 camPos = cameraTransform.position;
            camPos.y = GameTuning.CameraHeight;
            cameraTransform.position = camPos;
            cameraTransform.rotation = Quaternion.Euler(GameTuning.CameraPitchDegrees, 0f, 0f);
        }
        if (titleObject != null)
        {
            SetInstruction("かいろくんを一回転させてスタート");
        }
        else
        {
            // タイトルは TitleScene 側が担う。このシーンから直接始めた時も、
            // 置かれたかいろくんへ近づいて持ち上げる所から始める。
            BeginApproach();
        }
        UpdateBallChargeVisual();
    }

    private void Update()
    {
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        UpdateBall(input);
        UpdateSpinArcs(input);
        UpdateSound(input);

        float deltaTime = Time.deltaTime;
        if (phase == Phase.Title)
        {
            // 開始は、かいろくんを時計回りでも反時計回りでも一回転回した時 (TitleScene と同じ。
            // 2026-12-16 本人の希望)。逆向きに回した分は差し引く。傾き・振りでは
            // 開始せず、予備はEnterキーだけ (Escapeやクリックで誤って始まらない形)。
            if (!EscapeMenu.IsOpen) titleStartRotationDegrees += input.RotationDeltaDegrees;
            bool anyInput = !EscapeMenu.IsOpen &&
                            (Mathf.Abs(titleStartRotationDegrees) >= GameTuning.TitleStartRotationDegrees ||
                             (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame));
            if (anyInput)
            {
                if (titleObject != null) titleObject.SetActive(false);
                BeginApproach();
            }
        }
        else if (phase == Phase.Approaching) UpdateApproaching(input, deltaTime);
        else if (phase == Phase.PickingUp) UpdatePickingUp(input, deltaTime);
        else if (phase == Phase.Carrying) UpdateCarrying(input, deltaTime);
        else if (phase == Phase.Placing) UpdatePlacing(input, deltaTime);
        else if (phase == Phase.Spinning) UpdateSpinning(input, deltaTime);
        else if (phase == Phase.Finished)
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            else if (GameSession.AutoAdvanceToResult && Time.time - finishedAt > 1.6f && SceneExists("ResultScene"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("ResultScene");
        }

        if (currentMarker != null)
        {
            bool show = phase == Phase.Approaching || phase == Phase.PickingUp ||
                        phase == Phase.Carrying || phase == Phase.Placing || phase == Phase.Spinning;
            currentMarker.gameObject.SetActive(show);
            if (show)
            {
                if (goalOpen)
                    currentMarker.position = new Vector3(GameTuning.GoalX, GameTuning.GoalMarkerHeight, GameTuning.GoalZ);
                else
                {
                    Vector3 dockPos = docks[nodeIndex].position;
                    currentMarker.position = new Vector3(dockPos.x, dockPos.y + GameTuning.CurrentMarkerDockOffset, dockPos.z);
                }
            }
        }
        UpdateFloorWave();
        UpdateBallChargeVisual();
        UpdateSleepVisual();
        UpdateStatus();
        UpdateAnimator(input);
        UpdateCamera(deltaTime);
    }

}
