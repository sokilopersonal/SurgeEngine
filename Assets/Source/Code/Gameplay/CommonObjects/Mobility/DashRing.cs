using System.Xml.Linq;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.States.Characters.Sonic.SubStates;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Infrastructure.Custom.Drawers;
using SurgeEngine.Source.Code.Tools;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public class DashRing : StageObject, IHE1Importable
    {
        [SerializeField] protected float speed = 30f;
        [SerializeField] protected float keepVelocityDistance = 5f;
        [SerializeField] protected float outOfControl = 0.5f;
        [SerializeField] protected bool cancelBoost;

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);

            if (cancelBoost && context.StateMachine.GetState(out FBoost boost))
            {
                boost.Active = false;
            }

            var dashRingState = context.StateMachine.GetState<FStateDashRing>();
            dashRingState.SetKeepVelocityDistance(keepVelocityDistance);
            dashRingState.Origin = transform.position;
            dashRingState.Direction = -transform.forward;
            context.StateMachine.SetState<FStateDashRing>(true);

            Rigidbody body = context.Kinematics.Rigidbody;
            body.linearVelocity = -transform.forward * speed;
            
            context.Kinematics.MoveToPosition(body, transform.position);
            
            if (outOfControl > 0) context.Flags.AddFlag(new Flag(FlagType.OutOfControl, outOfControl));
        }

        private void OnDrawGizmosSelected()
        {
            TrajectoryDrawer.DrawTrajectory(transform.position,
                -transform.forward, Color.green, speed, keepVelocityDistance + 0.5f);
            DrawAnimatedFlightPoint();
        }

        private void DrawAnimatedFlightPoint()
        {
#if UNITY_EDITOR
            if (speed <= 0f)
                return;

            Vector3 direction = -transform.forward;
            float keepDistance = keepVelocityDistance + 0.5f;
            float keepTime = keepDistance / speed;
            Vector3 releasePosition = transform.position + direction * keepDistance;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float fallTime = GetTrajectoryDuration(releasePosition, direction * speed);

            float flightTime = keepTime + fallTime;
            if (flightTime <= 0f)
                return;

            float cycle = flightTime + 0.5f;
            float time = (float)(EditorApplication.timeSinceStartup % cycle);

            Vector3 point;
            if (time <= keepTime)
            {
                point = transform.position + direction * (speed * time);
            }
            else
            {
                float fallT = time - keepTime;
                point = releasePosition + direction * (speed * fallT) + Vector3.down * (0.5f * gravity * fallT * fallT);
            }

            Gizmos.color = Color.yellow;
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

        public void ImportSetData(string objectName, XElement elem)
        {
            speed = HE1Helper.GetFloat(elem, "FirstSpeed");
            outOfControl = HE1Helper.GetFloat(elem, "OutOfControl");
            keepVelocityDistance = HE1Helper.GetFloat(elem, "KeepVelocityDistance");
            cancelBoost = HE1Helper.GetBool(elem, "m_IsStopBoost");
        }
    }
}