using SurgeEngine.Source.Code.Gameplay.CommonObjects;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility.Rails;
using SurgeEngine.Source.Code.Infrastructure.Config.Sonic;
using UnityEngine;
using UnityEngine.Splines;
using Zenject;

namespace SurgeEngine.Source.Code.Core.Character.System
{
    public class HomingTargetDetector : MonoBehaviour
    {
        [SerializeField] private HomingConfig config;
        [SerializeField] private bool drawGizmos;

        [Inject] private CharacterBase _character;

        public HomingTarget Target { get; private set; }

        private readonly Collider[] _colliders = new Collider[64];

        private void FixedUpdate()
        {
            if (!_character.Kinematics.InAir || _character.Flags.HasFlag(FlagType.OutOfControl))
            {
                Target = null;
                return;
            }

            Target = FindHomingTarget(
                config.findDistance,
                config.findAngle,
                config.mask,
                _character.Config.castLayer
            );
        }

        private HomingTarget FindHomingTarget(float radius, float angle, LayerMask mask, LayerMask blockMask)
        {
            mask |= _character.Config.railMask;
            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, _colliders, mask, QueryTriggerInteraction.Collide);

            HomingTarget bestTarget = null;
            float bestDistance = Mathf.Infinity;
            float minDot = Mathf.Cos(angle * 0.5f * Mathf.Deg2Rad);

            Vector3 forwardFlat = transform.forward;
            forwardFlat.y = 0f;
            forwardFlat.Normalize();

            for (int i = 0; i < hitCount; i++)
            {
                var col = _colliders[i];
                if (col == null) continue;

                HomingTarget target;
                Vector3 targetPos = col.transform.position;

                if (col.TryGetComponent(out Rail rail))
                {
                    var railTarget = rail.HomingTarget ?? rail.GetComponentInChildren<HomingTarget>();
                    if (railTarget == null) continue;

                    Vector3 playerPos = transform.position + transform.forward * radius / 2;
                    var sample = rail.Data.EvaluateNearest(playerPos);

                    Vector3 endTargetPos = sample.Position + sample.Up * (rail.Radius + 0.5f);
                    targetPos = endTargetPos;

                    railTarget.transform.position = Vector3.Lerp(railTarget.transform.position, targetPos, 32 * Time.fixedDeltaTime);
                    target = railTarget;
                }
                else if (!col.TryGetComponent(out target))
                {
                    continue;
                }

                Vector3 dir = targetPos - transform.position;
                Vector3 dirFlat = new Vector3(dir.x, 0f, dir.z).normalized;

                Vector3 dirNorm = dir.normalized;
                float verticalDot = Mathf.Abs(Vector3.Dot(dirNorm, Vector3.up));
                if (verticalDot > 0.7f) continue;

                float dot = Vector3.Dot(forwardFlat, dirFlat);
                if (dot < minDot) continue;

                float dist = dir.magnitude;
                if (dist < bestDistance && !Physics.Linecast(transform.position, targetPos + Vector3.up * 0.5f, blockMask))
                {
                    bestDistance = dist;
                    bestTarget = target;
                }
            }

            global::System.Array.Clear(_colliders, 0, hitCount);
            return bestTarget;
        }
        
        private void OnDrawGizmos()
        {
            if (!drawGizmos) return;
            
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(Vector3.zero, config.findDistance);
            
            Vector3 forward = Vector3.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 rightBoundary = Quaternion.Euler(0f, config.findAngle * 0.5f, 0f) * forward;
            Vector3 leftBoundary = Quaternion.Euler(0f, -config.findAngle * 0.5f, 0f) * forward;

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(Vector3.zero, Vector3.zero + rightBoundary * config.findDistance);
            Gizmos.DrawLine(Vector3.zero, Vector3.zero + leftBoundary * config.findDistance);
        }
    }
}