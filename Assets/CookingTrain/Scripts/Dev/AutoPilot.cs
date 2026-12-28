#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Plays scripted scenarios for testing: CookingTrain.exe -ct-scenario loop -ct-out folder -ct-port 7801
    /// Uses the same server calls as a real player. Only exists in the editor and development builds.
    /// </summary>
    public partial class AutoPilot : MonoBehaviour
    {
        string outDir; ushort port; int failed, passed; float started;
        static string Arg(string n, string d = null) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Prepare() { if (Arg("-ct-scenario") != null) { SaveData.FileName = $"test_{Arg("-ct-scenario")}.json"; string p = Path.Combine(Application.persistentDataPath, SaveData.FileName); if (File.Exists(p)) File.Delete(p); UIManager.ForceCursor = true; Application.targetFrameRate = 60; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Arg("-ct-scenario") == null) return; var g = new GameObject("AutoPilot"); DontDestroyOnLoad(g); g.AddComponent<AutoPilot>(); }

        GameManager G => GameManager.I; PlayerCharacter Me => PlayerCharacter.Local; PlayerController Ctl => PlayerController.Local;
        void Log(string s) => Debug.Log($"[AP {Time.realtimeSinceStartup - started:0.0}] {s}");
        void Check(string what, bool ok, string detail = "") { if (ok) passed++; else failed++; Log($"{(ok ? "PASS" : "FAIL")} {what} {detail}"); }

        void Start()
        {
            started = Time.realtimeSinceStartup; outDir = Arg("-ct-out", Application.persistentDataPath); Directory.CreateDirectory(outDir); port = ushort.Parse(Arg("-ct-port", "7801"));
            Application.logMessageReceived += (m, st, t) => { if ((t == LogType.Exception || t == LogType.Error) && !(Arg("-ct-scenario") == "nohost" && m.StartsWith("Failed to connect to server"))) { failed++; Debug.Log($"[AP] FAIL logged {t}: {m} {st.Split('\n').FirstOrDefault(l => l.Contains("CookingTrain"))}"); } };
            StartCoroutine(Run(Arg("-ct-scenario")));
        }

        IEnumerator Run(string name)
        {
            yield return null; yield return null;
            var routine = name switch { "loop" => FullRun(), "combat" => Combat(), "survival" => Survival(), "tourin" => TourInside(), "tourout" => TourOutside(), "host" => CoopHost(), "client" => CoopClient(), "input" => RealInput(), "drive" => Driving(), "audit" => Audit(), "look" => Look(), "hands" => HandTour(), "cook" => CookTour(), "crewhost" => CrewHost(), "bedhost" => BedHost(), "bed1" => Beds(1), "bed2" => Beds(2), "bed3" => Beds(3), "crew1" => Crew(1), "crew2" => Crew(2), "crew3" => Crew(3), "crewfull" => Refused(6.5f, "full"), "nohost" => Refused(1f, "No train answered"), "badcode" => Refused(1f, "No train has that code"), "offline" => Offline(), "codes" => Codes(), "stuck" => Arg("-ct-part") == "station" ? StuckStation() : Stuck(), "wedge" => Wedge(), _ => null };
            var watchdog = StartCoroutine(Watchdog(float.Parse(Arg("-ct-limit", "100"))));
            yield return routine; StopCoroutine(watchdog); Finish();
        }
        IEnumerator Watchdog(float s) { yield return new WaitForSecondsRealtime(s); Check("finished in time", false); Finish(); }
        void Finish() { Log($"DONE passed={passed} failed={failed}"); Application.Quit(failed > 0 ? 1 : 0); }

        IEnumerator Until(Func<bool> f, float seconds, string what) { float t = 0; while (!f() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; } Check(what, f()); }
        IEnumerator Host() { PlayerController.TestSkill = 1f; if (Online) yield return HostTest(); else Check("host starts", Session.I.Host(port), Session.Notice); yield return Until(() => Me != null && Ctl != null && G.IsSpawned && Dispenser.Crates.Count == 5, 10, "player spawned"); yield return new WaitForSecondsRealtime(.3f); }
        static bool Online => Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-online") >= 0; string CodeFile => Path.Combine(outDir, $"code_{port}.txt");
        /// <summary>Hosts through the relay and leaves the code where the other copies of the game can find it.</summary>
        IEnumerator HostTest() { if (File.Exists(CodeFile)) File.Delete(CodeFile); float t = Time.realtimeSinceStartup; Session.I.HostOnline(); yield return Until(() => !Session.Working && Session.Code != "", 30, "train is online"); Log($"code {Session.Code} after {Time.realtimeSinceStartup - t:0.0}s {Session.Fallback}"); File.WriteAllText(CodeFile, Session.Code); }
        IEnumerator JoinTest()
        {
            if (!Online) { Check("join starts", Session.I.Join($"127.0.0.1:{port}"), Session.Notice); yield break; }
            float t = 0; while (!(File.Exists(CodeFile) && (DateTime.Now - File.GetLastWriteTime(CodeFile)).TotalSeconds < 60) && t < 40) { t += Time.unscaledDeltaTime; yield return null; } yield return new WaitForSecondsRealtime(.3f); string c = File.ReadAllText(CodeFile); c = c.Substring(0, 3).ToLower() + " " + c.Substring(3); t = Time.realtimeSinceStartup; Check("join starts", Session.I.Join(c), Session.Notice); while (Session.Working && Session.Notice == "" && Time.realtimeSinceStartup - t < 40) yield return null; Log($"joined after {Time.realtimeSinceStartup - t:0.0}s {Session.Notice}");
        }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) ScreenCapture.CaptureScreenshot(Path.Combine(outDir, n + ".png")); yield return new WaitForSecondsRealtime(.15f); }

        static T Find<T>(Func<T, bool> f = null) where T : Interactable => Interactable.All.OfType<T>().First(x => f == null || f(x));
        /// <summary>Stands next to something, checks the prompt a player would see, and uses it.</summary>
        IEnumerator Use(Interactable t, bool expect = true)
        {
            var p = t.UsePoint; bool aboard = TrainLayout.OnTrain(p); Ctl.Teleport(aboard ? new Vector3(0, TrainLayout.FloorY + .05f, p.z) : new Vector3(p.x - 1f, p.y > .9f ? TrainLayout.PlatformTopY + .05f : .05f, p.z), 0); Ctl.LookAt(p); yield return null; yield return null;
            var q = t.Query(Me); if (q.Can != expect) Check($"use {t.name}", false, $"prompt was \"{q.Text}\" holding {Me.Held.Value}"); if (q.Can) Ctl.Use(t); yield return null; yield return null;
        }
        IEnumerator Take(ItemId id, int n) { for (int i = 0; i < n; i++) yield return Use(Find<Dispenser>(d => d.item == id)); }
        IEnumerator Chop(bool knead = false)
        {
            var b = Find<PrepBoard>(x => x.knead == knead); yield return Use(b); Check(knead ? "leaning over the dough" : "leaning over the board", b.Worker.Value == Me.OwnerClientId); int n = b.Needed;
            for (int i = 0; i < n; i++) b.ServerStep(1f); yield return null; yield return null; Check("work ends by itself", b.Worker.Value == WorkStation.Nobody && WorkStation.Current == null); Check("careful work is good food", Me.Held.Value.Q >= 80, Me.Held.Value + " " + Me.Held.Value.Q);
        }
        IEnumerator Stir(Cooker pot) { yield return Use(pot); Check("stirring", pot.Worker.Value == Me.OwnerClientId); for (int i = 0; i < 8; i++) pot.ServerTurn(1f); pot.ServerSeason(1f); pot.ServerSeason(1f); WorkStation.Current?.Leave(); yield return null; yield return null; Check("pot let go", pot.Worker.Value == WorkStation.Nobody); }

        IEnumerator CookSoup(int which = 0)
        {
            var pot = Interactable.All.OfType<Cooker>().Where(c => c.kind == CookerKind.Pot).ElementAt(which); yield return Use(Find<SnowBin>()); yield return Use(pot);
            foreach (var (id, n) in new[] { (ItemId.Potato, 2), (ItemId.Cabbage, 1), (ItemId.Beet, 1) }) { yield return Take(id, n); yield return Chop(); yield return Use(pot); }
        }

        IEnumerator FullRun()
        {
            yield return Host(); Time.timeScale = 3f; Time.maximumDeltaTime = .1f;
            Check("starts at depot", G.CurPhase.Value == Phase.Depot); yield return Use(Find<Regulator>()); Check("lever starts travel", G.CurPhase.Value == Phase.Travel); Check("crowd is set", G.CrowdTotal.Value >= 3, G.CrowdTotal.Value.ToString());
            float d0 = G.Distance.Value, stock = Find<Dispenser>(d => d.item == ItemId.Potato).Stock.Value; yield return CookSoup(); var pot = Find<Cooker>(c => c.kind == CookerKind.Pot);
            Check("ingredients leave the crate", Find<Dispenser>(d => d.item == ItemId.Potato).Stock.Value == stock - 2); Check("pot is cooking", pot.Cooking && pot.Count == 4 && pot.Kinds == 3, $"count {pot.Count}"); yield return Stir(pot);
            float fuel = G.Fuel.Value; yield return Use(Find<CoalBunker>()); yield return Use(Find<Firebox>()); Check("coal feeds the fire", G.Fuel.Value > fuel + 10, $"{fuel:0} to {G.Fuel.Value:0}");
            yield return Take(ItemId.Meat, 2); yield return Chop(); var pan = Find<Cooker>(c => c.kind == CookerKind.Pan); yield return Use(pan); yield return Take(ItemId.Flour, 3); yield return Chop(true); var oven = Find<Cooker>(c => c.kind == CookerKind.Oven); yield return Use(oven);
            yield return Until(() => pan.Progress.Value > .5f, 10, "meat wants flipping"); if (pan.Progress.Value < .9f) yield return Use(pan); Check("flipped", pan.Turns.Value == 1);
            yield return Until(() => pan.Done, 10, "pan finishes"); int panYield = pan.Servings.Value; yield return Use(pan); Check("pan gives 4 or 5 meals", Me.Held.Value.Id == ItemId.Meal && Me.Held.Value.Count == panYield && panYield is 4 or 5, $"{Me.Held.Value} quality {Me.Held.Value.Q}"); yield return Use(Find<HotBox>());
            yield return Until(() => pot.Done, 15, "soup finishes"); int yieldd = pot.Servings.Value; Check("varied, well kept soup gives 7", yieldd == 7, $"{yieldd}, quality {pot.Quality}"); yield return Use(pot); yield return Use(Find<HotBox>()); Check("hot box holds them all", G.Meals.Value == 7 + panYield, G.Meals.Value.ToString()); Check("hot box remembers quality", G.MealQ.Value > 60, G.MealQ.Value.ToString("0"));
            Check("train moves", G.Distance.Value > d0 + 50, $"{G.Distance.Value - d0:0} m");
            yield return Until(() => oven.Burnt, 30, "forgotten bread burns"); yield return Use(oven); Check("slop in hand", Me.Held.Value.Id == ItemId.Slop); yield return Use(Find<Firebox>()); Check("slop burns", Me.Held.Value.Empty);

            for (int leg = 0; leg < Route.Legs; leg++)
            {
                G.TestClearAttacks(); if (leg > 0) { G.Meals.Value = leg == 1 ? 1 : 60; G.Fuel.Value = 45; } G.Speed.Value = Mathf.Min(G.Speed.Value, 4f); G.Distance.Value = Route.StopDistance(leg + 1) - 45f;
                yield return Until(() => G.CurPhase.Value == Phase.Station, 20, $"arrives at {Route.Stops[leg + 1]}"); Check("train is stopped exactly", G.Speed.Value == 0 && Mathf.Abs(G.Distance.Value - Route.StopDistance(leg + 1)) < .01f);
                if (leg == 0) { var loot = WorldItem.All.FirstOrDefault(w => w.Stack.Value.Id == ItemId.CoalSack); Check("loot on platform", loot != null); if (loot) { yield return Use(loot); Check("carry a coal sack", Me.Held.Value.Id == ItemId.CoalSack); int c = G.CoalStock.Value; yield return Use(Find<CoalBunker>()); Check("sack fills bunker", G.CoalStock.Value == Mathf.Min(40, c + 8)); } }
                int guard = 0; while (G.Meals.Value > 0 && ServingTable.I.Servings.Value + G.CrowdFed.Value < G.CrowdTotal.Value && guard++ < 12) { yield return Use(Find<HotBox>()); yield return Use(ServingTable.I); }
                yield return Until(() => G.CrowdFed.Value >= G.CrowdTotal.Value || ServingTable.I.Servings.Value == 0, 20, "queue is served"); Log($"leg {leg}: fed {G.CrowdFed.Value}/{G.CrowdTotal.Value} hope {G.Hope.Value:0}");
                float hope = G.Hope.Value; bool all = G.CrowdFed.Value == G.CrowdTotal.Value; yield return Use(Find<Regulator>());
                if (leg < Route.Legs - 1)
                {
                    yield return Until(() => G.CurPhase.Value == Phase.Reward, 10, "reward screen"); Check(all ? "hope rises" : "hope falls", all ? G.Hope.Value >= Mathf.Min(100, hope) : G.Hope.Value < hope, $"{hope:0} to {G.Hope.Value:0}"); Check("three offers", G.Offers.Count == 3 && G.Offers.AsEnumerable().Distinct().Count() == 3);
                    Log("offers " + string.Join(", ", G.Offers.AsEnumerable().Select(o => $"{Upgrades.All[o].Name}({Upgrades.All[o].Rarity})"))); Me.VoteRpc(leg % 3); yield return Until(() => G.CurPhase.Value == Phase.Travel, 5, "vote continues the run"); Check("upgrade kept", G.Picks.Count == leg + 1);
                }
            }
            yield return Until(() => G.CurPhase.Value == Phase.GameOver, 10, "run ends"); Check("victory", G.Ending.Value == EndReason.Victory, G.Ending.Value.ToString()); Check("stamps banked", SaveData.Current.stamps == G.Stamps.Value && G.Stamps.Value > 60, SaveData.Current.stamps.ToString());
            G.ReturnToDepotRpc(); yield return null; yield return null; Check("reset to depot", G.CurPhase.Value == Phase.Depot && G.Picks.Count == 0 && G.Leg.Value == 0 && G.Meals.Value == 0);
            SaveData.Current.skills = 1u << 1 | 1u; Me.Reintroduce(); yield return null; yield return null; yield return Use(Find<Regulator>()); Check("skill gives 6 more coal", G.CoalStock.Value == 20, G.CoalStock.Value.ToString()); Check("skill raises coal carry", Me.CarryLimit(ItemId.Coal) == 3);
        }

        IEnumerator Combat()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Fuel.Value = 60; Time.timeScale = 2f; yield return new WaitForSeconds(6f);
            // Plane, shot from the roof gun
            float hull = G.Hull.Value; G.ServerStartAttack(AttackKind.Plane); yield return null; Check("plane spawns", Enemy.All.Count == 1); yield return Use(Find<GunLadder>()); yield return null; Check("on the roof gun", Me.OnGun);
            float t = 0; while (Enemy.All.Count > 0 && t < 40) { t += Time.deltaTime; var e = Enemy.All[0]; Ctl.LookAt(e.transform.position - Vector3.up * 1.4f); if ((e.transform.position - Me.Position).magnitude < 170) Ctl.TryFire(); yield return null; }
            Check("plane shot down", G.Kills.Value == 1, $"after {t:0}s, hull {hull:0} to {G.Hull.Value:0}, my health {Me.Health.Value:0}, warmth {Me.Warmth.Value:0}"); Me.LeaveSeatRpc(); yield return null; yield return null; Check("back inside", !Me.OnGun && TrainLayout.CarAt(Me.Position) == TrainLayout.Sleeper);
            // Tank, with a Panzerfaust through the kitchen window
            G.Fausts.Value = 3; G.ServerStartAttack(AttackKind.Tank); yield return new WaitForSeconds(13f); Check("tank shells the train", G.Hull.Value < 99, $"hull {G.Hull.Value:0}, holes {Breach.All.Count(b => b.Open.Value)}"); var hole = Breach.All.FirstOrDefault(b => b.Open.Value); Check("a hole opened", hole != null);
            for (int i = 0; i < 3 && Enemy.All.Count > 0; i++) { yield return Use(Find<WeaponRack>(r => r.weapon == WeaponId.Faust)); var e = Enemy.All[0]; Check("panzerfaust in hand", Me.Weapon.Value == WeaponId.Faust); Ctl.Teleport(new Vector3(0, 1.25f, -18f), 0); yield return new WaitForSeconds(1.2f); Ctl.TestArm(); Ctl.LookAt(e.transform.position + Vector3.up * 1.2f); yield return null; Ctl.TryFire(); yield return new WaitForSeconds(.3f); }
            Check("tank destroyed", G.Kills.Value == 2, $"left {Enemy.All.Count}"); if (hole) { yield return Use(hole); Check("hole patched", !hole.Open.Value && hole.Patched.Value); }
            // Ambush
            yield return Use(Find<WeaponRack>(r => r.weapon == WeaponId.Rifle)); Check("rifle and ammo", Me.Weapon.Value == WeaponId.Rifle && Me.Mag.Value == 5 && Me.Reserve.Value > 0); Me.ServerRevive(100); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); G.ServerStartAttack(AttackKind.Ambush); int n = Enemy.All.Count; Check("raiders spawn", n >= 2);
            yield return Until(() => G.Speed.Value < .01f, 25, "barricade stops the train"); Check("stopped at the logs", Mathf.Abs(G.BarricadeAt.Value - G.Distance.Value - TrainLayout.BarricadeZ) < .1f); float h0 = Me.Health.Value; yield return Until(() => Enemy.All.Any(e => TrainLayout.CarAt(e.transform.position) >= 0) || Me.Health.Value < h0, 30, "raiders reach us"); yield return Until(() => Me.Health.Value < h0, 25, "raiders hurt us"); Ctl.TestArm();
            t = 0; while (Enemy.All.Count > 0 && t < 40) { t += Time.deltaTime; Me.Health.Value = 100; Me.Warmth.Value = 100; if (Me.Mag.Value == 0) { Me.ReloadRpc(); if (Me.Reserve.Value == 0) Me.Reserve.Value = 15; } var e = Enemy.All.OrderBy(x => (x.transform.position - Me.Position).magnitude).First(); if (e is Raider && TrainLayout.CarAt(e.transform.position) < 0) Ctl.Teleport(new Vector3(Mathf.Sign(e.transform.position.x) * 3f, .05f, -6f), 0); Ctl.LookAt(e.transform.position + Vector3.up * 1.1f); Ctl.TryFire(); yield return null; }
            Check("raiders beaten", G.Kills.Value == 2 + n, $"{G.Kills.Value}"); var b = Find<Barricade>(); yield return Use(b); Check("barricade cleared", G.BarricadeAt.Value < 0); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); yield return new WaitForSeconds(4f); Check("train rolls again", G.Speed.Value > 2f, G.Speed.Value.ToString("0.0"));
        }

        IEnumerator Survival()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); Time.timeScale = 3f; Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); yield return new WaitForSeconds(12f); Check("warm indoors", Me.Warmth.Value > 95 && G.Temp(1) > 12, $"warmth {Me.Warmth.Value:0} kitchen {G.Temp(1):0}C"); Check("at speed", G.Speed.Value > 7.5f, G.Speed.Value.ToString("0.0"));
            // Cross a gap at walking pace
            var door = Door.All.First(x => x.Car == 1); Ctl.Teleport(new Vector3(0, 1.25f, 6f), 0); float w0 = Me.Warmth.Value; yield return new WaitForSeconds(2f); float cost = w0 - Me.Warmth.Value; Check("a crossing hurts", cost > 14 && cost < 40, $"-{cost:0} warmth in 2s"); yield return new WaitForSeconds(11f); Check("outside kills", Me.Health.Value < 95 || Me.IsOut, $"warmth {Me.Warmth.Value:0} health {Me.Health.Value:0} after 13s");
            yield return Until(() => Me.IsOut, 15, "frozen down"); Check("still running while the second wind is available", G.CurPhase.Value is Phase.Travel or Phase.GameOver, G.CurPhase.Value.ToString());
            if (G.CurPhase.Value == Phase.GameOver) { Log("solo down ended the run"); yield break; }
            yield return Until(() => !Me.IsOut, 8, "second wind"); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); Me.Health.Value = 100; Me.Warmth.Value = 100;
            // Open doors leak
            float before = G.Temp(1); foreach (var d in Door.All.Where(x => x.Car == 1)) yield return Use(d); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); yield return new WaitForSeconds(20f); Check("open doors freeze the kitchen", G.Temp(1) < before - 8, $"{before:0}C to {G.Temp(1):0}C"); foreach (var d in Door.All.Where(x => x.Car == 1)) yield return Use(d); Check("doors shut", Door.All.All(x => !x.Open.Value));
            // Overpressure and venting
            G.Fuel.Value = 100; G.Pressure.Value = 104; float hull = G.Hull.Value; Ctl.Teleport(new Vector3(0, 1.25f, 9f), 0); yield return new WaitForSeconds(12f); Check("red line damages the train", G.Hull.Value < hull, $"{hull:0} to {G.Hull.Value:0}"); float p0 = G.Pressure.Value; yield return Use(Find<VentValve>()); Check("venting works", G.Pressure.Value < p0 - 25);
            // Sleep
            G.Fuel.Value = 60; yield return Use(Find<Bunk>()); yield return null; yield return null; Check("asleep", G.Warp.Value && Me.BunkIndex.Value >= 0); float d0 = G.Distance.Value; yield return new WaitForSeconds(3f); Check("time skips", G.Distance.Value - d0 > 150, $"{G.Distance.Value - d0:0} m in 3s"); yield return Until(() => !G.Warp.Value, 25, "wakes by itself"); Check("woken before arrival or by the fire", Me.BunkIndex.Value < 0, $"fuel {G.Fuel.Value:0}, {Route.StopDistance(1) - G.Distance.Value:0} m left");
            // Fire out: the train stalls and the whole place freezes
            G.Distance.Value = 500; G.Fuel.Value = 0; G.Pressure.Value = 20; Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); yield return Until(() => G.Speed.Value < .1f, 20, "no fire, no motion"); yield return new WaitForSeconds(25f); Check("everything freezes", G.Temp(1) < 2 && Me.Warmth.Value < 100, $"kitchen {G.Temp(1):0}C warmth {Me.Warmth.Value:0}");
            // Falling off
            G.Fuel.Value = 50; G.Pressure.Value = 90; Me.Health.Value = 100; Me.Warmth.Value = 100; yield return new WaitForSeconds(9f); Ctl.Teleport(new Vector3(4f, .1f, 0), 0); yield return Until(() => Me.IsOut, 25, "falling off is fatal"); yield return Until(() => G.CurPhase.Value == Phase.GameOver, 12, "alone and lost ends the run"); Check("reason", G.Ending.Value == EndReason.CrewDead);
        }

        const float F = TrainLayout.FloorY + .05f;
        IEnumerator View(string n, Vector3 at, Vector3 look, float wait = .3f) { Ctl.Teleport(at, 0); Ctl.LookAt(look); yield return new WaitForSecondsRealtime(wait); yield return Shot(n); }

        IEnumerator TourInside()
        {
            yield return new WaitForSecondsRealtime(1f); yield return Shot("a1_menu"); SaveData.Current.stamps = 96; SaveData.Current.skills = 1u | 1u << 5 | 1u << 6; foreach (var p in new[] { "Skills", "Settings", "Join" }) { UIManager.I.TestShow(p); yield return new WaitForSecondsRealtime(.2f); yield return Shot("a2_" + p); }
            yield return Host(); yield return View("a3_depot", new Vector3(0, F, -4f), new Vector3(0, 2.2f, 4)); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Distance.Value = 400; yield return CookSoup(); yield return View("a4_stove", new Vector3(.3f, F, 1.8f), new Vector3(-1.36f, 2.2f, 3.2f)); yield return Take(ItemId.Cabbage, 3); yield return View("a5_holding", new Vector3(.4f, F, -2.8f), new Vector3(-1.4f, 2.2f, -.6f)); Me.Held.Value = new ItemStack(ItemId.Meal, 6);
            yield return View("a6_hotbox", new Vector3(-.4f, F, -1.2f), new Vector3(1.4f, 2.1f, -1.2f)); Me.Held.Value = new ItemStack(ItemId.Coal, 2); yield return View("a7_engine", new Vector3(0, F, 9.2f), new Vector3(0, 2.3f, 11.6f), 1f); Me.Held.Value = ItemStack.None; yield return View("a8_bunker", new Vector3(.3f, F, 10f), new Vector3(-1.2f, 1.9f, 8.6f)); yield return View("a9_sleeper", new Vector3(0, F, -7.7f), new Vector3(0, 2.1f, -15)); yield return Use(Find<WeaponRack>(r => r.weapon == WeaponId.Rifle)); Ctl.TestArm(); yield return View("b1_rifle", new Vector3(.4f, F, -14.6f), new Vector3(-1.6f, 2.4f, -16f), .5f); yield return View("b2_window", new Vector3(-.2f, F, 1f), new Vector3(12, 2.8f, 1f)); yield return Use(Find<Bunk>()); yield return new WaitForSecondsRealtime(.25f); yield return Shot("b3_bunk"); UIManager.I.TestShow("Pause"); yield return new WaitForSecondsRealtime(.2f); yield return Shot("b4_pause");
        }

        IEnumerator TourOutside()
        {
            yield return Host(); yield return Use(Find<Regulator>()); G.TestClearAttacks(); G.Distance.Value = 400; G.Speed.Value = 11; foreach (var d in Door.All.Where(x => x.Car == 1)) d.Open.Value = true; yield return View("c1_gap", new Vector3(0, F, 3.9f), new Vector3(0, 2.2f, 9)); yield return View("c2_left", new Vector3(-.9f, F, 6f), new Vector3(-30, 5, 16));
            Me.GunUser.Value = true; yield return null; yield return null; G.ServerStartAttack(AttackKind.Plane); yield return new WaitForSecondsRealtime(4.1f); if (Enemy.All.Count > 0) Ctl.LookAt(Enemy.All[0].transform.position); yield return null; yield return Shot("c3_plane"); G.TestClearAttacks(); G.ServerStartAttack(AttackKind.Tank); yield return new WaitForSecondsRealtime(8.6f); if (Enemy.All.Count > 0) Ctl.LookAt(Enemy.All[0].transform.position + Vector3.up); yield return null; yield return Shot("c4_tank"); G.TestClearAttacks(); Me.LeaveSeatRpc(); yield return null; yield return null;
            Me.Warmth.Value = 12; yield return View("c5_frost", new Vector3(0, F, -6f), new Vector3(20, 3, -20), 1f); Me.Warmth.Value = 100; Me.Health.Value = 100; G.ServerStartAttack(AttackKind.Ambush); foreach (var e in Enemy.All) e.transform.position = new Vector3(8f + e.NetworkObjectId % 3, 0, 8 + e.NetworkObjectId % 4 * 2); yield return View("c6_raiders", new Vector3(.4f, F, 6f), new Vector3(7, 1.2f, 8), .45f); G.TestClearAttacks();
            G.CrowdTotal.Value = 17; G.Distance.Value = Route.StopDistance(1) - 8; yield return Until(() => G.CurPhase.Value == Phase.Station, 15, "station"); yield return View("c7_platform", new Vector3(2.8f, 1.15f, 1.5f), new Vector3(5, 1.9f, -10), .6f); ServingTable.I.Servings.Value = 9; yield return new WaitForSecondsRealtime(2.6f); yield return View("c8_queue", new Vector3(6.4f, 1.15f, -5.4f), new Vector3(4, 1.9f, -10)); yield return View("c9_fed", new Vector3(5f, 1.15f, 3f), new Vector3(7.2f, 1.9f, -2)); Ctl.Teleport(new Vector3(0, F, 9), 0); G.DepartTimer.Value = .1f; yield return Until(() => G.CurPhase.Value == Phase.Reward, 14, "reward"); yield return new WaitForSecondsRealtime(.4f); yield return Shot("d1_reward"); Me.VoteRpc(1); yield return new WaitForSecondsRealtime(.4f);
            for (int leg = 2; leg <= 5; leg++) { G.TestClearAttacks(); G.Leg.Value = leg; G.Distance.Value = Route.StopDistance(leg) + 300; yield return View($"d2_mood{leg}", new Vector3(1.3f, F, 6f), new Vector3(24, 5f, 14), .5f); } G.Hull.Value = 0; yield return new WaitForSecondsRealtime(.6f); yield return Shot("d3_over");
        }

        /// <summary>Drives the game through the input system: real pointer clicks and key presses.</summary>
        IEnumerator RealInput()
        {
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus; UIManager.TestInput = true;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("TestMouse"); var keys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("TestKeys");
            void Keys(params UnityEngine.InputSystem.Key[] k) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(k));
            IEnumerator Press(UnityEngine.InputSystem.Key k, float hold = .08f) { Keys(k); yield return new WaitForSecondsRealtime(hold); Keys(); yield return new WaitForSecondsRealtime(.12f); }
            yield return new WaitForSecondsRealtime(1f); var button = FindObjectsByType<UiButton>(FindObjectsSortMode.None).First(b => b.Label.text.Equals("Host a train", StringComparison.OrdinalIgnoreCase)); Vector2 at = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at }); yield return null; yield return null; UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left)); yield return null; yield return null; UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at });
            yield return Until(() => Me != null && Ctl != null && Dispenser.Crates.Count == 5, 8, "clicking Host starts a game"); yield return Until(() => UIManager.GameplayInput, 20, "player has control"); Check("clicking Host gives a code", Session.Code.Length >= 6 || Session.Fallback != "", Session.Code + Session.Fallback);
            Ctl.Teleport(new Vector3(0, 1.25f, -2f), 0); yield return null; float z = Me.Position.z; Keys(UnityEngine.InputSystem.Key.W); yield return new WaitForSecondsRealtime(.8f); Keys(); yield return null; Check("W walks forward", Me.Position.z - z > 1.6f, $"{Me.Position.z - z:0.0} m"); z = Me.Position.z; Keys(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.LeftShift); yield return new WaitForSecondsRealtime(3f); Keys(); yield return null; Check("closed door stops you", Me.Position.z > 4.2f && Me.Position.z < 5.1f, Me.Position.z.ToString("0.00"));
            float yaw = Ctl.Yaw; UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at, delta = new Vector2(120, 0) }); yield return null; yield return null; Check("mouse turns the view", Mathf.Abs(Ctl.Yaw - yaw) > 3f, $"{Ctl.Yaw - yaw:0.0}"); UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at });
            var door = Door.All.First(d => d.Car == 1 && d.transform.position.z > 0); Ctl.Teleport(new Vector3(0, 1.25f, 3.6f), 0); Ctl.LookAt(new Vector3(0, 2.3f, 5f)); yield return null; yield return null; Check("door prompt", Ctl.Target == door, Ctl.TargetInfo.Text); yield return Press(UnityEngine.InputSystem.Key.E); Check("E opens the door", door.Open.Value); yield return new WaitForSecondsRealtime(.6f);
            Ctl.LookAt(new Vector3(-.75f, 2.4f, 5f)); yield return null; yield return null; Check("handle prompt from inside", Ctl.Target == door, Ctl.TargetInfo.Text); Ctl.Teleport(new Vector3(0, 1.25f, 4f), 0); Keys(UnityEngine.InputSystem.Key.W); yield return new WaitForSecondsRealtime(.75f); Keys(); yield return null; Check("walk out onto the platform", TrainLayout.CarAt(Me.Position) < 0 && TrainLayout.OnTrain(Me.Position), Me.Position.ToString());
            Me.Held.Value = new ItemStack(ItemId.Potato, 2); var board = Find<PrepBoard>(b => !b.knead); Ctl.Teleport(new Vector3(-.4f, 1.25f, board.transform.position.z), 0); Ctl.LookAt(board.transform.position); yield return null; yield return null; Check("board prompt", Ctl.Target == board, Ctl.TargetInfo.Text); yield return Press(UnityEngine.InputSystem.Key.E); yield return new WaitForSecondsRealtime(.6f); Check("E leans over the board", WorkStation.Current == board);
            void MouseDo(Vector2 d, bool click) { var st = new UnityEngine.InputSystem.LowLevel.MouseState { position = at, delta = d }; UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, click ? st.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left) : st); }
            float edge0 = board.tool.localPosition.x; MouseDo(new Vector2(60, 0), false); yield return null; yield return null; MouseDo(default, false); yield return new WaitForSecondsRealtime(.15f); Check("the mouse moves the knife", Mathf.Abs(board.tool.localPosition.x - edge0) > .01f, $"{board.tool.localPosition.x - edge0:0.000}");
            int clicks = 0; while (board.Steps.Value < board.Needed && !board.On.Value.Empty && !Items.IsMade(board.On.Value.Id) && clicks++ < 24) { float off = board.mark.localPosition.x - board.tool.localPosition.x; for (int k = 0; k < 6 && Mathf.Abs(off) > .004f; k++) { MouseDo(new Vector2(Mathf.Clamp(off / .0009f, -90, 90), 0), false); yield return null; yield return null; MouseDo(default, false); yield return null; yield return null; off = board.mark.localPosition.x - board.tool.localPosition.x; } MouseDo(default, true); yield return null; yield return null; MouseDo(default, false); yield return new WaitForSecondsRealtime(.34f); if (clicks == 2) yield return Shot("input_chop"); }
            yield return new WaitForSecondsRealtime(.2f); Check("six cuts by mouse make sliced potato", Me.Held.Value.Id == ItemId.PotatoCut && Me.Held.Value.Count == 2 && clicks <= 7, $"{Me.Held.Value} after {clicks} clicks"); Check("straight cuts score well", Me.Held.Value.Q >= 70, Me.Held.Value.Q.ToString()); Check("standing up again", WorkStation.Current == null);
            Ctl.LookAt(new Vector3(-1.36f, 2.1f, board.transform.position.z - .7f)); yield return null; yield return Press(UnityEngine.InputSystem.Key.G, .6f); yield return new WaitForSecondsRealtime(.2f); var item = WorldItem.All.FirstOrDefault(); Check("holding G puts it on the counter", item != null && Me.Held.Value.Empty && Mathf.Abs(item.transform.position.y - 2.1f) < .1f, item ? item.transform.position.ToString() : "none"); if (item) { Ctl.LookAt(item.transform.position + Vector3.up * .1f); yield return null; yield return null; yield return Press(UnityEngine.InputSystem.Key.E); Check("E picks it back up", Me.Held.Value.Id == ItemId.PotatoCut, Ctl.TargetInfo.Text); }
            float dropT = Time.realtimeSinceStartup; yield return Press(UnityEngine.InputSystem.Key.G, .05f); Check("a tap of G drops it at once", Me.Held.Value.Empty && WorldItem.All.Count > 0, $"{Time.realtimeSinceStartup - dropT:0.00}s");
            // The regulator is a lever: hold E and push
            var reg = Find<Regulator>(); G.ServerSetRegulator(1); yield return null; G.TestClearAttacks(); Ctl.Teleport(new Vector3(.7f, 1.25f, 10.35f), 0); Ctl.LookAt(reg.grip.position); yield return null; yield return null; Check("lever prompt", Ctl.Target == reg, Ctl.TargetInfo.Text); int notch = G.Regulator.Value; Keys(UnityEngine.InputSystem.Key.E); yield return null; yield return null; yield return null; for (int i = 0; i < 10; i++) { MouseDo(new Vector2(0, 40), false); yield return null; } MouseDo(default, false); yield return new WaitForSecondsRealtime(.3f); Keys(); yield return null; yield return null; Check("pushing the lever opens it", G.Regulator.Value > notch, $"{notch} to {G.Regulator.Value}");
            var brk = Find<BrakeHandle>(); Ctl.LookAt(brk.grip.position); yield return null; yield return null; Check("brake prompt", Ctl.Target == brk, Ctl.TargetInfo.Text); int b0 = G.Brake.Value; Keys(UnityEngine.InputSystem.Key.E); yield return null; yield return null; yield return null; for (int i = 0; i < 10; i++) { MouseDo(new Vector2(0, b0 > 1 ? 40 : -40), false); yield return null; } MouseDo(default, false); yield return new WaitForSecondsRealtime(.3f); Keys(); yield return null; yield return null; Check("pulling moves the brake", G.Brake.Value != b0, $"{b0} to {G.Brake.Value}");
            yield return Press(UnityEngine.InputSystem.Key.Q); Check("Q raises the weapon", Ctl.Armed); yield return Press(UnityEngine.InputSystem.Key.Escape); Check("Esc pauses control", !UIManager.GameplayInput); yield return Press(UnityEngine.InputSystem.Key.Escape); Check("Esc resumes", UIManager.GameplayInput);
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; yield return new WaitForSecondsRealtime(.3f); int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(1.5f); Log($"FPS uncapped: {(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0}");
        }

        /// <summary>A full crew of four: everyone sleeps to skip ahead, one gets up, one leaves for good.</summary>
        IEnumerator CrewHost()
        {
            yield return Host(); yield return Until(() => PlayerCharacter.All.Count == 4, 25, "four players aboard"); yield return Use(Find<Regulator>()); yield return Until(() => G.CurPhase.Value == Phase.Travel, 12, "train leaves"); G.TestClearAttacks();
            Check("a bunk for each player", Interactable.All.OfType<Bunk>().Count() >= 4); yield return Until(() => PlayerCharacter.All.Count(p => p.BunkIndex.Value >= 0) == 3, 12, "three asleep"); yield return new WaitForSecondsRealtime(.3f); Check("no skip while one is awake", !G.Warp.Value);
            yield return Use(Bed(0)); yield return Until(() => G.Warp.Value, 3, "time skips once all four sleep"); yield return Until(() => !G.Warp.Value, 12, "skip ends when one gets up"); yield return Until(() => PlayerCharacter.All.Count == 3, 15, "one leaves, three remain"); Check("run goes on", G.CurPhase.Value == Phase.Travel); yield return new WaitForSecondsRealtime(8f);
        }
        Bunk Bed(int i) => Interactable.All.OfType<Bunk>().OrderBy(b => b.UsePoint.z).ThenBy(b => b.UsePoint.x).ThenBy(b => b.UsePoint.y).ElementAt(i);
        IEnumerator Crew(int i)
        {
            yield return new WaitForSecondsRealtime(2f + i * .7f); yield return JoinTest(); yield return Until(() => Me != null && Ctl != null && PlayerCharacter.All.Count == 4, 20, "sees all four"); yield return Until(() => G.CurPhase.Value == Phase.Travel, 25, "leaves with the train"); yield return new WaitForSecondsRealtime(.5f + i * .3f);
            // A teleport reaches the host a tick later than the use call would, so let the position settle as walking would.
            var bed = Bed(i); Ctl.Teleport(new Vector3(0, F, bed.UsePoint.z), 0); float settle = float.Parse(Arg("-ct-wait", "0.4"), System.Globalization.CultureInfo.InvariantCulture); if (settle > 0) yield return new WaitForSecondsRealtime(settle); else Ctl.Teleport(new Vector3(0, F, 9f), 0); yield return Use(bed); yield return new WaitForSecondsRealtime(.4f); Check("asleep", Me.BunkIndex.Value >= 0, $"bunk {Me.BunkIndex.Value}, prompt {bed.Query(Me).Text}"); yield return Until(() => G.Warp.Value, 20, "skips time"); yield return new WaitForSecondsRealtime(2f); if (i == 1) { Me.LeaveSeatRpc(); yield return Until(() => Me.BunkIndex.Value < 0, 3, "gets up"); } else yield return Until(() => !G.Warp.Value, 6, "skip ended");
            if (i == 2) { yield return new WaitForSecondsRealtime(1.5f); Session.I.Leave(); yield return Until(() => Me == null, 5, "left"); } else yield return Until(() => PlayerCharacter.All.Count == 3, 10, "sees one leave");
        }
        /// <summary>Clients use their bunk over and over, right after jumping across the train, to catch lost or refused actions.</summary>
        IEnumerator BedHost()
        {
            yield return Host(); yield return Until(() => PlayerCharacter.All.Count == 4, 25, "four players aboard"); yield return Use(Find<Regulator>()); yield return Until(() => G.CurPhase.Value == Phase.Travel, 12, "train leaves");
            float end = Time.realtimeSinceStartup + 40f; while (Time.realtimeSinceStartup < end && PlayerCharacter.All.Count > 1) { G.Distance.Value = 300; G.Fuel.Value = 45; G.Pressure.Value = 60; yield return null; }
        }
        IEnumerator Beds(int i)
        {
            yield return new WaitForSecondsRealtime(2f + i * .7f); yield return JoinTest(); yield return Until(() => Me != null && Ctl != null && PlayerCharacter.All.Count == 4, 20, "sees all four"); yield return Until(() => G.CurPhase.Value == Phase.Travel, 25, "leaves with the train");
            var bed = Bed(i); int tries = 0, late = 0, stuck = 0; float end = Time.realtimeSinceStartup + 28f;
            while (Time.realtimeSinceStartup < end)
            {
                tries++; Ctl.Teleport(new Vector3(0, F, 9f), 0); yield return new WaitForSecondsRealtime(.15f + UnityEngine.Random.value * .05f); yield return Use(bed); yield return new WaitForSecondsRealtime(.3f);
                if (Me.BunkIndex.Value < 0) { late++; Ctl.Use(bed); yield return new WaitForSecondsRealtime(.3f); if (Me.BunkIndex.Value < 0) stuck++; }
                Me.LeaveSeatRpc(); float t = 0; while (Me.BunkIndex.Value >= 0 && t < 2f) { t += Time.unscaledDeltaTime; yield return null; } if (Me.BunkIndex.Value >= 0) stuck++;
                yield return new WaitForSecondsRealtime(.05f);
            }
            Check("nobody stuck", stuck == 0, $"TRIES {tries}, refused at once {late}, stuck {stuck}");
        }
        IEnumerator Refused(float after, string expect) { yield return new WaitForSecondsRealtime(after); if (Arg("-ct-code") != null) Session.I.Join(Arg("-ct-code")); else if (Online) yield return JoinTest(); else Session.I.Join($"127.0.0.1:{port}"); yield return Until(() => Session.Notice != "", 40, "told why"); Check("in plain words", Session.Notice.Contains(expect), Session.Notice); yield return new WaitForSecondsRealtime(1f); Check("back at the menu", Me == null); }

        IEnumerator CoopHost()
        {
            yield return Host(); yield return Until(() => PlayerCharacter.All.Count == 2, 30, "second player joins"); yield return new WaitForSecondsRealtime(1f); var other = PlayerCharacter.All.First(p => p != Me); Check("other has a name", other.DisplayName.Value.Length > 0, other.DisplayName.Value.ToString()); yield return Use(Find<Regulator>()); G.TestClearAttacks();
            yield return Until(() => G.CoalStock.Value < 14 && other.Held.Value.Id == ItemId.Coal, 15, "client takes coal"); yield return Until(() => other.Held.Value.Empty, 15, "client feeds the fire"); other.ServerForceDown(); yield return new WaitForSecondsRealtime(1.2f); Check("client is down, run goes on", other.Life.Value == LifeState.Downed && G.CurPhase.Value == Phase.Travel); var r = other.GetComponent<ReviveTarget>(); Ctl.Teleport(other.Position + new Vector3(0, 0, -1f), 0); yield return null; Ctl.LookAt(other.Position); Check("revive prompt", r.Query(Me).Can, r.Query(Me).Text); Ctl.Use(r); yield return new WaitForSecondsRealtime(.3f); Check("revived", other.Life.Value == LifeState.Alive);
            G.Meals.Value = 8; G.ServerStartAttack(AttackKind.Tank); yield return Until(() => Enemy.All.Count == 0, 40, "client destroys the tank"); G.TestClearAttacks(); foreach (var b in new[] { Me, other }) b.BunkIndex.Value = b == Me ? 0 : 1; yield return new WaitForSecondsRealtime(.5f); Check("both asleep skips time", G.Warp.Value); Me.LeaveSeatRpc(); yield return new WaitForSecondsRealtime(.3f); Check("one awake stops it", !G.Warp.Value); other.ServerWake();
            Me.Health.Value = other.Health.Value = 100; G.Distance.Value = Route.StopDistance(1) - 20; yield return Until(() => G.CurPhase.Value == Phase.Station, 15, "station"); yield return Until(() => G.CrowdFed.Value > 0, 20, "client serves food"); Ctl.Teleport(new Vector3(0, 1.25f, 9), 0); yield return new WaitForSecondsRealtime(1f); yield return Use(Find<Regulator>()); yield return Until(() => G.CurPhase.Value == Phase.Reward, 14, "reward"); Me.VoteRpc(0); yield return new WaitForSecondsRealtime(.5f); yield return Until(() => G.CurPhase.Value == Phase.Travel, 10, "both voted"); yield return Shot("coop_host"); yield return new WaitForSecondsRealtime(3f);
        }

        IEnumerator CoopClient()
        {
            yield return new WaitForSecondsRealtime(3f); yield return JoinTest(); yield return Until(() => Me != null && Ctl != null && G.IsSpawned && PlayerCharacter.All.Count == 2 && Dispenser.Crates.Count == 5, 20, "client spawned"); yield return Until(() => G.CurPhase.Value == Phase.Travel, 15, "client sees departure"); yield return new WaitForSecondsRealtime(.8f);
            IEnumerator Go(Interactable t) { yield return Use(t); yield return new WaitForSecondsRealtime(.35f); }
            var other = PlayerCharacter.All.First(p => p != Me); Ctl.Teleport(new Vector3(0, 1.25f, 9.8f), 0); Ctl.LookAt(other.Position + Vector3.up); yield return new WaitForSecondsRealtime(.6f); yield return Shot("coop_client"); yield return Go(Find<CoalBunker>()); Check("coal arrived over the network", Me.Held.Value.Id == ItemId.Coal); yield return new WaitForSecondsRealtime(.6f); yield return Go(Find<Firebox>()); yield return new WaitForSecondsRealtime(1.2f); Ctl.Teleport(new Vector3(0, 1.25f, -1f), 0);
            yield return Until(() => Me.Life.Value == LifeState.Downed, 15, "client goes down"); yield return Until(() => Me.Life.Value == LifeState.Alive, 15, "client revived"); yield return Until(() => Enemy.All.Count > 0, 15, "client sees the tank"); yield return new WaitForSecondsRealtime(7f); Check("tank position replicates", Enemy.All.Count > 0 && Mathf.Abs(Enemy.All[0].transform.position.z) < 40, Enemy.All.Count > 0 ? Enemy.All[0].transform.position.ToString() : "gone");
            yield return Go(Find<WeaponRack>(r => r.weapon == WeaponId.Faust)); Check("client armed", Me.Weapon.Value == WeaponId.Faust); Ctl.Teleport(new Vector3(0, 1.25f, -18f), 0); yield return new WaitForSecondsRealtime(.8f); Ctl.TestArm(); if (Enemy.All.Count > 0) Ctl.LookAt(Enemy.All[0].transform.position + Vector3.up * 1.2f); yield return null; Ctl.TryFire(); yield return new WaitForSecondsRealtime(.5f); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0);
            yield return Until(() => G.CurPhase.Value == Phase.Station, 30, "client at station"); Check("world stopped for client", Mathf.Abs(G.ViewDistance - Route.StopDistance(1)) < 1.5f, (G.ViewDistance - Route.StopDistance(1)).ToString("0.00")); yield return Until(() => G.Meals.Value > 0, 3, "client sees meals"); yield return Go(Find<HotBox>()); yield return Go(ServingTable.I); Ctl.Teleport(new Vector3(0, 1.25f, 0), 0); yield return Until(() => G.CurPhase.Value == Phase.Reward, 40, "client votes"); Me.VoteRpc(0); yield return Until(() => G.CurPhase.Value == Phase.Travel && G.Leg.Value == 1, 12, "client on leg two"); Check("client has the upgrade", G.Picks.Count == 1); yield return Until(() => Me == null && G != null && !G.IsSpawned && Session.Notice != "", 25, "sent back to the menu when the host leaves"); Log("notice: " + Session.Notice); yield return new WaitForSecondsRealtime(.5f); port += 50; yield return Host(); Check("can host again after that", G.CurPhase.Value == Phase.Depot);
        }
    }

    public partial class GameManager
    {
        /// <summary>Removes scheduled and active attacks so a scenario controls its own.</summary>
        public void TestClearAttacks() { ClearEnemies(); blizzardPlanned = false; Blizzard.Value = false; }
    }

    static class TestExtensions
    {
        public static System.Collections.Generic.IEnumerable<int> AsEnumerable(this NetworkList<int> l) { for (int i = 0; i < l.Count; i++) yield return l[i]; }
    }
}
#endif
