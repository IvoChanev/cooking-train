using UnityEngine;

namespace CookingTrain
{
    /// <summary>Notices when the local player is wedged and puts them back somewhere they can walk. Also behind "I am stuck" in the pause menu.</summary>
    public class Footing
    {
        /// <summary>Name of the shapes that hold back people and nothing else.</summary>
        public const string KeepOff = "Keep off";
        const float Radius = .24f, Foot = .38f, Head = 1.72f;
        static readonly Collider[] near = new Collider[24]; static readonly RaycastHit[] rays = new RaycastHit[24];
        readonly Transform body; Vector3 safe; bool hasSafe; float safeClock, jam, inside, hang, blocked, high; Vector3 from, anchor, before; float lastY; int walls, way = -1;
        public Footing(Transform t) { body = t; from = t.position; lastY = t.position.y; }

        /// <summary>True when caught in mid-air between things, where a jump should work even though nothing is underfoot.</summary>
        public bool Hanging => hang > .2f;

        static bool Solid(Collider c, Transform me) => c != null && !c.isTrigger && !(me != null && c.transform.IsChildOf(me));
        /// <summary>True when a standing person overlaps nothing at this spot.</summary>
        public static bool Clear(Vector3 p, Transform me, float r = Radius)
        {
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * (.08f + r), p + Vector3.up * (Head - r), r, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(near[i], me)) return false; return true;
        }
        /// <summary>How many of eight directions have room for a step from here.</summary>
        public static int Exits(Vector3 p, Transform me, float step = .3f)
        {
            int open = 0;
            for (int d = 0; d < 8; d++)
            {
                var dir = Quaternion.Euler(0, d * 45, 0) * Vector3.forward; bool hit = false;
                int n = Physics.CapsuleCastNonAlloc(p + Vector3.up * (Foot + Radius), p + Vector3.up * (Head - Radius), Radius, dir, rays, step, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (Solid(rays[i].collider, me)) { hit = true; break; } if (!hit) open++;
            }
            return open;
        }
        static bool Ground(Vector3 p, Transform me, float reach, out Vector3 at)
        {
            at = p; float best = reach; int n = Physics.SphereCastNonAlloc(p + Vector3.up * .5f, .15f, Vector3.down, rays, reach + .5f, ~0, QueryTriggerInteraction.Ignore); bool ok = false;
            for (int i = 0; i < n; i++) if (Solid(rays[i].collider, me) && rays[i].distance > 0 && rays[i].distance < best + .35f && rays[i].normal.y > .7f) { best = rays[i].distance - .35f; at = new Vector3(p.x, rays[i].point.y + .04f, p.z); ok = true; }
            return ok;
        }

        /// <summary>Call after moving. Returns true, with a spot to go to, when the player cannot get out alone.</summary>
        public bool Tick(float dt, bool grounded, Vector3 push, bool drifting, out Vector3 rescue)
        {
            var p = body.position; rescue = p; bool pushing = push.sqrMagnitude > .5f; if (Tried(dt, p, push, pushing && !drifting)) return Out(out rescue);
            hang = !grounded && Mathf.Abs(p.y - lastY) < .004f ? hang + dt : 0; lastY = p.y;
            // Nothing in a carriage is meant to be stood on above a bench.
            bool up = TrainLayout.CarAt(p) >= 0 && p.y > TrainLayout.FloorY + .6f; high = up && (grounded || hang > 0) ? high + dt : up ? high : 0; if (high > .8f && pushing) return Out(out rescue);
            safeClock += dt;
            if (safeClock > .4f && grounded && !drifting && !up) { safeClock = 0; if (Clear(p, body) && Exits(p, body) >= 4) { safe = p; hasSafe = true; } }
            // Deep inside something solid, whatever the player does.
            inside = Clear(p, body, .14f) ? 0 : inside + dt;
            // Or pushing for a second without getting anywhere, with no way open.
            if (!pushing || drifting || (p - from).sqrMagnitude > .01f) { jam = 0; from = p; } else jam += dt;
            if (jam > 1f) { jam = 0; if (Exits(p, body, .18f) > 0) { from = p; return inside > .7f && Out(out rescue); } return Out(out rescue); }
            return inside > .7f && Out(out rescue);
        }

        /// <summary>True once the player has pushed back and forth and side to side and moved nowhere. In a corner or a narrow aisle one of those always works.</summary>
        bool Tried(float dt, Vector3 p, Vector3 push, bool pushing)
        {
            if ((p - anchor).sqrMagnitude > .06f) { anchor = p; walls = 0; }
            int d = pushing ? Mathf.RoundToInt(Mathf.Atan2(push.x, push.z) * Mathf.Rad2Deg / 45f) & 7 : -1; float moved = new Vector2(p.x - before.x, p.z - before.z).magnitude; before = p;
            if (d != way) { way = d; blocked = 0; return false; } if (d < 0) return false;
            blocked = moved < push.magnitude * dt * .08f ? blocked + dt : 0; if (blocked < .22f) return false; walls |= 1 << d;
            int axes = 0; for (int i = 0; i < 4; i++) if ((walls >> i & 1) != 0 && (walls >> (i + 4) & 1) != 0) axes++; return axes >= 2;
        }

        public bool Out(out Vector3 rescue)
        {
            inside = jam = hang = blocked = high = 0; walls = 0; var p = body.position; bool aboard = TrainLayout.OnTrain(p);
            if (hasSafe && TrainLayout.OnTrain(safe) == aboard && (safe - p).sqrMagnitude < 36f && Clear(safe, body)) { rescue = safe; return true; }
            if (aboard) { int car = Mathf.Max(0, System.Array.FindIndex(TrainLayout.CarZ0, z => p.z >= z - 1.1f)); for (int i = 0; i < 40; i++) { var q = new Vector3((i % 4 - 1.5f) * .15f, TrainLayout.FloorY + .05f, Mathf.Clamp(p.z, TrainLayout.CarZ0[car] + .6f, TrainLayout.CarZ1[car] - .6f) + (i % 2 == 0 ? 1 : -1) * (i / 4) * .35f); if (TrainLayout.CarAt(q) == car && Clear(q, body) && Exits(q, body) >= 3) { rescue = q; return true; } } }
            for (int ring = 1; ring < 14; ring++) for (int a = 0; a < 12; a++)
            {
                var q = p + Quaternion.Euler(0, a * 30, 0) * Vector3.forward * (ring * .3f) + Vector3.up * .3f;
                if (Ground(q, body, 2.5f, out var g) && TrainLayout.OnTrain(g) == aboard && Clear(g, body) && Exits(g, body) >= 4) { rescue = g; return true; }
            }
            rescue = TrainLayout.SpawnPoint(0); return true;
        }

        public void Moved() { inside = jam = hang = blocked = high = 0; walls = 0; anchor = before = body.position; from = body.position; lastY = from.y; }
        public void Forget() { hasSafe = false; Moved(); }
    }
}
