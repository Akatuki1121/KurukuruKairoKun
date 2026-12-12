using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// くるくる かいろくん の進行役。
// ステージのオブジェクトはすべてシーンの中に実物として配置されている前提で、
// ここでは生成も初期配置もせず、シーンの実物を名前で束ねて動かすだけにする。
public sealed partial class KairoGame : MonoBehaviour
{
    private enum Phase { Title, Carrying, Spinning, Finished }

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
    private GameObject titleObject;
    private Transform cameraTransform;
    private Transform currentMarker;
    private Transform[] roughnessMarkers;
    private Transform sliderBlock;
    private Vector3 carryVelocity;
    private float carrySpeedRatio;
    private float jumpOffset;
    private float jumpVelocity;
    private AudioSource audioSource;
    private AudioClip spinTone;
    private Phase phase = Phase.Title;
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
    private float shakeIntensity;
    private float flashUntil;
    private float lastPitchUpdate;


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
        if (Camera.main != null) cameraTransform = Camera.main.transform;
        if (titleObject != null)
        {
            SetInstruction("傾ける・振る・回す・キー入力でスタート");
        }
        else
        {
            // タイトルは TitleScene 側が担う。このシーンから直接始めた時は運搬から始める。
            phase = Phase.Carrying;
            SetCarryingInstruction();
        }
        UpdateBallChargeVisual();
    }

    private void Update()
    {
        ControllerState input = controllerInput != null ? controllerInput.State : default;
        UpdateBall(input);
        UpdateSound(input);

        float deltaTime = Time.deltaTime;
        if (phase == Phase.Title)
        {
            // 最初のひと押しは何でもよい: 傾け・振り・回転 (ボール / A・D / ホイール) に加え、
            // どのキーでも、マウスのクリックでも始まる。押す物ごとに始められない物があると、
            // 入力が届いていても「始まらない」ように見えてしまうため。
            bool anyInput = Mathf.Abs(input.Tilt.x) >= GameTuning.TiltDeadZone ||
                            Mathf.Abs(input.Tilt.y) >= GameTuning.TiltDeadZone || input.Shaken ||
                            Mathf.Abs(input.RotationDeltaDegrees) > GameTuning.InputDeadZone ||
                            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                            (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame ||
                                                        Mouse.current.rightButton.wasPressedThisFrame));
            if (anyInput)
            {
                phase = Phase.Carrying;
                if (titleObject != null) titleObject.SetActive(false);
                SetCarryingInstruction();
            }
        }
        else if (phase == Phase.Carrying) UpdateCarrying(input, deltaTime);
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
            bool show = phase == Phase.Carrying || phase == Phase.Spinning;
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
        UpdateBallChargeVisual();
        UpdateSleepVisual();
        UpdateStatus();
        UpdateAnimator(input);
        UpdateCamera(deltaTime);
    }

}
