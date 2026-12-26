using SixCity.Core;
using UnityEngine;

namespace SixCity.Vehicle
{
    /// <summary>Chase view with a gentle lag, a driver's-seat view, a free photo camera, and scripted shots.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public static CameraRig Current { get; private set; }
        public bool allowSeat = true;
        Camera cam;
        Vector3 pos;
        float yaw, look, tilt, dist = 5.4f, photoYaw, photoPitch;
        bool seat, scripted, snap = true;
        Vector3 shotPos, shotLook; float shotFov;

        void Awake() { Current = this; cam = GetComponent<Camera>(); seat = SaveGame.Current.data.seatView && allowSeat; }
        void OnDestroy() { if (Current == this) Current = null; }

        public bool Seat => seat;
        public void Shot(Vector3 p, Vector3 lookAt, float fov) { scripted = true; shotPos = p; shotLook = lookAt; shotFov = fov; }
        public void Release(bool cut = false) { scripted = false; snap = cut; if (!cut) { pos = transform.position; yaw = transform.eulerAngles.y; } }

        void LateUpdate()
        {
            var cart = Cart.Current;
            var dt = Time.deltaTime;
            if (scripted)
            {
                transform.position = shotPos;
                transform.rotation = Quaternion.LookRotation(shotLook - shotPos);
                cam.fieldOfView = shotFov;
                return;
            }
            if (!cart) return;
            if (Game.Panel == Panel.Photo) { Photo(dt); return; }
            if (Controls.Now.view && allowSeat && Game.CanDrive) { seat = !seat; snap = true; SaveGame.Current.data.seatView = seat; SaveGame.Current.Write(); }

            var t = cart.transform;
            var calm = SaveGame.Current.data.reduceMotion;
            look = Mathf.Lerp(look, Controls.Now.look.x * 110f, 1 - Mathf.Exp(-5 * dt));
            tilt = Mathf.Lerp(tilt, Controls.Now.look.y * 25f, 1 - Mathf.Exp(-5 * dt));
            if (seat)
            {
                transform.position = t.TransformPoint(new Vector3(-.25f, 1.48f, -.22f));
                var r = calm ? Quaternion.Euler(0, cart.Yaw, 0) : t.rotation;
                transform.rotation = r * Quaternion.Euler(4 - tilt, look + (calm ? 0 : cart.Steer * 7), 0);
                cam.fieldOfView = 68;
                cam.nearClipPlane = .06f;
                return;
            }
            cam.nearClipPlane = .15f;
            var fast = Mathf.Clamp01(Mathf.Abs(cart.Speed) / 25f);
            dist = Mathf.Lerp(dist, cart.Flying ? 8.2f : 5.4f, 1 - Mathf.Exp(-1.5f * dt));
            yaw = snap ? cart.Yaw : Mathf.LerpAngle(yaw, cart.Yaw, 1 - Mathf.Exp(-(calm ? 7f : 3.6f) * dt));
            var rot = Quaternion.Euler(0, yaw + look, 0);
            var pivot = t.position + Vector3.up * 1.7f;
            var want = pivot + rot * new Vector3(0, (cart.Flying ? 1.9f : 1.05f) - tilt * .06f, -dist);
            // Never look through a wall.
            var dir = want - pivot;
            if (Physics.SphereCast(pivot, .28f, dir.normalized, out var h, dir.magnitude, ~4, QueryTriggerInteraction.Ignore) && h.rigidbody != cart.Body)
                want = pivot + dir.normalized * Mathf.Max(h.distance - .05f, .9f);
            pos = snap ? want : Vector3.Lerp(pos, want, 1 - Mathf.Exp(-14f * dt));
            snap = false;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(t.position + Vector3.up * 1.35f + rot * Vector3.forward * 5f - pos);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 56 + (calm ? 0 : fast * 9), 1 - Mathf.Exp(-3 * dt));
            photoYaw = transform.eulerAngles.y; photoPitch = 0;
        }

        void Photo(float dt)
        {
            var c = Controls.Now;
            photoYaw += (c.look.x + c.steer * .6f) * 70 * dt;
            photoPitch = Mathf.Clamp(photoPitch - c.look.y * 50 * dt, -80, 80);
            transform.rotation = Quaternion.Euler(photoPitch, photoYaw, 0);
            var step = transform.TransformDirection(new Vector3(c.pan.x, 0, c.drive + c.pan.y)) * (9 * dt);
            if (step != Vector3.zero && !Physics.SphereCast(transform.position, .4f, step.normalized, out _, step.magnitude + .1f, ~4, QueryTriggerInteraction.Ignore)
                && (transform.position + step - Cart.Current.transform.position).sqrMagnitude < 60 * 60) transform.position += step;
            cam.fieldOfView = Mathf.Clamp(cam.fieldOfView - c.zoom * 30 * dt, 18, 80);
            pos = transform.position;
        }
    }
}
