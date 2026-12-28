using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CookingTrain
{
    /// <summary>Owns every screen and decides who gets the mouse.</summary>
    [DefaultExecutionOrder(-30)]
    public partial class UIManager : MonoBehaviour
    {
        public static UIManager I { get; private set; }
        /// <summary>True when the player is in control of their character.</summary>
        public static bool GameplayInput { get; private set; }
        /// <summary>True on the main menu, where the camera drifts around the train.</summary>
        public static bool CameraTaken { get; private set; } = true;

        enum Page { None, Title, Join, Skills, Settings, Pause, Connecting }
        Page page = Page.Title, back = Page.Title;
        RectTransform root, titlePage, joinPage, skillsPage, settingsPage, pausePage, connectPage, hud, reward, over;
        Text notice, stampsLabel, skillStamps, connectText; float connectClock, orbit; GameObject noticeStrip;
        static bool InGame => GameManager.I != null && GameManager.I.IsSpawned && PlayerCharacter.Local != null;
        static readonly Vector2 TL = new(0, 1), TR = new(1, 1), TC = new(.5f, 1), BL = Vector2.zero, BR = new(1, 0), BC = new(.5f, 0), C = new(.5f, .5f);

        void Awake()
        {
            I = this; GameInput.Enable(); CameraTaken = true; GameplayInput = false;
            var canvas = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); canvas.transform.SetParent(transform, false);
            var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 10;
            var s = canvas.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1280, 720); s.matchWidthOrHeight = 1f;
            root = (RectTransform)canvas.transform;
            if (EventSystem.current == null) { var e = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); e.transform.SetParent(transform, false); }
            BuildHud(); BuildReward(); BuildOver(); BuildTitle(); BuildJoin(); BuildSkills(); BuildSettings(); BuildPause(); BuildConnecting();
            GameManager.Announced += OnAnnounced;
            Show(Page.Title);
        }

        void OnDestroy() { GameManager.Announced -= OnAnnounced; if (I == this) I = null; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        void Show(Page p)
        {
            page = p;
            titlePage.gameObject.SetActive(p == Page.Title); joinPage.gameObject.SetActive(p == Page.Join); skillsPage.gameObject.SetActive(p == Page.Skills);
            settingsPage.gameObject.SetActive(p == Page.Settings); pausePage.gameObject.SetActive(p == Page.Pause); connectPage.gameObject.SetActive(p == Page.Connecting);
            if (p == Page.Title) { notice.text = Session.Notice; noticeStrip.SetActive(!string.IsNullOrEmpty(Session.Notice)); stampsLabel.text = SaveData.Current.stamps.ToString(); }
            if (p == Page.Skills) RefreshSkills();
            if (p == Page.Pause) RefreshPause();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>A dark page with one device in the middle. Returns the glass, already headed.</summary>
        RectTransform Screen1(string title, string art, out RectTransform whole)
        {
            whole = Ui.Fill(title, root); Ui.Box(Ui.Fill("Dim", whole), new Color(.01f, .012f, .015f, .62f), true);
            var g = Ui.Device(whole, art, C, C, Vector2.zero); Heading(g, title); return g;
        }
        static Text Heading(RectTransform g, string title)
        {
            var t = Ui.Label(g, title.ToUpper(), 30, Ui.Amber, TL, TL, new Vector2(22, -14), new Vector2(480, 36)); var line = Ui.Node("Rule", g, TL, TL, new Vector2(18, -54), new Vector2(0, 2)); line.anchorMax = Vector2.one; line.sizeDelta = new Vector2(-36, 2); Ui.Box(line, Ui.AmberDim); return t;
        }

        /// <summary>A food coupon with an amount typed on it.</summary>
        static Text Coupon(Transform parent, string art, Vector2 anchor, Vector2 pivot, Vector2 pos, float scale, float tilt)
        {
            var c = Ui.Pic(parent, art, anchor, pivot, pos); c.rectTransform.localScale = Vector3.one * scale; c.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt); bool brown = art.EndsWith("brown"); var ink = brown ? new Color(.34f, .17f, .07f) : Ui.Violet;
            Ui.Label(c.transform, "VALUE", 13, ink, TL, TL, new Vector2(50, -72), new Vector2(90, 16), TextAnchor.UpperLeft, true); return Ui.Label(c.transform, "0", 48, ink, TL, TL, new Vector2(48, -82), new Vector2(170, 56), TextAnchor.UpperLeft, true);
        }

        // ---- Title ---------------------------------------------------------------------------------------------

        void BuildTitle()
        {
            titlePage = Ui.Fill("Title", root);
            Ui.Label(titlePage, "COOKING\nTRAIN", 84, Ui.Bone, TL, TL, new Vector2(52, -40), new Vector2(520, 190), TextAnchor.UpperLeft, true).Shadow().lineSpacing = .84f;
            Ui.Label(titlePage, "Europe, the second winter without a sun. The line still runs.", 21, Ui.BoneDim, TL, TL, new Vector2(56, -206), new Vector2(520, 26)).Shadow();
            var g = Ui.Device(titlePage, "ui_device_title", TL, TL, new Vector2(44, -246)); float y = -16;
            void Item(string s, string k, System.Action a) { Ui.Button(g, s, 28, TL, TL, new Vector2(8, y), new Vector2(304, 40), a, false, k); y -= 45; }
            Item("HOST A TRAIN", "", () => { SaveData.Save(); Session.I.HostOnline(); Show(Page.Connecting); });
            Item("JOIN A TRAIN", "", () => Show(Page.Join));
            Item("RIDE ALONE", "", () => { SaveData.Save(); if (Session.I.Host()) Show(Page.Connecting); else Show(Page.Title); });
            Item("JOURNAL", "", () => { back = Page.Title; Show(Page.Skills); });
            Item("SETTINGS", "", () => { back = Page.Title; Show(Page.Settings); });
            Item("QUIT", "", Application.Quit);
            stampsLabel = Coupon(titlePage, "ui_coupon", BR, BR, new Vector2(-40, 34), .86f, -3f);
            var strip = Ui.Pic(titlePage, "ui_strip", BL, BL, new Vector2(44, 40)); noticeStrip = strip.gameObject; notice = Ui.Label(strip.transform, "", 18, Ui.Ink, C, C, new Vector2(0, 1), new Vector2(700, 40), TextAnchor.MiddleLeft, true);
        }

        // ---- Join ----------------------------------------------------------------------------------------------

        InputField address, nameField;
        void BuildJoin()
        {
            var p = Screen1("Join a train", "ui_device_title", out joinPage);
            Ui.Label(p, "YOUR NAME", 18, Ui.AmberDim, TL, TL, new Vector2(20, -64), new Vector2(280, 22)); nameField = Ui.Field(p, SaveData.Current.playerName, TL, TL, new Vector2(18, -86), new Vector2(284, 36), 14);
            Ui.Label(p, "TRAIN CODE", 18, Ui.AmberDim, TL, TL, new Vector2(20, -132), new Vector2(280, 22)); address = Ui.Field(p, "", TL, TL, new Vector2(18, -154), new Vector2(284, 36), 64);
            Ui.Label(p, "The host finds it in the pause menu.", 17, Ui.AmberDim, TL, TL, new Vector2(20, -196), new Vector2(286, 22));
            Ui.Button(p, "JOIN", 28, BL, BL, new Vector2(8, 12), new Vector2(148, 44), () =>
            {
                SaveData.Current.playerName = nameField.text; SaveData.Save();
                if (Session.I.Join(address.text)) Show(Page.Connecting); else Show(Page.Title);
            });
            Ui.Button(p, "BACK", 28, BR, BR, new Vector2(-8, 12), new Vector2(148, 44), () => Show(Page.Title));
        }

        void BuildConnecting()
        {
            connectPage = Ui.Fill("Connecting", root); Ui.Box(Ui.Fill("Dim", connectPage), new Color(0, 0, 0, .72f), true); var g = Ui.Device(connectPage, "ui_device_small", C, C, Vector2.zero);
            connectText = Ui.Label(g, "", 28, Ui.Amber, TL, TL, new Vector2(22, -24), new Vector2(400, 40)); Ui.Button(g, "CANCEL", 24, BR, BR, new Vector2(-10, 10), new Vector2(130, 38), () => Session.I.Leave());
        }

        // ---- Settings ------------------------------------------------------------------------------------------

        void BuildSettings()
        {
            var p = Screen1("Settings", "ui_device", out settingsPage); var s = SaveData.Current; float y = -78;
            Text Row(string n) => Ui.Label(p, n, 24, Ui.Amber, TL, TL, new Vector2(22, y), new Vector2(240, 30));
            Row("YOUR NAME"); var nm = Ui.Field(p, s.playerName, TL, TL, new Vector2(232, y + 3), new Vector2(274, 36), 14); nm.onEndEdit.AddListener(v => s.playerName = v); y -= 60;
            Row("VOLUME"); Ui.Slide(p, 0, 1, s.volume, new Vector2(232, y - 5), new Vector2(274, 20), v => s.volume = v); y -= 56;
            Row("LOOK SPEED"); Ui.Slide(p, .2f, 3f, s.sensitivity, new Vector2(232, y - 5), new Vector2(274, 20), v => s.sensitivity = v); y -= 56;
            var px = Row(""); void Px() => px.text = $"PICTURE: {s.pixelHeight} LINES"; Px();
            Ui.Slide(p, 180, 720, s.pixelHeight, new Vector2(232, y - 5), new Vector2(274, 20), v => { s.pixelHeight = Mathf.RoundToInt(v / 20f) * 20; Px(); }); y -= 56;
            UiButton full = null; full = Ui.Button(p, "FULL SCREEN", 24, TL, TL, new Vector2(10, y + 6), new Vector2(506, 40), () => { s.fullscreen = !s.fullscreen; Screen.fullScreen = s.fullscreen; full.Key.text = Fs(); }, false, Fs());
            string Fs() => s.fullscreen ? "ON" : "OFF";
            Ui.Button(p, "DONE", 28, BR, BR, new Vector2(-10, 14), new Vector2(170, 46), () => { SaveData.Save(); Show(back); });
        }

        // ---- Pause ---------------------------------------------------------------------------------------------

        Text pauseInfo, pauseCode; UiButton pauseSkills, copy;
        void BuildPause()
        {
            var p = Screen1("The train does not wait", "ui_device", out pausePage); float y = -72;
            UiButton Item(string s, string k, System.Action a) { var b = Ui.Button(p, s, 29, TL, TL, new Vector2(10, y), new Vector2(508, 46), a, false, k); y -= 54; return b; }
            Item("BACK TO WORK", "ESC", () => Show(Page.None));
            pauseSkills = Item("JOURNAL", "", () => { back = Page.Pause; Show(Page.Skills); });
            Item("SETTINGS", "", () => { back = Page.Pause; Show(Page.Settings); });
            Item("LEAVE THE TRAIN", "", () => Session.I.Leave());
            Item("I AM STUCK", "", () => { Show(Page.None); PlayerController.Local.FreeMe(); });
            pauseInfo = Ui.Label(p, "", 21, Ui.AmberDim, BL, BL, new Vector2(22, 18), new Vector2(490, 60), TextAnchor.LowerLeft);
            pauseCode = Ui.Label(p, "", 34, Ui.Amber, BL, BL, new Vector2(22, 72), new Vector2(360, 42), TextAnchor.LowerLeft); copy = Ui.Button(p, "COPY", 24, BR, BR, new Vector2(-10, 70), new Vector2(130, 40), () => { GUIUtility.systemCopyBuffer = Session.Code; copy.Label.text = "COPIED"; });
        }
        void RefreshPause()
        {
            var net = Unity.Netcode.NetworkManager.Singleton; bool host = net != null && net.IsHost;
            bool coded = Session.Code != ""; pauseCode.text = coded ? "TRAIN CODE  " + Session.Code : ""; copy.gameObject.SetActive(coded); copy.Label.text = "COPY";
            pauseInfo.text = (coded ? "Anyone with the code can join, from anywhere.\n" : host ? $"No train code. People on your network can join at {Session.LocalAddress()}\n" : "") + "The game keeps running while this is open.";
            bool depot = GameManager.I != null && GameManager.I.CurPhase.Value is Phase.Depot or Phase.GameOver;
            pauseSkills.interactable = depot; pauseSkills.Key.text = depot ? "" : "AT THE DEPOT";
        }

        // ---- Journal: permanent skills -------------------------------------------------------------------------

        readonly UiButton[] skillButtons = new UiButton[Skills.All.Length]; readonly Text[] skillNotes = new Text[Skills.All.Length]; readonly Image[] skillPrices = new Image[Skills.All.Length];
        void BuildSkills()
        {
            skillsPage = Ui.Fill("Skills", root); Ui.Box(Ui.Fill("Dim", skillsPage), new Color(.01f, .012f, .015f, .7f), true); var p = Ui.Pic(skillsPage, "ui_journal", C, C, Vector2.zero, null, true).rectTransform;
            Ui.Label(p, "What the winter taught us", 32, Ui.Ink, TL, TL, new Vector2(66, -84), new Vector2(560, 40), TextAnchor.UpperLeft, true); skillStamps = Coupon(p, "ui_coupon", TR, TR, new Vector2(-54, -14), .56f, 2.5f);
            for (int b = 0; b < 3; b++)
            {
                float x = 66 + b * 354; Ui.Label(p, CookingTrain.Skills.Branches[b], 27, Ui.Blood, TL, TL, new Vector2(x, -138), new Vector2(320, 32), TextAnchor.UpperLeft, true);
                Ui.Box(Ui.Node("Rule", p, TL, TL, new Vector2(x, -172), new Vector2(330, 2)), new Color(.15f, .10f, .07f, .55f));
            }
            for (int i = 0; i < CookingTrain.Skills.All.Length; i++)
            {
                int id = i; var s = CookingTrain.Skills.All[i];
                var btn = Ui.Button(p, s.Name, 21, TL, TL, new Vector2(66 + s.Branch * 354, -182 - s.Tier * 82), new Vector2(330, 74), () => Buy(id), true);
                btn.Label.alignment = TextAnchor.UpperLeft; btn.Label.rectTransform.anchoredPosition = new Vector2(12, -9);
                Ui.Label(btn.transform, s.Desc + (s.Crew ? " Whole crew." : ""), 19, new Color(.15f, .10f, .07f, .9f), TL, TL, new Vector2(12, -36), new Vector2(306, 40));
                skillButtons[i] = btn; skillPrices[i] = Ui.Pic(btn.transform, "ui_coupon_small", TR, TR, new Vector2(-6, -5), new Vector2(66, 27)); skillNotes[i] = Ui.Label(btn.transform, "", 17, Ui.Violet, TR, TR, new Vector2(-6, -5), new Vector2(66, 27), TextAnchor.MiddleCenter, true);
            }
            Ui.Button(p, "Close", 24, BR, BR, new Vector2(-60, 44), new Vector2(130, 40), () => Show(back), true);
        }

        void Buy(int id)
        {
            var s = SaveData.Current; var sk = CookingTrain.Skills.All[id];
            if (CookingTrain.Skills.Has(s.skills, id) || !CookingTrain.Skills.Unlocked(s.skills, id) || s.stamps < sk.Cost) { AudioManager.Ui(Sfx.DryFire); return; }
            s.stamps -= sk.Cost; s.skills |= 1u << id; SaveData.Save(); AudioManager.Ui(Sfx.Stamp, .9f); RefreshSkills();
            if (PlayerCharacter.Local != null) PlayerCharacter.Local.Reintroduce();
        }

        void RefreshSkills()
        {
            var s = SaveData.Current; skillStamps.text = s.stamps.ToString();
            for (int i = 0; i < skillButtons.Length; i++)
            {
                bool has = CookingTrain.Skills.Has(s.skills, i), open = CookingTrain.Skills.Unlocked(s.skills, i); int cost = CookingTrain.Skills.All[i].Cost;
                skillButtons[i].interactable = !has && open; skillPrices[i].enabled = !has; var pc = Color.white; pc.a = open && s.stamps >= cost ? 1f : .45f; skillPrices[i].color = pc;
                skillNotes[i].text = has ? "known" : cost.ToString(); var c = has ? Ui.Blood : Ui.Violet; c.a = has || open ? 1f : .5f; skillNotes[i].color = c; if (has) skillButtons[i].Label.color = Ui.Ink;
            }
        }

        // ---- Frame ---------------------------------------------------------------------------------------------

        void Update()
        {
            bool game = InGame;
            CameraTaken = !game;
            if (page == Page.Connecting)
            {
                connectClock += Time.unscaledDeltaTime; connectText.text = (Session.Stage != "" ? Session.Stage : "RAISING STEAM") + new string('.', (int)(connectClock * 2) % 4);
                if (game && !Session.Working) { connectClock = 0; Show(Page.None); if (Session.Code != "" && Unity.Netcode.NetworkManager.Singleton.IsHost) OnAnnounced($"Train code {Session.Code}. Anyone who types it can join.", false); else if (Session.Fallback != "") OnAnnounced(Session.Fallback, true); }
                else if (connectClock > 60f && Session.I != null) { connectClock = 0; Session.I.Leave("Nobody answered."); }
                else if (!game && !Session.Working && Session.Notice != "" && connectClock > .5f) { connectClock = 0; Show(Page.Title); }
            }
            if (game && !Session.Working && page is Page.Title or Page.Join && game && !Session.Working) Show(Page.None);
            if (game && GameInput.Pause.WasPressedThisFrame()) { if (page == Page.None && WorkStation.Current != null) WorkStation.Current.Leave(); else Show(page == Page.None ? Page.Pause : Page.None); }

            bool voting = game && GameManager.I.CurPhase.Value == Phase.Reward, ended = game && GameManager.I.CurPhase.Value == Phase.GameOver;
            hud.gameObject.SetActive(game && !ended && !voting && page is Page.None); reward.gameObject.SetActive(voting && page == Page.None); over.gameObject.SetActive(ended && page == Page.None);
            if (game) TickHud(); if (voting) TickReward(); if (ended) TickOver();

            GameplayInput = game && page == Page.None && !voting && !ended && (!ForceCursor || TestInput);
            var want = GameplayInput && !ForceCursor ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != want) Cursor.lockState = want; Cursor.visible = !GameplayInput;
            if (RetroCamera.I != null) RetroCamera.I.FadeTarget = game && GameManager.I.Warp.Value ? .82f : 0f;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void TestShow(string p) { back = InGame ? Page.None : Page.Title; Show((Page)System.Enum.Parse(typeof(Page), p)); }
        public static bool TestKit;
#endif
        /// <summary>Lets automated checks run without grabbing the mouse.</summary>
        public static bool ForceCursor, TestInput;

        void LateUpdate()
        {
            if (!CameraTaken || RetroCamera.I == null) return;
            orbit += Time.deltaTime; var cam = RetroCamera.I.Cam; float a = Mathf.Sin(orbit * .07f) * .5f;
            cam.transform.position = new Vector3(8.6f + Mathf.Sin(orbit * .11f) * 1.2f, 2.0f + Mathf.Sin(orbit * .09f) * .5f, 27.5f + a * 5f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(4.2f, 2.7f, 8f) - cam.transform.position); cam.fieldOfView = 46f;
        }
    }
}
