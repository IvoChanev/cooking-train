using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// The train never moves: it sits at the origin facing +Z and the world scrolls past it.
    /// Every system that needs to know where a carriage is reads it from here.
    /// </summary>
    public static class TrainLayout
    {
        public const float FloorY = 1.2f, CeilY = 3.9f, HalfW = 1.7f;
        public const int Engine = 0, Kitchen = 1, Sleeper = 2, CarCount = 3;
        public static readonly float[] CarZ0 = { 7f, -5f, -17f };
        public static readonly float[] CarZ1 = { 12f, 5f, -7f };
        public static readonly string[] CarNames = { "Engine", "Kitchen", "Sleeper" };

        public const float RearZ = -19f, FrontZ = 20.4f;
        public const float GapA = 6f, GapB = -6f, GapRear = -18f;
        public const float PlatformTopY = 1.1f, PlatformX = 1.95f;
        /// <summary>Barricades stop the train with this much track left in front of the buffers.</summary>
        public const float BarricadeZ = 25f;
        public static readonly Vector3 GunSeat = new Vector3(0, 4.45f, -12f);

        /// <summary>Carriage index if the point is indoors, otherwise -1.</summary>
        public static int CarAt(Vector3 p)
        {
            if (Mathf.Abs(p.x) > HalfW + 0.08f || p.y < FloorY - 0.25f || p.y > CeilY + 0.05f) return -1;
            for (int i = 0; i < CarCount; i++) if (p.z >= CarZ0[i] - 0.05f && p.z <= CarZ1[i] + 0.05f) return i;
            return -1;
        }

        public static bool OnTrain(Vector3 p) =>
            Mathf.Abs(p.x) < HalfW + 0.2f && p.y > FloorY - 0.3f && p.z > RearZ - 0.2f && p.z < FrontZ;

        public static Vector3 SpawnPoint(int i) => new Vector3(i % 2 == 0 ? -0.35f : 0.35f, FloorY + 0.05f, 2.4f - i * 1.1f);
        public static Vector3 PlatformSpawn(int i) => new Vector3(3.4f, PlatformTopY + 0.05f, 1.5f - i * 1.2f);
    }

    public enum Phase : byte { Depot, Travel, Station, Reward, GameOver }
    public enum EndReason : byte { None, Victory, CrewDead, NoHope, HullLost }
    public enum LifeState : byte { Alive, Downed, Dead }

    public static class Route
    {
        public static readonly string[] Stops = { "Warsaw Depot", "Breslau", "Dresden", "Nuremberg", "Strasbourg", "Lyon", "Marseille" };
        public static int Legs => Stops.Length - 1;
        public static float LegLength(int leg) => 2350f + leg * 130f;
        public static float StopDistance(int stop) { float d = 0; for (int i = 0; i < stop; i++) d += LegLength(i); return d; }
    }
}
