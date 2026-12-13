using System.Collections.Generic;
using FMODUnity;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.States.Characters.Sonic;
using SurgeEngine.Source.Code.Core.Character.States.Characters.Sonic.SubStates;
using SurgeEngine.Source.Code.Core.Character.System;
using UnityEngine;

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Environment
{
    public class WaterSurface : StageObject
    {
        [Header("Water")]
        [SerializeField] private float minimumSpeed = 20f;
        [SerializeField, Range(0, 1f)] private float resistance = 0.7f;
        [SerializeField, Range(0, 1f)] private float underwaterResistance = 0.45f;
        public float MinimumSpeed => minimumSpeed;

        [Header("Particles")] 
        [SerializeField] private ParticleSystem splash;
        [SerializeField] private ParticleSystem runSplash;
        private ParticleSystem _currentRunSplash;

        private static readonly Dictionary<CharacterBase, HashSet<WaterSurface>> ActiveSurfaces = new();

        private bool _isInWater;
        private CharacterBase _character;
        private Rigidbody _cRigidbody;
        private Collider _collider;
        private int _waterLayerMask;
        private Vector3 _contactPoint;
        private bool _isUnderwater;
        private bool _isRunning;
        private float _lastDetachTime = -1f;
        
        private EventReference _splashSound;
        private const string SplashEventPath = "event:/CommonObjects/WaterSplash";

        private void Awake()
        {
            _splashSound = RuntimeManager.PathToEventReference(SplashEventPath);
            _collider = GetComponent<Collider>();

            int waterLayer = LayerMask.NameToLayer("WaterCollision");
            if (waterLayer != -1)
            {
                gameObject.layer = waterLayer;
            }
            _waterLayerMask = 1 << gameObject.layer;

            if (!gameObject.name.Contains("@Water"))
            {
                gameObject.name += "@Water"; // Add water tag
            }
        }

        private void FixedUpdate()
        {
            if (!_isInWater || _character == null || _cRigidbody == null)
            {
                _isRunning = false;
                _isUnderwater = false;
                return;
            }

            Vector3 fullVelocity = _cRigidbody.linearVelocity;
            Vector3 horizontalVelocity = new Vector3(fullVelocity.x, 0f, fullVelocity.z);
            float speed = horizontalVelocity.magnitude;
            float surfaceY = _collider != null ? _collider.bounds.max.y : _contactPoint.y;
            float delta = _cRigidbody.transform.position.y - surfaceY;

            _isUnderwater = delta <= -0.5f;
            _isRunning = speed > minimumSpeed && !_isUnderwater;

            if (_currentRunSplash)
            {
                if (_isRunning)
                {
                    if (!_currentRunSplash.isPlaying)
                        _currentRunSplash.Play(true);
                    _currentRunSplash.transform.localPosition = new Vector3(0, -0.75f, 1);
                }
                else if (_currentRunSplash.isPlaying)
                {
                    _currentRunSplash.Stop(true);
                }
            }

            Vector3 counterForce;
            if (!_isUnderwater)
            {
                counterForce = horizontalVelocity.sqrMagnitude > 0.0001f
                    ? horizontalVelocity.normalized * (speed * resistance * Time.fixedDeltaTime)
                    : Vector3.zero;
            }
            else
            {
                Vector3 clampedVel = new Vector3(fullVelocity.x, Mathf.Min(fullVelocity.y, 0f), fullVelocity.z);
                counterForce = clampedVel * (underwaterResistance * Time.fixedDeltaTime);
            }

            if (_character.StateMachine.CurrentState is IWaterMaintainSpeed
                || (_character.StateMachine.GetState(out FBoost boost) && boost.Active))
            {
                counterForce = Vector3.zero;
            }

            _cRigidbody.linearVelocity -= counterForce;

            if (!_isUnderwater)
            {
                bool insideCollider = _collider != null && _collider.bounds.Contains(_cRigidbody.position);
                if (!insideCollider)
                {
                    var currentState = _character.StateMachine.CurrentState;
                    bool isJumping = currentState is FStateJump;
                    bool onWaterSurface = !isJumping && Physics.Raycast(
                        _cRigidbody.position,
                        Vector3.down,
                        _character.Config.castDistance,
                        _waterLayerMask,
                        QueryTriggerInteraction.Collide);

                    if (!onWaterSurface)
                    {
                        Detach(_character);
                    }
                }
            }
        }

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);

            if (context.StateMachine.CurrentState is FStateJump && context.Kinematics.VerticalVelocity.y > 0f)
                return;

            Attach(msg.ClosestPoint(context.transform.position), context);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent(out CharacterBase character))
            {
                Detach(character);
            }
        }

        public void Attach(Vector3 point, CharacterBase context)
        {
            if (context == null) return;
            if (Time.time - _lastDetachTime < 0.15f) return;

            if (_character == context)
            {
                _contactPoint = point;
                return;
            }

            if (_character == null)
            {
                _character = context;
                _cRigidbody = context.Rigidbody;
                _isInWater = true;
                _contactPoint = point;

                RuntimeManager.PlayOneShot(_splashSound, _contactPoint);

                Vector3 splashPoint = _contactPoint;
                splashPoint.y -= 0.75f;
                if (Mathf.Abs(_character.Kinematics.VerticalVelocity.y) > 8) SpawnSplash(splashPoint);

                DestroyRunSplash();
                if (runSplash)
                    _currentRunSplash = Instantiate(runSplash, _cRigidbody.transform);

                RegisterSurface(context, this);
            }
        }

        public void Detach(CharacterBase character)
        {
            if (!_isInWater || character == null || _character != character)
                return;

            Vector3 splashPoint = character.Rigidbody.position;
            splashPoint.y -= 0.75f;
            if (Mathf.Abs(character.Kinematics.VerticalVelocity.y) > 8) SpawnSplash(splashPoint);

            RuntimeManager.PlayOneShot(_splashSound, character.Rigidbody.position);

            UnregisterSurface(character, this);

            _cRigidbody = null;
            _character = null;
            _isInWater = false;
            _isRunning = false;
            _isUnderwater = false;
            _lastDetachTime = Time.time;

            DestroyRunSplash();
        }

        private static void RegisterSurface(CharacterBase character, WaterSurface surface)
        {
            if (!ActiveSurfaces.TryGetValue(character, out var set))
            {
                set = new HashSet<WaterSurface>();
                ActiveSurfaces[character] = set;
            }

            if (set.Add(surface))
            {
                character.Flags.AddFlag(FlagType.OnWater);
            }
        }

        private static void UnregisterSurface(CharacterBase character, WaterSurface surface)
        {
            if (!ActiveSurfaces.TryGetValue(character, out var set))
            {
                character.Flags.RemoveFlag(FlagType.OnWater);
                return;
            }

            set.Remove(surface);
            if (set.Count == 0)
            {
                ActiveSurfaces.Remove(character);
                character.Flags.RemoveFlag(FlagType.OnWater);
            }
        }

        private void DestroyRunSplash()
        {
            if (_currentRunSplash)
            {
                _currentRunSplash.Stop(true);
                Destroy(_currentRunSplash.gameObject, 1f);
            }
        }

        private void SpawnSplash(Vector3 splashPoint)
        {
            var instance = Instantiate(splash, splashPoint, splash.transform.rotation);
            Destroy(instance.gameObject, 2f);
        }

        private void OnDisable()
        {
            if (_isInWater && _character != null)
            {
                Detach(_character);
            }
        }

        private void OnDestroy()
        {
            if (_isInWater && _character != null)
            {
                Detach(_character);
            }
            RuntimeManager.StudioSystem.setParameterByName("Underwater", 0);
        }

        private void OnDrawGizmos()
        {
            if (_cRigidbody)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(_contactPoint, 0.2f);
            }
        }
    }
    
    /// <summary>
    /// Interface for player states that maintain water speed.
    /// </summary>
    public interface IWaterMaintainSpeed { }
}