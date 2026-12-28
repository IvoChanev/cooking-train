using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CookingTrain
{
    // What is on screen while playing: two gauges, what is in hand, and the slip of paper with the news.
    // Everything else is written on things inside the train or in the field kit (Tab).
    public partial class UIManager
    {
        Dial warmth, health, heat, timing; Text prompt, promptKey, held, weaponText, ammoText, tagText, alert, warn, sleepText, tempText, result, workHint, timingText, dropText; Image dot, itemIcon, placeMark, workFill, rack; Image[] hitMarks, rounds;
        RectTransform promptRow, holdBar, holdFill, tag, strip, workRow, heldRow; Image promptCap; float alertClock, resultClock, healthShow, stripAt, tagShow; string alertText = ""; readonly List<Text> tags = new(); static float lastResult = -1; static float resultAt = -9;

        void BuildHud()
        {
            hud = Ui.Fill("HUD", root);
            warmth = new Dial(hud, "ui_gauge_warmth", BL, BL, new Vector2(24, 22), 112); health = new Dial(hud, "ui_gauge_health", BL, BL, new Vector2(142, 22), 88);
            tempText = Ui.Label(hud, "", 24, Ui.Frost, BL, BL, new Vector2(30, 134), new Vector2(110, 28), TextAnchor.LowerCenter).Shadow();

            tag = Ui.Pic(hud, "ui_tag", TR, TR, new Vector2(-18, -18)).rectTransform; tagText = Ui.Label(tag, "", 20, Ui.Ink, C, C, new Vector2(-14, 0), new Vector2(226, 90), TextAnchor.MiddleLeft, true); tagText.lineSpacing = .95f;
            strip = Ui.Pic(hud, "ui_strip", TC, TC, new Vector2(0, 60)).rectTransform; alert = Ui.Label(strip, "", 20, Ui.Ink, C, C, new Vector2(0, 0), new Vector2(716, 40), TextAnchor.MiddleCenter, true);
            warn = Ui.Label(hud, "", 27, Ui.Ember, BC, BC, new Vector2(0, 84), new Vector2(800, 34), TextAnchor.LowerCenter).Shadow();

            dot = Ui.Box(Ui.Node("Dot", hud, C, C, Vector2.zero, new Vector2(3, 3)), new Color(1, 1, 1, .7f)); placeMark = Ui.Pic(hud, "ui_ring", C, C, Vector2.zero, new Vector2(30, 30)); placeMark.color = Ui.Amber;
            hitMarks = new Image[4];
            for (int i = 0; i < 4; i++) { var r = Ui.Node("Hit", hud, C, C, Quaternion.Euler(0, 0, 45 + 90 * i) * Vector3.right * 13f, new Vector2(10, 2)); r.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i); hitMarks[i] = Ui.Box(r, Ui.Bone); }

            promptRow = Ui.Node("Prompt", hud, C, C, new Vector2(0, -62), new Vector2(10, 30)); promptKey = Ui.Key(promptRow, "E", C, new Vector2(1, .5f), Vector2.zero); promptCap = promptKey.transform.parent.GetComponent<Image>();
            prompt = Ui.Label(promptRow, "", 25, Ui.Bone, C, C, Vector2.zero, new Vector2(900, 30), TextAnchor.MiddleCenter).Shadow();
            holdBar = Ui.Node("Hold", hud, C, C, new Vector2(0, -86), new Vector2(150, 5)); Ui.Box(holdBar, new Color(0, 0, 0, .6f)); holdFill = Ui.Node("Fill", holdBar, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(0, 5)); Ui.Box(holdFill, Ui.Amber);

            timing = new Dial(hud, "ui_gauge_blank", C, C, new Vector2(0, -158), 128, true); timingText = Ui.Label(timing.Root, "", 19, Ui.Bone, C, C, new Vector2(0, -24), new Vector2(120, 24), TextAnchor.MiddleCenter).Shadow(); result = Ui.Label(hud, "", 30, Ui.Bone, C, C, new Vector2(0, -246), new Vector2(400, 40), TextAnchor.MiddleCenter).Shadow();
            workRow = Ui.Node("Work", hud, BC, BC, new Vector2(0, 26), new Vector2(760, 50)); workHint = Ui.Label(workRow, "", 23, Ui.Bone, TC, TC, Vector2.zero, new Vector2(900, 28), TextAnchor.UpperCenter).Shadow();
            var wb = Ui.Node("Bar", workRow, BC, BC, Vector2.zero, new Vector2(320, 6)); Ui.Box(wb, new Color(0, 0, 0, .6f)); workFill = Ui.Box(Ui.Node("Fill", wb, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(0, 6)), Ui.Amber);

            heat = new Dial(hud, "ui_gauge_heat", BC, BC, new Vector2(0, 20), 104);
            heldRow = Ui.Node("Held", hud, BR, BR, new Vector2(-24, 74), new Vector2(400, 60)); itemIcon = Ui.Box(Ui.Node("Icon", heldRow, new Vector2(1, .5f), new Vector2(1, .5f), Vector2.zero, new Vector2(60, 60)), Color.white); held = Ui.Label(heldRow, "", 26, Ui.Bone, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-68, -4), new Vector2(330, 30), TextAnchor.UpperRight).Shadow();
            Ui.Key(heldRow, "G", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-68, 3), 22); dropText = Ui.Label(heldRow, "", 18, Ui.BoneDim, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-96, 3), new Vector2(260, 22), TextAnchor.MiddleRight).Shadow();
            weaponText = Ui.Label(hud, "", 23, Ui.BoneDim, BR, BR, new Vector2(-24, 20), new Vector2(400, 28), TextAnchor.LowerRight).Shadow(); ammoText = Ui.Label(hud, "", 23, Ui.Bone, BR, BR, new Vector2(-24, 46), new Vector2(200, 28), TextAnchor.LowerRight).Shadow();
            rounds = new Image[5]; for (int i = 0; i < 5; i++) rounds[i] = Ui.Pic(hud, "ui_round", BR, BR, new Vector2(-62 - i * 12, 46), new Vector2(10, 36));
            sleepText = Ui.Label(hud, "", 36, Ui.Bone, C, C, new Vector2(0, 40), new Vector2(900, 50), TextAnchor.MiddleCenter, true).Shadow();
            BuildKit();
        }

        void OnAnnounced(string text, bool urgent) { alertText = text; alert.text = ""; stripAt = 0; alert.color = urgent ? Ui.Blood : Ui.Ink; alertClock = 5f + text.Length * .03f; AudioManager.Ui(urgent ? Sfx.Bell : Sfx.Cloth, urgent ? .22f : .3f); }
        /// <summary>Shows how a cut, a stir or a throw went. Below 0 clears it.</summary>
        public static void JobResult(float q) { lastResult = q; resultAt = Time.time; }

        static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        void TickHud()
        {
            var g = GameManager.I; var me = PlayerCharacter.Local; var c = PlayerController.Local; if (c == null) return; float dt = Time.deltaTime; bool alive = !me.IsOut; var phase = g.CurPhase.Value; var work = WorkStation.Current;
            float w = me.Warmth.Value / 100f, hp = me.Health.Value / me.MaxHealth; warmth.Set(w + (w < .3f ? Mathf.Sin(Time.time * 31f) * .006f : 0)); health.Set(hp); healthShow = Mathf.MoveTowards(healthShow, hp < .985f || Kit ? 1f : 0f, dt * 1.4f); health.Alpha = healthShow;
            float t = g.Temp(me.OnGun ? -1 : TrainLayout.CarAt(me.Position)); tempText.text = $"{Mathf.RoundToInt(t)}°C"; tempText.color = t < 5 ? Ui.Frost : Ui.Amber;

            string st = phase switch
            {
                Phase.Depot => Session.Code != "" ? $"{PlayerCharacter.All.Count} of {Session.MaxPlayers} aboard\nTrain code {Session.Code}" : $"Warsaw depot\n{PlayerCharacter.All.Count} of {Session.MaxPlayers} aboard",
                Phase.Station => $"{Route.Stops[g.Leg.Value]}: fed {g.CrowdFed.Value} of {g.CrowdTotal.Value}\n" + (g.DepartTimer.Value >= 0 ? $"Leaving in {Mathf.CeilToInt(g.DepartTimer.Value)}" : $"Storm in {Clock(g.PhaseTimer.Value)}"),
                _ => ""
            };
            if (st != "") tagText.text = st; tagShow = Mathf.MoveTowards(tagShow, st != "" ? 1 : 0, dt * 2.5f); tag.gameObject.SetActive(tagShow > 0); tag.anchoredPosition = new Vector2(-18 + 310 * (1 - Mathf.SmoothStep(0, 1, tagShow)), -64); tag.localRotation = Quaternion.Euler(0, 0, 1.6f + Mathf.Sin(Time.time * .9f) * .5f);

            // The news comes in on a strip of teleprinter paper, letter by letter.
            alertClock -= dt; stripAt += dt; float drop = Mathf.Clamp01(Mathf.Min(stripAt * 5f, alertClock * 3f)); strip.gameObject.SetActive(alertClock > 0); strip.anchoredPosition = new Vector2(0, 60 - 82 * Mathf.SmoothStep(0, 1, drop)); int shown = Mathf.Min(alertText.Length, (int)(stripAt * 75f)); if (alert.text.Length != shown) alert.text = alertText.Substring(0, shown);

            string wn = "";
            if (me.Life.Value == LifeState.Downed) wn = PlayerCharacter.All.Count > 1 ? $"You are down. {Mathf.CeilToInt(me.Bleed.Value)} seconds for someone to reach you" : "You are down...";
            else if (me.Life.Value == LifeState.Dead) wn = "You are dead. You return at the next stop if the others make it";
            else if (w < .3f) wn = "You are freezing. Get inside!";
            else if (phase == Phase.Travel && g.Pressure.Value > GameManager.RedLine) wn = "Boiler over the red line. Vent it!";
            else if (phase == Phase.Travel && g.Water.Value < GameManager.LowWater) wn = "Boiler water is low. Open the injector!";
            else if (phase == Phase.Travel && g.Fuel.Value < 12) wn = "The fire is dying. Bring coal!";
            else if (phase == Phase.Travel && g.Pressure.Value < 40) wn = "Steam is low. The train is slowing.";
            else if (me.OnGun && c.Overheated) wn = "Barrel overheated";
            warn.text = work != null ? "" : wn; warn.color = new Color(1f, .55f, .3f, .7f + .3f * Mathf.Sin(Time.time * 6f));

            var info = c.TargetInfo; string p = "", key = null; bool bunk = me.BunkIndex.Value >= 0;
            if (alive && bunk) { p = "Get up"; key = "E"; } else if (alive && me.OnGun) { p = ""; } else if (alive && work == null && info.Text != null) { p = info.Text; if (info.Can) key = info.Grip || info.Hold > 0 ? "HOLD E" : "E"; if (info.Grip) p += c.Gripped != null ? "" : "   push or pull with the mouse"; }
            if (c.Checking) { p = ""; key = null; }
            prompt.text = p; prompt.color = key != null ? Ui.Bone : Ui.BoneDim; promptCap.gameObject.SetActive(key != null);
            if (key != null) { bool wide = key.Length > 1; var art = GameAssets.I.Ui(wide ? "ui_key_wide" : "ui_key"); if (promptCap.sprite != art) { promptCap.sprite = art; promptCap.rectTransform.sizeDelta = new Vector2(wide ? 62 : 28, 28); } promptKey.text = key; float half = prompt.preferredWidth / 2; promptCap.rectTransform.anchoredPosition = new Vector2(-half + (wide ? 25 : 8), 0); prompt.rectTransform.anchoredPosition = new Vector2(wide ? 35 : 18, 0); } else prompt.rectTransform.anchoredPosition = Vector2.zero;
            holdBar.gameObject.SetActive(c.HoldProgress > 0 && c.HoldProgress < 1); holdFill.sizeDelta = new Vector2(150 * c.HoldProgress, 5);
            dot.enabled = alive && !bunk && work == null && c.AimBlend < .5f && !(c.HoldProgress > 0);

            bool check = c.Checking, dial = check || alive && work == null && info.HasDial; timing.On = dial; timingText.text = check ? c.ActiveCheck.Value.Text.ToUpper() : "";
            if (check) { var k = c.ActiveCheck.Value; timing.Gold(k.Lo, k.Hi); timing.Set(c.CheckAt, true); } else if (dial) { timing.Gold(info.Lo, info.Hi); timing.Set(info.Dial); }
            float since = Time.time - resultAt; bool say = lastResult >= 0 && since < 1f; result.enabled = say; if (say) { result.text = lastResult > .88f ? "PERFECT" : lastResult >= .6f ? "GOOD" : lastResult > .25f ? "ROUGH" : "MISSED"; var rc = lastResult > .88f ? Ui.Amber : lastResult >= .6f ? Ui.Leaf : lastResult > .25f ? Ui.Bone : Ui.Ember; rc.a = Mathf.Clamp01(2.4f - since * 2.4f); result.color = rc; result.rectTransform.localScale = Vector3.one * (1f + .35f * Mathf.Exp(-since * 14f)); }
            workRow.gameObject.SetActive(work != null); if (work != null) { workHint.text = work.Hint; workFill.rectTransform.sizeDelta = new Vector2(320 * Mathf.Clamp01(work.Done01), 6); }

            var place = c.PlaceSpot; placeMark.enabled = place.HasValue; if (place.HasValue) { var v = RetroCamera.I.Cam.WorldToViewportPoint(place.Value); placeMark.rectTransform.anchorMin = placeMark.rectTransform.anchorMax = new Vector2(v.x, v.y); placeMark.rectTransform.localScale = new Vector3(1, .45f, 1); }
            foreach (var h in hitMarks) { var hc = h.color; hc.a = c.HitFlash; h.color = hc; }
            heat.On = me.OnGun; if (me.OnGun) heat.Set(c.Heat);

            var item = me.Held.Value; heldRow.gameObject.SetActive(alive && !item.Empty && work == null);
            if (!item.Empty) { held.text = Items.IsMade(item.Id) ? $"{item}  <size=20><color=#e9b45a>{Items.Grade(item.Q)}</color></size>" : item.ToString(); itemIcon.sprite = Icon(item.Id); dropText.text = place.HasValue ? "let go to set it down here" : "drop, hold to place"; }
            var wi = WeaponInfo.Get(me.Weapon.Value); bool rifle = me.Weapon.Value == WeaponId.Rifle && c.Armed && !me.OnGun && work == null; weaponText.enabled = alive && work == null;
            weaponText.text = me.OnGun ? "E  climb down" : c.Reloading ? "reloading" : (c.Armed ? "" : "Q  ") + wi.Name.ToLower(); weaponText.color = c.Armed ? Ui.Bone : Ui.BoneDim;
            for (int i = 0; i < 5; i++) { rounds[i].enabled = rifle; rounds[i].color = i < me.Mag.Value ? Color.white : new Color(0, 0, 0, .45f); }
            ammoText.enabled = alive && work == null && c.Armed && !me.OnGun && wi.Mag > 1; ammoText.text = rifle ? me.Reserve.Value.ToString() : $"{me.Mag.Value} / {me.Reserve.Value}";

            int inBed = 0, up = 0; foreach (var pl in PlayerCharacter.All) if (!pl.IsOut) { if (pl.BunkIndex.Value >= 0) inBed++; else up++; }
            sleepText.text = g.Warp.Value ? "Sleeping..." : me.BunkIndex.Value >= 0 && up > 0 ? $"{inBed} of {inBed + up} in bed" : "";
            TickTags(); TickKit();
        }

        static readonly Dictionary<ItemId, Sprite> icons = new();
        static Sprite Icon(ItemId id) { if (icons.TryGetValue(id, out var s) && s != null) return s; var t = GameAssets.I.itemIcons[(int)id]; return icons[id] = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), C); }

        void TickTags()
        {
            int n = 0; var cam = RetroCamera.I.Cam;
            foreach (var p in PlayerCharacter.All)
            {
                if (p.IsOwner || p.Life.Value == LifeState.Dead) continue;
                bool down = p.Life.Value == LifeState.Downed; var vis = p.GetComponent<PlayerVisual>(); var world = down || vis == null ? p.transform.position + Vector3.up * .9f : vis.HeadPoint; float d = (world - cam.transform.position).magnitude;
                if (d > (down ? 40f : 8f)) continue;
                var v = cam.WorldToViewportPoint(world); if (v.z < .2f) continue;
                if (n >= tags.Count) tags.Add(Ui.Label(hud, "", 21, Ui.Bone, Vector2.zero, BC, Vector2.zero, new Vector2(300, 26), TextAnchor.LowerCenter).Shadow());
                var t = tags[n++]; t.enabled = true; t.text = down ? $"{p.DisplayName.Value} is down" : p.DisplayName.Value.ToString(); t.color = down ? Ui.Ember : Color.Lerp(PlayerVisual.Colors[p.ColorIndex], Color.white, .25f);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(v.x, v.y);
            }
            for (; n < tags.Count; n++) tags[n].enabled = false;
        }

        // ---- Field kit: hold Tab -------------------------------------------------------------------------------

        RectTransform kit; Text kitStops, kitState, kitOrders; float kitUp;
        static bool Kit { get { bool k = GameplayInput && GameInput.Kit.IsPressed();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            k |= TestKit;
#endif
            return k; } }
        void BuildKit()
        {
            kit = Ui.Node("Kit", hud, C, C, Vector2.zero, new Vector2(860, 560)); var g = Ui.Device(kit, "ui_device_wide", C, C, Vector2.zero); Heading(g, "Field kit");
            Ui.Label(g, "THE LINE", 18, Ui.AmberDim, TL, TL, new Vector2(24, -64), new Vector2(200, 22)); kitStops = Ui.Label(g, "", 23, Ui.Amber, TL, TL, new Vector2(24, -88), new Vector2(230, 220)); kitStops.lineSpacing = 1.04f;
            Ui.Label(g, "THE TRAIN", 18, Ui.AmberDim, TL, TL, new Vector2(24, -300), new Vector2(200, 22)); kitState = Ui.Label(g, "", 21, Ui.Amber, TL, TL, new Vector2(24, -324), new Vector2(330, 160)); kitState.lineSpacing = 1.02f;
            var keys = new[] { ("USE, GRIP A LEVER (HOLD)", "E"), ("DROP, PLACE WITH CARE (HOLD)", "G"), ("WEAPON IN HAND", "Q"), ("RELOAD", "R"), ("AIM", "RMB"), ("SPRINT", "SHIFT"), ("FIELD KIT", "TAB") };
            for (int i = 0; i < keys.Length; i++) { float y = -64 - i * 30; if (i == 6) { var row = Ui.Pic(g, "ui_row", TR, TR, new Vector2(-14, y + 1), new Vector2(384, 28)); row.color = Color.white; } Ui.Label(g, keys[i].Item1, 21, i == 6 ? Ui.Glass : Ui.Amber, TR, TR, new Vector2(-110, y), new Vector2(278, 26), TextAnchor.MiddleLeft); Ui.Label(g, keys[i].Item2, 21, i == 6 ? Ui.Glass : Ui.Amber, TR, TR, new Vector2(-26, y), new Vector2(90, 26), TextAnchor.MiddleRight); }
            Ui.Label(g, "ORDERS", 18, Ui.AmberDim, TR, TR, new Vector2(-14, -300), new Vector2(374, 22)); kitOrders = Ui.Label(g, "", 20, Ui.Amber, TR, TR, new Vector2(-14, -324), new Vector2(374, 160)); kitOrders.lineSpacing = 1.02f; kit.gameObject.SetActive(false);
        }

        void TickKit()
        {
            kitUp = Mathf.MoveTowards(kitUp, Kit ? 1 : 0, Time.deltaTime * 6f); bool on = kitUp > 0; if (kit.gameObject.activeSelf != on) { kit.gameObject.SetActive(on); if (on) AudioManager.Ui(Sfx.Cloth, .5f); } if (!on) return;
            float s = Mathf.SmoothStep(0, 1, kitUp); kit.anchoredPosition = new Vector2(0, -620 * (1 - s)); kit.localRotation = Quaternion.Euler(0, 0, 5 * (1 - s));
            var g = GameManager.I; var phase = g.CurPhase.Value; string l = ""; for (int i = 0; i < Route.Stops.Length; i++) l += (i < g.Leg.Value ? "<color=#a87833>" : i == g.Leg.Value ? "> <color=#f2b044>" : "<color=#f2b044>") + Route.Stops[i].ToUpper() + "</color>" + (phase == Phase.Travel && i == g.Leg.Value + 1 ? $"   {Mathf.Max(0, g.ToStop) / 1000f:0.0} KM" : "") + "\n"; kitStops.text = l;
            string Bar(float v) { int n = Mathf.RoundToInt(Mathf.Clamp01(v / 100f) * 14); return new string('|', n) + "<color=#5c4119>" + new string('|', 14 - n) + "</color>"; }
            kitState.text = $"HOPE  {Bar(g.Hope.Value)}  {Mathf.RoundToInt(g.Hope.Value)}\nTRAIN  {Bar(g.Hull.Value)}  {Mathf.RoundToInt(g.Hull.Value)}\n{g.Meals.Value} MEALS IN THE HOT BOX" + (g.Meals.Value > 0 ? $", {Items.Grade((int)g.MealQ.Value).ToUpper()}" : "") + $"\n{g.CoalStock.Value} COAL,  {g.Ammo.Value} ROUNDS,  {g.Fausts.Value} PANZERFAUST\n{PlayerCharacter.All.Count} CREW ABOARD";
            kitOrders.text = phase switch
            {
                Phase.Depot => "Learn the galley, then open the regulator in the engine to leave.\nChop food, melt snow in a pot, stir it. Store the meals in the hot box.",
                Phase.Travel when g.Leg.Value == 0 => "Cook more than you think you need. Keep the fire near 45, water between 40 and 90. Read the strip chart: slow for curves, brake for the station. Sleep to skip ahead.",
                Phase.Travel => "Nobody knows how many are waiting. Slow for curves, brake by hand for the platform, and keep the doors shut.",
                Phase.Station => "Carry the meals to the platform table. Take the crates and sacks. Warm up by the fire barrel. Open the regulator to leave.",
                _ => ""
            };
        }

        // ---- Reward --------------------------------------------------------------------------------------------

        class Card { public RectTransform root; public RawImage icon; public Text name, desc, rarity, votes; public UiButton button; }
        readonly Card[] cards = new Card[3]; Text rewardTitle, rewardNote;
        void BuildReward()
        {
            reward = Ui.Fill("Reward", root); Ui.Box(Ui.Fill("Dim", reward), new Color(.02f, .022f, .028f, .78f), true); var head = Ui.Pic(reward, "ui_strip", TC, TC, new Vector2(0, -46));
            rewardTitle = Ui.Label(head.transform, "", 23, Ui.Ink, C, C, Vector2.zero, new Vector2(730, 40), TextAnchor.MiddleCenter, true);
            rewardNote = Ui.Label(reward, "", 24, Ui.BoneDim, TC, TC, new Vector2(0, -104), new Vector2(1000, 30), TextAnchor.UpperCenter);
            for (int i = 0; i < 3; i++)
            {
                int id = i; var k = cards[i] = new Card(); var r = k.root = Ui.Pic(reward, "ui_card", C, C, new Vector2((i - 1) * 336, -44), null, true).rectTransform; r.localRotation = Quaternion.Euler(0, 0, (1 - i) * 1.2f + (i == 1 ? -.7f : 0));
                k.rarity = Ui.Label(r, "", 21, Ui.Ink, TC, TC, new Vector2(0, -50), new Vector2(260, 28), TextAnchor.MiddleCenter, true);
                k.icon = Ui.Node("Icon", r, TC, TC, new Vector2(0, -83), new Vector2(100, 100)).gameObject.AddComponent<RawImage>(); k.icon.raycastTarget = false;
                k.name = Ui.Label(r, "", 24, Ui.Ink, TL, TL, new Vector2(24, -194), new Vector2(256, 56), TextAnchor.UpperLeft, true); k.name.lineSpacing = .9f;
                k.desc = Ui.Label(r, "", 21, Ui.Ink, TL, TL, new Vector2(24, -248), new Vector2(254, 66));
                k.votes = Ui.Label(r, "", 18, Ui.Blood, TL, TL, new Vector2(24, -320), new Vector2(254, 22), TextAnchor.UpperLeft, true);
                k.button = Ui.Button(r, "Requisition", 24, BC, BC, new Vector2(0, 18), new Vector2(258, 42), () => { PlayerCharacter.Local.VoteRpc(id); AudioManager.Ui(Sfx.Stamp, .8f); }, true);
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
                var u = Upgrades.All[g.Offers[i]]; k.name.text = u.Name; k.desc.text = u.Desc; k.rarity.text = u.Rarity.ToString(); k.rarity.color = Ui.RarityColors[(int)u.Rarity]; k.icon.texture = GameAssets.I.itemIcons[(int)u.Icon];
                string v = ""; foreach (var p in PlayerCharacter.All) if (p.Vote.Value == i) v += (v == "" ? "" : ", ") + p.DisplayName.Value; k.votes.text = v;
            }
        }

        // ---- Run over ------------------------------------------------------------------------------------------

        Text overTitle, overBody, overStamps; UiButton again;
        void BuildOver()
        {
            over = Ui.Fill("Run over", root); Ui.Box(Ui.Fill("Dim", over), new Color(.01f, .012f, .015f, .7f), true); var p = Ui.Device(over, "ui_device", C, C, Vector2.zero); overTitle = Heading(p, "End of the line");
            overBody = Ui.Label(p, "", 24, Ui.Amber, TL, TL, new Vector2(22, -70), new Vector2(490, 210)); overStamps = Coupon(p, "ui_coupon_brown", BL, BL, new Vector2(24, 76), .8f, 2f);
            again = Ui.Button(p, "BACK TO THE DEPOT", 26, BL, BL, new Vector2(10, 14), new Vector2(262, 44), () => GameManager.I.ReturnToDepotRpc());
            Ui.Button(p, "LEAVE THE TRAIN", 26, BR, BR, new Vector2(-10, 14), new Vector2(230, 44), () => Session.I.Leave());
        }

        void TickOver()
        {
            var g = GameManager.I;
            overTitle.text = g.Ending.Value == EndReason.Victory ? "THE SEA, AT LAST" : "END OF THE LINE";
            string why = g.Ending.Value switch
            {
                EndReason.Victory => "The ships at Marseille are still loading. The train made it.",
                EndReason.CrewDead => "Nobody was left to feed the fire.",
                EndReason.NoHope => "Word travels faster than trains. Nobody waits at the stations now.",
                EndReason.HullLost => "The train came apart on the open line.", _ => ""
            };
            overBody.text = $"{why}\n\nLast stop reached: {Route.Stops[g.Leg.Value]}\nPeople fed: {g.TotalFed.Value}" + (g.TotalFed.Value > 0 ? $"  ({Items.Grade((int)g.ServedQ.Value)} food)" : "") + $"\nLeft hungry: {g.TotalMissed.Value}\nClean stops: {g.CleanStops.Value}\nAttackers stopped: {g.Kills.Value}";
            overStamps.text = $"+{g.Stamps.Value}";
            bool host = g.IsServer; again.interactable = host; again.Label.text = host ? "BACK TO THE DEPOT" : "WAITING FOR THE HOST";
        }
    }
}
