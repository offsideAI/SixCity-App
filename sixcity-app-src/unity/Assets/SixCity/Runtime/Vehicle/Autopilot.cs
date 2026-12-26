using SixCity.Core;
using UnityEngine;

namespace SixCity.Vehicle
{
    /// <summary>Drives the real cart along a route through the normal controls. Used by tests and scripted device runs.</summary>
    public sealed class Autopilot
    {
        readonly Route route;
        readonly float side;
        public float Progress { get; private set; }
        public bool Done => Progress > route.Length - 6;

        public Autopilot(Vector3[] points, float side = 1.7f) { route = new Route(points); this.side = side; }

        public void Tick(Cart cart, float pace = 1)
        {
            Progress = Mathf.Max(Progress, route.Project(cart.transform.position));
            var ahead = Progress + 5 + Mathf.Abs(cart.Speed) * .55f;
            Vector3 a = route.At(ahead), b = route.At(ahead + 1.5f);
            var right = Vector3.Cross(Vector3.up, (b - a).normalized);
            var to = a + right * side - cart.transform.position;
            var angle = Vector3.SignedAngle(Quaternion.Euler(0, cart.Yaw, 0) * Vector3.forward, new Vector3(to.x, 0, to.z), Vector3.up);
            Controls.Scripted = true;
            Controls.Now = new DriveInput { steer = Mathf.Clamp(angle / 22f, -1, 1), drive = Done ? -1 : pace * Mathf.Lerp(1, .4f, Mathf.Abs(angle) / 45f) };
        }
    }
}
