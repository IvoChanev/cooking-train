using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CookingTrain
{
    public partial class UIManager
    {
        Meter health, warmth, hope, hull, heat; Text prompt, held, weaponText, meals, status, order, alert, warn, sleepText, tempText; RectTransform holdBar, holdFill, marker, routeLine; Image dot; Image[] hitMarks;
        Text nextStop; float alertClock; readonly List<Text> tags = new();

        void BuildHud()
        {
            hud = Ui.Fill("HUD", root);
            warmth = new Meter(hud, "Warmth", BL, BL, new Vector2(28, 26), 20, 11, 14, Ui.Bone); health = new Meter(hud, "Health", BL, BL, new Vector2(28, 68), 20, 11, 14, Ui.Bone);
            tempText = Ui.Label(hud, "", 24, Ui.Frost, BL, BL, new Vector2(262, 22), new Vector2(170, 26)).Shadow();
            hope = new Meter(hud, "Hope", TL, TL, new Vector2(28, -24), 14, 11, 10, Ui.Bone); hull = new Meter(hud, "Train", TL, TL, new Vector2(28, -62), 14, 11, 10, Ui.Bone);

            routeLine = Ui.Node("Route", hud, TC, TC, new Vector2(0, -30), new Vector2(520, 3)); Ui.Box(routeLine, new Color(.93f, .9f, .82f, .7f));
            for (int i = 0; i < Route.Stops.Length; i++) Ui.Box(Ui.Node("Stop", routeLine, new Vector2(i / (float)Route.Legs, .5f), C, Vector2.zero, new Vector2(4, 16)), Ui.Bone);
            marker = Ui.Node("Marker", routeLine, new Vector2(0, .5f), C, new Vector2(0, 0), new Vector2(18, 12)); Ui.Box(marker, Ui.Ember);
            nextStop = Ui.Label(hud, "", 24, Ui.Bone, TC, TC, new Vector2(0, -44), new Vector2(620, 26), TextAnchor.UpperCenter).Shadow();

            meals = Ui.Label(hud, "", 30, Ui.Bone, TR, TR, new Vector2(-28, -22), new Vector2(420, 32), TextAnchor.UpperRight).Shadow();
            status = Ui.Label(hud, "", 24, Ui.PaperDim, TR, TR, new Vector2(-28, -54), new Vector2(420, 90), TextAnchor.UpperRight).Shadow();
            order = Ui.Label(hud, "", 22, new Color(.93f, .9f, .82f, .8f), TL, TL, new Vector2(28, -112), new Vector2(300, 220)).Shadow();
            alert = Ui.Label(hud, "", 34, Ui.Bone, TC, TC, new Vector2(0, -92), new Vector2(980, 44), TextAnchor.UpperCenter).Shadow();
            warn = Ui.Label(hud, "", 28, Ui.Ember, BC, BC, new Vector2(0, 92), new Vector2(800, 34), TextAnchor.LowerCenter).Shadow();

            dot = Ui.Box(Ui.Node("Dot", hud, C, C, Vector2.zero, new Vector2(4, 4)), new Color(1, 1, 1, .8f));
            hitMarks = new Image[4];
            for (int i = 0; i < 4; i++) { var r = Ui.Node("Hit", hud, C, C, Quaternion.Euler(0, 0, 45 + 90 * i) * Vector3.right * 13f, new Vector2(10, 2)); r.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i); hitMarks[i] = Ui.Box(r, Ui.Ember); }
            prompt = Ui.Label(hud, "", 27, Ui.Bone, C, C, new Vector2(0, -52), new Vector2(760, 30), TextAnchor.MiddleCenter).Shadow();
            holdBar = Ui.Node("Hold", hud, C, C, new Vector2(0, -76), new Vector2(180, 8)); Ui.Box(holdBar, new Color(0, 0, 0, .6f));
            holdFill = Ui.Node("Fill", holdBar, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(0, 8)); Ui.Box(holdFill, Ui.Ember);
            heat = new Meter(hud, "Barrel heat", BC, BC, new Vector2(0, 40), 24, 9, 10, Ui.Bone);
            held = Ui.Label(hud, "", 32, Ui.Bone, BR, BR, new Vector2(-28, 56), new Vector2(500, 34), TextAnchor.LowerRight).Shadow();
            weaponText = Ui.Label(hud, "", 24, Ui.PaperDim, BR, BR, new Vector2(-28, 26), new Vector2(500, 28), TextAnchor.LowerRight).Shadow();
            sleepText = Ui.Label(hud, "", 40, Ui.Bone, C, C, new Vector2(0, 40), new Vector2(900, 50), TextAnchor.MiddleCenter, true).Shadow();
        }

        void OnAnnounced(string text, bool urgent) { alert.text = text; alert.color = urgent ? new Color(1f, .62f, .35f) : Ui.Bone; alertClock = urgent ? 5.5f : 6.5f; if (urgent) AudioManager.Ui(Sfx.Bell, .22f); }

        static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        void TickHud()
        {
            var g = GameManager.I; var me = PlayerCharacter.Local; var c = PlayerController.Local; if (c == null) return; float dt = Time.deltaTime;
            health.Set(me.Health.Value / me.MaxHealth, Ui.Blood); float w = me.Warmth.Value / 100f; warmth.Set(w, Color.Lerp(Ui.Frost, Ui.Ember, w * 1.3f - .3f));
            hope.Set(g.Hope.Value / 100f, Ui.Paper); hull.Set(g.Hull.Value / 100f, g.Hull.Value < 35 ? Ui.Blood : Ui.PaperDim);
            int car = TrainLayout.CarAt(me.Position); float t = g.Temp(me.OnGun ? -1 : car);
            tempText.text = $"{Mathf.RoundToInt(t)}°C"; tempText.color = t < 5 ? Ui.Frost : Ui.Ember;

            float along = g.CurPhase.Value == Phase.Travel ? g.Leg.Value + g.LegProgress : g.Leg.Value;
            marker.anchorMin = marker.anchorMax = new Vector2(Mathf.Clamp01(along / Route.Legs), .5f); marker.anchoredPosition = Vector2.zero;
            float left = Route.StopDistance(Mathf.Min(g.Leg.Value + 1, Route.Legs)) - g.ViewDistance;
            nextStop.text = g.CurPhase.Value switch { Phase.Travel => $"{Route.Stops[g.Leg.Value + 1]}, {Mathf.Max(0, left) / 100f:0.0} km", _ => Route.Stops[g.Leg.Value] };

            meals.text = g.CurPhase.Value == Phase.Depot ? "" : $"{g.Meals.Value} meals ready";
            string st = "";
            if (g.CurPhase.Value == Phase.Station)
            {
                st = $"Fed {g.CrowdFed.Value} of {g.CrowdTotal.Value}\n" + (g.DepartTimer.Value >= 0 ? $"<color=#ff8a50>Leaving in {Mathf.CeilToInt(g.DepartTimer.Value)}</color>" : $"Storm in {Clock(g.PhaseTimer.Value)}");
            }
            else if (g.CurPhase.Value == Phase.Travel) st = "How many are waiting: unknown" + (g.Blizzard.Value ? "\n<color=#9fc7e0>Blizzard</color>" : "");
            else if (g.CurPhase.Value == Phase.Depot) st = $"{PlayerCharacter.All.Count} of {Session.MaxPlayers} aboard";
            status.text = st;

            order.text = g.CurPhase.Value switch
            {
                Phase.Depot => "ORDERS\nTry out the kitchen, then pull the brass lever in the engine to leave.\n\nChop food, melt snow in a pot, store the soup in the hot box.\n\nE use   G put down   Q weapon",
                Phase.Travel when g.Leg.Value == 0 && g.LegProgress < .4f => "ORDERS\nCook more than you think you need.\nKeep the fire near 45%. Coal is in the engine.\nSleep in the bunks to skip ahead.",
                Phase.Station when g.DepartTimer.Value < 0 && g.Leg.Value == 1 => "ORDERS\nTake meals from the hot box to the platform table.\nGrab the crates and sacks.\nPull the lever to leave.",
                _ => ""
            };

            alertClock -= dt; var ac = alert.color; ac.a = Mathf.Clamp01(alertClock); alert.color = ac;
            string wn = "";
            if (me.Life.Value == LifeState.Downed) wn = PlayerCharacter.All.Count > 1 ? $"You are down. {Mathf.CeilToInt(me.Bleed.Value)} seconds for someone to reach you" : "You are down...";
            else if (me.Life.Value == LifeState.Dead) wn = "You are dead. You return at the next stop if the others make it";
            else if (w < .3f) wn = "You are freezing. Get inside!";
            else if (g.CurPhase.Value == Phase.Travel && g.Fuel.Value < 12) wn = "The fire is dying. Bring coal!";
            else if (g.CurPhase.Value == Phase.Travel && g.Pressure.Value > GameManager.RedLine) wn = "Boiler over the red line. Vent it!";
            else if (g.CurPhase.Value == Phase.Travel && g.Pressure.Value < 40) wn = "Steam is low. The train is slowing.";
            else if (me.OnGun) wn = c.Overheated ? "Barrel overheated" : "";
            warn.text = wn; warn.color = new Color(1f, .55f, .3f, .7f + .3f * Mathf.Sin(Time.time * 6f));

            bool alive = !me.IsOut; dot.enabled = alive && me.BunkIndex.Value < 0;
            var info = c.TargetInfo; string p = "";
            if (alive && me.BunkIndex.Value >= 0) p = "[E] Get up"; else if (alive && me.OnGun) p = ""; else if (alive && info.Text != null) p = info.Can ? (info.Hold > 0 ? "[Hold E] " : "[E] ") + info.Text : info.Text;
            prompt.text = p; prompt.color = info.Can || me.BunkIndex.Value >= 0 ? Ui.Bone : Ui.PaperDim;
            holdBar.gameObject.SetActive(c.HoldProgress > 0 && c.HoldProgress < 1); holdFill.sizeDelta = new Vector2(180 * c.HoldProgress, 8);
            foreach (var h in hitMarks) { var hc = h.color; hc.a = c.HitFlash; h.color = hc; }
            heat.Root.gameObject.SetActive(me.OnGun); if (me.OnGun) heat.Set(c.Heat, c.Overheated ? Ui.Blood : Ui.Ember);

            held.text = me.Held.Value.ToString();
            var wi = WeaponInfo.Get(me.Weapon.Value);
            weaponText.text = me.OnGun ? "[E] Climb down" : c.Reloading ? "Reloading..." : (c.Armed ? "" : "[Q] ") + (wi.Mag > 1 ? $"{wi.Name}  {me.Mag.Value} / {me.Reserve.Value}" : wi.Name);
            weaponText.color = c.Armed ? Ui.Bone : Ui.PaperDim;

            int inBed = 0, up = 0; foreach (var pl in PlayerCharacter.All) if (!pl.IsOut) { if (pl.BunkIndex.Value >= 0) inBed++; else up++; }
            sleepText.text = g.Warp.Value ? "Sleeping..." : me.BunkIndex.Value >= 0 && up > 0 ? $"{inBed} of {inBed + up} in bed" : "";
            TickTags();
        }

        void TickTags()
        {
            int n = 0; var cam = RetroCamera.I.Cam;
            foreach (var p in PlayerCharacter.All)
            {
                if (p.IsOwner || p.Life.Value == LifeState.Dead) continue;
                var world = p.transform.position + Vector3.up * (p.Life.Value == LifeState.Downed ? .9f : 2.15f); float d = (world - cam.transform.position).magnitude;
                bool down = p.Life.Value == LifeState.Downed; if (d > (down ? 40f : 9f)) continue;
                var v = cam.WorldToViewportPoint(world); if (v.z < .2f) continue;
                if (n >= tags.Count) tags.Add(Ui.Label(hud, "", 24, Ui.Bone, Vector2.zero, BC, Vector2.zero, new Vector2(300, 26), TextAnchor.LowerCenter).Shadow());
                var t = tags[n++]; t.enabled = true; t.text = down ? $"{p.DisplayName.Value} is down" : p.DisplayName.Value.ToString(); t.color = down ? Ui.Ember : PlayerVisual.Colors[p.ColorIndex] * 1.2f;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(v.x, v.y);
            }
            for (; n < tags.Count; n++) tags[n].enabled = false;
        }

        // ---- Reward --------------------------------------------------------------------------------------------

        class Card { public RectTransform root; public RawImage icon; public Text name, desc, rarity, votes; public Image band; public UiButton button; }
        readonly Card[] cards = new Card[3]; Text rewardTitle, rewardNote;
        void BuildReward()
        {
            reward = Ui.Fill("Reward", root); Ui.Box(Ui.Fill("Dim", reward), new Color(.03f, .03f, .035f, .8f), true);
            rewardTitle = Ui.Label(reward, "", 46, Ui.Bone, TC, TC, new Vector2(0, -64), new Vector2(1100, 54), TextAnchor.UpperCenter, true);
            rewardNote = Ui.Label(reward, "", 27, Ui.PaperDim, TC, TC, new Vector2(0, -126), new Vector2(1000, 60), TextAnchor.UpperCenter);
            for (int i = 0; i < 3; i++)
            {
                int id = i; var k = cards[i] = new Card(); var r = k.root = Ui.Node("Card", reward, C, C, new Vector2((i - 1) * 330, -40), new Vector2(300, 390)); Ui.PaperBox(r);
                k.band = Ui.Box(Ui.Node("Band", r, TL, TL, Vector2.zero, new Vector2(300, 40)), Ui.Ink);
                k.rarity = Ui.Label(r, "", 25, Ui.Bone, TL, TL, new Vector2(18, -7), new Vector2(264, 28));
                k.icon = Ui.Node("Icon", r, TC, TC, new Vector2(0, -52), new Vector2(118, 118)).gameObject.AddComponent<RawImage>(); k.icon.raycastTarget = false;
                k.name = Ui.Label(r, "", 29, Ui.Ink, TL, TL, new Vector2(18, -180), new Vector2(268, 62), TextAnchor.UpperLeft, true); k.name.lineSpacing = .9f;
                k.desc = Ui.Label(r, "", 24, Ui.Ink, TL, TL, new Vector2(18, -246), new Vector2(266, 84));
                k.votes = Ui.Label(r, "", 22, Ui.Blood, BL, BL, new Vector2(18, 58), new Vector2(266, 24));
                k.button = Ui.Button(r, "Take this", 28, BC, BC, new Vector2(0, 12), new Vector2(272, 42), () => { PlayerCharacter.Local.VoteRpc(id); AudioManager.Ui(Sfx.Stamp, .8f); }, true);
            }
        }

        void TickReward()
        {
            var g = GameManager.I; int missed = g.CrowdTotal.Value - g.CrowdFed.Value;
            rewardTitle.text = missed == 0 ? $"All {g.CrowdFed.Value} fed in {Route.Stops[g.Leg.Value]}" : $"{g.CrowdFed.Value} fed, {missed} left hungry in {Route.Stops[g.Leg.Value]}";
            rewardNote.text = $"Choose one for the rest of this run. {(PlayerCharacter.All.Count > 1 ? "Most votes wins. " : "")}{Mathf.CeilToInt(g.PhaseTimer.Value)}";
            for (int i = 0; i < 3; i++)
            {
                var k = cards[i]; bool on = i < g.Offers.Count; k.root.gameObject.SetActive(on); if (!on) continue;
                var u = Upgrades.All[g.Offers[i]]; k.name.text = u.Name; k.desc.text = u.Desc; k.rarity.text = u.Rarity.ToString(); k.band.color = Ui.RarityColors[(int)u.Rarity]; k.icon.texture = GameAssets.I.itemIcons[(int)u.Icon];
                string v = ""; foreach (var p in PlayerCharacter.All) if (p.Vote.Value == i) v += (v == "" ? "" : ", ") + p.DisplayName.Value; k.votes.text = v;
            }
        }

        // ---- Run over ------------------------------------------------------------------------------------------

        Text overTitle, overBody, overStamps; UiButton again;
        void BuildOver()
        {
            var p = Sheet("", new Vector2(700, 520)); over = (RectTransform)p.parent; over.name = "Run over"; overTitle = p.GetComponentInChildren<Text>();
            overBody = Ui.Label(p, "", 28, Ui.Ink, TL, TL, new Vector2(34, -100), new Vector2(630, 230));
            overStamps = Ui.Label(p, "", 34, Ui.Blood, TL, TL, new Vector2(34, -336), new Vector2(630, 40), TextAnchor.UpperLeft, true);
            again = Ui.Button(p, "Back to the depot", 30, BL, BL, new Vector2(34, 32), new Vector2(330, 48), () => GameManager.I.ReturnToDepotRpc(), true);
            Ui.Button(p, "Leave the train", 30, BR, BR, new Vector2(-34, 32), new Vector2(280, 48), () => Session.I.Leave(), true);
        }

        void TickOver()
        {
            var g = GameManager.I;
            overTitle.text = g.Ending.Value == EndReason.Victory ? "The sea, at last" : "End of the line";
            string why = g.Ending.Value switch
            {
                EndReason.Victory => "The ships at Marseille are still loading. The train made it.",
                EndReason.CrewDead => "Nobody was left to feed the fire.",
                EndReason.NoHope => "Word travels faster than trains. Nobody waits at the stations now.",
                EndReason.HullLost => "The train came apart on the open line.", _ => ""
            };
            overBody.text = $"{why}\n\nLast stop reached: {Route.Stops[g.Leg.Value]}\nPeople fed: {g.TotalFed.Value}\nLeft hungry: {g.TotalMissed.Value}\nAttackers stopped: {g.Kills.Value}";
            overStamps.text = $"+{g.Stamps.Value} ration stamps";
            bool host = g.IsServer; again.interactable = host; again.Label.text = host ? "Back to the depot" : "Waiting for the host";
        }
    }
}
