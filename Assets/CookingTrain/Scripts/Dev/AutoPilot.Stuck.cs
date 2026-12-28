#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CookingTrain
{
    // Looks for places a player can get into and not out of again.
    public partial class AutoPilot
    {
        UnityEngine.InputSystem.Keyboard board; void Press(params UnityEngine.InputSystem.Key[] k) { UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus; board ??= UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>(); UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(k)); }
        CharacterController body; const float Step = .034f;
        static Vector3Int Cell(Vector3 p) => new(Mathf.RoundToInt(p.x / .2f), Mathf.RoundToInt(p.y / .2f), Mathf.RoundToInt(p.z / .2f));
        /// <summary>Walks or jumps one way with the real body and returns where it comes to rest.</summary>
        Vector3 Act(Vector3 from, int act)
        {
            body.enabled = false; body.transform.position = from; Physics.SyncTransforms(); body.enabled = true; bool jump = act >= 8; var dir = Quaternion.Euler(0, act % 8 * 45, 0) * Vector3.forward * 3.3f; float vy = jump ? PlayerController.JumpSpeed : -2f; int still = 0;
            for (int i = 0; i < 90; i++)
            {
                bool g = body.isGrounded && i > 0; if (g && vy < 0) vy = -2f; vy += PlayerController.Gravity * Step; body.stepOffset = g || i == 0 && !jump ? PlayerController.StepUp : .02f; var before = body.transform.position; body.Move(((i < (jump ? 22 : 3) ? dir : Vector3.zero) + Vector3.up * vy) * Step); if (i >= (jump ? 12 : 3) && body.isGrounded) break;
                still = Mathf.Abs(body.transform.position.y - before.y) < .001f && !body.isGrounded ? still + 1 : 0; if (still > 12) break; if (body.transform.position.y < -.5f) break;
            }
            return body.transform.position;
        }

        IEnumerator Flood(string what, Vector3 start, System.Func<Vector3, bool> inside, System.Func<Vector3, bool> home)
        {
            var at = new Dictionary<Vector3Int, Vector3>(); var back = new Dictionary<Vector3Int, List<Vector3Int>>(); var todo = new Queue<Vector3Int>(); var first = Act(start, 0); at[Cell(first)] = first; todo.Enqueue(Cell(first)); float t = Time.realtimeSinceStartup, frame = t;
            while (todo.Count > 0 && Time.realtimeSinceStartup - t < 75)
            {
                var k = todo.Dequeue(); for (int a = 0; a < 16; a++) { var p = Act(at[k], a); if (!inside(p)) continue; var c = Cell(p); if (!at.ContainsKey(c)) { at[c] = p; todo.Enqueue(c); } if (!back.TryGetValue(c, out var l)) back[c] = l = new(); l.Add(k); }
                if (Time.realtimeSinceStartup - frame > .1f) { yield return null; frame = Time.realtimeSinceStartup; }
            }
            // Everything that can lead home, worked out backwards.
            var good = new HashSet<Vector3Int>(at.Where(k => home(k.Value)).Select(k => k.Key)); var q = new Queue<Vector3Int>(good); int homes = good.Count; while (q.Count > 0) if (back.TryGetValue(q.Dequeue(), out var l)) foreach (var k in l) if (good.Add(k)) q.Enqueue(k);
            var bad = new List<Vector3>(); var rnd = new System.Random(3); int suspects = 0;
            foreach (var k in at.Keys.Where(k => !good.Contains(k)).ToArray())
            {
                suspects++; bool free = false; for (int n = 0; n < 25 && !free; n++) { var p = at[k]; for (int i = 0; i < 12 && !free; i++) { p = Act(p, rnd.Next(16)); free = good.Contains(Cell(p)); } } if (free) good.Add(k); else bad.Add(at[k]);
                if (Time.realtimeSinceStartup - frame > .1f) { yield return null; frame = Time.realtimeSinceStartup; } if (bad.Count > 400) break;
            }
            var groups = bad.GroupBy(p => (Mathf.RoundToInt(p.x / .7f), Mathf.RoundToInt(p.y / .7f), Mathf.RoundToInt(p.z / .7f))).OrderByDescending(g => g.Count());
            Check($"no traps {what}", bad.Count == 0 && todo.Count == 0 && homes > 0, $"{at.Count} places, {homes} home, {suspects} doubtful, {bad.Count} traps, {todo.Count} left, {Time.realtimeSinceStartup - t:0}s");
            foreach (var g in groups.Take(25)) { var p = g.First(); Physics.SyncTransforms(); var hits = Physics.OverlapSphere(p + Vector3.up * .6f, .75f, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(body.transform)).Select(c => c.name + (c is BoxCollider b ? $"[{b.bounds.center:0.00} {b.bounds.size:0.00}]" : "")).Distinct().Take(6); Log($"TRAP {g.Count()} at {p:0.00}: {string.Join(", ", hits)}"); }
        }

        /// <summary>Without the internet a train still leaves, and joining says what is wrong.</summary>
        IEnumerator Offline()
        {
            Session.I.HostOnline(); yield return Until(() => !Session.Working && Me != null && G.IsSpawned, 15, "still hosts a train"); Check("says why", Session.Code == "" && Session.Fallback.StartsWith("No internet"), Session.Fallback); yield return new WaitForSecondsRealtime(.5f);
            Session.I.Leave(); yield return Until(() => Me == null && Session.I != null && GameManager.I != null && !GameManager.I.IsSpawned, 8, "back at the menu"); yield return new WaitForSecondsRealtime(.5f); Session.I.Join("KX7P2M"); yield return Until(() => Session.Notice != "", 15, "joining gives up"); Check("in plain words", Session.Notice.StartsWith("No internet"), Session.Notice); yield return new WaitForSecondsRealtime(1f);
            Check("too short", !Session.I.Join("AB") && Session.Notice.Contains("too short"), Session.Notice); Check("spaces and case do not matter", Session.Tidy(" kx7-p2 m") == "KX7P2M");
        }
        /// <summary>Pictures of everything that shows the code.</summary>
        IEnumerator Codes()
        {
            yield return new WaitForSecondsRealtime(1f); yield return Shot("k1_title"); UIManager.I.TestShow("Join"); yield return new WaitForSecondsRealtime(.3f); yield return Shot("k2_join"); UIManager.I.TestShow("Connecting"); Session.I.HostOnline(); yield return new WaitForSecondsRealtime(1f); yield return Shot("k3_wait"); yield return Until(() => !Session.Working && Me != null, 25, "online"); yield return new WaitForSecondsRealtime(2.5f); yield return Shot("k4_depot"); UIManager.I.TestShow("Pause"); yield return new WaitForSecondsRealtime(.3f); yield return Shot("k5_pause");
        }

        IEnumerator Stuck()
        {
            yield return Host(); G.TestClearAttacks(); body = Me.GetComponent<CharacterController>(); foreach (var d in Door.All) d.Open.Value = true; foreach (var b in Breach.All) b.Open.Value = false; yield return new WaitForSecondsRealtime(.8f);
            // Fixed places the game puts people.
            var spots = Bunk.All.Select(b => (b.name, b.StandPoint)).Append(("ladder", GunLadder.I.StandPoint)).Concat(Enumerable.Range(0, 4).Select(i => ("spawn " + i, TrainLayout.SpawnPoint(i)))).Concat(Interactable.All.OfType<ClimbPoint>().Select(c => (c.name, c.top.position)));
            foreach (var (n, p) in spots) Check("room at " + n, Footing.Clear(p, Me.transform) && Footing.Exits(p, Me.transform) >= 2, $"{p:0.00} exits {Footing.Exits(p, Me.transform)}");
            Ctl.enabled = false; bool part = Arg("-ct-part") == "out"; var climbs = Interactable.All.OfType<ClimbPoint>().Select(c => c.UsePoint).ToArray();
            if (!part) yield return Flood("aboard", TrainLayout.SpawnPoint(0), TrainLayout.OnTrain, p => (p - TrainLayout.SpawnPoint(0)).magnitude < .5f);
            else
            {
                bool Near(Vector3 p) => Mathf.Abs(p.x) < 4f && p.z > -23 && p.z < 24 && p.y > -.4f; bool Aboard(Vector3 p) => TrainLayout.CarAt(p) >= 0 || climbs.Any(c => (c - p - Vector3.up * 1.5f).magnitude < 2f && p.y < .9f);
                yield return Flood("on the ground", new Vector3(3.2f, .1f, 0), p => Near(p) && TrainLayout.CarAt(p) < 0, Aboard);
            }
            Ctl.enabled = true;
        }
        /// <summary>The same around a platform.</summary>
        IEnumerator StuckStation()
        {
            yield return Host(); G.TestClearAttacks(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Distance.Value = Route.StopDistance(1) - 8; yield return Until(() => G.CurPhase.Value == Phase.Station, 15, "station"); body = Me.GetComponent<CharacterController>(); foreach (var d in Door.All) d.Open.Value = true; yield return new WaitForSecondsRealtime(1.5f);
            for (int i = 0; i < 4; i++) { var p = TrainLayout.PlatformSpawn(i); Check("room on the platform " + i, Footing.Clear(p, Me.transform) && Footing.Exits(p, Me.transform) >= 3, $"{p:0.00}"); }
            Ctl.enabled = false; Time.timeScale = .02f; yield return Flood("at the station", TrainLayout.PlatformSpawn(0), p => p.x > -4f && p.x < 7.5f && p.z > -22 && p.z < 23 && p.y > -.4f && TrainLayout.CarAt(p) < 0, p => (p - TrainLayout.PlatformSpawn(0)).magnitude < .6f || p.y < .9f && Interactable.All.OfType<ClimbPoint>().Any(c => (c.UsePoint - p - Vector3.up * 1.5f).magnitude < 2f)); Time.timeScale = 1; Ctl.enabled = true;
        }

        /// <summary>Puts the player inside things on purpose and expects the game to free them.</summary>
        IEnumerator Wedge()
        {
            yield return Host(); G.TestClearAttacks(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); var rnd = new System.Random(5); int tried = 0, stuck = 0; var where = new List<string>(); UIManager.TestInput = true; Time.timeScale = 2f;
            for (int i = 0; i < 400 && tried < 45; i++)
            {
                int car = rnd.Next(3); var p = new Vector3((float)rnd.NextDouble() * 3.2f - 1.6f, TrainLayout.FloorY + .1f + (float)rnd.NextDouble() * .6f, Mathf.Lerp(TrainLayout.CarZ0[car] + .3f, TrainLayout.CarZ1[car] - .3f, (float)rnd.NextDouble())); if (Footing.Clear(p, Me.transform)) continue; tried++; G.Pressure.Value = 60; Me.Health.Value = Me.Warmth.Value = 100;
                Ctl.Teleport(p, rnd.Next(360)); Press(UnityEngine.InputSystem.Key.W); yield return new WaitForSeconds(2.6f); Press(); if (!Footing.Clear(Me.Position, Me.transform) || Footing.Exits(Me.Position, Me.transform, .18f) == 0) { stuck++; where.Add($"{p:0.00}>{Me.Position:0.00}"); }
            }
            Time.timeScale = 1f; Check("always freed", stuck == 0 && tried > 30, $"{tried} tried, {PlayerController.Rescues} rescued, {stuck} stuck " + string.Join(" ", where.Take(5)));
            // The old traps on top of the furniture, with the shapes that now prevent them switched off.
            var off = GameObject.Find("Train").transform.Find(Footing.KeepOff).gameObject; off.SetActive(false); int held = 0, freed = 0;
            foreach (var p in new[] { new Vector3(-1.35f, 2.03f, -7.49f), new Vector3(-1.34f, 2.07f, 8.44f), new Vector3(1.35f, 2.02f, 9.69f), new Vector3(-1.07f, 2.12f, -3.71f), new Vector3(-1.27f, 2.03f, -9.21f), new Vector3(1.07f, 2.12f, -2.23f), new Vector3(1.35f, 1.99f, -11.44f), new Vector3(-1.35f, 2.03f, -10.96f) })
            {
                Ctl.Teleport(new Vector3(0, F, p.z), 0); yield return new WaitForSeconds(.6f); int was = PlayerController.Rescues; Ctl.Teleport(p, 0); yield return new WaitForSeconds(.3f);
                for (int i = 0; i < 9 && Me.Position.y > F + .5f; i++) { Ctl.LookAt(Me.Position + Quaternion.Euler(0, i * 135, 0) * Vector3.forward * 5 + Vector3.up * 1.6f); Press(UnityEngine.InputSystem.Key.W); yield return new WaitForSeconds(.45f); Press(); }
                if (Me.Position.y > F + .5f) { held++; where.Add($"held {Me.Position:0.00}"); } else if (PlayerController.Rescues > was) freed++;
            }
            off.SetActive(true); Check("freed from the tops of things", held == 0, $"{freed} rescued, {held} held " + string.Join(" ", where));
            int r = PlayerController.Rescues; Ctl.Teleport(new Vector3(0, F, 0), 90); Press(UnityEngine.InputSystem.Key.W); yield return new WaitForSecondsRealtime(3f); Press(); Check("leaning on a counter is not stuck", PlayerController.Rescues == r && Mathf.Abs(Me.Position.z) < 1f, Me.Position.ToString());
            Ctl.FreeMe(); yield return null; Check("the button works", Footing.Exits(Me.Position, Me.transform) >= 3, Me.Position.ToString());
            var door = Door.All.First(d => d.Car == 1); door.Open.Value = true; yield return new WaitForSecondsRealtime(.5f); Ctl.Teleport(new Vector3(0, F, door.transform.position.z), 0); yield return null; door.Open.Value = false; yield return new WaitForSecondsRealtime(1f); Check("a door does not close on you", Footing.Clear(Me.Position, Me.transform)); Ctl.Teleport(new Vector3(0, F, 0), 0); yield return new WaitForSecondsRealtime(.3f); Check("and then it shuts", door.blocker.enabled);
        }
    }
}
#endif
