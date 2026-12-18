using Unity.Mathematics;

namespace Unsquare.Core.Automation
{
    /// <summary>An orbit camera view: the point it circles, yaw and pitch in degrees and its distance in metres.</summary>
    public readonly struct CameraWaypoint
    {
        public CameraWaypoint(float3 pivot, float yaw, float pitch, float distance)
        {
            Pivot = pivot;
            Yaw = yaw;
            Pitch = pitch;
            Distance = distance;
        }

        public float3 Pivot { get; }
        public float Yaw { get; }
        public float Pitch { get; }
        public float Distance { get; }
    }
}
