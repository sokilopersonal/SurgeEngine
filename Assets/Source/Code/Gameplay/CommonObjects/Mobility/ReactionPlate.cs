using System;
using System.Collections.Generic;
using System.Threading;
using System.Xml.Linq;
using Alchemy.Inspector;
using Cysharp.Threading.Tasks;
using FMODUnity;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Core.StateMachine;
using SurgeEngine.Source.Code.Infrastructure.Custom;
using SurgeEngine.Source.Code.Tools;
using UnityEngine;
using Zenject;
using Random = UnityEngine.Random;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public enum ReactionPlateType
    {
        Spring,
        Plate,
        End
    }

    public enum ReactionPlateButton
    {
        B = 1,
        A = 0,
        X = 2,
        Y = 3,
        Random = 4
    }
    
    public class ReactionPlate : StageObject, IHE1Importable, IHE1TargetResolvable
    {
        private static readonly int InputDevice = Shader.PropertyToID("_InputDevice");
        private const float MaxFrameTime = 0.33f;
        private const float FailPushSpeed = 6f;
        private const float FailPushUpSpeed = 2f;

        [Header("General Settings")]
        [SerializeField] private ReactionPlateType type;
        [SerializeField] private ReactionPlateButton buttonType;
        [SerializeField] private ReactionPlate target;
        [SerializeField] private Collider col;

        [Header("QTE Settings")]
        [Tooltip("Duration of the QTE window (gauge drain) once the prompt appears on this plate. Also scales the delay before the next launch after a successful press (earlier press = longer wait) and the delay before the fail push-off on a wrong button. Used when this plate is the flight target.")]
        [SerializeField] private float mainAcceptingTime = 0.5f;
        [Tooltip("Lead time before landing: the prompt appears and input starts being accepted when the remaining flight time to this plate drops to this value. Bigger = prompt shows earlier in the flight; if it exceeds the whole flight time, the prompt appears right at launch. Used when this plate is the flight target.")]
        [SerializeField] private float preAcceptingTime = 1;
        [SerializeField] private float failOutOfControlTime = 0.5f;

        [Header("Launch Settings")]
        [SerializeField] private float jumpMinVelocity = 40f;
        [SerializeField] private float jumpMaxVelocity = 60f;
        [SerializeField] private bool isPathChange;
        [SerializeField] private bool isChangeCameraWhenPathChange;
        [SerializeField] private int score = 1000;

        [Header("Sound References")]
        [SerializeField] private EventReference qteTouchSound;
        [SerializeField] private EventReference qteSuccessSound;
        [SerializeField] private EventReference qteFailSound;

        [Header("Rendering")]
        [ShowIf(nameof(ShowPlate))]
        [SerializeField] private MeshRenderer mesh;
        [ShowIf(nameof(ShowPlate))]
        [SerializeField] private Material materialTemplate;
        [SerializeField] private Transform springRenderer;
        [SerializeField] private Transform plateRenderer;

        private bool ShowPlate() => type != ReactionPlateType.Spring;

        public ReactionPlate Target => target;
        public ReactionPlateType Type => type;
        public bool IsPathChange => isPathChange;
        public bool IsChangeCameraWhenPathChange => isChangeCameraWhenPathChange;
        public int Score => score > 0 ? score : 1000;
        public float PreAcceptingTime => preAcceptingTime;
        public float MainAcceptingTime => mainAcceptingTime;
        public static float Velocity => 30f;

        // Original ReactionJump tuning (CPlayerSpeedContext parameters).
        public const float ReactionJumpGravity = 25f;
        public const float ReactionJumpMinEnterVelocity = 40f;
        public const float ReactionJumpMaxEnterVelocity = 60f;

        public Action<QTEResult> OnQTEResultReceived;
        public event Action OnCorrectButton;
        public event Action<QTESequence> OnNewSequenceStarted;
        private QTESequence _qteSequence;
        private float _timer;
        private float _remainedTime;
        private QTESequence _finishingSequence;
        private Material _material;
        private ReactionPlateJumpInfo _info;
        private bool _countdown;
        private CancellationTokenSource _lifetimeCts;

        [Inject] private CharacterBase _character;

        private void OnEnable()
        {
            _lifetimeCts?.Cancel();
            _lifetimeCts?.Dispose();
            _lifetimeCts = new CancellationTokenSource();
            OnQTEResultReceived += HandleQTEResult;
        }

        private void OnDisable()
        {
            _lifetimeCts?.Cancel();
            _material = null;
            OnQTEResultReceived -= HandleQTEResult;
        }

        private void OnDestroy()
        {
            _lifetimeCts?.Cancel();
            _lifetimeCts?.Dispose();
            _lifetimeCts = null;
        }

        private CancellationToken LifetimeToken =>
            _lifetimeCts?.Token ?? CancellationToken.None;

#if UNITY_EDITOR
        private void OnValidate()
        {
            EditorApplication.delayCall += UpdateVisual;
        }
        
#endif
        private void Update()
        {
            if (_qteSequence != null)
            {
                float deltaTime = Time.deltaTime;
                if (deltaTime < MaxFrameTime && _countdown)
                {
                    _timer -= deltaTime;
                }

                if (_timer <= 0)
                {
                    OnQTEResultReceived?.Invoke(QTEResult.Fail);
                }
            }
                
            if (_material != null)
                _material.SetFloat(InputDevice, (int)_character.Input.Device);
        }

        private void UpdateVisual()
        {
            if (col) col.enabled = type == ReactionPlateType.Spring;

            if (springRenderer && plateRenderer)
            {
                if (type != ReactionPlateType.End)
                {
                    springRenderer.gameObject.SetActive(type == ReactionPlateType.Spring);
                    plateRenderer.gameObject.SetActive(type == ReactionPlateType.Plate);
                }
                else
                {
                    springRenderer.gameObject.SetActive(false);
                    plateRenderer.gameObject.SetActive(false);
                }
            }

            if (mesh == null || materialTemplate == null)
                return;

            if (mesh.sharedMaterials.Length != 2)
                return;

            if (_material == null)
                _material = new Material(materialTemplate);
            
            Material[] mats = mesh.sharedMaterials;
            mats[1] = _material;
            mesh.sharedMaterials = mats;
            
            _material.SetFloat("_ButtonFace", (int)buttonType);
            _material.SetFloat("_InputDevice", 1);
        }

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);

            if (type != ReactionPlateType.End)
            {
                if (type == ReactionPlateType.Spring)
                {
                    RuntimeManager.PlayOneShot(qteSuccessSound);
                    Launch(context);
                }
            }
        }

        public void PerformTrickContact(CharacterBase context)
        {
            if (target)
            {
                RuntimeManager.PlayOneShot(qteTouchSound);
                context.Kinematics.ResetVelocity();
            }
        }

        // Original ReactionJump: the flight state opens the accepting window once the
        // remaining flight time drops to PreAcceptingTime; the window then lasts
        // MainAcceptingTime (no artificial delay / countdown lag).
        public void BeginQTEWindow()
        {
            if (_qteSequence != null)
                return;

            _countdown = false;

            ObjectEvents.OnReactionPanelTriggered?.Invoke(this);
            CreateSequence(mainAcceptingTime);
            _character.Input.OnButtonPressed += HandleButtonPressed;

            _countdown = true;
        }

        private void CreateSequence(float time)
        {
            _qteSequence = new QTESequence { time = time };
            
            ButtonType _buttonType = buttonType.Equals(ReactionPlateButton.Random) ? (ButtonType)Random.Range(0, 3) : (ButtonType)buttonType;
            QTEButton button = new QTEButton(_buttonType);

            _qteSequence.buttons.Add(button);

            _timer = _qteSequence.time;
            _remainedTime = _timer;
            OnNewSequenceStarted?.Invoke(_qteSequence);
        }

        private void HandleButtonPressed(ButtonType button)
        {
            ButtonType sequenceButton = _qteSequence.buttons[0].type;
            if (sequenceButton == button)
            {
                OnCorrectButton?.Invoke();

                float reaction01 = _remainedTime > 0f ? Mathf.Clamp01(_timer / _remainedTime) : 0f;
                int bonus = Mathf.RoundToInt(Score * reaction01);
                Utility.AddScore(Score + bonus);

                OnQTEResultReceived.Invoke(QTEResult.Success);
                
                RuntimeManager.PlayOneShot(qteSuccessSound);
            }
            else
            {
                OnQTEResultReceived.Invoke(QTEResult.Fail);
            }
        }

        private async void HandleQTEResult(QTEResult result)
        {
            _character.Input.OnButtonPressed -= HandleButtonPressed;
            _finishingSequence = _qteSequence;
            _qteSequence = null;

            if (result.success)
            {
                float reaction01 = Mathf.Clamp01(_timer / _remainedTime);
                float scaledDelay = mainAcceptingTime * (1f - reaction01);
                float minDelay = Mathf.Max(0f, mainAcceptingTime - 0.25f);
                float delay = Mathf.Max(minDelay, scaledDelay);

                if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.DeltaTime, cancellationToken: LifetimeToken).SuppressCancellationThrow())
                    return;

                Launch(_character);

                RuntimeManager.PlayOneShot(qteSuccessSound);
            }
            else
            {
                if (_timer > 0.0f && await UniTask.Delay(TimeSpan.FromSeconds(mainAcceptingTime), DelayType.DeltaTime, cancellationToken: LifetimeToken).SuppressCancellationThrow())
                    return;

                _character.Flags.RemoveFlag(FlagType.OutOfControl);
                if (failOutOfControlTime > 0) _character.Flags.AddFlag(new Flag(FlagType.OutOfControl, failOutOfControlTime));
                _character.StateMachine.SetState<FStateAir>();

                // Knocked off the plate: small push away from the plate center, as if
                // he slipped off it. World-space axes on purpose: the plate's local
                // up/forward are rotated (up points along the flight direction).
                // OutOfControl blocks deceleration, so the push carries him clear
                // of the plate before control returns.
                Vector3 fromCenter = _character.transform.position - transform.position;
                Vector3 pushDir = Vector3.ProjectOnPlane(fromCenter, Vector3.up);
                if (pushDir.sqrMagnitude < 0.0001f)
                    pushDir = Vector3.ProjectOnPlane(_character.transform.forward, Vector3.up);
                if (pushDir.sqrMagnitude > 0.0001f)
                {
                    pushDir.Normalize();
                    _character.Kinematics.Rigidbody.linearVelocity =
                        pushDir * FailPushSpeed + Vector3.up * FailPushUpSpeed;
                }

                RuntimeManager.PlayOneShot(qteFailSound);
            }
        }

        private void Launch(CharacterBase context)
        {
            if (target == null)
                return;

            if (isPathChange || target.isPathChange)
                DetachFromPath(context);

            FStateMachine st = context.StateMachine;
            FStateReactionPlateJump plateJump = st.GetState<FStateReactionPlateJump>();

            Vector3 start = context.transform.position;
            Vector3 endPosition = GetLandingPosition();
            Vector3 velocity = CalculateLaunchVelocity(start, endPosition,
                context.Kinematics.HorizontalVelocity.magnitude, out float duration);

            ReactionPlateJumpInfo info = new ReactionPlateJumpInfo(start, target, velocity, duration, ReactionJumpGravity);

            target._info = info;
            _info = info;

            plateJump.SetInfo(info);

            st.SetState<FStateReactionPlateJump>();
        }

        private Vector3 GetLandingPosition()
        {
            return target.transform.position - target.transform.forward + target.transform.up * 1.225f;
        }

        private Vector3 CalculateLaunchVelocity(Vector3 start, Vector3 endPosition, float entrySpeed, out float duration)
        {
            Vector3 toEnd = endPosition - start;
            Vector3 horizontal = Vector3.ProjectOnPlane(toEnd, Vector3.up);

            float minVelocity = jumpMinVelocity > 0f ? jumpMinVelocity : ReactionJumpMinEnterVelocity;
            float maxVelocity = Mathf.Max(jumpMaxVelocity > 0f ? jumpMaxVelocity : ReactionJumpMaxEnterVelocity, minVelocity);

            float clampedEntry = Mathf.Clamp(entrySpeed, ReactionJumpMinEnterVelocity, ReactionJumpMaxEnterVelocity);
            float speed = Mathf.Clamp(clampedEntry, minVelocity, maxVelocity);

            float horizontalDistance = horizontal.magnitude;
            duration = speed > 0f ? horizontalDistance / speed : 0f;
            Vector3 horizontalDir = horizontalDistance > 0.0001f ? horizontal / horizontalDistance : toEnd.normalized;
            float verticalVelocity = duration > 0f
                ? (toEnd.y + 0.5f * ReactionJumpGravity * duration * duration) / duration
                : 0f;

            return horizontalDir * speed + Vector3.up * verticalVelocity;
        }

        private void DetachFromPath(CharacterBase context)
        {
            var mode = context.Kinematics.Mode;
            mode.Set2DMode(null);
            mode.SetForwardMode(null);
            mode.SetDashPath(null);

            if (isChangeCameraWhenPathChange || target != null && target.isChangeCameraWhenPathChange)
                context.Camera.StateMachine.SetDirection(context.transform.forward);
        }

        public float GetTimer()
        {
            return _timer;
        }

        public QTESequence GetCurrentSequence()
        {
            return _qteSequence;
        }

        public QTESequence GetFinishingSequence()
        {
            return _finishingSequence;
        }

        public override void OnImport()
        {
            base.OnImport();
            
            UpdateVisual();
        }

        private void OnDrawGizmosSelected()
        {
            if (!target)
                return;

            Gizmos.color = Color.green;

            Vector3 start = transform.position;
            Vector3 endPosition = GetLandingPosition();
            Vector3 velocity = CalculateLaunchVelocity(start, endPosition, ReactionJumpMaxEnterVelocity, out float duration);

            if (duration <= 0f)
            {
                Gizmos.DrawLine(start, endPosition);
                return;
            }

            const int segments = 32;
            Vector3 previous = start;
            for (int i = 1; i <= segments; i++)
            {
                float t = duration * i / segments;
                Vector3 point = start + velocity * t + Vector3.down * (0.5f * ReactionJumpGravity * t * t);
                Gizmos.DrawLine(previous, point);
                previous = point;
            }

            Gizmos.DrawWireSphere(endPosition, 0.25f);

#if UNITY_EDITOR
            float cycle = duration + 0.5f;
            float animatedTime = (float)(EditorApplication.timeSinceStartup % cycle);
            if (animatedTime <= duration)
            {
                Vector3 animatedPoint = start + velocity * animatedTime
                    + Vector3.down * (0.5f * ReactionJumpGravity * animatedTime * animatedTime);

                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(animatedPoint, 0.18f);
                Gizmos.DrawWireSphere(animatedPoint, 0.3f);
                Gizmos.color = Color.green;
            }

            SceneView.RepaintAll();
#endif
        }

        public void ImportSetData(string objectName, XElement elem)
        {
            int impType = HE1Helper.GetInt(elem, "Type");
            switch (impType)
            {
                case 0:
                    type = ReactionPlateType.Spring;
                    break;
                case 1 | 2 | 3 | 4:
                    buttonType = (ReactionPlateButton)impType;
                    type = ReactionPlateType.Plate;
                    break;
                case 5:
                    type = ReactionPlateType.End;
                    break;
            }

            preAcceptingTime = HE1Helper.GetFloat(elem, "PreAcceptingTime", preAcceptingTime);
            mainAcceptingTime = HE1Helper.GetFloat(elem, "MainAcceptingTime", mainAcceptingTime);
            failOutOfControlTime = HE1Helper.GetFloat(elem, "m_FailOutOfControlTime", failOutOfControlTime);
            jumpMinVelocity = HE1Helper.GetFloat(elem, "m_JumpMinVelocity", jumpMinVelocity);
            jumpMaxVelocity = HE1Helper.GetFloat(elem, "m_JumpMaxVelocity", jumpMaxVelocity);
            isPathChange = HE1Helper.GetBool(elem, "IsPathChange", isPathChange);
            isChangeCameraWhenPathChange = HE1Helper.GetBool(elem, "IsChangeCameraWhenPathChange", isChangeCameraWhenPathChange);
            score = HE1Helper.GetInt(elem, "m_Score", score);
        }

        public void ResolveTarget(XElement elem, Dictionary<long, StageObject> sceneObjects)
        {
            if (sceneObjects.TryGetValue(HE1Helper.GetTargetID(elem), out var value))
                target = value.GetComponent<ReactionPlate>();
        }
    }
}