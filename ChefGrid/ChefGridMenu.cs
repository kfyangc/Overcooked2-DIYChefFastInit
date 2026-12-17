using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OC2DIYChef
{
    public sealed class ChefGridMenu : MonoBehaviour
    {
        static ConfigEntry<bool> configured;
        static readonly MethodInfo fixedValue = AccessTools.Method(typeof(PlayerInputLookup), "GetFixedValue",
            new[] { typeof(PlayerInputLookup.LogicalValueID), typeof(PlayerGameInput) });
        internal static ChefGridMenu Active;
        static readonly Color Ink = ChefGridTheme.Ink;

        sealed class Cursor
        {
            internal long Key;
            internal int Player, Index;
            internal bool Chosen;
            internal FrontendChefCustomisation View;
            internal PlayerGameInput Input;
            internal readonly ILogicalButton[] Buttons = new ILogicalButton[6];
            internal ChefGridControls Controls = new ChefGridControls();
            internal ChefGridControlEvents Events;
            internal ILogicalButton Customize;
            internal ChefGridLivePreview Preview;
            internal ChefGridPanelLayout Layout;
            internal int FirstRow;
            internal Panel UI;
        }

        sealed class Cell
        {
            internal GameObject Root;
            internal Image Background;
            internal Image[] Highlight;
            internal RawImage Portrait;
            internal ChefGridLoadingIndicator Loading;
            internal Text Failure;
            internal Text Locked;
            internal bool Selected;
        }

        BaseMenuBehaviour owner;
        FrontendChefCustomisation[] playerViews;
        Action cancel;
        List<ChefGridEntry> entries;
        readonly List<Cursor> cursors = new List<Cursor>();
        readonly HashSet<long> alive = new HashSet<long>();
        readonly List<ChefGridEntry> wanted = new List<ChefGridEntry>();
        readonly List<long> playerOrder = new List<long>();
        readonly ChefGridReadySet ready = new ChefGridReadySet();
        sealed class Panel
        {
            internal Cell[] Cells;
            internal RectTransform Grid, Scroll;
            internal Text Name, Kind, Position, Status, Accept, Key, Player, Hat, Hint;
            internal Image Icon;
            internal Image PlayerBackground;
            internal RawImage Detail;
            internal float ReadyAt;
            internal readonly ChefGridButtonPrompts Prompts = new ChefGridButtonPrompts();
        }
        GameObject canvasObject;
        RectTransform frame;
        Font font;
        Image backIcon;
        Text backKey;
        Text heading, backLabel;
        readonly ChefGridButtonPrompts backPrompts = new ChefGridButtonPrompts();
        ChefGridControls backControls = new ChefGridControls();
        PlayerGameInput backInput;
        ILogicalButton backButton;
        long? backIdentity;
        Vector3 lastMouse;
        string panelSignature;
        ChefGridPortraits portraits;
        Cursor focused;
        int openedFrame;
        int preferenceRevision;
        enum ExitRequest { None, Accept, Cancel }
        ExitRequest exitRequest;
        bool open, failed, ownsFont;
        readonly PlayerHatTransaction hatEdits = new PlayerHatTransaction();
        internal bool IsOpen { get { return open; } }
        internal static bool Enabled { get { return configured != null && configured.Value; } }

        internal static void Configure(ConfigFile config, ConfigSettings settings)
        {
            configured = settings.Bind(
                config,
                "ChefSelection",
                "GridEnabled",
                true,
                null,
                TextKey.ConfigGroupChefSelection,
                TextKey.ConfigGridEnabledName,
                TextKey.ConfigGridEnabledDesc,
                20);
        }

        internal static void Show(FrontendChefMenu menu)
        {
            Show(menu, menu.m_PlayerChefs, menu.Close);
        }

        internal static void Show(BaseMenuBehaviour menu, FrontendChefCustomisation[] views, Action onCancel)
        {
            if (!Enabled) return;
            var grid = menu.GetComponent<ChefGridMenu>() ?? menu.gameObject.AddComponent<ChefGridMenu>();
            if (grid.failed) return;
            try { grid.Open(menu, views, onCancel); }
            catch (Exception ex)
            {
                grid.failed = true;
                grid.CloseGrid();
                DIYChefPlugin.Warn("Chef grid unavailable; original menu retained: " + ex);
            }
        }

        void Open(BaseMenuBehaviour menu, FrontendChefCustomisation[] views, Action onCancel)
        {
            CloseGrid();
            owner = menu;
            playerViews = views;
            cancel = onCancel;
            ready.Sync(new long[0]);
            panelSignature = null;
            lastMouse = Input.mousePosition;
            exitRequest = ExitRequest.None;
            hatEdits.Begin();
            var progress = GameUtils.GetMetaGameProgress();
            if (progress == null) return;
            entries = ChefGridRoster.Build(GameUtils.GetAvatarDirectoryData().Avatars, progress.GetUnlockedAvatars());
            preferenceRevision = DIYChefCustomisation.PreferenceRevision;
            if (entries.Count == 0) return;
            SyncPlayers();
            if (focused == null) return;
            BuildUI();
            try { portraits = new ChefGridPortraits(focused.View); }
            catch (Exception ex) { DIYChefPlugin.Warn("Portrait studio unavailable; chef names remain selectable: " + ex); }
            openedFrame = Time.frameCount;
            open = true;
            Active = this;
            ChefGridEngagementGuard.Open();
            // Observe the menu-opening confirm/mouse input without accepting it again.
            PollControls(false);
            PreparePortraits();
            Refresh();
            DIYChefPlugin.Log("Chef grid opened entries=" + entries.Count + " layout=horizontal-panels parallelPlayers=" + cursors.Count);
        }

        void SyncPlayers()
        {
            var users = ClientUserSystem.m_Users;
            alive.Clear();
            for (int i = 0; i < users.Count && i < playerViews.Length && i < 4; i++)
            {
                var user = users._items[i];
                var view = playerViews[i];
                if (!user.IsLocal || view == null || !view.IsActive()) continue;
                long key = ChefGridNavigation.PlayerKey((int)user.Engagement, (int)user.Split);
                alive.Add(key);
                var cursor = cursors.Find(x => x.Key == key);
                if (cursor == null)
                {
                    int index = ChefGridRoster.Find(entries, i);
                    cursor = new Cursor { Key = key, Index = index >= 0 ? index : ChefGridRoster.FirstSelectable(entries), Chosen = index >= 0 };
                    cursors.Add(cursor);
                    hatEdits.Capture(user);
                }
                cursor.Player = i;
                cursor.View = view;
                var input = view.GetAssignedInput();
                if (cursor.Input != input)
                {
                    cursor.Input = input;
                    cursor.Controls.Bind((int)input.Pad, (int)input.Side);
                    var ids = new[] { PlayerInputLookup.LogicalButtonID.UILeftPlayerSpecific,
                        PlayerInputLookup.LogicalButtonID.UIRightPlayerSpecific, PlayerInputLookup.LogicalButtonID.UIUp,
                        PlayerInputLookup.LogicalButtonID.UIDown, PlayerInputLookup.LogicalButtonID.UISelect,
                        PlayerInputLookup.LogicalButtonID.UICancel };
                    for (int n = 0; n < ids.Length; n++)
                        cursor.Buttons[n] = PlayerInputLookup.GetFixedButton(ids[n], input);
                    cursor.Buttons[4] = ChefGridButtonPrompts.Binding(input, true);
                    cursor.Buttons[5] = ChefGridButtonPrompts.Binding(input, false);
                    cursor.Customize = PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.WorkstationInteract, input);
                    // Unlike UIUp/UIDown, MovementY respects the two sides of a split keyboard.
                    var vertical = (ILogicalValue)fixedValue.Invoke(null,
                        new object[] { PlayerInputLookup.LogicalValueID.MovementY, input });
                    cursor.Buttons[2] = new ValueThresholdButton(vertical, ValueThresholdButton.ThresholdType.LessThan, -0.75f);
                    cursor.Buttons[3] = new ValueThresholdButton(vertical, ValueThresholdButton.ThresholdType.Greater, 0.75f);
                }
            }
            for (int i = cursors.Count - 1; i >= 0; i--)
                if (!alive.Contains(cursors[i].Key))
                {
                    if (cursors[i].Preview != null) cursors[i].Preview.Dispose();
                    cursors.RemoveAt(i);
                }
            cursors.Sort((a, b) => a.Player.CompareTo(b.Player));
            playerOrder.Clear();
            foreach (var cursor in cursors) playerOrder.Add(cursor.Key);
            ready.Sync(playerOrder);
            focused = cursors.Count == 0 ? null : cursors[0];
            string signature = "";
            foreach (var cursor in cursors) signature += cursor.Key + ":" + cursor.Player + ";";
            if (signature != panelSignature)
            {
                panelSignature = signature;
                for (int i = 0; i < cursors.Count; i++)
                {
                    var cursor = cursors[i];
                    cursor.Layout = new ChefGridPanelLayout(i, cursors.Count);
                    cursor.FirstRow = cursor.Layout.Follow(cursor.FirstRow, cursor.Index, entries.Count);
                }
                if (canvasObject != null) { DestroyUI(); BuildUI(); }
            }
            if (!ready.Complete && exitRequest == ExitRequest.Accept) exitRequest = ExitRequest.None;
            if (ready.Complete && exitRequest == ExitRequest.None) RequestExit(ExitRequest.Accept);
            // P1 means the first actual local input identity, even in a scoped P2 arcade menu.
            for (int i = 0; i < users.Count; i++)
            {
                var user = users._items[i];
                if (!user.IsLocal) continue;
                long key = ChefGridNavigation.PlayerKey((int)user.Engagement, (int)user.Split);
                if (backIdentity != key || backInput == null || backInput.Side != user.PadSide)
                {
                    backIdentity = key;
                    var manager = GameUtils.RequireManager<PlayerManager>();
                    backInput = new PlayerGameInput((ControlPadInput.PadNum)user.Engagement, user.PadSide,
                        user.PadSide == PadSide.Both ? manager.UnsidedAmbiMapping : manager.SidedAmbiMapping);
                    backButton = ChefGridButtonPrompts.ReturnBinding(backInput);
                    backControls.Bind((int)backInput.Pad, (int)backInput.Side);
                }
                break;
            }
        }

        internal void Tick()
        {
            if (!open) return;
            try { TickCore(); }
            catch (Exception ex)
            {
                failed = true;
                CloseGrid();
                DIYChefPlugin.Warn("Chef grid closed after an error; original menu retained: " + ex);
            }
        }

        void TickCore()
        {
            RefreshPreferences();
            if (!open) return;
            SyncPlayers();
            if (focused == null) { CloseGrid(); return; }
            bool enabled = Time.frameCount > openedFrame && Application.isFocused &&
                !T17DialogBoxManager.HasAnyOpenDialogs() && exitRequest == ExitRequest.None;
            bool goBack = PollControls(enabled);
            if (exitRequest != ExitRequest.None)
            {
                FinishExit();
                if (open) { PreparePortraits(); Refresh(); }
                return;
            }
            if (enabled)
            {
                if (goBack) RequestExit(ExitRequest.Cancel);
                else
                {
                    foreach (var cursor in cursors)
                    {
                        var input = cursor.Events;
                        if (input.CycleHat) ChangeHat(cursor, 1);
                        if (!ready.IsConfirmed(cursor.Key) && input.Direction >= 0)
                        {
                            int dx = input.Direction == 0 ? -1 : input.Direction == 1 ? 1 : 0;
                            int dy = input.Direction == 2 ? -1 : input.Direction == 3 ? 1 : 0;
                            Select(cursor, ChefGridNavigation.MoveSelectable(cursor.Index, entries.Count, cursor.Layout.Columns, dx, dy, IsSelectable));
                        }
                        if (!ready.IsConfirmed(cursor.Key) && KeyboardUtils.IsKeyboard(cursor.Input) && cursor.Input.Side == PadSide.Both)
                        {
                            int rows = Input.GetKeyDown(KeyCode.PageUp) ? -3 : Input.GetKeyDown(KeyCode.PageDown) ? 3 : 0;
                            if (rows != 0)
                            {
                                int target = Math.Max(0, Math.Min(entries.Count - 1, cursor.Index + rows * cursor.Layout.Columns));
                                if (!IsSelectable(target)) target = ChefGridNavigation.MoveSelectable(cursor.Index, entries.Count,
                                    cursor.Layout.Columns, 0, rows, IsSelectable);
                                Select(cursor, target);
                            }
                        }
                        if (input.Accept) Accept(cursor);
                    }
                    if (exitRequest == ExitRequest.None) Mouse();
                }
            }
            if (!open) return;
            if (exitRequest != ExitRequest.None) FinishExit();
            if (!open) return;
            PreparePortraits();
            Refresh();
        }

        void RefreshPreferences()
        {
            if (preferenceRevision == DIYChefCustomisation.PreferenceRevision) return;
            var progress = GameUtils.GetMetaGameProgress();
            if (progress == null) return;
            var previous = entries;
            var updated = ChefGridRoster.Refresh(previous, GameUtils.GetAvatarDirectoryData().Avatars,
                progress.GetUnlockedAvatars());
            preferenceRevision = DIYChefCustomisation.PreferenceRevision;
            if (updated.Count == 0) { CloseGrid(); return; }
            foreach (var cursor in cursors)
            {
                int index = cursor.Index < 0 ? -1 : ChefGridRoster.Find(updated, previous[cursor.Index]);
                if (index < 0)
                {
                    cursor.Chosen = false;
                    ready.Reopen(cursor.Key);
                }
                cursor.Index = index >= 0 ? index : ChefGridRoster.FirstSelectable(updated);
                cursor.Layout.EndScroll();
                cursor.FirstRow = cursor.Layout.Follow(cursor.FirstRow, cursor.Index, updated.Count);
            }
            entries = updated;
            if (portraits != null) portraits.Refresh(entries);
        }

        bool PollControls(bool enabled)
        {

            // Sample every participant before Select can publish a usersChanged event.
            foreach (var cursor in cursors)
            {
                int direction = -1;
                for (int n = 0; n < 4; n++) if (Down(cursor.Buttons[n])) { direction = n; break; }
                bool keyboard = KeyboardUtils.IsKeyboard(cursor.Input) && cursor.Input.Side == PadSide.Both;
                if (keyboard)
                {
                    if (Input.GetKey(KeyCode.LeftArrow)) direction = 0;
                    else if (Input.GetKey(KeyCode.RightArrow)) direction = 1;
                    else if (Input.GetKey(KeyCode.UpArrow)) direction = 2;
                    else if (Input.GetKey(KeyCode.DownArrow)) direction = 3;
                }
                bool accept = ChefGridButtonPrompts.Down(cursor.Input, cursor.Buttons[4]) || (keyboard && (Input.GetKey(KeyCode.Space) ||
                    Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)));
                bool cancel = ChefGridButtonPrompts.Down(cursor.Input, cursor.Buttons[5]) || (keyboard && Input.GetKey(KeyCode.Escape));
                cursor.Events = cursor.Controls.Poll(direction, accept, cancel, Time.unscaledTime, enabled,
                    ChefGridButtonPrompts.Down(cursor.Input, cursor.Customize));
            }
            foreach (var cursor in cursors) foreach (var button in cursor.Buttons) Claim(button);
            foreach (var cursor in cursors) Claim(cursor.Customize);
            var back = backControls.Poll(-1, false, ChefGridButtonPrompts.ReturnDown(backInput, backButton),
                Time.unscaledTime, enabled);
            Claim(backButton);
            return back.Cancel;
        }

        static bool Down(ILogicalButton button) { return button != null && button.IsDown(); }

        void PreparePortraits()
        {
            if (portraits != null && focused != null)
            {
                wanted.Clear();
                var selected = new List<ChefGridEntry>();
                foreach (var cursor in cursors)
                    if (IsSelectable(cursor.Index) && !selected.Contains(entries[cursor.Index])) selected.Add(entries[cursor.Index]);
                wanted.AddRange(selected);
                foreach (var cursor in cursors)
                {
                    int start = cursor.FirstRow * cursor.Layout.Columns;
                    for (int i = start; i < Math.Min(entries.Count, start + cursor.Layout.VisibleCount); i++)
                        if (IsSelectable(i) && !wanted.Contains(entries[i])) wanted.Add(entries[i]);
                }
                portraits.Tick(wanted);
            }
            foreach (var cursor in cursors)
                if (cursor.Preview != null && IsSelectable(cursor.Index))
                    cursor.Preview.Select(entries[cursor.Index].Avatar, ClientUserSystem.m_Users._items[cursor.Player]);
        }

        internal void RenderPreviews()
        {
            if (!open) return;
            foreach (var cursor in cursors) if (cursor.Preview != null && IsSelectable(cursor.Index)) cursor.Preview.Render();
        }

        void ChangeHat(Cursor cursor, int step)
        {
            if (ready.IsConfirmed(cursor.Key) || !IsSelectable(cursor.Index)) return;
            PlayerHats.Cycle(ClientUserSystem.m_Users._items[cursor.Player], step);
        }

        static void Claim(ILogicalButton button)
        {
            if (button == null) return;
            button.ClaimPressEvent();
            button.ClaimReleaseEvent();
        }

        bool IsSelectable(int index) { return index >= 0 && index < entries.Count && !entries[index].Locked; }

        bool Select(Cursor cursor, int index, bool follow = true)
        {
            if (cursor == null || ready.IsConfirmed(cursor.Key) || !IsSelectable(index)) return false;
            cursor.Layout.EndScroll();
            if (follow) cursor.FirstRow = cursor.Layout.Follow(cursor.FirstRow, index, entries.Count);
            if (cursor.Index == index && cursor.Chosen) return true;
            if (ChefGridRoster.Select(entries[index], cursor.Player, cursor.View))
            {
                cursor.Index = index;
                cursor.Chosen = true;
                GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                return true;
            }
            return false;
        }

        void Accept(Cursor cursor)
        {
            if (ready.IsConfirmed(cursor.Key)) { ready.Reopen(cursor.Key); return; }
            if (!Select(cursor, cursor.Index) || !ready.Confirm(cursor.Key)) return;
            if (ready.Complete) RequestExit(ExitRequest.Accept);
        }

        void RequestExit(ExitRequest request) { exitRequest = request; }

        void FinishExit()
        {
            // Hide rejects requests during the original camera animation. Retain the request
            // and retry once allowed, rather than losing an early confirmation or cancellation.
            var flow = T17FrontendFlow.Instance;
            if (T17DialogBoxManager.HasAnyOpenDialogs()) return;
            if (owner is FrontendChefMenu && (flow == null || flow.IsCameraTransitioning())) return;
            if (exitRequest == ExitRequest.Cancel) cancel();
            else if (exitRequest == ExitRequest.Accept)
            {
                hatEdits.Commit();
                var playerMenu = owner as ChefGridLobbyMenu;
                if (playerMenu != null) playerMenu.Commit();
                else if (owner is InGameCustomisation) ChefGridWorldMap.Commit((InGameCustomisation)owner);
                else owner.Hide();
            }
        }

        void Mouse()
        {
            Vector2 point;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, Input.mousePosition, null, out point)) return;
            float x = point.x + 640, y = 360 - point.y;
            bool moved = (Input.mousePosition - lastMouse).sqrMagnitude > 0.1f;
            lastMouse = Input.mousePosition;
            bool click = Input.GetMouseButtonDown(0);
            // A drag belongs to its original panel even while crossing another one.
            foreach (var cursor in cursors)
            {
                var layout = cursor.Layout;
                if (layout.Dragging)
                {
                    if (Input.GetMouseButton(0)) cursor.FirstRow = layout.DragScroll(y, entries.Count);
                    else layout.EndScroll();
                    return;
                }
            }
            if (click && ChefGridPanelLayout.Back.Contains(x, y)) { RequestExit(ExitRequest.Cancel); return; }
            foreach (var cursor in cursors)
            {
                var layout = cursor.Layout;
                if (x < layout.Left || x >= layout.Left + layout.Width) continue;
                if (click && layout.Confirm.Contains(x, y)) { Accept(cursor); return; }
                if (click && !ready.IsConfirmed(cursor.Key) && IsSelectable(cursor.Index))
                {
                    int action = layout.HatAction(x, y);
                    if (action >= 0)
                    {
                        if (action == 0) ChangeHat(cursor, -1);
                        else if (action == 1) PlayerHats.Set(ClientUserSystem.m_Users._items[cursor.Player], PlayerHats.Inherit);
                        else ChangeHat(cursor, 1);
                        return;
                    }
                }
                if (click && layout.BeginScroll(x, y, cursor.FirstRow, entries.Count))
                { cursor.FirstRow = layout.DragScroll(y, entries.Count); return; }
                if (Input.mouseScrollDelta.y != 0 && y >= layout.GridTop && y < layout.GridTop + layout.GridHeight)
                {
                    cursor.FirstRow = Math.Max(0, Math.Min(layout.LastFirstRow(entries.Count),
                        cursor.FirstRow + (Input.mouseScrollDelta.y > 0 ? -1 : 1)));
                    return;
                }
                int hit = layout.HitTest(x, y, cursor.FirstRow, entries.Count);
                if (hit >= 0 && (moved || click) && Select(cursor, hit, false) && click) Accept(cursor);
                return;
            }
        }

        void BuildUI()
        {
            var loadingArtwork = ChefGridLoadingIndicator.FindArtwork();
            // Use a readable body font: the game's decorative font loses detail in small names.
            font = Font.CreateDynamicFontFromOSFont(I18n.GetUiOsFontCandidates(I18n.CurrentLanguage), 24);
            ownsFont = true;
            canvasObject = new GameObject("DIYChef grid", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            // Keep this a root canvas. A canvas below the original menu inherits its transform scale
            // and becomes a nested canvas, so CanvasScaler cannot size it to the actual screen.
            if (owner.CachedEventSystem != null) owner.CachedEventSystem.SetSelectedGameObject(null);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(canvasObject.transform, false);
            var backRect = (RectTransform)backdrop.transform;
            backRect.anchorMin = Vector2.zero; backRect.anchorMax = Vector2.one;
            backRect.offsetMin = backRect.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = new Color(0.04f, 0.08f, 0.12f, 0.68f);
            var panel = Box(canvasObject.transform, "Native menu background", 0, 24, 1280, 672, Color.white);
            var panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0, 0.5f);
            panelRect.anchorMax = new Vector2(1, 0.5f);
            panelRect.sizeDelta = new Vector2(0, 672);
            panelRect.anchoredPosition = Vector2.zero;
            frame = Rect(canvasObject.transform, "Frame", 0, 0, 1280, 720);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            var header = Box(frame, "Native menu header", 0, 24, 880, 80, Color.white);
            ChefGridTheme.Apply(panel, header);
            heading = Label(frame, "Title", "", 0, 24, 880, 64, 42, Color.white);
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 28; heading.resizeTextMaxSize = 42;
            foreach (var cursor in cursors)
            {
                var l = cursor.Layout;
                var ui = cursor.UI = new Panel();
                // Centre the visible glyphs rather than the font's baseline box:
                // YaHei's line metrics place mixed Latin/Chinese text too low.
                ui.PlayerBackground = Box(frame, "Player strip", l.Left + 3, 108, l.Width - 6, 28, PlayerColour(cursor));
                ui.Player = Label(frame, "Player", "P" + (cursor.Player + 1), l.Left + 10, 108, l.Width - 20, 28, 21, Color.black);
                ui.Player.alignByGeometry = true;
                ui.Player.resizeTextForBestFit = true; ui.Player.resizeTextMinSize = 12; ui.Player.resizeTextMaxSize = 21;
                float imageSize = l.DetailImageSize, textX = l.DetailLeft + imageSize + 8, detailY = l.DetailTop;
                ui.Detail = Rect(frame, "Selected portrait", l.DetailLeft, detailY, imageSize, imageSize).gameObject.AddComponent<RawImage>();
                ui.Detail.raycastTarget = false;
                if (cursor.Preview == null)
                    try { cursor.Preview = new ChefGridLivePreview(cursor.View, cursor.Player); }
                    catch (Exception ex) { DIYChefPlugin.Warn("Live preview unavailable: " + ex); }
                ui.Name = Label(frame, "Chef name", "", textX, l.DetailTextTop, l.DetailTextWidth, ChefGridPanelLayout.NameHeight, 22, Ink);
                ui.Name.resizeTextForBestFit = true; ui.Name.resizeTextMinSize = 16; ui.Name.resizeTextMaxSize = 22;
                ui.Kind = Label(frame, "Chef kind", "", textX, l.KindTop, l.DetailTextWidth, ChefGridPanelLayout.InfoRowHeight, 15, Ink);
                ui.Kind.resizeTextForBestFit = true; ui.Kind.resizeTextMinSize = 11; ui.Kind.resizeTextMaxSize = 15;
                ui.Position = Label(frame, "Position", "", textX, l.PositionTop, l.DetailTextWidth, ChefGridPanelLayout.InfoRowHeight, 15, Ink);
                ui.Hat = DetailControl("Hat", textX, l.HatTop, l.DetailTextWidth);
                ui.Hint = Label(frame, "Customize hint", "", textX, l.HintTop, l.DetailTextWidth, ChefGridPanelLayout.HintHeight, 11, Ink);
                ui.Hint.resizeTextForBestFit = true; ui.Hint.resizeTextMinSize = 9; ui.Hint.resizeTextMaxSize = 11;
                ui.Status = Label(frame, "Preview status", "", l.DetailLeft, detailY + (imageSize - 48) / 2, imageSize, 48, 16, Ink);
                ui.Status.resizeTextForBestFit = true; ui.Status.resizeTextMinSize = 11; ui.Status.resizeTextMaxSize = 16;
                ui.Grid = Rect(frame, "Grid", 0, 0, 1280, 720);
                ui.Cells = new Cell[l.VisibleCount];
                for (int slot = 0; slot < ui.Cells.Length; slot++)
                {
                    var rect = l.Cell(slot); float side = rect.Size;
                    var cell = ui.Cells[slot] = new Cell();
                    cell.Background = Box(ui.Grid, "Chef", rect.X, rect.Y, side, side, ChefGridTheme.Cell);
                    cell.Root = cell.Background.gameObject;
                    cell.Portrait = Rect(cell.Root.transform, "Portrait", 0, 0, side, side).gameObject.AddComponent<RawImage>();
                    cell.Portrait.raycastTarget = false;
                    cell.Loading = Rect(cell.Root.transform, "Portrait loading", (side - 26) / 2, (side - 26) / 2, 26, 26)
                        .gameObject.AddComponent<ChefGridLoadingIndicator>();
                    cell.Loading.sprite = loadingArtwork;
                    cell.Loading.color = loadingArtwork == null ? Ink : Color.white;
                    cell.Loading.preserveAspect = true;
                    cell.Loading.raycastTarget = false;
                    cell.Failure = Label(cell.Root.transform, "Portrait unavailable", "!", 0, 0, side, side, 22, Ink);
                    cell.Failure.enabled = false;
                    cell.Locked = Label(cell.Root.transform, "Locked chef", "", 2, 2, side - 4, side - 4, 14, Ink);
                    cell.Locked.resizeTextForBestFit = true; cell.Locked.resizeTextMinSize = 8; cell.Locked.resizeTextMaxSize = 14;
                    cell.Locked.enabled = false;
                    const float stroke = 5;
                    cell.Highlight = new[] {
                        Box(cell.Root.transform, "Selected top", -stroke, -stroke, side + stroke * 2, stroke, Ink),
                        Box(cell.Root.transform, "Selected right", side, 0, stroke, side, Ink),
                        Box(cell.Root.transform, "Selected bottom", -stroke, side, side + stroke * 2, stroke, Ink),
                        Box(cell.Root.transform, "Selected left", -stroke, 0, stroke, side, Ink) };
                }
                float trackX = l.ScrollLeft;
                Box(frame, "Scroll track", trackX, l.GridTop, 6, l.GridHeight, new Color(Ink.r, Ink.g, Ink.b, 0.15f));
                ui.Scroll = (RectTransform)Box(frame, "Scroll thumb", trackX, l.GridTop, 6, l.GridHeight, Ink).transform;
                ActionButton("Confirm", l.Confirm, out ui.Accept, out ui.Icon, out ui.Key);
            }
            ActionButton("Back", ChefGridPanelLayout.Back, out backLabel, out backIcon, out backKey);
            backLabel.text = I18n.Get(TextKey.GridBack);
        }

        void Refresh()
        {
            heading.text = I18n.Format(TextKey.GridTitle, entries.Count);
            if (backLabel != null) backLabel.text = I18n.Get(TextKey.GridBack);
            foreach (var cursor in cursors)
            {
                var ui = cursor.UI; var l = cursor.Layout;
                var playerColour = PlayerColour(cursor);
                ui.PlayerBackground.color = playerColour;
                bool confirmed = ready.IsConfirmed(cursor.Key);
                ui.Player.text = I18n.Format(confirmed ? TextKey.GridPlayerReady : TextKey.GridPlayerSelecting, cursor.Player + 1);
                for (int slot = 0; slot < ui.Cells.Length; slot++)
                {
                    var cell = ui.Cells[slot]; int index = cursor.FirstRow * l.Columns + slot;
                    cell.Root.SetActive(index < entries.Count);
                    if (index >= entries.Count) continue;
                    var entry = entries[index];
                    var texture = entry.Locked || portraits == null ? null : portraits.Get(entry);
                    cell.Portrait.texture = texture; cell.Portrait.enabled = texture != null;
                    bool unavailable = portraits == null || portraits.Failed(entry);
                    cell.Loading.gameObject.SetActive(!entry.Locked && texture == null && !unavailable);
                    cell.Failure.enabled = !entry.Locked && texture == null && unavailable;
                    cell.Locked.enabled = entry.Locked;
                    if (entry.Locked) cell.Locked.text = I18n.Get(TextKey.GridLocked);
                    cell.Selected = !entry.Locked && index == cursor.Index;
                    cell.Background.color = cell.Selected ? playerColour : entry.Locked ? new Color(0.38f, 0.42f, 0.44f, 0.25f) : ChefGridTheme.Cell;
                    foreach (var edge in cell.Highlight) { edge.enabled = cell.Selected; edge.color = playerColour; }
                    if (cell.Selected) cell.Root.transform.SetAsLastSibling();
                }
                var selected = IsSelectable(cursor.Index) ? entries[cursor.Index] : null;
                var detail = selected == null || cursor.Preview == null ? null : cursor.Preview.Image;
                if (detail != ui.Detail.texture) ui.ReadyAt = Time.unscaledTime;
                ui.Detail.texture = detail; ui.Detail.enabled = detail != null;
                if (detail != null) ui.Detail.color = new Color(1, 1, 1, Mathf.Clamp01((Time.unscaledTime - ui.ReadyAt) / 0.15f));
                ui.Status.enabled = detail == null;
                ui.Status.text = I18n.Get(selected == null ? TextKey.GridNoAvailableChefs : cursor.Preview == null || cursor.Preview.Failed ? TextKey.GridPreviewFailed : TextKey.GridPreviewLoading);
                ui.Name.text = selected == null ? "" : selected.Label;
                ui.Kind.text = selected == null ? "" : I18n.Get(selected.CustomID == ChefIdentity.Official ? TextKey.GridKindOriginal : TextKey.GridKindCustom);
                ui.Position.text = (cursor.Index + 1) + " / " + entries.Count;
                string hat = PlayerHats.Get(ClientUserSystem.m_Users._items[cursor.Player]);
                ui.Hat.text = selected == null ? "" : HatLabel(hat);
                string button = ChefGridButtonPrompts.Describe(cursor.Input, cursor.Customize);
                ui.Hint.text = selected == null ? "" : I18n.Format(TextKey.GridHintCycleHat, button);
                float height = l.ThumbHeight(entries.Count);
                ui.Scroll.sizeDelta = new Vector2(6, height);
                ui.Scroll.anchoredPosition = new Vector2(l.ScrollLeft + 3, -l.ThumbTop(cursor.FirstRow, entries.Count) - height / 2);
                ui.Accept.text = I18n.Get(selected == null ? TextKey.GridAcceptUnavailable : confirmed ? TextKey.GridAcceptEdit : TextKey.GridAcceptReady);
                ui.Prompts.Refresh(cursor.Input, cursor.Buttons[4], cursor.Buttons[5]);
                ShowPrompt(ui.Icon, ui.Key, ui.Prompts.Accept);
            }
            backPrompts.Refresh(backInput, null, backButton);
            ShowPrompt(backIcon, backKey, backPrompts.Back);
        }

        static Color PlayerColour(Cursor cursor)
        {
            var data = ClientUserSystem.m_Users._items[cursor.Player].SelectedChefData;
            if (data == null || data.Colour == null) return ChefGridTheme.Control;
            // MaskColour is the actual neckerchief dye, whereas UIColour is a
            // separate muted palette (its red is brown). Lift the dye for an
            // unlit UI swatch; the model receives lighting in its preview scene.
            const float exposure = 4;
            var dye = data.Colour.MaskColour;
            return new Color(Mathf.Clamp01(dye.r * exposure), Mathf.Clamp01(dye.g * exposure),
                Mathf.Clamp01(dye.b * exposure), 1);
        }

        string HatLabel(string hat)
        {
            switch (hat)
            {
                case PlayerHats.Inherit: return I18n.Get(TextKey.GridHatDefault);
                case "None": return I18n.Get(TextKey.GridHatNone);
                case "Fancy": return I18n.Get(TextKey.GridHatFancy);
                case "Santa": return I18n.Get(TextKey.GridHatSanta);
                case "Baseballcap": return I18n.Get(TextKey.GridHatBaseballcap);
                default: return hat;
            }
        }

        Text DetailControl(string name, float x, float y, float width)
        {
            Box(frame, name, x, y, width, 28, ChefGridTheme.Control);
            Label(frame, name + " previous", "‹", x, y, 22, 28, 24, Color.white);
            Label(frame, name + " next", "›", x + width - 22, y, 22, 28, 24, Color.white);
            var text = Label(frame, name + " value", "", x + 22, y, width - 44, 28, 16, Color.white);
            text.resizeTextForBestFit = true; text.resizeTextMinSize = 9; text.resizeTextMaxSize = 16;
            return text;
        }

        void DestroyUI()
        {
            if (canvasObject != null) { canvasObject.SetActive(false); Object.Destroy(canvasObject); canvasObject = null; }
            heading = null; backLabel = null;
            if (ownsFont && font != null) Object.Destroy(font);
            ownsFont = false; font = null;
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w / 2, -y - h / 2);
            return rect;
        }

        static Image Box(Transform parent, string name, float x, float y, float w, float h, Color colour)
        {
            var box = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            box.color = colour;
            box.raycastTarget = false;
            return box;
        }

        Text Label(Transform parent, string name, string value, float x, float y, float w, float h, int size, Color colour)
        {
            var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        void ActionButton(string name, ChefGridActionRect rect, out Text label, out Image icon, out Text key)
        {
            var background = Box(frame, name, rect.X, rect.Y, rect.Width, rect.Height, ChefGridTheme.Control);
            label = Label(background.transform, "Label", "", 6, 0, rect.Width - 66, rect.Height, 17, Color.white);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 17;
            key = Label(background.transform, "Key", "", rect.Width - 56, 0, 50, rect.Height, 13, Color.white);
            key.resizeTextForBestFit = true;
            key.resizeTextMinSize = 10;
            key.resizeTextMaxSize = 13;
            icon = Rect(background.transform, "Key icon", rect.Width - 42, (rect.Height - 24) / 2, 24, 24).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        static void ShowPrompt(Image icon, Text key, ChefGridButtonPrompt prompt)
        {
            icon.sprite = prompt.Icon;
            icon.enabled = prompt.Icon != null;
            key.text = prompt.Key;
            key.enabled = prompt.Icon == null;
        }

        internal void CloseGrid()
        {
            hatEdits.Dispose();
            backPrompts.Reset();
            backIdentity = null;
            backControls = new ChefGridControls();
            open = false;
            if (Active == this)
            {
                ChefGridEngagementGuard.Close();
                Active = null;
            }
            if (portraits != null) { portraits.Dispose(); portraits = null; }
            foreach (var cursor in cursors) if (cursor.Preview != null) cursor.Preview.Dispose();
            DestroyUI();
            cursors.Clear();
            focused = null;
        }

        void OnDisable() { CloseGrid(); }
        void OnDestroy() { CloseGrid(); }

        internal bool Owns(FrontendChefCustomisation view)
        {
            return owner != null && playerViews != null && Array.IndexOf(playerViews, view) >= 0;
        }
    }

    [HarmonyPatch]
    internal static class ChefGridPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(GamepadEngagementManager), "Update")]
        static void GuardEngagement(GamepadEngagementManager __instance, ILogicalButton[] ___m_cancelButtons)
        {
            ChefGridEngagementGuard.BeforeUpdate(__instance, ___m_cancelButtons);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrontendChefMenu), "Show")]
        static void Show(FrontendChefMenu __instance, bool __result)
        {
            if (__result)
            {
                ChefGridMenu.Show(__instance);
                var grid = __instance.GetComponent<ChefGridMenu>();
                if (grid != null && grid.IsOpen && T17FrontendFlow.Instance != null)
                    ChefGridFrontendUpdate.Arm(T17FrontendFlow.Instance.m_Rootmenu);
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrontendChefMenu), "Hide")]
        static void Hide(FrontendChefMenu __instance, bool __result)
        {
            var grid = __instance.GetComponent<ChefGridMenu>();
            if (__result && grid != null) grid.CloseGrid();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendChefMenu), "Update")]
        static bool Update(FrontendChefMenu __instance)
        {
            var grid = __instance.GetComponent<ChefGridMenu>();
            if (grid == null || !grid.IsOpen) return true;
            grid.Tick();
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendChefCustomisation), "Update")]
        static bool UpdateChef(FrontendChefCustomisation __instance)
        {
            // Other uses of chef customisation (lobby and DLC auto-selection) keep their normal behavior.
            var menu = ChefGridMenu.Active;
            return menu == null || !menu.IsOpen || !menu.Owns(__instance);
        }
    }
}
