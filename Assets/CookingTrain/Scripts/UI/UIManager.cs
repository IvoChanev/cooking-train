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
        Text notice, stampsLabel, skillStamps, connectText; float connectClock, orbit;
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
            if (p == Page.Title) { notice.text = Session.Notice; stampsLabel.text = $"{SaveData.Current.stamps} ration stamps"; }
            if (p == Page.Skills) RefreshSkills();
            if (p == Page.Pause) RefreshPause();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ---- Title ---------------------------------------------------------------------------------------------

        void BuildTitle()
        {
            titlePage = Ui.Fill("Title", root);
            var shade = Ui.Node("Shade", titlePage, TL, TL, Vector2.zero, new Vector2(470, 0)); shade.anchorMin = Vector2.zero; Ui.Box(shade, new Color(.04f, .035f, .035f, .72f));
            Ui.Label(titlePage, "COOKING\nTRAIN", 82, Ui.Bone, TL, TL, new Vector2(48, -54), new Vector2(420, 190), TextAnchor.UpperLeft, true).lineSpacing = .86f;
            Ui.Label(titlePage, "Europe, the second winter without a sun.\nThe stations are full. The line still runs.", 25, Ui.PaperDim, TL, TL, new Vector2(52, -226), new Vector2(400, 60));
            float y = -318;
            void Item(string s, System.Action a) { Ui.Button(titlePage, s, 34, TL, TL, new Vector2(42, y), new Vector2(380, 46), a); y -= 50; }
            Item("Host a train", () => { SaveData.Save(); if (Session.I.Host()) Show(Page.Connecting); else Show(Page.Title); });
            Item("Join a train", () => Show(Page.Join));
            Item("Skills", () => { back = Page.Title; Show(Page.Skills); });
            Item("Settings", () => { back = Page.Title; Show(Page.Settings); });
            Item("Quit", Application.Quit);
            stampsLabel = Ui.Label(titlePage, "", 25, Ui.Ember, BL, BL, new Vector2(56, 64), new Vector2(380, 26));
            notice = Ui.Label(titlePage, "", 25, Ui.Ember, BL, BL, new Vector2(56, 24), new Vector2(390, 30)); notice.color = new Color(1f, .7f, .5f);
        }

        // ---- Join ----------------------------------------------------------------------------------------------

        InputField address, nameField;
        RectTransform Sheet(string title, Vector2 size)
        {
            var page = Ui.Fill(title, root); Ui.Box(Ui.Fill("Dim", page), new Color(0, 0, 0, .55f), true);
            var p = Ui.Node("Sheet", page, C, C, Vector2.zero, size); Ui.PaperBox(p, true);
            Ui.Label(p, title, 44, Ui.Ink, TL, TL, new Vector2(34, -26), new Vector2(size.x - 60, 50), TextAnchor.UpperLeft, true);
            var line = Ui.Node("Rule", p, TL, TL, new Vector2(34, -82), new Vector2(size.x - 68, 2)); Ui.Box(line, Ui.Ink);
            return p;
        }

        void BuildJoin()
        {
            var p = Sheet("Join a train", new Vector2(560, 400)); joinPage = (RectTransform)p.parent;
            Ui.Label(p, "Your name", 24, Ui.Ink, TL, TL, new Vector2(34, -98), new Vector2(300, 24));
            nameField = Ui.Field(p, SaveData.Current.playerName, TL, TL, new Vector2(34, -124), new Vector2(492, 40), 14);
            Ui.Label(p, "Host address", 24, Ui.Ink, TL, TL, new Vector2(34, -178), new Vector2(300, 24));
            address = Ui.Field(p, SaveData.Current.lastAddress, TL, TL, new Vector2(34, -204), new Vector2(492, 40), 64);
            Ui.Label(p, "The host can read their address from the pause menu.", 21, new Color(.13f, .1f, .08f, .75f), TL, TL, new Vector2(34, -252), new Vector2(492, 24));
            Ui.Button(p, "Join", 32, BL, BL, new Vector2(34, 34), new Vector2(236, 48), () =>
            {
                SaveData.Current.playerName = nameField.text; SaveData.Current.lastAddress = address.text; SaveData.Save();
                if (Session.I.Join(address.text)) Show(Page.Connecting); else Show(Page.Title);
            }, true);
            Ui.Button(p, "Back", 32, BR, BR, new Vector2(-34, 34), new Vector2(236, 48), () => Show(Page.Title), true);
        }

        void BuildConnecting()
        {
            connectPage = Ui.Fill("Connecting", root); Ui.Box(Ui.Fill("Dim", connectPage), new Color(0, 0, 0, .75f), true);
            connectText = Ui.Label(connectPage, "", 34, Ui.Bone, C, C, Vector2.zero, new Vector2(800, 60), TextAnchor.MiddleCenter);
            Ui.Button(connectPage, "Cancel", 28, C, C, new Vector2(0, -70), new Vector2(150, 44), () => Session.I.Leave());
        }

        // ---- Settings ------------------------------------------------------------------------------------------

        void BuildSettings()
        {
            var p = Sheet("Settings", new Vector2(620, 520)); settingsPage = (RectTransform)p.parent; var s = SaveData.Current;
            float y = -100;
            Text Row(string n) { var t = Ui.Label(p, n, 26, Ui.Ink, TL, TL, new Vector2(34, y), new Vector2(540, 28)); return t; }
            Row("Your name"); var nm = Ui.Field(p, s.playerName, TL, TL, new Vector2(270, y + 6), new Vector2(316, 38), 14); nm.onEndEdit.AddListener(v => s.playerName = v); y -= 62;
            Row("Volume"); Ui.Slide(p, 0, 1, s.volume, new Vector2(270, y - 4), new Vector2(316, 22), v => s.volume = v); y -= 54;
            Row("Look speed"); Ui.Slide(p, .2f, 3f, s.sensitivity, new Vector2(270, y - 4), new Vector2(316, 22), v => s.sensitivity = v); y -= 54;
            var px = Row(""); void Px() => px.text = $"Picture: {s.pixelHeight} lines"; Px();
            Ui.Slide(p, 180, 720, s.pixelHeight, new Vector2(270, y - 4), new Vector2(316, 22), v => { s.pixelHeight = Mathf.RoundToInt(v / 20f) * 20; Px(); }); y -= 56;
            UiButton full = null; full = Ui.Button(p, "", 26, TL, TL, new Vector2(20, y), new Vector2(300, 40), () => { s.fullscreen = !s.fullscreen; Screen.fullScreen = s.fullscreen; full.Label.text = Fs(); }, true); full.Label.text = Fs();
            string Fs() => s.fullscreen ? "Full screen: on" : "Full screen: off";
            Ui.Button(p, "Done", 32, BR, BR, new Vector2(-34, 30), new Vector2(200, 48), () => { SaveData.Save(); Show(back); }, true);
        }

        // ---- Pause ---------------------------------------------------------------------------------------------

        Text pauseInfo; UiButton pauseSkills;
        void BuildPause()
        {
            var p = Sheet("Stopped for a breath", new Vector2(600, 480)); pausePage = (RectTransform)p.parent;
            pauseInfo = Ui.Label(p, "", 23, Ui.Ink, TL, TL, new Vector2(34, -96), new Vector2(530, 60));
            float y = -168; UiButton Item(string s, System.Action a) { var b = Ui.Button(p, s, 32, TL, TL, new Vector2(20, y), new Vector2(540, 48), a, true); y -= 56; return b; }
            Item("Back to work", () => Show(Page.None));
            pauseSkills = Item("Skills", () => { back = Page.Pause; Show(Page.Skills); });
            Item("Settings", () => { back = Page.Pause; Show(Page.Settings); });
            Item("Leave the train", () => Session.I.Leave());
        }
        void RefreshPause()
        {
            var net = Unity.Netcode.NetworkManager.Singleton; bool host = net != null && net.IsHost;
            pauseInfo.text = (host ? $"Friends on your network can join at {Session.LocalAddress()}\n" : "") + "The train does not wait. The game keeps running.";
            bool depot = GameManager.I != null && GameManager.I.CurPhase.Value is Phase.Depot or Phase.GameOver;
            pauseSkills.interactable = depot; pauseSkills.Label.text = depot ? "Skills" : "Skills (only at the depot)";
        }

        // ---- Skills --------------------------------------------------------------------------------------------

        readonly UiButton[] skillButtons = new UiButton[Skills.All.Length]; readonly Text[] skillNotes = new Text[Skills.All.Length];
        void BuildSkills()
        {
            var p = Sheet("Skills", new Vector2(1160, 660)); skillsPage = (RectTransform)p.parent;
            skillStamps = Ui.Label(p, "", 28, Ui.Blood, TR, TR, new Vector2(-34, -38), new Vector2(500, 30), TextAnchor.UpperRight);
            for (int b = 0; b < 3; b++)
            {
                float x = 34 + b * 368;
                Ui.Label(p, CookingTrain.Skills.Branches[b], 30, Ui.Ink, TL, TL, new Vector2(x, -96), new Vector2(340, 34), TextAnchor.UpperLeft, true);
                var line = Ui.Node("Thread", p, TL, TL, new Vector2(x + 2, -138), new Vector2(3, 430)); Ui.Box(line, new Color(.13f, .1f, .08f, .4f));
            }
            for (int i = 0; i < CookingTrain.Skills.All.Length; i++)
            {
                int id = i; var s = CookingTrain.Skills.All[i];
                var btn = Ui.Button(p, s.Name, 26, TL, TL, new Vector2(34 + s.Branch * 368 + 14, -138 - s.Tier * 88), new Vector2(338, 78), () => Buy(id), true);
                btn.Label.alignment = TextAnchor.UpperLeft; btn.Label.rectTransform.anchoredPosition = new Vector2(14, -6);
                Ui.Label(btn.transform, s.Desc + (s.Crew ? " Whole crew." : ""), 20, new Color(.13f, .1f, .08f, .85f), TL, TL, new Vector2(14, -33), new Vector2(314, 42));
                skillButtons[i] = btn; skillNotes[i] = Ui.Label(btn.transform, "", 22, Ui.Blood, TR, TR, new Vector2(-10, -7), new Vector2(120, 24), TextAnchor.UpperRight);
            }
            Ui.Button(p, "Done", 30, BR, BR, new Vector2(-34, 20), new Vector2(180, 44), () => Show(back), true);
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
            var s = SaveData.Current; skillStamps.text = $"{s.stamps} ration stamps";
            for (int i = 0; i < skillButtons.Length; i++)
            {
                bool has = CookingTrain.Skills.Has(s.skills, i), open = CookingTrain.Skills.Unlocked(s.skills, i); int cost = CookingTrain.Skills.All[i].Cost;
                skillButtons[i].interactable = !has && open; skillNotes[i].text = has ? "LEARNED" : open ? $"{cost} stamps" : "locked";
                skillNotes[i].color = has ? Ui.Blood : s.stamps >= cost && open ? Ui.Ink : new Color(.13f, .1f, .08f, .5f);
                if (has) skillButtons[i].Label.color = Ui.Ink;
            }
        }

        // ---- Frame ---------------------------------------------------------------------------------------------

        void Update()
        {
            bool game = InGame;
            CameraTaken = !game;
            if (page == Page.Connecting)
            {
                connectClock += Time.unscaledDeltaTime; connectText.text = "Waiting for the signal" + new string('.', (int)(connectClock * 2) % 4);
                if (game) { connectClock = 0; Show(Page.None); }
                else if (connectClock > 15f) { connectClock = 0; Session.I.Leave("No answer from that address."); }
            }
            if (game && page is Page.Title or Page.Join && game) Show(Page.None);
            if (game && GameInput.Pause.WasPressedThisFrame()) Show(page == Page.None ? Page.Pause : Page.None);

            bool voting = game && GameManager.I.CurPhase.Value == Phase.Reward, ended = game && GameManager.I.CurPhase.Value == Phase.GameOver;
            hud.gameObject.SetActive(game && !ended && !voting); reward.gameObject.SetActive(voting && page == Page.None); over.gameObject.SetActive(ended && page == Page.None);
            if (game) TickHud(); if (voting) TickReward(); if (ended) TickOver();

            GameplayInput = game && page == Page.None && !voting && !ended && (!ForceCursor || TestInput);
            var want = GameplayInput && !ForceCursor ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != want) Cursor.lockState = want; Cursor.visible = !GameplayInput;
            if (RetroCamera.I != null) RetroCamera.I.FadeTarget = game && GameManager.I.Warp.Value ? .82f : 0f;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void TestShow(string p) { back = InGame ? Page.None : Page.Title; Show((Page)System.Enum.Parse(typeof(Page), p)); }
#endif
        /// <summary>Lets automated checks run without grabbing the mouse.</summary>
        public static bool ForceCursor, TestInput;

        void LateUpdate()
        {
            if (!CameraTaken || RetroCamera.I == null) return;
            orbit += Time.deltaTime; var cam = RetroCamera.I.Cam;
            float a = Mathf.Sin(orbit * .07f) * .5f;
            cam.transform.position = new Vector3(13f + Mathf.Sin(orbit * .11f) * 2f, 3.4f + Mathf.Sin(orbit * .09f) * .8f, 21f + a * 7f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(-6.5f, 2.6f, 1f) - cam.transform.position); cam.fieldOfView = 48f;
        }
    }
}
