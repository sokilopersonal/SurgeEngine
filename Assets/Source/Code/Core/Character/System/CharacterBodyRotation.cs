using UnityEngine;

namespace SurgeEngine.Source.Code.Core.Character.System
{
    /// <summary>
    /// Handles character body rotation logic
    /// </summary>
    public class CharacterBodyRotation
    {
        private readonly CharacterBase _character;
        private const float SpeedThreshold = 3.5f;
        private const float VelocityBlendMultiplier = 8f;
        private const float InputThresholdSqr = 0.02f * 0.02f;
        private const float MinVectorSqr = 0.0001f;

        public CharacterBodyRotation(CharacterBase character)
        {
            _character = character;
        }

        /// <summary>
        /// Rotates body based on velocity direction
        /// </summary>
        public void RotateBody(Vector3 normal)
        {
            Vector3 safeNormal = GetSafeNormal(normal);
            Vector3 velOnPlane = Vector3.ProjectOnPlane(_character.Kinematics.Velocity, safeNormal);

            if (velOnPlane.sqrMagnitude > MinVectorSqr)
            {
                Quaternion targetRotation = Quaternion.LookRotation(velOnPlane.normalized, safeNormal);
                _character.Kinematics.Rigidbody.MoveRotation(targetRotation);
            }
        }

        /// <summary>
        /// Rotates body with advanced input and velocity blending
        /// </summary>
        public void RotateBody(Vector3 vector, Vector3 normal, float angleDelta = 1200f)
        {
            var kinematics = _character.Kinematics;
            var rb = kinematics.Rigidbody;

            Vector3 safeNormal = GetSafeNormal(normal);
            Quaternion currentRot = rb.rotation;

            Quaternion normalAlignedRot = Quaternion.FromToRotation(currentRot * Vector3.up, safeNormal) * currentRot;
            Vector3 currentForward = GetPlanarDirection(normalAlignedRot * Vector3.forward, safeNormal, normalAlignedRot * Vector3.right);

            Vector3 currentVelocity = Vector3.ProjectOnPlane(vector, safeNormal);
            float currentSpeed = currentVelocity.magnitude;

            Vector3 inputDir = kinematics.GetInputDir();
            Vector3 desiredDir = inputDir.sqrMagnitude > InputThresholdSqr
                ? GetPlanarDirection(inputDir, safeNormal, currentForward)
                : currentForward;

            Vector3 targetDir = CalculateTargetDirection(desiredDir, currentVelocity, currentSpeed, safeNormal);
            float rotSpeed = CalculateRotationSpeed(angleDelta, currentSpeed);

            Quaternion targetRot = Quaternion.LookRotation(targetDir, safeNormal);
            Quaternion finalRot = Quaternion.RotateTowards(normalAlignedRot, targetRot, rotSpeed * Time.deltaTime);
            rb.MoveRotation(finalRot);
        }

        /// <summary>
        /// Rotates character to face velocity direction
        /// </summary>
        public void VelocityRotation(Vector3 vel)
        {
            if (vel.sqrMagnitude <= MinVectorSqr)
                return;

            var rb = _character.Kinematics.Rigidbody;
            Vector3 velDir = vel.normalized;
            float dot = Vector3.Dot(velDir, Vector3.up);

            if (Mathf.Abs(dot) >= 0.99f)
            {
                Quaternion currentRot = rb.rotation;
                Quaternion upAlignment = Quaternion.FromToRotation(currentRot * Vector3.up, velDir) * currentRot;
                rb.MoveRotation(upAlignment);
                return;
            }

            Vector3 left = Vector3.Cross(velDir, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(velDir, left).normalized;
            rb.MoveRotation(Quaternion.LookRotation(forward, velDir));
        }

        public bool AlignToUpOverTime(float deltaTime, ref float remainingTime)
        {
            var rb = _character.Kinematics.Rigidbody;
            Quaternion currentRot = rb.rotation;
            Vector3 currentUp = currentRot * Vector3.up;

            if (Vector3.Angle(currentUp, Vector3.up) < 0.1f)
            {
                remainingTime = 0f;
                return true;
            }

            float t = 1f;
            if (remainingTime > 0f)
            {
                t = Mathf.Clamp01(deltaTime / remainingTime);
                remainingTime = Mathf.Max(0f, remainingTime - deltaTime);
            }

            Vector3 newUp = Vector3.Slerp(currentUp, Vector3.up, t).normalized;
            Vector3 newForward = GetPlanarDirection(currentRot * Vector3.forward, newUp, currentRot * Vector3.right);

            rb.MoveRotation(Quaternion.LookRotation(newForward, newUp));
            return remainingTime <= 0f;
        }

        private Vector3 CalculateTargetDirection(Vector3 desiredDir, Vector3 currentVelocity, float currentSpeed, Vector3 normal)
        {
            if (currentSpeed <= SpeedThreshold || currentVelocity.sqrMagnitude <= MinVectorSqr)
                return desiredDir;

            Vector3 velDir = currentVelocity.normalized;
            float blend = CalculateVelocityBlendFactor(currentSpeed);
            float signedAngle = Vector3.SignedAngle(desiredDir, velDir, normal);

            return (Quaternion.AngleAxis(signedAngle * blend, normal) * desiredDir).normalized;
        }

        private float CalculateVelocityBlendFactor(float currentSpeed)
        {
            float topSpeed = _character.Config.topSpeed;
            if (topSpeed <= SpeedThreshold)
                return 1f;

            float normalizedSpeed = (currentSpeed - SpeedThreshold) / (topSpeed - SpeedThreshold);
            return Mathf.Clamp01(normalizedSpeed * VelocityBlendMultiplier);
        }

        private float CalculateRotationSpeed(float angleDelta, float currentSpeed)
        {
            float t = Mathf.InverseLerp(SpeedThreshold, _character.Config.topSpeed, currentSpeed);
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            float rotationMultiplier = Mathf.Lerp(1f, 0.5f, smooth);

            return angleDelta * rotationMultiplier;
        }

        private static Vector3 GetSafeNormal(Vector3 normal)
        {
            return normal.sqrMagnitude > MinVectorSqr ? normal.normalized : Vector3.up;
        }

        private static Vector3 GetPlanarDirection(Vector3 vector, Vector3 normal, Vector3 fallback)
        {
            Vector3 projected = Vector3.ProjectOnPlane(vector, normal);
            if (projected.sqrMagnitude > MinVectorSqr)
                return projected.normalized;

            Vector3 fallbackProjected = Vector3.ProjectOnPlane(fallback, normal);
            if (fallbackProjected.sqrMagnitude > MinVectorSqr)
                return fallbackProjected.normalized;

            Vector3 ortho = Vector3.Cross(normal, Vector3.right);
            if (ortho.sqrMagnitude <= MinVectorSqr)
                ortho = Vector3.Cross(normal, Vector3.forward);

            return ortho.normalized;
        }
    }
}
