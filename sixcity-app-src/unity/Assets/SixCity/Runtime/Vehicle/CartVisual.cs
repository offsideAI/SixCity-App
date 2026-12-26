using SixCity.Core;
using UnityEngine;

namespace SixCity.Vehicle
{
    /// <summary>Moves the cart's parts: wheels, steering wheel, folding arms and fans.</summary>
    public sealed class CartVisual : MonoBehaviour
    {
        public Transform[] wheels, arms, fans;
        public Transform steering;
        public Light headlights;
        Cart cart;
        Vector3[] wheelRest, armRest;
        Quaternion[] armOpen, armFolded;
        Quaternion steeringRest;
        float spin, open, fan, fanSpeed;

        void Awake()
        {
            cart = GetComponentInParent<Cart>();
            if (headlights) headlights.enabled = Game.Night;
            wheelRest = new Vector3[wheels.Length];
            for (var i = 0; i < wheels.Length; i++) wheelRest[i] = wheels[i].localPosition;
            armRest = new Vector3[arms.Length];
            armOpen = new Quaternion[arms.Length]; armFolded = new Quaternion[arms.Length];
            for (var i = 0; i < arms.Length; i++)
            {
                armOpen[i] = arms[i].localRotation;
                var p = arms[i].localPosition;
                armFolded[i] = Quaternion.Euler(0, -165f * Mathf.Sign(p.x) * Mathf.Sign(p.z), 0) * armOpen[i];
                armRest[i] = p;
            }
            steeringRest = steering.localRotation;
        }

        void LateUpdate()
        {
            var dt = Time.deltaTime;
            spin += cart.Speed / .23f * Mathf.Rad2Deg * dt * (cart.Flying ? 0 : 1);
            for (var i = 0; i < wheels.Length; i++)
            {
                wheels[i].localPosition = wheelRest[i] + Vector3.up * Mathf.Clamp(cart.restLength * .77f - cart.wheelDrop[i], -.12f, .1f);
                wheels[i].localRotation = Quaternion.Euler(0, i < 2 ? cart.Steer * 28f : 0, 0) * Quaternion.Euler(spin % 360, 0, 0);
            }
            steering.localRotation = steeringRest * Quaternion.AngleAxis(cart.Steer * 95f, new Vector3(0, .788f, -.616f));
            open = Mathf.MoveTowards(open, cart.Flying ? 1 : 0, dt * 1.6f);
            var k = Mathf.SmoothStep(0, 1, open);
            for (var i = 0; i < arms.Length; i++)
            {
                arms[i].localRotation = Quaternion.Slerp(armFolded[i], armOpen[i], k);
                // The left pair folds on top of the right pair.
                arms[i].localPosition = armRest[i] + Vector3.up * (armRest[i].x < 0 ? (1 - k) * .15f : 0);
            }
            fanSpeed = Mathf.MoveTowards(fanSpeed, cart.Flying ? 2300 : 0, dt * 1800);
            fan = (fan + fanSpeed * dt) % 360;
            for (var i = 0; i < fans.Length; i++) fans[i].localRotation = Quaternion.Euler(0, i % 2 == 0 ? fan : -fan, 0);
        }
    }
}
