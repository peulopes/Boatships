using UnityEngine;

namespace Boatships
{
    /// <summary>A ship mover that other hulls can crash into: it reports where it is heading and accepts a shove.</summary>
    public interface IShipCrashBody
    {
        /// <summary>Velocity the helm is driving the ship at, flat on the sea (world metres per second).</summary>
        Vector3 PlanarVelocity { get; }

        /// <summary>Pushes the ship by <paramref name="worldOffset"/> on its next physics step and keeps
        /// <paramref name="speedKept"/> (0..1) of its way.</summary>
        void Shove(Vector3 worldOffset, float speedKept);
    }
}
