using System.Xml.Linq;
using FMODUnity;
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
    public class Spring : StageObject, IHE1Importable
    {
        [SerializeField] protected float speed = 30f;
        [SerializeField] protected float keepVelocityDistance = 5;
        [SerializeField] protected float outOfControl = 0.5f;
        [SerializeField] protected bool cancelBoost;
        [SerializeField] protected bool isTo3D;
        [SerializeField] protected bool isWallWalk;
        [SerializeField] private bool hasBase;
        [SerializeField] private EventReference sound;
        [SerializeField] private GameObject baseModel;
        public float Speed => speed;
        public virtual float KeepVelocityDistance => keepVelocityDistance;
        public bool IsWallWalk => isWallWalk;
        public virtual Vector3 Direction => transform.up;

        public virtual bool ShouldSnap => true;

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);

            Launch(context);
        }

        protected virtual void Launch(CharacterBase context)
        {
            var springState = context.StateMachine.GetState<FStateSpring>();
            if (springState.SpringObject == this) return;

            if (cancelBoost && context.StateMachine.GetState(out FBoost boost)) 
                boost.Active = false;
            
            springState.SetKeepVelocityDistance(keepVelocityDistance);
            springState.SetSpringObject(this);
            context.StateMachine.SetState<FStateSpring>();
            
            if (ShouldSnap) Snap(context);
            
            if (outOfControl > 0) context.Flags.AddFlag(new Flag(FlagType.OutOfControl, outOfControl));
            
            RuntimeManager.PlayOneShot(sound, transform.position);

            if (context.Kinematics.Mode.ModeSide != null)
            {
                if (isTo3D)
                {
                    context.Kinematics.Mode.Set2DMode(null);
                    context.Kinematics.Mode.SetForwardMode(null);
                    context.Kinematics.Mode.SetDashPath(null);
                }
            }
        }

        private void Snap(CharacterBase context)
        {
            context.Kinematics.MoveToPosition(context.Kinematics.Rigidbody, transform.position);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            EditorApplication.delayCall += () =>
            {
                if (baseModel)
                    baseModel.SetActive(hasBase);
            };
        }
#endif

        private void OnDrawGizmosSelected()
        {
            TrajectoryDrawer.DrawTrajectory(transform.position, Direction, Color.green, speed, keepVelocityDistance);
            DrawAnimatedFlightPoint(transform.position);
        }

        protected void DrawAnimatedFlightPoint(Vector3 startPosition, bool stopAtCollision = true)
        {
#if UNITY_EDITOR
            if (speed <= 0f)
                return;

            Vector3 direction = Direction.normalized;
            float keepTime = keepVelocityDistance > 0f ? keepVelocityDistance / speed : 0f;
            Vector3 releasePosition = startPosition + direction * keepVelocityDistance;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float fallTime;
            if (stopAtCollision)
            {
                fallTime = GetTrajectoryDuration(releasePosition, direction * speed);
            }
            else
            {
                float upVelocity = direction.y * speed;
                float releaseHeight = direction.y * keepVelocityDistance;
                float discriminant = upVelocity * upVelocity + 2f * gravity * releaseHeight;
                fallTime = discriminant > 0f ? (upVelocity + Mathf.Sqrt(discriminant)) / gravity : 0f;
            }

            float flightTime = keepTime + fallTime;
            if (flightTime <= 0f)
                return;

            float cycle = flightTime + 0.5f;
            float time = (float)(EditorApplication.timeSinceStartup % cycle);

            Vector3 point;
            if (time <= keepTime)
            {
                point = startPosition + direction * (speed * time);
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
        protected static float GetTrajectoryDuration(Vector3 startPosition, Vector3 velocity)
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
            speed = HE1Helper.GetFloat(elem, "FirstSpeed");
            keepVelocityDistance = HE1Helper.GetFloat(elem, "KeepVelocityDistance");
            outOfControl = HE1Helper.GetFloat(elem, "OutOfControl");
            isTo3D = HE1Helper.GetBool(elem, "m_IsTo3D");
            cancelBoost = HE1Helper.GetBool(elem, "m_IsStopBoost");
            hasBase = HE1Helper.GetBool(elem, "HasBase");
        }
    }
}