using System.Xml.Linq;
using FMODUnity;
using SurgeEngine.Source.Code.Core.Character.States;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Tools;
using UnityEngine;

namespace SurgeEngine.Source.Code.Gameplay.CommonObjects.Mobility
{
    public class SpringPole : StageObject, IHE1Importable
    {
        // Original CObjJumpPole adds these bases to the AddMin/AddMaxVelocity object parameters.
        private const float BaseMinSpeed = 20f;
        private const float BaseMaxSpeed = 30f;
        private const float CooldownTime = 0.2f;

        [SerializeField] private float addMinVelocity;
        [SerializeField] private float addMaxVelocity;
        [SerializeField] private Transform pole;
        [SerializeField] private Transform point;
        [SerializeField] private Animator animator;
        [SerializeField] private EventReference soundEffect;

        private float _cooldownTimer;

        private void Awake()
        {
            pole.localEulerAngles = new Vector3(90, 0, 0);
        }

        private void Update()
        {
            _cooldownTimer -= Time.deltaTime;
        }

        public override void OnEnter(Collider msg, CharacterBase context)
        {
            if (_cooldownTimer > 0f)
                return;

            Vector3 localVelocity = transform.InverseTransformDirection(context.Kinematics.Velocity);
            float along = Mathf.Abs(localVelocity.y);
            float bend = Mathf.Abs(localVelocity.z);
            float t = along + bend > 0f ? along / (along + bend) : 0f;

            if (t >= 0.8f)
                animator.Play("Large", 0, 0);
            else if (t >= 0.6f)
                animator.Play("Medium", 0, 0);
            else
                animator.Play("Small", 0, 0);

            RuntimeManager.PlayOneShot(soundEffect, transform.position);

            context.StateMachine.GetState<FStateSpecialJump>().SetSpecialData(new SpecialJumpData(SpecialJumpType.Spring, transform, 0)).SetKeepVelocity(0);
            context.StateMachine.SetState<FStateSpecialJump>(true);

            float finalSpeed = Mathf.Lerp(addMinVelocity + BaseMinSpeed, addMaxVelocity + BaseMaxSpeed, t);
            context.Kinematics.Rigidbody.linearVelocity = transform.up * finalSpeed;
            _cooldownTimer = CooldownTime;
        }

        public void ImportSetData(string objectName, XElement elem)
        {
            addMinVelocity = HE1Helper.GetFloat(elem, "AddMinVelocity", 0f);
            addMaxVelocity = HE1Helper.GetFloat(elem, "AddMaxVelocity", 0f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            
            Vector3 velocity = point.up * (addMaxVelocity + BaseMaxSpeed);
            Vector3 currentPos = point.position;
            float timeStep = 0.1f;
            int segments = 32;

            for (int i = 0; i < segments; i++)
            {
                float t = timeStep * i;
                Vector3 gravity = Physics.gravity * t;
                Vector3 nextPos = point.position + velocity * t + 0.5f * gravity * t;

                Gizmos.DrawLine(currentPos, nextPos);
                currentPos = nextPos;

                // Stop drawing if trajectory goes below starting point
                if (nextPos.y < point.position.y)
                    break;
            }
        }
    }
}