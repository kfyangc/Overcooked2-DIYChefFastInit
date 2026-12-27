using System;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OC2DIYChef
{
    // First-run native-styled modal shown once upon entering the main menu after
    // upgrading, allowing the user to opt in to default appearance sharing and
    // guiding them on per-chef / per-hat privacy controls.
    internal sealed class ShareConsentDialog
    {
        static ShareConsentDialog active;
        static bool failed;

        internal static bool IsOpen { get { return active != null && active.open; } }
        internal static int ClosedFrame { get; private set; }

        GameObject canvasObject;
        RectTransform frame;
        Font bodyFont, displayFont;
        bool ownsBodyFont;

        ChefGridGraphic toggleBorder, toggleFace, toggleBadge, toggleBadgeIcon;
        ChefGridGraphic switchDepth, switchTrack, switchKnobDepth, switchKnob;
        ChefGridGraphic confirmDepth, confirmFace, confirmKeyCap;
        Text titleText, termsHeading, termsBody, guideHeading, guideBody;
        Text toggleTitle, toggleDesc, confirmText, confirmKey;
        Image confirmIcon;

        readonly ChefGridControls controls = new ChefGridControls();
        readonly ChefGridButtonPrompts prompts = new ChefGridButtonPrompts();
        PlayerGameInput input;
        readonly ILogicalButton[] buttons = new ILogicalButton[6];
        long? inputIdentity;

        bool open;
        bool fromGrid;
        bool toggleOn;
        float knobT;
        int focusIndex = 1; // 0 = toggle row, 1 = confirm button
        int hoverIndex = -1;
        int openedFrame;
        Vector3 lastMouse;

        internal static void Tick()
        {
            if (active != null)
            {
                active.UpdateSafe();
                return;
            }
            if (failed || SteamAppearance.ShareConsentConfirmed || !CanPresent()) return;
            try
            {
                var dialog = new ShareConsentDialog();
                dialog.Open(false);
                active = dialog;
            }
            catch (Exception ex)
            {
                failed = true;
                DIYChefPlugin.Warn("Share consent dialog failed to open: " + ex);
            }
        }

        internal static void OpenFromGrid()
        {
            if (active != null && active.open) return;
            try
            {
                var dialog = new ShareConsentDialog();
                dialog.Open(true);
                active = dialog;
            }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("Share consent dialog failed to open from chef grid: " + ex);
            }
        }

        internal static void Shutdown()
        {
            if (active != null)
            {
                active.Close(false);
                active = null;
            }
        }

        internal static bool CanPresent()
        {
            if (!DIYChefCustomisation.Registered) return false;
            var flow = T17FrontendFlow.Instance;
            if (flow == null || flow.m_Rootmenu == null) return false;
            if (!flow.m_Rootmenu.gameObject.activeInHierarchy) return false;
            if (flow.IsCameraTransitioning()) return false;
            if (T17DialogBoxManager.HasAnyOpenDialogs()) return false;
            if (ChefGridMenu.Active != null || ChefGridLobby.Blocking) return false;
            var users = ClientUserSystem.m_Users;
            return users != null && users.Count > 0;
        }

        void Open(bool openedFromGrid)
        {
            open = true;
            fromGrid = openedFromGrid;
            toggleOn = SteamAppearance.ShareAppearances; // Defaults to false on first upgrade.
            knobT = toggleOn ? 1f : 0f;
            focusIndex = 1;
            hoverIndex = -1;
            openedFrame = Time.frameCount;
            lastMouse = Input.mousePosition;

            BuildUI();
            BindInput();
            if (!fromGrid)
            {
                var flow = T17FrontendFlow.Instance;
                ChefGridFrontendGuard.Begin(flow != null ? flow.m_Rootmenu : null);
            }
            RefreshVisuals(true);
        }

        void UpdateSafe()
        {
            if (!open) return;
            try
            {
                UpdateDialog();
            }
            catch (Exception ex)
            {
                failed = true;
                DIYChefPlugin.Warn("Share consent dialog closed after error: " + ex);
                Close(false);
            }
        }

        void UpdateDialog()
        {
            if (fromGrid)
            {
                if (ChefGridMenu.Active == null)
                {
                    Close(false);
                    return;
                }
            }
            else
            {
                var flow = T17FrontendFlow.Instance;
                if (flow == null || flow.m_Rootmenu == null || !flow.m_Rootmenu.gameObject.activeInHierarchy)
                {
                    Close(false);
                    return;
                }
            }

            BindInput();
            bool enabled = Time.frameCount > openedFrame && Application.isFocused && !T17DialogBoxManager.HasAnyOpenDialogs();

            int direction = -1;
            for (int n = 0; n < 4; n++)
                if (buttons[n] != null && buttons[n].IsDown()) { direction = n; break; }

            bool keyboard = input != null && KeyboardUtils.IsKeyboard(input) && input.Side == PadSide.Both;
            if (keyboard)
            {
                if (Input.GetKey(KeyCode.LeftArrow)) direction = 0;
                else if (Input.GetKey(KeyCode.RightArrow)) direction = 1;
                else if (Input.GetKey(KeyCode.UpArrow)) direction = 2;
                else if (Input.GetKey(KeyCode.DownArrow)) direction = 3;
            }
            bool acceptDown = (input != null && ChefGridButtonPrompts.Down(input, buttons[4])) ||
                (keyboard && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)));
            bool cancelDown = (input != null && ChefGridButtonPrompts.Down(input, buttons[5])) ||
                (keyboard && Input.GetKey(KeyCode.Escape));
            bool spaceToggle = keyboard && Input.GetKeyDown(KeyCode.Space);

            var events = controls.Poll(direction, acceptDown, cancelDown, Time.unscaledTime, enabled);
            for (int i = 0; i < buttons.Length; i++) Claim(buttons[i]);

            if (enabled)
            {
                if (fromGrid && events.Cancel)
                {
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                    Close(false);
                    return;
                }

                if (events.Direction == 2) focusIndex = 0;
                else if (events.Direction == 3) focusIndex = 1;
                else if (events.Direction == 0 || events.Direction == 1 || spaceToggle)
                {
                    focusIndex = 0;
                    ToggleSwitch();
                }

                if (events.Accept)
                {
                    if (focusIndex == 0) ToggleSwitch();
                    else { ConfirmAndClose(); return; }
                }

                HandleMouse();
                if (!open) return;
            }

            RefreshVisuals(false);
        }

        void HandleMouse()
        {
            hoverIndex = -1;
            Vector2 point;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, Input.mousePosition, null, out point)) return;
            float x = point.x + ShareConsentLayout.CanvasWidth * 0.5f;
            float y = ShareConsentLayout.CanvasHeight * 0.5f - point.y;
            bool moved = (Input.mousePosition - lastMouse).sqrMagnitude > 0.1f;
            lastMouse = Input.mousePosition;
            bool click = Input.GetMouseButtonDown(0);

            int hit = ShareConsentLayout.HitTest(x, y);
            hoverIndex = hit;
            if (hit >= 0 && moved) focusIndex = hit;
            if (!click) return;

            if (hit == 0)
            {
                focusIndex = 0;
                ToggleSwitch();
            }
            else if (hit == 1)
            {
                focusIndex = 1;
                ConfirmAndClose();
            }
        }

        void ToggleSwitch()
        {
            toggleOn = !toggleOn;
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
        }

        void ConfirmAndClose()
        {
            SteamAppearance.ShareAppearances = toggleOn;
            SteamAppearance.ShareConsentConfirmed = true;
            if (DIYChefPlugin.Instance != null && DIYChefPlugin.Instance.Config != null)
            {
                try { DIYChefPlugin.Instance.Config.Save(); }
                catch (Exception ex) { DIYChefPlugin.Warn("Failed to save share consent config: " + ex.Message); }
            }
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
            DIYChefPlugin.Log("Appearance sharing consent confirmed: ShareAppearances=" + toggleOn);
            Close(true);
        }

        void Close(bool armFrontend)
        {
            if (!open) return;
            open = false;
            ClosedFrame = Time.frameCount;
            prompts.Reset();
            if (!fromGrid)
            {
                var flow = T17FrontendFlow.Instance;
                ChefGridFrontendGuard.End(Time.frameCount);
                if (armFrontend && flow != null && flow.m_Rootmenu != null)
                    ChefGridFrontendUpdate.Arm(flow.m_Rootmenu);
            }
            DestroyUI();
            if (active == this) active = null;
        }

        void BindInput()
        {
            var users = ClientUserSystem.m_Users;
            if (users == null) return;
            for (int i = 0; i < users.Count; i++)
            {
                var user = users._items[i];
                if (user == null || !user.IsLocal) continue;
                long key = ChefGridNavigation.PlayerKey((int)user.Engagement, (int)user.Split);
                if (inputIdentity == key && input != null && input.Side == user.PadSide) return;
                inputIdentity = key;
                var manager = GameUtils.RequireManager<PlayerManager>();
                input = new PlayerGameInput((ControlPadInput.PadNum)user.Engagement, user.PadSide,
                    user.PadSide == PadSide.Both ? manager.UnsidedAmbiMapping : manager.SidedAmbiMapping);
                buttons[0] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UILeft, input);
                buttons[1] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UIRight, input);
                buttons[2] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UIUp, input);
                buttons[3] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UIDown, input);
                buttons[4] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UISelect, input);
                buttons[5] = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UICancel, input);
                controls.Bind((int)input.Pad, (int)input.Side);
                return;
            }
        }

        static void Claim(ILogicalButton button)
        {
            if (button == null) return;
            button.HasUnclaimedPressEvent();
            button.ClaimPressEvent();
            button.HasUnclaimedReleaseEvent();
            button.ClaimReleaseEvent();
        }

        void BuildUI()
        {
            bodyFont = Font.CreateDynamicFontFromOSFont(I18n.GetUiOsFontCandidates(I18n.CurrentLanguage), 32);
            ownsBodyFont = bodyFont != null;
            if (bodyFont == null) bodyFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            displayFont = ChefGridTheme.ResolveDisplayFont(bodyFont);

            canvasObject = new GameObject("DIYChefShareConsentCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Object.DontDestroyOnLoad(canvasObject);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ShareConsentLayout.CanvasWidth, ShareConsentLayout.CanvasHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            frame = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(canvasObject.transform, false);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(ShareConsentLayout.CanvasWidth, ShareConsentLayout.CanvasHeight);

            // Full-screen semi-transparent dark scrim absorbing outside clicks.
            var backdrop = Box(frame, "Backdrop", -1600f, -800f, 5120f, 2680f, 0f,
                new Color(0.02f, 0.06f, 0.10f, 0.62f), new Color(0.01f, 0.03f, 0.06f, 0.76f));
            backdrop.raycastTarget = true;

            // Three-layer elevated native board.
            var b = ShareConsentLayout.Board;
            Box(frame, "BoardDepth", b.X, b.Y + 12f, b.Width, b.Height, 36f, ChefGridTheme.BoardDepth);
            Box(frame, "BoardRim", b.X, b.Y, b.Width, b.Height, 36f, ChefGridTheme.BoardRim);
            Box(frame, "BoardPanel", b.X + 7f, b.Y + 7f, b.Width - 14f, b.Height - 14f, 30f,
                ChefGridTheme.BoardTop, ChefGridTheme.BoardBottom);

            // Tilted +1° title banner with procedural chef-hat emblem.
            var bn = ShareConsentLayout.Banner;
            var bannerDepth = Box(frame, "BannerDepth", bn.X, bn.Y + 7f, bn.Width, bn.Height, 22f, ChefGridTheme.BannerDepth);
            var banner = Box(frame, "Banner", bn.X, bn.Y, bn.Width, bn.Height, 22f, ChefGridTheme.BannerTop, ChefGridTheme.BannerBottom);
            banner.transform.localRotation = bannerDepth.transform.localRotation = Quaternion.Euler(0f, 0f, 1f);
            Transform bt = banner.transform;
            Box(bt, "HatBase", 42f, 42f, 46f, 29f, 6f, Color.white);
            Box(bt, "HatLeft", 28f, 27f, 36f, 36f, 18f, Color.white);
            Box(bt, "HatTop", 44f, 15f, 42f, 43f, 21f, Color.white);
            Box(bt, "HatRight", 66f, 27f, 36f, 36f, 18f, Color.white);
            Box(bt, "HatSeam", 42f, 60f, 46f, 4f, 2f, ChefGridTheme.HatSeam);
            titleText = Label(bt, "Title", "", 122f, 4f, bn.Width - 148f, 84f, 36, Color.white, true, TextAnchor.MiddleLeft);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 20;
            titleText.resizeTextMaxSize = 36;
            AddShadow(titleText);

            // Card 1: Sharing agreement & privacy terms.
            BuildInfoCard(ShareConsentLayout.TermsCard, "TermsCard", ChefGridGraphic.ShapeKind.Lock, out termsHeading, out termsBody);

            // Card 2: Quick privacy control guide.
            BuildInfoCard(ShareConsentLayout.GuideCard, "GuideCard", ChefGridGraphic.ShapeKind.Check, out guideHeading, out guideBody);

            // Interactive consent toggle row.
            var tr = ShareConsentLayout.ToggleRow;
            Box(frame, "ToggleRowDepth", tr.X, tr.Y + 5f, tr.Width, tr.Height, 22f, ChefGridTheme.DetailDepth);
            toggleBorder = Box(frame, "ToggleRowBorder", tr.X, tr.Y, tr.Width, tr.Height, 22f, ChefGridTheme.CardTop, ChefGridTheme.CardBottom);
            toggleFace = Box(frame, "ToggleRowFace", tr.X + 4f, tr.Y + 4f, tr.Width - 8f, tr.Height - 8f, 18f,
                ChefGridTheme.CardTop, ChefGridTheme.CardBottom);

            float badgeSize = 54f;
            toggleBadge = Box(toggleFace.transform, "ToggleBadge", 20f, (tr.Height - 8f - badgeSize) * 0.5f,
                badgeSize, badgeSize, badgeSize * 0.5f, ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
            toggleBadgeIcon = Box(toggleBadge.transform, "ToggleBadgeIcon", 12f, 11f, 30f, 30f, 0f,
                Color.white, Color.white, ChefGridGraphic.ShapeKind.Lock);

            float textLeft = 92f;
            float textWidth = ShareConsentLayout.SwitchTrack.X - tr.X - textLeft - 24f;
            toggleTitle = Label(toggleFace.transform, "ToggleTitle", "", textLeft, 14f, textWidth, 40f,
                24, ChefGridTheme.Ink, false, TextAnchor.MiddleLeft);
            toggleTitle.fontStyle = FontStyle.Bold;
            toggleTitle.resizeTextForBestFit = true;
            toggleTitle.resizeTextMinSize = 14;
            toggleTitle.resizeTextMaxSize = 24;

            toggleDesc = Label(toggleFace.transform, "ToggleDesc", "", textLeft, 54f, textWidth, 34f,
                18, ChefGridTheme.SubInk, false, TextAnchor.MiddleLeft);
            toggleDesc.resizeTextForBestFit = true;
            toggleDesc.resizeTextMinSize = 12;
            toggleDesc.resizeTextMaxSize = 18;

            // Procedural sliding switch.
            var sw = ShareConsentLayout.SwitchTrack;
            switchDepth = Box(frame, "SwitchDepth", sw.X, sw.Y + 4f, sw.Width, sw.Height, sw.Height * 0.5f, ChefGridTheme.PrivateDepth);
            switchTrack = Box(frame, "SwitchTrack", sw.X, sw.Y, sw.Width, sw.Height, sw.Height * 0.5f,
                ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
            switchKnobDepth = Box(switchTrack.transform, "SwitchKnobDepth", 5f, 8f, 44f, 44f, 22f,
                new Color(0.05f, 0.15f, 0.22f, 0.35f));
            switchKnob = Box(switchTrack.transform, "SwitchKnob", 5f, 5f, 44f, 44f, 22f, Color.white, ChefGridTheme.KeyCapBottom);

            // Confirm & continue button.
            var cf = ShareConsentLayout.Confirm;
            confirmDepth = Box(frame, "ConfirmDepth", cf.X, cf.Y + 6f, cf.Width, cf.Height, 20f, ChefGridTheme.ButtonDepth);
            confirmFace = Box(frame, "ConfirmFace", cf.X, cf.Y, cf.Width, cf.Height, 20f, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            confirmText = Label(confirmFace.transform, "ConfirmLabel", "", 28f, 0f, cf.Width - 132f, cf.Height,
                28, Color.white, true, TextAnchor.MiddleCenter);
            confirmText.resizeTextForBestFit = true;
            confirmText.resizeTextMinSize = 15;
            confirmText.resizeTextMaxSize = 28;
            AddShadow(confirmText);

            confirmKeyCap = Box(confirmFace.transform, "ConfirmKeyCap", cf.Width - 96f, (cf.Height - 38f) * 0.5f,
                74f, 38f, 10f, ChefGridTheme.KeyCapTop, ChefGridTheme.KeyCapBottom);
            confirmKey = Label(confirmKeyCap.transform, "ConfirmKey", "", 6f, 0f, 62f, 38f, 18, ChefGridTheme.Ink, true);
            confirmKey.resizeTextForBestFit = true;
            confirmKey.resizeTextMinSize = 10;
            confirmKey.resizeTextMaxSize = 18;

            confirmIcon = Rect(confirmFace.transform, "ConfirmKeyIcon", cf.Width - 78f, (cf.Height - 40f) * 0.5f, 40f, 40f)
                .gameObject.AddComponent<Image>();
            confirmIcon.preserveAspect = true;
            confirmIcon.raycastTarget = false;
        }

        void BuildInfoCard(ChefGridActionRect rect, string name, ChefGridGraphic.ShapeKind iconKind, out Text heading, out Text body)
        {
            Box(frame, name + "Depth", rect.X, rect.Y + 5f, rect.Width, rect.Height, 22f, ChefGridTheme.DetailDepth);
            var card = Box(frame, name + "Face", rect.X, rect.Y, rect.Width, rect.Height, 22f,
                ChefGridTheme.CardTop, ChefGridTheme.CardBottom);

            var badge = Box(card.transform, name + "IconBg", 22f, 16f, 34f, 34f, 17f,
                ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            Box(badge.transform, name + "Icon", 7f, 6f, 20f, 20f, 0f, Color.white, Color.white, iconKind);

            heading = Label(card.transform, name + "Heading", "", 68f, 14f, rect.Width - 96f, 38f,
                24, ChefGridTheme.Ink, false, TextAnchor.MiddleLeft);
            heading.fontStyle = FontStyle.Bold;
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 15;
            heading.resizeTextMaxSize = 24;

            Box(card.transform, name + "Divider", 22f, 60f, rect.Width - 44f, 2f, 1f, ChefGridTheme.Divider);

            body = Label(card.transform, name + "Body", "", 24f, 70f, rect.Width - 48f, rect.Height - 84f,
                23, ChefGridTheme.Ink, false, TextAnchor.UpperLeft);
            body.lineSpacing = 1.28f;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 14;
            body.resizeTextMaxSize = 23;
        }

        void RefreshVisuals(bool instant)
        {
            titleText.text = I18n.Get(TextKey.ConsentTitle);
            termsHeading.text = I18n.Get(TextKey.ConsentTermsHeading);
            termsBody.text = I18n.Get(TextKey.ConsentTermsBody);
            guideHeading.text = I18n.Get(TextKey.ConsentGuideHeading);
            guideBody.text = I18n.Get(TextKey.ConsentGuideBody);
            toggleTitle.text = I18n.Get(TextKey.ConsentToggleTitle);
            toggleDesc.text = I18n.Get(toggleOn ? TextKey.ConsentToggleDescOn : TextKey.ConsentToggleDescOff);

            bool highlightToggle = focusIndex == 0 || hoverIndex == 0;

            toggleBorder.Fill(
                highlightToggle ? ChefGridTheme.HoverTop : ChefGridTheme.CardTop,
                highlightToggle ? ChefGridTheme.HoverBottom : ChefGridTheme.CardBottom);
            toggleFace.Fill(
                toggleOn ? new Color(0.92f, 0.99f, 0.96f, 1f) : ChefGridTheme.CardTop,
                toggleOn ? new Color(0.84f, 0.96f, 0.91f, 1f) : ChefGridTheme.CardBottom);

            toggleBadge.Fill(
                toggleOn ? ChefGridTheme.ReadyTop : ChefGridTheme.MutedTop,
                toggleOn ? ChefGridTheme.ReadyBottom : ChefGridTheme.MutedBottom);
            toggleBadgeIcon.Fill(toggleOn ? Color.white : ChefGridTheme.SubInk);
            toggleBadgeIcon.SetShape(toggleOn ? ChefGridGraphic.ShapeKind.Unlock : ChefGridGraphic.ShapeKind.Lock);
            toggleDesc.color = toggleOn ? ChefGridTheme.ReadyDepth : ChefGridTheme.SubInk;

            switchDepth.Fill(toggleOn ? ChefGridTheme.ReadyDepth : ChefGridTheme.MutedDepth);
            switchTrack.Fill(
                toggleOn ? ChefGridTheme.ReadyTop : ChefGridTheme.MutedTop,
                toggleOn ? ChefGridTheme.ReadyBottom : ChefGridTheme.MutedBottom);

            float target = toggleOn ? 1f : 0f;
            knobT = instant ? target : Mathf.MoveTowards(knobT, target, Time.unscaledDeltaTime * 9f);
            float knobX = Mathf.Lerp(5f, ShareConsentLayout.SwitchTrack.Width - 49f, knobT);
            PlaceRect(switchKnobDepth.rectTransform, knobX, 8f, 44f, 44f);
            PlaceRect(switchKnob.rectTransform, knobX, 5f, 44f, 44f);

            if (toggleOn)
            {
                Color top = hoverIndex == 1 ? Color.Lerp(ChefGridTheme.DangerTop, Color.white, 0.16f) : ChefGridTheme.DangerTop;
                Color bot = hoverIndex == 1 ? Color.Lerp(ChefGridTheme.DangerBottom, Color.white, 0.12f) : ChefGridTheme.DangerBottom;
                confirmDepth.Fill(ChefGridTheme.DangerDepth);
                confirmFace.Fill(top, bot);
            }
            else if (hoverIndex == 1)
            {
                confirmDepth.Fill(ChefGridTheme.HoverDepth);
                confirmFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
            }
            else
            {
                confirmDepth.Fill(ChefGridTheme.ButtonDepth);
                confirmFace.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            }

            confirmText.text = I18n.Get(toggleOn ? TextKey.ConsentConfirmOn : TextKey.ConsentConfirmOff);
            if (input != null)
            {
                prompts.Refresh(input, buttons[4], buttons[5]);
                var prompt = prompts.Accept;
                bool showIcon = prompt.Icon != null;
                confirmIcon.sprite = prompt.Icon;
                confirmIcon.enabled = showIcon;
                bool showKey = !showIcon && !string.IsNullOrEmpty(prompt.Key);
                confirmKeyCap.gameObject.SetActive(showKey);
                confirmKey.text = showKey ? prompt.Key : "";
            }
            else
            {
                confirmIcon.enabled = false;
                confirmKeyCap.gameObject.SetActive(false);
            }
        }

        void DestroyUI()
        {
            if (canvasObject != null) { canvasObject.SetActive(false); Object.Destroy(canvasObject); canvasObject = null; }
            frame = null;
            if (ownsBodyFont && bodyFont != null) Object.Destroy(bodyFont);
            ownsBodyFont = false;
            bodyFont = null;
            displayFont = null;
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
            return rect;
        }

        static void PlaceRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
        }

        static ChefGridGraphic Box(Transform parent, string name, float x, float y, float w, float h, float radius,
            Color top, Color? bottom = null, ChefGridGraphic.ShapeKind shape = ChefGridGraphic.ShapeKind.Box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(ChefGridGraphic));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
            var graphic = go.GetComponent<ChefGridGraphic>();
            graphic.raycastTarget = false;
            graphic.Radius = radius;
            graphic.Shape = shape;
            graphic.Fill(top, bottom.HasValue ? bottom.Value : top);
            return graphic;
        }

        Text Label(Transform parent, string name, string value, float x, float y, float w, float h, int size,
            Color colour, bool useDisplayFont, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            bool usingNativeDisplay = useDisplayFont && displayFont != null && displayFont != bodyFont;
            text.font = usingNativeDisplay ? displayFont : bodyFont;
            if (useDisplayFont && !usingNativeDisplay) text.fontStyle = FontStyle.Bold;
            text.fontSize = size;
            text.text = value;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        static void AddShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.04f, 0.18f, 0.27f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -2f);
        }
    }
}
