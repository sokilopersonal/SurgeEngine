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

        [Header("General Settings")]
        [SerializeField] private ReactionPlateType type;
        [SerializeField] private ReactionPlateButton buttonType;
        [SerializeField] private ReactionPlate target;
        [SerializeField] private Collider col;

        [Header("QTE Settings")]
        [SerializeField] private float mainAcceptingTime = 0.5f;
        [SerializeField] private float preAcceptingTime = 1;
        [SerializeField] private float failOutOfControlTime = 0.5f;

        [Header("Launch Settings")]
        [SerializeField] private float jumpMaxVelocity;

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
        public static float Velocity => 30f;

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

        private async void InitializeQTESequences(float trickTime)
        {
            _countdown = false;
            float time = Vector3.Distance(_info.start, _info.target.transform.position) / Velocity;
            
            if (await UniTask.Delay(TimeSpan.FromSeconds(time * 0.75f), DelayType.DeltaTime, cancellationToken: LifetimeToken).SuppressCancellationThrow())
                return;

            ObjectEvents.OnReactionPanelTriggered?.Invoke(this);
            CreateSequence(trickTime);
            _character.Input.OnButtonPressed += HandleButtonPressed;

            if (await UniTask.Delay(TimeSpan.FromSeconds(0.13f), DelayType.DeltaTime, cancellationToken: LifetimeToken).SuppressCancellationThrow())
            {
                _character.Input.OnButtonPressed -= HandleButtonPressed;
                return;
            }
            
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

                float additionalScore = 1000f * _qteSequence.time * (1.0f - _timer * 0.01f);
                int score = 1000;
                Utility.AddScore(score + (int)additionalScore);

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

                RuntimeManager.PlayOneShot(qteFailSound);
            }
        }

        private void Launch(CharacterBase context)
        {
            FStateMachine st = context.StateMachine;
            FStateReactionPlateJump plateJump = st.GetState<FStateReactionPlateJump>();
            ReactionPlateJumpInfo info = new ReactionPlateJumpInfo(context.transform.position, target);
            
            target._info = info;
            _info = info;
            
            plateJump.SetInfo(info);
            
            st.SetState<FStateReactionPlateJump>();

            if (target.type == ReactionPlateType.Plate)
                target.InitializeQTESequences(target.preAcceptingTime);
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
            if (target)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position, target.transform.position);
            }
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
        }

        public void ResolveTarget(XElement elem, Dictionary<long, StageObject> sceneObjects)
        {
            if (sceneObjects.TryGetValue(HE1Helper.GetTargetID(elem), out var value))
                target = value.GetComponent<ReactionPlate>();
        }
    }
}