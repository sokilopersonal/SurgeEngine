using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Infrastructure.Custom;
using SurgeEngine.Source.Code.Infrastructure.Custom.Drawers;
using UnityEngine;

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public class JumpPanel3D : JumpPanelBase
    {
        protected override Vector3 StartPosition => transform.position + transform.up * Mathf.Max(transform.localScale.y, 1f);
        private const float Pitch = 30f;
        
        public override void OnEnter(Collider msg, CharacterBase context)
        {
            base.OnEnter(msg, context);
            
            Launch(context, Pitch);
        }

        private void OnDrawGizmosSelected()
        {
            TrajectoryDrawer.DrawTrajectory(StartPosition, Utility.GetImpulseWithPitch(-transform.forward, transform.right, Pitch, impulseOnNormal), Color.green, impulseOnNormal);
            TrajectoryDrawer.DrawTrajectory(StartPosition, Utility.GetImpulseWithPitch(-transform.forward, transform.right, Pitch, impulseOnBoost), Color.blue, impulseOnBoost);
            DrawAnimatedFlightPoint(StartPosition, Utility.GetImpulseWithPitch(-transform.forward, transform.right, Pitch, impulseOnNormal), Color.yellow);
            DrawAnimatedFlightPoint(StartPosition, Utility.GetImpulseWithPitch(-transform.forward, transform.right, Pitch, impulseOnBoost), Color.cyan);
        }
    }
}