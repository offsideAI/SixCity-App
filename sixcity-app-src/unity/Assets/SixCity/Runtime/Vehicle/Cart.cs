using SixCity.Core;
using SixCity.World;
using UnityEngine;

namespace SixCity.Vehicle
{
    /// <summary>The golf cart: arcade driving on four suspension rays, and folding-rotor flight. It cannot flip.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Cart : MonoBehaviour
    {
        [Header("Wheels")]
        public float topSpeed = 11.1f, reverseSpeed = 4f, acceleration = 4.2f, braking = 11f, grip = 9f, turn = 1.55f;
        public float restLength = .42f, spring = 62f, damping = 9f;
        [Header("Flight")]
        public float cruise = 25f, climb = 12f, glide = 2.2f, sink = 9f, ceiling = 600f, flightTurn = .95f;

        static readonly Vector3[] Corner = { new(-.52f, .55f, .86f), new(.52f, .55f, .86f), new(-.52f, .55f, -.76f), new(.52f, .55f, -.76f) };
        const float WheelRadius = .23f;

        public static Cart Current { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Flying { get; private set; }
        public bool Landing { get; private set; }
        public bool Held { get; private set; }
        public bool Grounded { get; private set; }
        public float Speed { get; private set; }            // along the nose, m/s
        public float Steer { get; private set; }
        public float Throttle { get; private set; }
        public float Yaw { get; private set; }
        public float Altitude => transform.position.y;
        public readonly float[] wheelDrop = new float[4];

        Vector3 up = Vector3.up;
        float bank, pitch, resetAt;
        int falls;
        public int Falls => falls;

        void Awake()
        {
            Current = this;
            Body = GetComponent<Rigidbody>();
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Yaw = transform.eulerAngles.y;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        void Update()
        {
            if (Held || !Game.CanDrive) return;
            if (Controls.Now.fly) ToggleFlight();
            if (Controls.Now.reset && Time.time > resetAt) { resetAt = Time.time + 1; ResetToRoad(); }
        }

        public void ToggleFlight()
        {
            if (!Flying)
            {
                Flying = true; Landing = false;
                Body.useGravity = false;
                var v = Body.linearVelocity; v.y = 5; Body.linearVelocity = v;
                Game.Play("rotor_start");
                if (!SaveGame.Current.data.flownOnce) { SaveGame.Current.data.flownOnce = true; SaveGame.Current.Write(); }
            }
            else Landing = !Landing;
        }

        void TouchDown()
        {
            Flying = Landing = false;
            Body.useGravity = true;
            Game.Play("land");
        }

        /// <summary>Puts the cart somewhere exactly, at rest.</summary>
        public void Place(Vector3 pos, float yaw, bool flying = false)
        {
            Yaw = yaw; Flying = flying; Landing = false; up = Vector3.up; bank = pitch = Speed = 0;
            Body.useGravity = !flying;
            Body.position = transform.position = pos;
            Body.rotation = transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (Body.isKinematic) return;
            Body.linearVelocity = flying ? transform.forward * cruise * .6f : Vector3.zero;
            Body.angularVelocity = Vector3.zero;
        }

        /// <summary>A held cart ignores physics; scenes move it with Place.</summary>
        public void Hold(bool on)
        {
            if (Held == on) return;
            Held = on;
            if (on) { Body.linearVelocity = Vector3.zero; Body.isKinematic = true; }
            else Body.isKinematic = false;
        }

        public void ResetToRoad()
        {
            if (!CityMap.Current.NearestRoad(transform.position, out var road, out var p, out var along, 3)) return;
            var side = Vector3.Cross(Vector3.up, along) * Mathf.Min(road.curb * .4f, 2.2f);
            if (Vector3.Dot(along, transform.forward) < 0) { along = -along; side = -side; }
            Place(Ground(p + side) + Vector3.up * .5f, Quaternion.LookRotation(along).eulerAngles.y);
            Game.Play("reset");
        }

        /// <summary>The street surface under a map point, ignoring anything overhead.</summary>
        public static Vector3 Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 3.5f, Vector3.down, out var h, 40, ~4, QueryTriggerInteraction.Ignore) ? h.point : p;

        void FixedUpdate()
        {
            if (Held) { Speed = 0; return; }
            var dt = Time.fixedDeltaTime;
            // The ground under a tile that is still loading is not there yet, so wait for it.
            var ready = !Streamer.Current || Flying || Streamer.Current.ReadyAt(transform.position);
            if (Body.isKinematic == ready) Body.isKinematic = !ready;
            if (!ready) return;

            var active = Game.CanDrive;
            var input = active ? Controls.Now : default;
            Steer = Mathf.MoveTowards(Steer, Mathf.Clamp(input.steer, -1, 1), dt * 5f);
            Throttle = Mathf.MoveTowards(Throttle, Mathf.Clamp(input.drive, -1, 1), dt * 6f);
            if (Flying) Fly(dt, active); else Drive(dt, active);

            if (transform.position.y < -4f) { falls++; Debug.LogWarning($"[SixCity] fell through at {transform.position}"); ResetToRoad(); }
        }

        void Drive(float dt, bool active)
        {
            int hits = 0;
            var normal = Vector3.zero;
            for (var i = 0; i < 4; i++)
            {
                var o = transform.TransformPoint(Corner[i]);
                var reach = restLength + WheelRadius;
                if (Physics.Raycast(o, -transform.up, out var h, reach + .12f, ~4, QueryTriggerInteraction.Ignore))
                {
                    hits++;
                    normal += h.normal;
                    var x = reach - h.distance;
                    var v = Vector3.Dot(Body.GetPointVelocity(o), transform.up);
                    Body.AddForceAtPosition(transform.up * Mathf.Max(0, x * spring - v * damping), o, ForceMode.Acceleration);
                    wheelDrop[i] = Mathf.Lerp(wheelDrop[i], h.distance - WheelRadius, .4f);
                }
                else wheelDrop[i] = Mathf.Lerp(wheelDrop[i], restLength, .2f);
            }
            Grounded = hits >= 2;

            var vel = Body.linearVelocity;
            var fwd = transform.forward;
            Speed = Vector3.Dot(vel, fwd);
            if (Grounded)
            {
                var a = 0f;
                if (!active) a = -Mathf.Clamp(Speed / dt, -braking, braking);
                else if (Throttle > .02f) a = Speed < -.2f ? braking : Speed < topSpeed * Throttle ? acceleration * Mathf.Lerp(1.5f, .35f, Speed / topSpeed) : -1.5f;
                else if (Throttle < -.02f) a = Speed > .3f ? braking * Throttle : Speed > reverseSpeed * Throttle ? -acceleration * .6f : 0;
                else a = -Mathf.Clamp(Speed / dt, -1.8f, 1.8f);
                var side = Vector3.Dot(vel, transform.right);
                // Hold the cart on slopes instead of letting gravity slide it.
                var slope = Vector3.ProjectOnPlane(Physics.gravity, transform.up);
                Body.AddForce(fwd * a - transform.right * (side * grip) - slope, ForceMode.Acceleration);
                var rate = Steer * turn * Mathf.Clamp(Speed / 4.5f, -1, 1) * Mathf.Lerp(1, .62f, Mathf.Abs(Speed) / topSpeed);
                Yaw += rate * Mathf.Rad2Deg * dt;
                up = Vector3.Slerp(up, normal.normalized, 1 - Mathf.Exp(-9 * dt));
            }
            else up = Vector3.Slerp(up, Vector3.up, 1 - Mathf.Exp(-3 * dt));
            bank = Mathf.Lerp(bank, 0, .2f); pitch = Mathf.Lerp(pitch, 0, .2f);
            Body.MoveRotation(Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Yaw, 0));
        }

        float perched, hop;
        void Fly(float dt, bool active)
        {
            Grounded = false;
            for (var i = 0; i < 4; i++) wheelDrop[i] = Mathf.Lerp(wheelDrop[i], restLength * .8f, .1f);
            var vel = Body.linearVelocity;
            var low = Physics.Raycast(transform.position + Vector3.up * .5f, Vector3.down, out var under, 14f, ~4, QueryTriggerInteraction.Ignore);
            var height = low ? under.distance - .5f : 99f;

            var want = Landing || !active ? 0 : Throttle < -.3f ? cruise * .35f : cruise;
            if (height < 6 && Throttle <= 0) want = Mathf.Min(want, 7f);
            var rise = Landing ? -Mathf.Min(sink, Mathf.Max(height * 1.1f, 1.2f)) : !active ? 0 : Throttle > .02f ? climb * Throttle : Throttle < -.02f ? Mathf.Lerp(-glide, -sink, -Throttle) : -glide;
            if (height < 8 && rise < 0) rise = Mathf.Max(rise, -Mathf.Max(height * .9f, 1.2f));
            if (Altitude > ceiling - 30 && rise > 0) rise *= Mathf.Clamp01((ceiling - Altitude) / 30);

            var flat = Quaternion.Euler(0, Yaw, 0);
            var target = flat * Vector3.forward * want + Vector3.up * rise;
            // Coming down half on a ledge, the cart would hang there for good: it lifts off, moves on a little and tries again.
            perched = Landing && vel.sqrMagnitude < .1f ? perched + dt : 0;
            if (perched > 1) { perched = 0; hop = 1.4f; }
            if (hop > 0) { hop -= dt; if (Landing) target = flat * Vector3.forward * 7f + Vector3.up * 2f; }
            // Buildings push the cart away softly, more so the closer it gets.
            for (var i = 0; i < 8; i++)
            {
                var dir = flat * Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                var reach = i == 0 ? 26f : i is 1 or 7 ? 15f : 8f;
                if (!Physics.Raycast(transform.position + Vector3.up, dir, out var h, reach, ~4, QueryTriggerInteraction.Ignore)) continue;
                var k = 1 - h.distance / reach;
                target += new Vector3(h.normal.x, 0, h.normal.z) * (k * k * 34f);
                if (i == 0) target += Vector3.up * (k * 7f);
            }
            Body.AddForce(Vector3.ClampMagnitude((target - vel) * 1.9f, 22f), ForceMode.Acceleration);
            Speed = Vector3.Dot(vel, flat * Vector3.forward);
            Yaw += Steer * flightTurn * Mathf.Rad2Deg * dt * Mathf.Clamp01(.4f + Speed / cruise);
            bank = Mathf.Lerp(bank, -Steer * 24f, 1 - Mathf.Exp(-3.5f * dt));
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-vel.y * 1.1f + Speed * .16f, -14, 14), 1 - Mathf.Exp(-3f * dt));
            up = Vector3.up;
            Body.MoveRotation(Quaternion.Euler(pitch, Yaw, bank));
            if (height < .75f && vel.y <= .3f && (Landing || Throttle <= 0) && under.normal.y > .8f) TouchDown();
        }
    }
}
