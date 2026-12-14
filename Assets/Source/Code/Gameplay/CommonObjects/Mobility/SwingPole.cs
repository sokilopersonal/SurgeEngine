using SurgeEngine.Source.Code.Core.Character.States.Characters.Sonic;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Infrastructure.Custom.Drawers;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public class SwingPole : StageObject
    {
        [SerializeField] private float shotVelSuccess = 17;
        [SerializeField] private float shotVelFail = 10;
        [SerializeField] private Transform grip;
        [SerializeField] private bool trail2D;
        
        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);

            float lookDot = Vector3.Dot(context.Kinematics.Velocity, transform.forward);
            
            context.Rigidbody.position = grip.position;
            context.Effects.SwingTrail.trail2D = trail2D;

            if (lookDot < 0f)
                grip.localEulerAngles = new Vector3(grip.localEulerAngles.x, 180, grip.localEulerAngles.z);
            else
                grip.localEulerAngles = new Vector3(grip.localEulerAngles.x, 0, grip.localEulerAngles.z);

            context.transform.rotation = grip.rotation;

            var state = context.StateMachine.GetState<FStateSwingJump>();
            state.successVel = shotVelSuccess;
            state.failVel = shotVelFail;

            context.StateMachine.GetState<FStateSwing>().poleGrip = grip;
            context.StateMachine.SetState<FStateSwing>();
        }

        private void OnDrawGizmosSelected()
        {
            TrajectoryDrawer.DrawTrajectory(transform.position, (transform.up + transform.forward).normalized, Color.green, shotVelSuccess);
            TrajectoryDrawer.DrawTrajectory(transform.position, (transform.up + transform.forward).normalized, Color.red, shotVelFail);
            DrawAnimatedFlightPoint((transform.up + transform.forward).normalized * shotVelSuccess, Color.yellow);
            DrawAnimatedFlightPoint((transform.up + transform.forward).normalized * shotVelFail, Color.cyan);
        }

        private void DrawAnimatedFlightPoint(Vector3 impulse, Color color)
        {
#if UNITY_EDITOR
            if (impulse.sqrMagnitude <= 0f)
                return;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float flightTime = GetTrajectoryDuration(transform.position, impulse);
            float cycle = flightTime + 0.5f;
            float time = (float)(EditorApplication.timeSinceStartup % cycle);

            if (time > flightTime)
                return;

            Vector3 point = transform.position + impulse * time + Vector3.down * (0.5f * gravity * time * time);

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
    }
}
