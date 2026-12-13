using System;
using System.Xml.Linq;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.AnimationCallback;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.Interfaces;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.Sensors;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.System;
using SurgeEngine.Source.Code.Gameplay.Enemy.Base;
using SurgeEngine.Source.Code.Gameplay.Enemy.EggFighter.States;
using SurgeEngine.Source.Code.Gameplay.Enemy.RagdollPhysics;
using UnityEngine;
using UnityEngine.AI;
using Zenject;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.PhysicsObjects;
using SurgeEngine.Source.Code.Tools;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.Enemy.EggFighter
{
    public enum EggFighterType
    {
        Normal,
        Tutorial
    }

    [Serializable]
    struct EggFighterStyle
    {
        public Material bodyOneMaterial;
        public Material bodyTwoMaterial;
        public Material bodyOneTMaterial;
        public Material bodyTwoTMaterial;
        public DestroyedPiece defaultPieces;
        public DestroyedPiece tutorialPieces;
    }
    
    public class EggFighter : EnemyBase, IDamageable, IPointMarkerLoader, IHE1Importable
    {
        [SerializeField] private new EGAnimation animation;
        [SerializeField] private EGEffects effects;
        [SerializeField] private EnemyRagdoll ragdollPrefab;
        public EGAnimation Animation => animation;
        
        public VisionSensor Sensor { get; private set; }
        [SerializeField] private AnimationEventCallback punchAnimationCallback;
        [SerializeField] private BoxCollider punchColliderReference;
        public AnimationEventCallback PunchAnimationCallback => punchAnimationCallback;
        public BoxCollider PunchColliderReference => punchColliderReference;
        [SerializeField] private EggFighterType type;

        [Header("AI")]
        [SerializeField, Tooltip("Disabling this will disable enemy vision, meaning enemy won't notice you, but still will be functional.")] private bool enableAI = true;
        [SerializeField] private float punchRadius = 2f;
        [SerializeField] private bool followPlayer = true;
        public float PunchRadius => punchRadius;
        public bool FollowPlayer => followPlayer;

        [Space(10)] 
        [SerializeField] private EggFighterStyle style;

        public NavMeshAgent Agent { get; private set; }
        public CharacterBase Character => _character;

        [Inject] private CharacterBase _character;
        private int _ragdollLayer = 69;

        private Vector3 _startPosition;
        private Quaternion _startRotation;

#if UNITY_EDITOR
        private void OnValidate()
        {
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            SkinnedMeshRenderer meshRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

            if (meshRenderer == null)
                return;

            Material[] mats = meshRenderer.sharedMaterials;

            if (mats.Length < 4)
                return;

            mats[0] = type == EggFighterType.Normal ? style.bodyOneMaterial : style.bodyOneTMaterial;
            mats[3] = type == EggFighterType.Normal ? style.bodyTwoMaterial : style.bodyTwoTMaterial;

            meshRenderer.sharedMaterials = mats;

            View.SetDestroyedPiece(type == EggFighterType.Normal ? style.defaultPieces : style.tutorialPieces);
        }

        public override void OnImport()
        {
            base.OnImport();
            
            UpdateVisuals();
        }
#endif

        private void Awake()
        {
            _startPosition = transform.position;
            _startRotation = transform.rotation;

            _ragdollLayer = LayerMask.NameToLayer("EnemyRagdoll");
            
            Agent = GetComponent<NavMeshAgent>();
            Agent.updatePosition = false;
            Agent.updateRotation = true;
            
            bool sample = NavMesh.SamplePosition(transform.position, out var hit, 100f, NavMesh.AllAreas);
            if (!sample)
                Agent.enabled = false;
            
            Sensor = GetComponentInChildren<VisionSensor>();
            Sensor.enabled = enableAI;
            
            StateMachine.AddState(new EGStateIdle(this));
            StateMachine.AddState(new EGStateChase(this));
            StateMachine.AddState(new EGStatePunch(this));
            StateMachine.AddState(new EGStateDead(this));
            
            StateMachine.SetState<EGStateIdle>();
        }

        public void TakeDamage(Component sender)
        {
            if (!IsDead)
            {
                Vector3 force = sender.GetComponentInChildren<Rigidbody>().linearVelocity;
                Kill(force);
            
                OnDied?.Invoke();
            }
        }

        private void OnCollisionEnter(Collision other)
        {
            if (other.gameObject.layer == _ragdollLayer)
            {
                TakeDamage(other.rigidbody);
            }
        }

        private void Kill(Vector3 force)
        {
            StateMachine.SetState<EGStateDead>(true).ApplyKnockback(force, ragdollPrefab);
        }

        public void Load()
        {
            Agent.Warp(_startPosition);
            transform.rotation = _startRotation;

            IsDead = false;
        }

        private void OnDrawGizmos()
        {
#if UNITY_EDITOR
            if (StateMachine?.CurrentState != null)
            {
                float maxDistance = 40f;
                if (Camera.current != null)
                {
                    var style = new GUIStyle(EditorStyles.boldLabel);
                    style.fontSize = 24;
                    
                    float distance = Vector3.Distance(Camera.current.transform.position, transform.position);
                    if (distance <= maxDistance)
                    {
                        Handles.Label(transform.position + Vector3.up * 2f, StateMachine.CurrentState.GetType().Name, style);
                    }
                }
            }
#endif
        }

        public void ImportSetData(string objectName, XElement elem)
        {
            if (objectName == "eFighterTutorial")
                type = EggFighterType.Tutorial;

            bool onlyPlayerAttack = HE1Helper.GetBool(elem, "OnlyPlayerAttack");
            float radiusActive = HE1Helper.GetFloat(elem, "RadiusActive");
            float radiusAttack = HE1Helper.GetFloat(elem, "RadiusAttack");
            
            var sensor = GetComponentInChildren<VisionSensor>();
            sensor.SetRadius(Mathf.Sqrt(radiusActive));
            punchRadius = Mathf.Sqrt(radiusAttack);
            followPlayer = !onlyPlayerAttack;
        }
    }
}