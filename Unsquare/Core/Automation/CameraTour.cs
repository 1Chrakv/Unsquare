using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace Unsquare.Core.Automation
{
    /// <summary>
    /// A camera path through waypoints, each leg taking the same share of the tour. Played per frame, not per second,
    /// so every perf run renders exactly the same views whatever its frame rate.
    /// </summary>
    public sealed class CameraTour
    {
        private readonly CameraWaypoint[] _waypoints;

        public CameraTour(IReadOnlyList<CameraWaypoint> waypoints)
        {
            if (waypoints == null || waypoints.Count < 2)
                throw new ArgumentException("A tour needs at least two waypoints.", nameof(waypoints));
            _waypoints = new CameraWaypoint[waypoints.Count];
            for (int i = 0; i < waypoints.Count; i++)
                _waypoints[i] = waypoints[i];
        }

        /// <summary>The view at <paramref name="t"/> (0 = first waypoint, 1 = last); yaw turns the short way round.</summary>
        public CameraWaypoint At(float t)
        {
            var legs = _waypoints.Length - 1;
            var position = math.clamp(t, 0f, 1f) * legs;
            var leg = math.min((int)position, legs - 1);
            var s = position - leg;
            var a = _waypoints[leg];
            var b = _waypoints[leg + 1];
            var turn = (b.Yaw - a.Yaw) % 360f;
            if (turn > 180f)
                turn -= 360f;
            else if (turn < -180f)
                turn += 360f;
            return new CameraWaypoint(math.lerp(a.Pivot, b.Pivot, s), a.Yaw + turn * s,
                math.lerp(a.Pitch, b.Pitch, s), math.lerp(a.Distance, b.Distance, s));
        }
    }
}
