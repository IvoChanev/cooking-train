#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CookingTrain
{
    // Driving rules, checks on the built train, and tours for looking at the new art.
    public partial class AutoPilot
    {
        IEnumerator Driving()
        {
            yield return Host(); Time.timeScale = 4f; Time.maximumDeltaTime = .1f; yield return Use(Find<Regulator>()); Check("opening the regulator departs", G.CurPhase.Value == Phase.Travel && G.Regulator.Value > 0, $"notch {G.Regulator.Value}"); G.TestClearAttacks(); void Steam() { G.Fuel.Value = 45; G.Pressure.Value = 85; G.Water.Value = 70; G.Clinker.Value = 0; G.TestClearAttacks(); }
            var plan = Route.Plan(G.Seed.Value, 0); Check("the leg has bends and hills", plan.Count(s => s.Curve) >= 2 && plan.Count(s => !s.Curve) >= 2, string.Join(" ", plan.Select(s => $"{(s.Curve ? "curve " + Mathf.RoundToInt(Route.Kmh(s.Limit)) : s.Grade > 0 ? "up" : "down")}@{s.From:0}")));
            Steam(); G.ServerSetBrake(0); G.ServerSetRegulator(4); G.Distance.Value = 60; yield return new WaitForSeconds(12f); float vFull = G.Speed.Value; Steam(); G.ServerSetRegulator(1); G.Distance.Value = 60; G.Speed.Value = 6; yield return new WaitForSeconds(10f); Check("notches set the speed", vFull > 11 && G.Speed.Value < vFull * .65f, $"{vFull:0.0} against {G.Speed.Value:0.0}");
            G.ServerSetRegulator(0); G.Speed.Value = 12; G.Distance.Value = 60; G.ServerSetBrake(2); yield return new WaitForSeconds(5f); Check("the brake stops her", G.Speed.Value < 6f, G.Speed.Value.ToString("0.0")); G.ServerSetBrake(0);
            var c = plan.First(s => s.Curve); Steam(); float hull = G.Hull.Value = 100; G.ServerSetRegulator(4); G.Speed.Value = 14; G.Distance.Value = c.From - 5; yield return new WaitForSeconds((c.To - c.From) / 14f); Check("racing round a curve hurts", G.Hull.Value < hull - 2 && G.Hull.Value > hull - 40, $"hull {G.Hull.Value:0}"); hull = G.Hull.Value; G.ServerSetRegulator(0); G.Speed.Value = c.Limit; G.Distance.Value = c.From; yield return new WaitForSeconds(6f); Check("at the limit it does not", Mathf.Approximately(G.Hull.Value, hull));
            Steam(); G.Water.Value = 30; G.ServerSetRegulator(4); G.Distance.Value = 60; yield return new WaitForSeconds(8f); float w = G.Water.Value; Check("steam uses up water", w < 28, w.ToString("0")); yield return Use(Find<Injector>()); Check("injector runs", G.Injector.Value); yield return new WaitForSeconds(6f); Check("injector fills the boiler", G.Water.Value > w + 15, $"{w:0} to {G.Water.Value:0}"); yield return Use(Find<Injector>()); Check("and shuts", !G.Injector.Value);
            Steam(); G.Clinker.Value = 90; float clean = GameManager.SettledPressure(45); G.Distance.Value = 60; yield return new WaitForSeconds(14f); Check("clinker chokes the fire", G.Pressure.Value < clean - 12, $"{G.Pressure.Value:0} against {clean:0}"); var fb = Find<Firebox>(); Me.Held.Value = ItemStack.None; Check("firebox offers the rake", fb.Query(Me).Grip, fb.Query(Me).Text); for (int i = 0; i < 40; i++) fb.LocalGrip(Me, new Vector2(0, i / 5 % 2 == 0 ? 60 : -60), .02f); fb.LocalGripEnd(Me, false); yield return null; Check("raking clears it", G.Clinker.Value < 60, G.Clinker.Value.ToString("0"));
            // A stop made by hand, then one left to the emergency brake
            float hope = G.Hope.Value = 60; Steam(); hull = G.Hull.Value; G.ServerSetRegulator(1); G.Speed.Value = 9; G.Distance.Value = Route.StopDistance(1) - 170; float t = 0; while (G.CurPhase.Value == Phase.Travel && t < 90) { t += Time.deltaTime; float left = Route.StopDistance(1) - G.Distance.Value, v = G.Speed.Value; G.ServerSetBrake(left < v * v / 2.2f + 10 && v > 2.6f ? 2 : 0); if (left < 130) G.ServerSetRegulator(0); yield return null; }
            Check("a stop by hand is clean", G.CurPhase.Value == Phase.Station && G.Hull.Value >= hull && G.Hope.Value > hope && G.CleanStops.Value == 1, $"hull {hull:0} to {G.Hull.Value:0}, hope {G.Hope.Value:0}, {t:0}s"); Check("controls are set at rest", G.Regulator.Value == 0 && G.Brake.Value > 0); G.CrowdTotal.Value = 1; G.CrowdFed.Value = 1; yield return Use(Find<Regulator>()); yield return Until(() => G.CurPhase.Value == Phase.Reward, 12, "reward"); Me.VoteRpc(0); yield return Until(() => G.CurPhase.Value == Phase.Travel, 6, "leg two");
            Steam(); hull = G.Hull.Value = 90; G.Meals.Value = 30; G.ServerSetBrake(0); G.ServerSetRegulator(4); G.Speed.Value = 14; G.Distance.Value = Route.StopDistance(2) - 120; yield return Until(() => G.CurPhase.Value == Phase.Station, 30, "runs in at full speed"); Check("the emergency brake costs", G.Hull.Value < hull && G.Meals.Value < 30, $"hull {G.Hull.Value:0}, meals {G.Meals.Value}");
        }

        // ---- Audit of the built train --------------------------------------------------------------------------

        IEnumerator Audit()
        {
            yield return Host(); G.TestClearAttacks(); Ctl.Teleport(new Vector3(0, F, 0), 0); yield return new WaitForSecondsRealtime(.5f); var train = GameObject.Find("Train").transform; const int L = 30; Physics.queriesHitBackfaces = true; var shapes = new List<MeshCollider>();
            // Copies of everything visible, on their own layer, so a ray sees exactly what the eye sees.
            foreach (var r in train.GetComponentsInChildren<MeshRenderer>()) { var mf = r.GetComponent<MeshFilter>(); if (!r.enabled || mf == null || mf.sharedMesh == null || r.name == "Glow" || r.GetComponent<TextMesh>() || r.transform.parent.name.StartsWith("Breach")) continue; if (!mf.sharedMesh.isReadable) { Log("unreadable " + r.name); continue; } var g = new GameObject(r.name) { layer = L }; g.transform.SetParent(r.transform, false); var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; shapes.Add(mc); }
            Physics.SyncTransforms(); yield return null; Log($"{shapes.Count} visible shapes"); var rng = new System.Random(5); float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            // 1. No ray from inside a carriage may get out without passing a surface.
            int rays = 0, holes = 0; var where = new Dictionary<string, int>(); for (int c = 0; c < 3; c++) for (int i = 0; i < 9000; i++) { var from = new Vector3(R(-.5f, .5f), R(1.7f, 3.1f), R(TrainLayout.CarZ0[c] + .4f, TrainLayout.CarZ1[c] - .8f)); var dir = Random.onUnitSphere; rays++; if (Physics.Raycast(from, dir, out _, 12f, 1 << L)) continue; holes++; float s = Mathf.Min(dir.x == 0 ? 99 : (Mathf.Sign(dir.x) * 1.75f - from.x) / dir.x, dir.y == 0 ? 99 : ((dir.y > 0 ? 3.9f : 1.2f) - from.y) / dir.y); var p = from + dir * s; string key = $"{TrainLayout.CarNames[c]} x{p.x:0.0} y{p.y - 1.2f:0.0} z{p.z:0.0}"; where[key] = where.GetValueOrDefault(key) + 1; }
            Check("no gaps in the carriages", holes == 0, $"{holes} of {rays}: " + string.Join("; ", where.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key} ({k.Value})")));
            // 2. What can be seen can be bumped into: compare with the real colliders, from where people stand, up to head height.
            var soft = new Dictionary<string, int>(); int solidRays = 0; for (int c = 0; c < 3; c++) for (int i = 0; i < 9000; i++) { var from = new Vector3(R(-.4f, .4f), R(1.35f, 2.9f), R(TrainLayout.CarZ0[c] + .5f, TrainLayout.CarZ1[c] - .9f)); var dir = Random.onUnitSphere; if (!Physics.Raycast(from, dir, out var see, 4f, 1 << L)) continue; solidRays++; bool hit = Physics.Raycast(from, dir, out var real, 6f, ~(1 << L), QueryTriggerInteraction.Ignore); if (hit && real.distance <= see.distance + .16f) continue; string key = see.collider.name; soft[key] = soft.GetValueOrDefault(key) + 1; }
            int bad = soft.Values.Sum(); Check("what you see is solid", bad < solidRays * .012f, $"{bad} of {solidRays}: " + string.Join(", ", soft.OrderByDescending(k => k.Value).Take(14).Select(k => $"{k.Key} {k.Value}")));
            // 3. The outside too, all the way round.
            soft.Clear(); solidRays = 0; for (int i = 0; i < 12000; i++) { var from = new Vector3((i % 2 == 0 ? -1 : 1) * R(3f, 6f), R(.5f, 3.5f), R(-20, 23)); var to = new Vector3(0, R(1f, 3.8f), R(-18, 19)); var dir = (to - from).normalized; if (!Physics.Raycast(from, dir, out var see, 12f, 1 << L)) continue; solidRays++; if (Physics.Raycast(from, dir, out var real, 14f, ~(1 << L), QueryTriggerInteraction.Ignore) && real.distance <= see.distance + .35f) continue; string key = see.collider.name; soft[key] = soft.GetValueOrDefault(key) + 1; } bad = soft.Values.Sum(); Check("the outside is solid", bad < solidRays * .04f, $"{bad} of {solidRays}: " + string.Join(", ", soft.OrderByDescending(k => k.Value).Take(10).Select(k => $"{k.Key} {k.Value}")));
            foreach (var s in shapes) if (s) Destroy(s.gameObject); Physics.queriesHitBackfaces = false; yield return null; Physics.SyncTransforms();
            // 4. Everything useful can be pointed at from somewhere a person can stand.
            G.Fausts.Value = 2; G.Ammo.Value = 40; G.CoalStock.Value = 20; G.Meals.Value = 20; yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Clinker.Value = 50; foreach (var b in Breach.All) b.Open.Value = true; yield return null; var missed = new List<string>(); int tried = 0;
            foreach (var it in Interactable.All.ToArray())
            {
                if (it is ReviveTarget or Barricade or ClimbPoint or ServingTable or WorldItem) continue; var u = it.UsePoint; Me.Held.Value = ItemStack.None; if (it.Query(Me).Text == null) { Log("silent " + it.name); continue; } tried++; bool got = false; string last = "";
                foreach (var dz in new[] { 0f, .4f, -.4f, .8f, -.8f }) { foreach (var dx in new[] { 0f, .3f }) { float z = u.z + dz; if (it is Regulator or BrakeHandle or Firebox or VentValve or Injector) z = Mathf.Min(z, 10.9f); Ctl.Teleport(new Vector3(-Mathf.Sign(u.x) * dx, F, z), 0); Ctl.LookAt(u); yield return null; yield return null; if (Ctl.Target == it) { got = true; break; } last = Ctl.Target ? Ctl.Target.name : "nothing"; } if (got) break; } if (!got) missed.Add($"{it.name} (saw {last})");
            }
            Check("everything can be reached", missed.Count == 0, $"{tried} tried. " + string.Join(", ", missed));
            // 5. Walk the length of the train.
            foreach (var d in Door.All) d.Open.Value = true; foreach (var b in Breach.All) b.Open.Value = false; yield return new WaitForSecondsRealtime(.8f); Ctl.Teleport(new Vector3(0, F, -16.4f), 0); yield return null; var cc = Me.GetComponent<CharacterController>(); float t0 = Time.time; while (Me.Position.z < 10.4f && Time.time - t0 < 20) { cc.Move(new Vector3(0, -2f, 5f) * Time.deltaTime); yield return null; } Check("the aisle is clear end to end", Me.Position.z > 10.3f, Me.Position.ToString());
        }

        // ---- Looking at things ---------------------------------------------------------------------------------

        IEnumerator Free(string n, Vector3 at, Vector3 look, float fov = 0) { RetroCamera.TestPose = (at, Quaternion.LookRotation(look - at), fov); yield return new WaitForSecondsRealtime(.25f); yield return Shot(n); RetroCamera.TestPose = null; }

        /// <summary>Free camera round the outside and the rooms.</summary>
        IEnumerator Look()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Distance.Value = 420; G.Speed.Value = 9; G.Fuel.Value = 45; Ctl.Teleport(new Vector3(0, F, -4), 0); yield return new WaitForSecondsRealtime(2.5f);
            yield return Free("e1_nose", new Vector3(4.6f, 1.5f, 28f), new Vector3(0, 2.4f, 17)); yield return Free("e2_side", new Vector3(8.5f, 2.2f, 21f), new Vector3(0, 2f, 9)); yield return Free("e3_flank", new Vector3(6f, 2f, 3f), new Vector3(0, 2.2f, -5)); yield return Free("e4_rear", new Vector3(-4.6f, 3f, -25f), new Vector3(0, 2.2f, -12)); yield return Free("e5_wheels", new Vector3(4f, 1.1f, 15f), new Vector3(0, 1.2f, 14)); yield return Free("e6_top", new Vector3(5f, 8f, -18f), new Vector3(0, 3.5f, -8));
            yield return Free("f1_compartment", new Vector3(-.75f, 2.75f, -9.9f), new Vector3(1.5f, 2.1f, -8.3f)); yield return Free("f2_table", new Vector3(.55f, 2.55f, -9.2f), new Vector3(1.6f, 2.0f, -8.5f)); yield return Free("f3_sleeper", new Vector3(.1f, 2.8f, -7.5f), new Vector3(0, 2.2f, -15)); yield return Free("f4_pantry", new Vector3(.4f, 2.8f, -7.6f), new Vector3(-1.4f, 1.7f, -10)); yield return Free("f5_bunks", new Vector3(0, 2.8f, -11.9f), new Vector3(-.5f, 2f, -16)); yield return Free("f6_stove", new Vector3(-.6f, 2.7f, -10.8f), new Vector3(1.4f, 2f, -12));
            yield return Free("g1_galley", new Vector3(0, 2.8f, -4.4f), new Vector3(0, 2.2f, 4)); yield return Free("g2_galleyback", new Vector3(0, 2.8f, 4.4f), new Vector3(0, 2.1f, -4)); yield return Free("g3_range", new Vector3(.5f, 2.8f, 3.2f), new Vector3(-1.4f, 2.1f, 2.4f)); yield return Free("g4_cab", new Vector3(0, 2.9f, 8.3f), new Vector3(0, 2.5f, 12)); yield return Free("g5_gauges", new Vector3(0, 2.95f, 10.3f), new Vector3(0, 2.95f, 12)); yield return Free("g6_levers", new Vector3(.2f, 2.8f, 9.9f), new Vector3(1.4f, 2.0f, 11.2f)); yield return Free("g7_gangway", new Vector3(0, 2.8f, 4f), new Vector3(0, 2.5f, 9f));
        }

        /// <summary>Tries hand poses given on the command line as weapon:rp:rr:lp:lr, each a comma list.</summary>
        IEnumerator HandTour()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); Vector3 P(string s) { var f = s.Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(f[0], f[1], f[2]); } int n = 0;
            foreach (var t in Arg("-ct-poses", "Rifle:0,0,0:0,0,0:0,0,0:0,0,0").Split(';')) { var a = t.Split(':'); Me.Weapon.Value = System.Enum.Parse<WeaponId>(a[0]); Me.Mag.Value = 4; Ctl.TestArm(); ViewModel.TestRp = P(a[1]); ViewModel.TestRr = P(a[2]); ViewModel.TestLp = P(a[3]); ViewModel.TestLr = P(a[4]); yield return View("p" + n++, new Vector3(0, F, -4f), new Vector3(0, 2.6f, 4), .9f); }
        }

        /// <summary>The jobs as the player sees them.</summary>
        IEnumerator CookTour()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Distance.Value = 420; G.Fuel.Value = 45; PlayerController.TestSkill = -1; UIManager.TestInput = true;
            yield return Take(ItemId.Potato, 2); var b = Find<PrepBoard>(x => !x.knead); yield return Use(b); yield return new WaitForSecondsRealtime(.7f); yield return Shot("h1_chop"); b.ServerStep(1); b.ServerStep(1); yield return new WaitForSecondsRealtime(.35f); yield return Shot("h2_chop"); while (!b.On.Value.Empty) { b.ServerStep(1); yield return null; } yield return new WaitForSecondsRealtime(.5f); yield return Shot("h3_sliced");
            var pot = Find<Cooker>(c => c.kind == CookerKind.Pot); yield return Use(pot); yield return Use(Find<SnowBin>()); yield return Use(pot); Me.Held.Value = new ItemStack(ItemId.BeetCut, 1, 80); yield return Use(pot); Me.Held.Value = new ItemStack(ItemId.CabbageCut, 1, 80); yield return Use(pot); yield return Use(pot); yield return new WaitForSecondsRealtime(1f); yield return Shot("h4_stir"); yield return new WaitForSecondsRealtime(2.1f); yield return Shot("h5_salt"); pot.Progress.Value = .7f; yield return new WaitForSecondsRealtime(.3f); yield return Shot("h6_stirlate"); WorkStation.Current?.Leave(); yield return new WaitForSecondsRealtime(.2f);
            Me.Held.Value = new ItemStack(ItemId.Flour, 2); var kn = Find<PrepBoard>(x => x.knead); yield return Use(kn); yield return new WaitForSecondsRealtime(.7f); yield return Shot("h7_knead"); while (!kn.On.Value.Empty) { kn.ServerStep(1); yield return null; }
            Me.Held.Value = new ItemStack(ItemId.MeatCut, 2, 80); var pan = Find<Cooker>(c => c.kind == CookerKind.Pan); yield return Use(pan); yield return View("h8_pan", new Vector3(.55f, F, 3.85f), pan.transform.position, .4f); pan.Progress.Value = .5f; yield return null; Ctl.Use(pan); yield return new WaitForSecondsRealtime(.24f); yield return Shot("h9_flip");
            Me.Held.Value = new ItemStack(ItemId.Dough, 2, 80); var oven = Find<Cooker>(c => c.kind == CookerKind.Oven); yield return Use(oven); oven.Progress.Value = .8f; yield return View("i1_oven", new Vector3(-.1f, F, 1.34f), oven.transform.position + Vector3.up * .95f, .8f); Me.Held.Value = new ItemStack(ItemId.Meal, 6); yield return View("i2_meals", new Vector3(-.3f, F, -1.2f), new Vector3(1.4f, 2f, -1.2f));
            Me.Held.Value = new ItemStack(ItemId.Coal, 2); yield return View("i3_shovel", new Vector3(0, F, 9.9f), new Vector3(0, 2f, 11.5f), .6f); Ctl.Use(Find<Firebox>()); yield return new WaitForSecondsRealtime(.4f); yield return Shot("i4_swing"); yield return new WaitForSecondsRealtime(1f); Me.Held.Value = ItemStack.None; UIManager.TestKit = true; yield return new WaitForSecondsRealtime(.4f); yield return Shot("i5_kit"); UIManager.TestKit = false;
            foreach (var w in new[] { WeaponId.Rifle, WeaponId.Smg, WeaponId.Faust, WeaponId.Ladle }) { Me.Weapon.Value = w; Me.Mag.Value = 4; Me.Reserve.Value = 20; Ctl.TestArm(); yield return View("j_" + w, new Vector3(0, F, -4f), new Vector3(0, 2.6f, 4), .6f); if (w is WeaponId.Rifle or WeaponId.Smg) { Ctl.TryFire(); yield return null; yield return null; yield return Shot("j_" + w + "_fire"); yield return new WaitForSecondsRealtime(.3f); yield return Shot("j_" + w + "_bolt"); yield return new WaitForSecondsRealtime(1f); Me.Reserve.Value = 20; Ctl.TestReload(); for (int i = 0; i < 4; i++) { yield return new WaitForSecondsRealtime(i == 0 ? .5f : .38f); yield return Shot("j_" + w + "_reload" + i); } yield return new WaitForSecondsRealtime(1.5f); } }
        }
    }
}
#endif
