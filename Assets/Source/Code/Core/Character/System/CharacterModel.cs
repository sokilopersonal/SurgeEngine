using System.Collections;
using System.Collections.Generic;
using SurgeEngine.Source.Code.Core.Character.States;
using UnityEngine;

namespace SurgeEngine.Source.Code.Core.Character.System
{
    public class CharacterModel : CharacterComponent
    {
        [SerializeField] private CapsuleCollider collision;
        public CapsuleCollider Collision => collision;
        private float _collisionStartHeight;
        private float _collisionStartRadius;

        private bool _isAirRestoring;
        private float _restoreTimer;
        private bool _isUpRestoring;
        private float _upRestoreTimer;

        private bool _isWallFlipping;
        private float _wallFlipElapsed;
        private float _wallFlipDuration;
        private Quaternion _wallFlipStartRot;
        private Vector3 _wallFlipFallbackForward;
        
        private Vector3 _normal;
        private Vector3 _normalVelocity;

        private CharacterBodyRotation _bodyRotation;

        [Header("Invincibility Blink")]
        [SerializeField] private float blinkInterval = 0.08f;

        private readonly Dictionary<Renderer, bool> _blinkRenderers = new();
        private bool _blinkVisible = true;
        private bool _wasInvincible;

        private void Awake()
        {
            _collisionStartHeight = Collision.height;
            _collisionStartRadius = Collision.radius;
            _normal = Vector3.up;
            
            Collision.excludeLayers |= LayerMask.GetMask("Collision"); // TODO: Move collision to kinematics
            
            _bodyRotation = new CharacterBodyRotation(Character);
            CacheRenderers();
        }

        private void CacheRenderers()
        {
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                _blinkRenderers[renderer] = renderer.enabled;

            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                _blinkRenderers[renderer] = renderer.enabled;
        }

        private void Update()
        {
            bool invincible = Character.Flags.HasFlag(FlagType.Invincible);

            if (invincible)
            {
                bool visible = Mathf.FloorToInt(Time.time / blinkInterval) % 2 == 0;
                if (visible != _blinkVisible)
                    SetRenderersVisible(visible);
            }
            else if (_wasInvincible)
            {
                SetRenderersVisible(true);
            }

            _wasInvincible = invincible;
        }

        private void SetRenderersVisible(bool visible)
        {
            foreach (var pair in _blinkRenderers)
                pair.Key.enabled = visible ? pair.Value : false;

            _blinkVisible = visible;
        }

        private void OnDisable()
        {
            if (!_blinkVisible)
                SetRenderersVisible(true);
        }

        private void FixedUpdate()
        {
            if (_isWallFlipping)
            {
                if (Character.StateMachine.CurrentState is not FStateAir)
                {
                    _isWallFlipping = false;
                }
                else
                {
                    _wallFlipElapsed += Time.fixedDeltaTime;
                    float t = _wallFlipDuration > 0f ? Mathf.Clamp01(_wallFlipElapsed / _wallFlipDuration) : 1f;
                    float easedT = EaseInOutCubic(t);

                    Vector3 targetForward = Vector3.ProjectOnPlane(Character.Kinematics.Velocity, Vector3.up);
                    if (targetForward.sqrMagnitude <= 0.0001f)
                        targetForward = _wallFlipFallbackForward;

                    Quaternion targetRot = Quaternion.LookRotation(targetForward.normalized, Vector3.up);
                    Quaternion baseRot = Quaternion.Slerp(_wallFlipStartRot, targetRot, easedT);
                    Quaternion flipRot = baseRot * Quaternion.AngleAxis(-360f * easedT, Vector3.right);
                    Character.Rigidbody.MoveRotation(flipRot);

                    if (t >= 1f)
                    {
                        _isWallFlipping = false;
                    }
                }
            }

            var previousState = Character.StateMachine.PreviousState;
            bool isObject = previousState is FStateObject;
            if (isObject && previousState is IWallJumpDetect { WallDetected: false })
            {
                if (_isAirRestoring)
                {
                    _bodyRotation.VelocityRotation(Character.Kinematics.Velocity.normalized);
                    _restoreTimer -= Time.fixedDeltaTime;

                    if (_restoreTimer <= 0)
                    {
                        _restoreTimer = 0;
                        _isAirRestoring = false;
                        _isUpRestoring = true;
                        _upRestoreTimer = 0.4f;
                    }
                }
                else if (_isUpRestoring)
                {
                    bool isComplete = _bodyRotation.AlignToUpOverTime(Time.fixedDeltaTime, ref _upRestoreTimer);
                    if (isComplete)
                    {
                        _isUpRestoring = false;
                        _upRestoreTimer = 0;
                    }
                }
            }
            else
            {
                _isAirRestoring = false;
                _isUpRestoring = false;
                _restoreTimer = 0;
                _upRestoreTimer = 0;
            }
            
            _normal = Vector3.SmoothDamp(_normal, Character.Kinematics.Normal, ref _normalVelocity, 0.02f, Character.Kinematics.Speed * 0.77f, Time.fixedDeltaTime);
        }
        
        public void RotateBody()
        {
            _bodyRotation.RotateBody(_normal);
        }

        public void RotateBody(Vector3 vector, float angleDelta = 25f)
        {
            if (_isAirRestoring || _isUpRestoring || _isWallFlipping)
                return;
            
            _bodyRotation.RotateBody(vector, _normal, angleDelta * Mathf.Rad2Deg);
        }

        public void VelocityRotation(Vector3 vel)
        {
            _bodyRotation.VelocityRotation(vel);
        }

        /// <summary>
        /// Sets the collision parameters for the actor
        /// </summary>
        public void SetCollisionParam(float height, float vertical, float radius = 0)
        {
            if (height != 0 || vertical != 0 || radius != 0)
            {
                Collision.height = height;
                Collision.radius = radius;
                Collision.center = new Vector3(0, vertical, 0);
            }
        }

        /// <summary>
        /// Sets the collision to lower level (sitting, crawling, etc.)
        /// </summary>
        public void SetLowerCollision()
        {
            Collision.height = 0.3f;
            Collision.radius = 0.15f;
            Collision.center = new Vector3(0, -0.5f, 0);
        }

        /// <summary>
        /// Sets the collision to default
        /// </summary>
        public void ResetCollisionToDefault()
        {
            Collision.height = _collisionStartHeight;
            Collision.radius = _collisionStartRadius;
            Collision.center = new Vector3(0, -0.25f, 0);
        }

        public void StartAirRestore(float time)
        {
            _isAirRestoring = true;
            _restoreTimer = time;
        }

        public void StopAirRestore()
        {
            _isAirRestoring = false;
            _isUpRestoring = false;
            _restoreTimer = 0;
            _upRestoreTimer = 0;
        }

        public void StartWallFlip(float duration = 1f)
        {
            _isWallFlipping = true;
            _wallFlipElapsed = 0f;
            _wallFlipDuration = duration;
            _wallFlipStartRot = Character.Rigidbody.rotation;

            Vector3 fallback = Vector3.ProjectOnPlane(_wallFlipStartRot * Vector3.forward, Vector3.up);
            if (fallback.sqrMagnitude <= 0.0001f)
                fallback = Vector3.ProjectOnPlane(-(_wallFlipStartRot * Vector3.up), Vector3.up);
            _wallFlipFallbackForward = fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public void StopWallFlip()
        {
            _isWallFlipping = false;
            _wallFlipElapsed = 0f;
        }

        public void DisableCollision(float time) => StartCoroutine(DisableCollisionRoutine(time));
        
        private IEnumerator DisableCollisionRoutine(float time)
        {
            Collision.enabled = false;
            yield return new WaitForSeconds(time);
            Collision.enabled = true;
        }
    }
}