using System;
using System.Xml.Linq;
using DG.Tweening;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Infrastructure.Custom;
using SurgeEngine.Source.Code.Infrastructure.Custom.Drawers;
using SurgeEngine.Source.Code.Tools;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    [SelectionBase]
    public class JumpSelector : StageObject, IHE1Importable
    {
        [SerializeField] private float downShotForce = 10f;
        [SerializeField] private float downShotOutOfControl = 0.5f;
        [SerializeField] private float forwardShotForce = 15f;
        [SerializeField] private float forwardShotOutOfControl = 0.25f;
        [SerializeField] private float upShotForce = 20f;
        [SerializeField] private float upShotOutOfControl = 0.75f;
        [SerializeField] private float upShotPitch;
        [SerializeField] private float inputTime = 0.85f;
        [SerializeField] private JumpSelectorButton button;
        public float DownShotForce => downShotForce;
        public float DownShotOutOfControl => downShotOutOfControl;
        public float ForwardShotForce => forwardShotForce;
        public float ForwardShotOutOfControl => forwardShotOutOfControl;
        public float UpShotForce => upShotForce;
        public float UpShotOutOfControl => upShotOutOfControl;
        public float UpShotPitch => upShotPitch;
        public float InputTime => inputTime;
        public JumpSelectorButton Button => button;
        
        public Action<JumpSelectorResultType> OnJumpSelectorResult;

        private Transform _model;
        private Sequence _sequence;

        private void Awake()
        {
            _model = transform.GetChild(0);
        }

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            var state = context.StateMachine.GetState<FStateJumpSelector>();
            state.AttachJumpSelector(this);
            context.StateMachine.SetState<FStateJumpSelector>();
        }

        public void Rotate(JumpSelectorButton button)
        {
            _sequence?.Kill(true);
            _sequence = DOTween.Sequence();
            float angle = 0;
            switch (button)
            {
                case JumpSelectorButton.A:
                    angle = -90;
                    break;
                case JumpSelectorButton.B:
                    angle = 90;
                    break;
            }

            _sequence.Append(_model.DOLocalRotate(new Vector3(angle, 0, 0), 0.3f));
            _sequence.AppendInterval(0.4f);
            _sequence.Append(_model.DOLocalRotate(new Vector3(0, 0, 0), 0.5f));
        }

        private void OnDrawGizmosSelected()
        {
            // Forward
            TrajectoryDrawer.DrawTrajectory(transform.position, transform.forward, Color.blue, forwardShotForce, forwardShotForce * forwardShotOutOfControl);
            
            // Down
            TrajectoryDrawer.DrawTrajectory(transform.position, -transform.up, Color.red, downShotForce);
            
            // Up
            TrajectoryDrawer.DrawTrajectory(transform.position, Utility.GetImpulseWithPitch(transform.up, transform.right, upShotPitch, upShotForce), Color.green, upShotForce);

            DrawAnimatedFlightPoint(transform.forward * forwardShotForce, forwardShotOutOfControl, Color.cyan);
            DrawAnimatedFlightPoint(-transform.up * downShotForce, downShotOutOfControl, Color.magenta);
            DrawAnimatedFlightPoint(Utility.GetImpulseWithPitch(transform.up, transform.right, upShotPitch, upShotForce), upShotOutOfControl, Color.yellow);
        }

        private void DrawAnimatedFlightPoint(Vector3 velocity, float keepTime, Color color)
        {
#if UNITY_EDITOR
            if (velocity.sqrMagnitude <= 0f)
                return;

            Vector3 startPosition = transform.position;
            Vector3 releasePosition = startPosition + velocity * keepTime;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float fallTime = GetTrajectoryDuration(releasePosition, velocity);

            float flightTime = keepTime + fallTime;
            if (flightTime <= 0f)
                return;

            float cycle = flightTime + 0.5f;
            float time = (float)(EditorApplication.timeSinceStartup % cycle);

            if (time > flightTime)
                return;

            Vector3 point;
            if (time <= keepTime)
            {
                point = startPosition + velocity * time;
            }
            else
            {
                float fallT = time - keepTime;
                point = releasePosition + velocity * fallT + Vector3.down * (0.5f * gravity * fallT * fallT);
            }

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

        public void ImportSetData(string objectName, XElement elem)
        {
            downShotForce = HE1Helper.GetFloat(elem, "DownShotForce");
            downShotOutOfControl = HE1Helper.GetFloat(elem, "DownShotOutOfControl");
            forwardShotForce = HE1Helper.GetFloat(elem, "FrontJumpForce");
            forwardShotOutOfControl = HE1Helper.GetFloat(elem, "FrontJumpOutOfControl");
            upShotForce = HE1Helper.GetFloat(elem, "UpJumpForce");
            upShotOutOfControl = HE1Helper.GetFloat(elem, "UpJumpOutOfControl");
            upShotPitch = HE1Helper.GetFloat(elem, "UpJumpPitch");
            
            int buttonIndex = HE1Helper.GetInt(elem, "SuccessButton");
            bool isQuestion = HE1Helper.GetBool(elem, "IsQuestion");
            if (isQuestion)
            {
                button = JumpSelectorButton.U;
            }
            else
            {
                button = buttonIndex switch
                {
                    2 => JumpSelectorButton.X,
                    1 => JumpSelectorButton.A,
                    0 => JumpSelectorButton.B,
                    _ => button
                };
            }
        }
    }

    public enum JumpSelectorResultType
    {
        Start,
        OK,
        Wrong,
        Fall
    }
    
    public enum JumpSelectorButton
    {
        A,
        X,
        B,
        U
    }
}