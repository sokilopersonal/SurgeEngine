using System.Xml.Linq;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.States.Characters.Sonic.SubStates;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Gameplay.Inputs;
using SurgeEngine.Source.Code.Infrastructure.Custom;
using SurgeEngine.Source.Code.Tools;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public abstract class JumpPanelBase : StageObject, IHE1Importable
    {
        [SerializeField] protected float impulseOnNormal = 30;
        [SerializeField] protected float impulseOnBoost = 30;
        [SerializeField] protected float outOfControl = 0.5f;
        [SerializeField] private Collider collision;

        protected virtual Vector3 StartPosition => transform.position;

        // Original CObjJumpBoard requires the player's velocity along the launch
        // direction to exceed this value (dot product gates in the hit handler).
        private const float MinApproachDot = 10f;

        protected void Launch(CharacterBase context, float pitch)
        {
            bool boosted = false;
            if (context.StateMachine.GetState(out FBoost boost))
            {
                if (boost != null)
                {
                    boosted = boost.Active;
                }
            }

            Vector3 impulse = Utility.GetImpulseWithPitch(-transform.forward, transform.right, pitch,
                !boosted ? impulseOnNormal : impulseOnBoost);

            float approachDot = Vector3.Dot(impulse.normalized, context.Kinematics.Velocity);
            if (approachDot <= MinApproachDot)
                return;

            if (boosted)
                context.Effects.JumpDeluxEffect.Toggle(true);

            var disableCollision = new DisableCollision<FStateJumpPanel>();

            context.transform.forward = Vector3.Cross(-transform.right, Vector3.up);
            context.Kinematics.Rigidbody.linearVelocity = impulse;

            disableCollision.Disable(context, collision);

            var jumpPanelState = context.StateMachine.GetState<FStateJumpPanel>();
            jumpPanelState.SetDelux(boosted);
            jumpPanelState.SetKeepVelocity(outOfControl);
            context.StateMachine.SetState<FStateJumpPanel>(true);
            
            context.Kinematics.MoveToPosition(context.Kinematics.Rigidbody, StartPosition, context.Kinematics.Rigidbody.linearVelocity);

            if (outOfControl > 0) context.Flags.AddFlag(new Flag(FlagType.OutOfControl, outOfControl));

            Rumble.Vibrate(0.3f, 0.4f);
        }

        protected void DrawAnimatedFlightPoint(Vector3 startPosition, Vector3 impulse, Color color)
        {
#if UNITY_EDITOR
            if (impulse.sqrMagnitude <= 0f)
                return;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float flightTime = GetTrajectoryDuration(startPosition, impulse);
            float cycle = flightTime + 0.5f;
            float time = (float)(EditorApplication.timeSinceStartup % cycle);

            if (time > flightTime)
                return;

            Vector3 point = startPosition + impulse * time + Vector3.down * (0.5f * gravity * time * time);

            Gizmos.color = color;
            Gizmos.DrawSphere(point, 0.18f);
            Gizmos.DrawWireSphere(point, 0.3f);

            SceneView.RepaintAll();
#endif
        }

#if UNITY_EDITOR
        private static float GetTrajectoryDuration(Vector3 startPosition, Vector3 velocity)
        {
            const float timeStep = 0.05f;
            const int trajectoryPoints = 256;

            Trajectory.Calculate(startPosition, velocity, velocity.magnitude, timeStep, trajectoryPoints,
                Physics.gravity, out Vector3[] positions, out _);

            int layerMask = 1 << LayerMask.NameToLayer("Default");
            for (int i = 0; i < positions.Length - 1; i++)
            {
                if (Physics.Linecast(positions[i], positions[i + 1], out _, layerMask, QueryTriggerInteraction.Ignore))
                    return (i + 1) * timeStep;
            }

            return trajectoryPoints * timeStep;
        }
#endif

        public virtual void ImportSetData(string objectName, XElement elem)
        {
            impulseOnNormal = HE1Helper.GetFloat(elem, "ImpulseSpeedOnNormal");
            impulseOnBoost = HE1Helper.GetFloat(elem, "ImpulseSpeedOnBoost");
            outOfControl = HE1Helper.GetFloat(elem, "OutOfControl");
        }
    }
}