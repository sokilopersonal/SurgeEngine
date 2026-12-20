using SurgeEngine.Source.Code.Core.Character.States.BaseStates;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility;
using UnityEngine;

namespace SurgeEngine.Source.Code.Core.Character.States
{
    public class FStateReactionPlateJump : FStateAirObject
    {
        private ReactionPlateJumpInfo _info;
        private float _timer;
        private float _jumpDuration;
        private bool _qteShown;

        private Vector3 _endPosition;

        public FStateReactionPlateJump(CharacterBase owner) : base(owner)
        {
        }

        public override void OnEnter()
        {
            base.OnEnter();

            Kinematics.IsKinematic = true;
            Kinematics.ResetVelocity();
            
            _timer = 0;
            _qteShown = false;

            float distance = Vector3.Distance(_info.start, _endPosition);
            _jumpDuration = _info.duration > 0f ? _info.duration : distance / ReactionPlate.Velocity;
            
            var dir = (_endPosition - _info.start).normalized;
            Rigidbody.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, Vector3.up));
        }

        public override void OnExit()
        {
            base.OnExit();

            Kinematics.IsKinematic = false;
        }

        public override void OnTick(float dt)
        {
            base.OnTick(dt);

            var target = _info.target;
            
            _timer += dt;

            // Original: the prompt appears when the remaining flight time falls
            // to the target plate's PreAcceptingTime (checked every tick here,
            // instead of a timer based on a fraction of the flight).
            if (!_qteShown && target.Type == ReactionPlateType.Plate &&
                _jumpDuration - _timer <= target.PreAcceptingTime)
            {
                _qteShown = true;
                target.BeginQTEWindow();
            }

            if (_timer >= _jumpDuration)
            {
                Rigidbody.MovePosition(_endPosition);

                if (target.Type == ReactionPlateType.Plate)
                {
                    StateMachine.SetState<FStateReactionPlate>();
                    target.PerformTrickContact(Character);
                
                    var nextTarget = target.Target;
                    if (nextTarget != null)
                    {
                        Rigidbody.rotation = Quaternion.LookRotation(target.transform.up);
                    
                        var dirToNext = Vector3.ProjectOnPlane(
                            nextTarget.transform.position - target.transform.position,
                            Vector3.up
                        ).normalized;

                        var characterRight = Rigidbody.transform.right;
                        var dot = Vector3.Dot(dirToNext, characterRight);
            
                        var animator = Animation.StateAnimator;
                        if (dot < 0f)
                            animator.TransitionToState("ReactionPlate_R", 0.1f);
                        else if (dot > 0f)
                            animator.TransitionToState("ReactionPlate_L", 0.1f);
                    }
                    else
                    {
                        StateMachine.SetState<FStateAir>();
                    }
                }
                else if (target.Type == ReactionPlateType.End)
                {
                    Rigidbody.linearVelocity = Kinematics.Velocity;
                    StateMachine.SetState<FStateAir>();
                }
                
                return;
            }
    
            Vector3 targetPosition;

            if (_info.duration > 0f)
            {
                targetPosition = _info.start + _info.velocity * _timer
                    + Vector3.down * (0.5f * _info.gravity * _timer * _timer);
            }
            else
            {
                float t = _timer / _jumpDuration;

                targetPosition = Vector3.Lerp(_info.start, _endPosition, t);

                float height = 2f;
                float heightOffset = Mathf.Sin(t * Mathf.PI) * height;

                float yOffset = Mathf.Lerp(0, _endPosition.y - _info.start.y, t);

                targetPosition.y = _info.start.y + yOffset + heightOffset;
            }

            Rigidbody.MovePosition(targetPosition);
        }

        public ReactionPlate TargetPlate => _info.target;

        public void SetInfo(ReactionPlateJumpInfo info)
        {
            _info = info;
            
            var targetTransform = _info.target.transform;
            _endPosition = targetTransform.position - targetTransform.forward + targetTransform.up * 1.225f;
        }
    }

    public readonly struct ReactionPlateJumpInfo
    {
        public readonly Vector3 start;
        public readonly ReactionPlate target;
        public readonly Vector3 velocity;
        public readonly float duration;
        public readonly float gravity;

        public ReactionPlateJumpInfo(Vector3 start, ReactionPlate target)
        {
            this.start = start;
            this.target  = target;
            velocity = Vector3.zero;
            duration = 0f;
            gravity = ReactionPlate.ReactionJumpGravity;
        }

        public ReactionPlateJumpInfo(Vector3 start, ReactionPlate target, Vector3 velocity, float duration, float gravity)
        {
            this.start = start;
            this.target  = target;
            this.velocity = velocity;
            this.duration = duration;
            this.gravity = gravity;
        }
    }
}