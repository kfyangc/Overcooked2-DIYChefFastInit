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
    public sealed partial class ChefGridMenu : MonoBehaviour
    {
        static ConfigEntry<bool> configured;
        static ConfigEntry<ChefGridDensity> densityConfig;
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
            internal bool HoverConfirm, HoverRandom, HoverScroll, HoverChefPrivacy;
            internal int HoverHatPart = -1;
            internal Panel UI;
        }

        sealed class Cell
        {
            internal GameObject Root;
            internal ChefGridGraphic Depth, Face, InnerFrame, Portrait, LockedShade, LockIcon;
            internal ChefGridGraphic PrivateBadgeBg, PrivateBadgeIcon;
            internal ChefGridLoadingIndicator Loading;
            internal Text Failure, Locked;
            internal bool Selected;
        }

        sealed class Panel
        {
            internal Cell[] Cells;
            internal RectTransform Grid, ScrollThumbRect, KindLabelRect;
            internal ChefGridGraphic HeaderFill, ReadyBadgeBg, ReadyCheck, ScrollTrack, ScrollThumb;
            internal ChefGridGraphic KindDepth, KindPill, KindIcon;
            internal ChefGridGraphic HatPrevDepth, HatPrevFace, HatPrevIcon;
            internal ChefGridGraphic HatMidDepth, HatMidFace;
            internal ChefGridGraphic HatNextDepth, HatNextFace, HatNextIcon;
            internal ChefGridGraphic HatLockDepth, HatLockFace, HatLockIcon;
            internal ChefGridGraphic RandomDepth, RandomFace, RandomIcon;
            internal ChefGridGraphic ConfirmDepth, ConfirmFace, ConfirmKeyCap;
            internal Text Name, Kind, Position, Status, Accept, Key, Player, Hat, Hint;
            internal Image Icon;
            internal RawImage Detail;
            internal ChefGridPreviewFrame Frames = new ChefGridPreviewFrame();
            internal ChefGridLoadingIndicator PreviewSpinner;
            internal float ReadyAt;
            internal bool HatHasPrivacy;
            internal readonly ChefGridButtonPrompts Prompts = new ChefGridButtonPrompts();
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

        GameObject canvasObject;
        RectTransform frame, selectionRoot;
        Font bodyFont, displayFont;
        ChefGridGraphic statusPillDepth, statusPillFace;
        GridButton editButton, randomButton;
        ChefGridGraphic shareDepth, shareFace, shareIcon;
        ChefGridGraphic shareInfoDepth, shareInfoFace;
        ChefGridGraphic backDepth, backFace, backKeyCap;
        Image backIcon;
        Text heading, statusPillText, shareText, shareInfoText, backLabel, backKey;
        readonly ChefGridButtonPrompts backPrompts = new ChefGridButtonPrompts();
        ChefGridControls backControls = new ChefGridControls();
        PlayerGameInput backInput;
        ILogicalButton backButton;
        long? backIdentity;
        Vector3 lastMouse;
        bool hoverBack, hoverEdit, hoverRandomMode, hoverShare, hoverShareInfo;
        string panelSignature;
        ChefGridPortraits portraits;
        Cursor focused;
        int openedFrame;
        int preferenceRevision;
        enum ExitRequest { None, Accept, Cancel }
        ExitRequest exitRequest;
        bool open, failed, ownsBodyFont;
        readonly PlayerHatTransaction hatEdits = new PlayerHatTransaction();

        internal bool IsOpen { get { return open; } }
        internal static bool Enabled { get { return configured != null && configured.Value; } }
        internal static ChefGridDensity Density { get { return densityConfig != null ? densityConfig.Value : ChefGridDensity.Comfortable; } }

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
            densityConfig = settings.Bind(
                config,
                "ChefSelection",
                "SinglePlayerDensity",
                ChefGridDensity.Comfortable,
                null,
                TextKey.ConfigGroupChefSelection,
                TextKey.ConfigGridDensityName,
                TextKey.ConfigGridDensityDesc,
                15,
                ConfigSettings.FormatGridDensity,
                ConfigSettings.ParseGridDensity);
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
            hoverBack = hoverEdit = false;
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
            if (owner is FrontendChefMenu) ChefGridFrontendGuard.Begin(owner);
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
            DIYChefPlugin.Log("Chef grid opened entries=" + entries.Count + " layout=" +
                (cursors.Count == 1 ? "single-split-" + Density : "parallel-cards") + " parallelPlayers=" + cursors.Count);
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
            ChefGridDensity activeDensity = Density;
            string signature = (cursors.Count == 1 ? (int)activeDensity : -1) + "|";
            foreach (var cursor in cursors) signature += cursor.Key + ":" + cursor.Player + ";";
            if (signature != panelSignature)
            {
                panelSignature = signature;
                for (int i = 0; i < cursors.Count; i++)
                {
                    var cursor = cursors[i];
                    cursor.Layout = new ChefGridPanelLayout(i, cursors.Count, activeDensity);
                    cursor.FirstRow = cursor.Layout.Follow(cursor.FirstRow, cursor.Index, entries.Count);
                }
                if (canvasObject != null) { DestroyUI(); BuildUI(); if (owner is FrontendChefMenu) ChefGridFrontendGuard.Begin(owner); }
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
                var frontend = owner as FrontendChefMenu;
                CloseGrid();
                ChefGridPatches.RestoreCameraAfterFallback(frontend);
                DIYChefPlugin.Warn("Chef grid closed after an error; original menu retained: " + ex);
            }
        }

        void TickCore()
        {
            RefreshPreferences();
            if (!open) return;
            SyncPlayers();
            if (focused == null) { CloseGrid(); return; }
            bool modalBlocking = ShareConsentDialog.IsOpen || Time.frameCount <= ShareConsentDialog.ClosedFrame;
            bool enabled = !modalBlocking && Time.frameCount > openedFrame && Application.isFocused &&
                !T17DialogBoxManager.HasAnyOpenDialogs() && exitRequest == ExitRequest.None;
            bool goBack = PollControls(enabled);
            if (editor != null && exitRequest == ExitRequest.None)
            {
                TickEditor(enabled, goBack);
                if (editor == null && open) { PreparePortraits(); Refresh(); }
                return;
            }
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
                            int pageRows = Math.Max(1, cursor.Layout.Rows - 1);
                            int rows = Input.GetKeyDown(KeyCode.PageUp) ? -pageRows : Input.GetKeyDown(KeyCode.PageDown) ? pageRows : 0;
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
                    if (editor != null) return;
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
            var reusable = previous;
            if (editor != null)
            {
                // A newly enabled chef can already have a warm editor portrait.
                reusable = new List<ChefGridEntry>(previous);
                reusable.AddRange(editor.Inactive.Items);
            }
            var updated = ChefGridRoster.Refresh(reusable, GameUtils.GetAvatarDirectoryData().Avatars,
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
            if (portraits != null && editor == null) portraits.Refresh(entries);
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
                bool cancelDown = ChefGridButtonPrompts.Down(cursor.Input, cursor.Buttons[5]) || (keyboard && Input.GetKey(KeyCode.Escape));
                cursor.Events = cursor.Controls.Poll(direction, accept, cancelDown, Time.unscaledTime, enabled,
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
            if (editor != null)
            {
                if (focused != null && focused.Preview != null) focused.Preview.Render();
                return;
            }
            foreach (var cursor in cursors) if (cursor.Preview != null && IsSelectable(cursor.Index)) cursor.Preview.Render();
        }

        void ChangeHat(Cursor cursor, int step)
        {
            if (ready.IsConfirmed(cursor.Key) || !IsSelectable(cursor.Index)) return;
            PlayerHats.Cycle(ClientUserSystem.m_Users._items[cursor.Player], step);
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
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
            if (ready.IsConfirmed(cursor.Key))
            {
                ready.Reopen(cursor.Key);
                GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                return;
            }
            if (!Select(cursor, cursor.Index) || !ready.Confirm(cursor.Key)) return;
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
            if (ready.Complete) RequestExit(ExitRequest.Accept);
        }

        internal void RequestCancel()
        {
            if (Time.frameCount == editorClosedFrame) return;
            if (editor != null) { editorCancel = true; return; }
            if (open && exitRequest == ExitRequest.None) RequestExit(ExitRequest.Cancel);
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
            hoverBack = hoverEdit = false;
            hoverRandomMode = false;
            hoverShare = false;
            hoverShareInfo = false;
            foreach (var cursor in cursors)
            {
                cursor.HoverConfirm = false;
                cursor.HoverRandom = false;
                cursor.HoverScroll = false;
                cursor.HoverChefPrivacy = false;
                cursor.HoverHatPart = -1;
            }

            Vector2 point;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, Input.mousePosition, null, out point)) return;
            float x = point.x + ChefGridPanelLayout.CanvasWidth * 0.5f;
            float y = ChefGridPanelLayout.CanvasHeight * 0.5f - point.y;
            bool moved = (Input.mousePosition - lastMouse).sqrMagnitude > 0.1f;
            lastMouse = Input.mousePosition;
            bool click = Input.GetMouseButtonDown(0);

            // A drag belongs to its original panel even while crossing another one.
            foreach (var cursor in cursors)
            {
                var layout = cursor.Layout;
                if (layout.Dragging)
                {
                    cursor.HoverScroll = true;
                    if (Input.GetMouseButton(0)) cursor.FirstRow = layout.DragScroll(y, entries.Count);
                    else layout.EndScroll();
                    return;
                }
            }

            if (ChefGridPanelLayout.Back.Contains(x, y))
            {
                hoverBack = true;
                if (click) RequestExit(ExitRequest.Cancel);
                return;
            }

            if (editButton.Bounds.Contains(x, y))
            {
                hoverEdit = true;
                if (click) OpenEditor();
                return;
            }

            if (randomButton.Bounds.Contains(x, y))
            {
                hoverRandomMode = true;
                if (click)
                {
                    RandomChef.CycleMode();
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                }
                return;
            }

            if (ChefGridPanelLayout.ShareInfo(cursors.Count).Contains(x, y))
            {
                hoverShareInfo = true;
                if (click)
                {
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                    ShareConsentDialog.OpenFromGrid();
                }
                return;
            }

            if (ChefGridPanelLayout.ShareToggle(cursors.Count).Contains(x, y))
            {
                hoverShare = true;
                if (click)
                {
                    SteamAppearance.ShareConsentConfirmed = true;
                    SteamAppearance.ShareAppearances = !SteamAppearance.ShareAppearances;
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                }
                return;
            }

            foreach (var cursor in cursors)
            {
                var layout = cursor.Layout;
                if (x < layout.Left || x >= layout.Left + layout.Width || y < layout.Top || y >= layout.Top + layout.Height) continue;

                if (layout.Confirm.Contains(x, y))
                {
                    cursor.HoverConfirm = true;
                    if (click) Accept(cursor);
                    return;
                }

                if (!ready.IsConfirmed(cursor.Key) && layout.RandomPick.Contains(x, y))
                {
                    cursor.HoverRandom = true;
                    if (click) RollRandomChef(cursor);
                    return;
                }

                var selected = IsSelectable(cursor.Index) ? entries[cursor.Index] : null;
                string chefKey = CustomChefDirectoryKey(selected);
                if (chefKey != null && layout.ChefPrivacy.Contains(x, y))
                {
                    cursor.HoverChefPrivacy = true;
                    if (click)
                    {
                        DIYChefCustomisation.ToggleChefPrivate(chefKey);
                        GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                    }
                    return;
                }

                if (selected != null)
                {
                    string slotHat = PlayerHats.Get(ClientUserSystem.m_Users._items[cursor.Player]);
                    string customHat = EffectiveCustomHat(selected, slotHat);
                    bool hasCustomHat = customHat != null;
                    int action = layout.HatAction(x, y, hasCustomHat);
                    if (action == 3 && hasCustomHat)
                    {
                        cursor.HoverHatPart = 3;
                        if (click)
                        {
                            DIYChefCustomisation.ToggleHatPrivate(customHat);
                            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                        }
                        return;
                    }
                    if (!ready.IsConfirmed(cursor.Key) && action >= 0 && action <= 2)
                    {
                        cursor.HoverHatPart = action;
                        if (click)
                        {
                            if (action == 0) ChangeHat(cursor, -1);
                            else if (action == 1)
                            {
                                PlayerHats.Set(ClientUserSystem.m_Users._items[cursor.Player], PlayerHats.Inherit);
                                GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                            }
                            else ChangeHat(cursor, 1);
                        }
                        return;
                    }
                }

                if (layout.LastFirstRow(entries.Count) > 0 && layout.ContainsScrollTrack(x, y))
                {
                    cursor.HoverScroll = true;
                    if (click && layout.BeginScroll(x, y, cursor.FirstRow, entries.Count))
                    {
                        cursor.FirstRow = layout.DragScroll(y, entries.Count);
                        return;
                    }
                }

                if (Input.mouseScrollDelta.y != 0 && x >= layout.GridLeft && x < layout.ScrollLeft + ChefGridPanelLayout.ScrollWidth &&
                    y >= layout.GridTop && y < layout.GridTop + layout.GridHeight)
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
            bodyFont = Font.CreateDynamicFontFromOSFont(I18n.GetUiOsFontCandidates(I18n.CurrentLanguage), 32);
            ownsBodyFont = true;
            displayFont = ChefGridTheme.ResolveDisplayFont(bodyFont);

            // Always host on a unified root ScreenSpaceOverlay canvas (1920x1080 Expand, sortingOrder 2000)
            // so Main Menu, World Map, and Arcade/Versus Lobby share identical scaling, layering, and footer chrome.
            canvasObject = new GameObject("DIYChef grid", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            // Keep this a root canvas. A canvas below the original menu inherits its transform scale
            // and becomes a nested canvas, so CanvasScaler cannot size it to the actual screen.
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ChefGridPanelLayout.CanvasWidth, ChefGridPanelLayout.CanvasHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            frame = Rect(canvasObject.transform, "Frame", 0f, 0f, ChefGridPanelLayout.CanvasWidth, ChefGridPanelLayout.CanvasHeight);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            if (owner.CachedEventSystem != null) owner.CachedEventSystem.SetSelectedGameObject(null);

            // Semi-transparent dark scrim backdrop absorbing outside clicks while keeping the 3D scene visible.
            var backdrop = Box(frame, "Backdrop", -1600f, -800f, 5120f, 2680f, 0f, ChefGridTheme.BackdropTop, ChefGridTheme.BackdropBottom);
            backdrop.raycastTarget = true;

            // LevelBrowser-style 3-layer elevated board: depth shadow, crisp bright rim, ice-blue gradient body.
            Box(frame, "BoardDepth", ChefGridPanelLayout.BoardLeft, ChefGridPanelLayout.BoardTop + 12f,
                ChefGridPanelLayout.BoardWidth, ChefGridPanelLayout.BoardHeight, 36f, ChefGridTheme.BoardDepth);
            Box(frame, "BoardRim", ChefGridPanelLayout.BoardLeft, ChefGridPanelLayout.BoardTop,
                ChefGridPanelLayout.BoardWidth, ChefGridPanelLayout.BoardHeight, 36f, ChefGridTheme.BoardRim);
            Box(frame, "BoardPanel", ChefGridPanelLayout.BoardLeft + 7f, ChefGridPanelLayout.BoardTop + 7f,
                ChefGridPanelLayout.BoardWidth - 14f, ChefGridPanelLayout.BoardHeight - 14f, 30f, ChefGridTheme.BoardTop, ChefGridTheme.BoardBottom);

            // Top-left Back pill (sits left of the title banner so the entire bottom footer becomes usable grid space).
            var backRect = ChefGridPanelLayout.Back;
            backDepth = Box(frame, "BackDepth", backRect.X, backRect.Y + 6f, backRect.Width, backRect.Height, 20f, ChefGridTheme.ButtonDepth);
            backFace = Box(frame, "BackFace", backRect.X, backRect.Y, backRect.Width, backRect.Height, 20f, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            Transform backParent = backFace.transform;
            Box(backParent, "BackArrowShadow", 18f, 25f, 36f, 30f, 0f,
                new Color(0.03f, 0.14f, 0.22f, 0.45f), null, ChefGridGraphic.ShapeKind.BackArrow);
            Box(backParent, "BackArrow", 18f, 22f, 36f, 30f, 0f,
                Color.white, Color.white, ChefGridGraphic.ShapeKind.BackArrow);
            backLabel = Label(backParent, "BackLabel", I18n.Get(TextKey.GridBack), 62f, 0f, 102f, backRect.Height,
                24, Color.white, true, TextAnchor.MiddleLeft);
            backLabel.resizeTextForBestFit = true;
            backLabel.resizeTextMinSize = 13;
            backLabel.resizeTextMaxSize = 24;
            AddShadow(backLabel);
            backKeyCap = Box(backParent, "BackKeyCap", 170f, 20f, 64f, 36f, 10f,
                ChefGridTheme.KeyCapTop, ChefGridTheme.KeyCapBottom);
            backKey = Label(backKeyCap.transform, "BackKey", "", 6f, 0f, 52f, 36f, 17, Ink, true);
            backKey.resizeTextForBestFit = true;
            backKey.resizeTextMinSize = 10;
            backKey.resizeTextMaxSize = 17;
            backIcon = Rect(backParent, "BackKeyIcon", 184f, 18f, 40f, 40f).gameObject.AddComponent<Image>();
            backIcon.preserveAspect = true;
            backIcon.raycastTarget = false;

            // Tilted +1° title banner shifted cleanly to the right of the Back pill.
            string titleSample = I18n.Format(TextKey.GridTitle, entries.Count);
            float bannerWidth = ChefGridPanelLayout.BannerWidth(cursors.Count, titleSample.Length);
            float bannerX = backRect.X + backRect.Width + 16f;
            var bannerDepth = Box(frame, "BannerDepth", bannerX, 33f, bannerWidth, 92f, 22f, ChefGridTheme.BannerDepth);
            var banner = Box(frame, "Banner", bannerX, 26f, bannerWidth, 92f, 22f, ChefGridTheme.BannerTop, ChefGridTheme.BannerBottom);
            banner.transform.localRotation = bannerDepth.transform.localRotation = Quaternion.Euler(0f, 0f, 1f);
            Transform bt = banner.transform;
            Box(bt, "HatBase", 46f, 42f, 46f, 29f, 6f, Color.white);
            Box(bt, "HatLeft", 32f, 27f, 36f, 36f, 18f, Color.white);
            Box(bt, "HatTop", 48f, 15f, 42f, 43f, 21f, Color.white);
            Box(bt, "HatRight", 70f, 27f, 36f, 36f, 18f, Color.white);
            Box(bt, "HatSeam", 46f, 60f, 46f, 4f, 2f, ChefGridTheme.HatSeam);
            heading = Label(bt, "Title", "", 128f, 4f, bannerWidth - 156f, 84f, 40, Color.white, true, TextAnchor.MiddleLeft);
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 22;
            heading.resizeTextMaxSize = 40;
            AddShadow(heading);

            selectionRoot = Rect(frame, "Selection", 0, 0, ChefGridPanelLayout.CanvasWidth, ChefGridPanelLayout.CanvasHeight);
            BuildSelection(selectionRoot, loadingArtwork);
        }

        void BuildSelection(Transform frame, Sprite loadingArtwork)
        {
            editButton = BuildButton(frame, "EditList", ChefGridPanelLayout.EditList(cursors.Count), ChefGridGraphic.ShapeKind.List);
            randomButton = BuildButton(frame, "RandomMode", ChefGridPanelLayout.RandomMode(cursors.Count), ChefGridGraphic.ShapeKind.Dice);

            // Top-right sharing guide/agreement '?' circle button sitting immediately left of ShareToggle.
            var infoRect = ChefGridPanelLayout.ShareInfo(cursors.Count);
            float infoRadius = infoRect.Height * 0.5f;
            shareInfoDepth = Box(frame, "ShareInfoDepth", infoRect.X, infoRect.Y + 5f, infoRect.Width, infoRect.Height, infoRadius, ChefGridTheme.ButtonDepth);
            shareInfoFace = Box(frame, "ShareInfoFace", infoRect.X, infoRect.Y, infoRect.Width, infoRect.Height, infoRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            shareInfoText = Label(shareInfoFace.transform, "ShareInfoText", "?", 0f, 0f, infoRect.Width, infoRect.Height, 28, Color.white, true, TextAnchor.MiddleCenter);
            AddShadow(shareInfoText);

            // Top-right global appearance-sharing toggle pill.
            var shareRect = ChefGridPanelLayout.ShareToggle(cursors.Count);
            shareDepth = Box(frame, "ShareToggleDepth", shareRect.X, shareRect.Y + 5f, shareRect.Width, shareRect.Height, 27f, ChefGridTheme.ButtonDepth);
            shareFace = Box(frame, "ShareToggleFace", shareRect.X, shareRect.Y, shareRect.Width, shareRect.Height, 27f, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            shareIcon = Box(shareFace.transform, "ShareToggleIcon", 18f, (shareRect.Height - 26f) * 0.5f, 26f, 26f, 0f,
                Color.white, Color.white, ChefGridGraphic.ShapeKind.Unlock);
            shareText = Label(shareFace.transform, "ShareToggleText", "", 50f, 0f, shareRect.Width - 68f, shareRect.Height, 22, Color.white, true, TextAnchor.MiddleCenter);
            shareText.resizeTextForBestFit = true;
            shareText.resizeTextMinSize = 12;
            shareText.resizeTextMaxSize = 22;
            AddShadow(shareText);

            // Top-right team readiness pill (shown in multiplayer only; 1P already shows status on the detail card header).
            if (cursors.Count > 1)
            {
                var statusRect = ChefGridPanelLayout.StatusPill(cursors.Count);
                statusPillDepth = Box(frame, "StatusPillDepth", statusRect.X, statusRect.Y + 5f, statusRect.Width, statusRect.Height, 27f, ChefGridTheme.ButtonDepth);
                statusPillFace = Box(frame, "StatusPillFace", statusRect.X, statusRect.Y, statusRect.Width, statusRect.Height, 27f, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                statusPillText = Label(statusPillFace.transform, "StatusPillText", "", 16f, 0f, statusRect.Width - 32f, statusRect.Height, 24, Color.white, true);
                statusPillText.resizeTextForBestFit = true;
                statusPillText.resizeTextMinSize = 13;
                statusPillText.resizeTextMaxSize = 24;
            }

            foreach (var cursor in cursors)
            {
                BuildPlayerPanel(frame, cursor, loadingArtwork);
            }
        }

        void BuildCard(Transform frame, Panel ui, ChefGridPanelLayout l, string id)
        {
            float cardRadius = l.SinglePlayer ? 24f : 22f;

            // Elevated white/ice-blue card container (detail card in 1P; full player card in 2-4P).
            Box(frame, "PlayerCardDepth_" + id, l.CardLeft, l.CardTop + 6f, l.CardWidth, l.CardHeight, cardRadius, ChefGridTheme.DetailDepth);
            Box(frame, "PlayerCardFace_" + id, l.CardLeft, l.CardTop, l.CardWidth, l.CardHeight, cardRadius, ChefGridTheme.CardTop, ChefGridTheme.CardBottom);

            // Player-coloured top header strip with rounded top corners.
            ui.HeaderFill = Box(frame, "PlayerHeader_" + id, l.CardLeft, l.CardTop, l.CardWidth, l.HeaderHeight,
                cardRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom, ChefGridGraphic.ShapeKind.TopBox);
        }

        void BuildCells(Transform frame, Panel ui, ChefGridPanelLayout l, string id, Sprite loadingArtwork)
        {
            // Chef portrait grid cells.
            ui.Grid = Rect(frame, "Grid_" + id, 0f, 0f, ChefGridPanelLayout.CanvasWidth, ChefGridPanelLayout.CanvasHeight);
            ui.Cells = new Cell[l.VisibleCount];
            float cellRadius = l.Side >= 130f ? 18f : l.Side >= 108f ? 15f : 13f;
            float inset = l.Side >= 110f ? 6f : 5f;
            float innerRadius = Math.Max(6f, cellRadius - 4f);
            float innerSide = l.Side - inset * 2f;

            for (int slot = 0; slot < ui.Cells.Length; slot++)
            {
                var rect = l.Cell(slot);
                float side = rect.Size;
                var cell = ui.Cells[slot] = new Cell();
                var root = Rect(ui.Grid, "Chef_" + slot, rect.X, rect.Y, side, side);
                cell.Root = root.gameObject;

                cell.Depth = Box(root, "Depth", 0f, 5f, side, side, cellRadius, ChefGridTheme.CardDepth);
                cell.Face = Box(root, "Face", 0f, 0f, side, side, cellRadius, ChefGridTheme.CellTop, ChefGridTheme.CellBottom);
                cell.InnerFrame = Box(root, "InnerFrame", inset, inset, innerSide, innerSide, innerRadius, ChefGridTheme.CellTop, ChefGridTheme.CellBottom);

                cell.Portrait = Box(root, "Portrait", inset, inset, innerSide, innerSide, innerRadius, Color.white);

                float spinnerSize = Mathf.Clamp(side * 0.32f, 24f, 42f);
                cell.Loading = Rect(root, "PortraitLoading", (side - spinnerSize) * 0.5f, (side - spinnerSize) * 0.5f, spinnerSize, spinnerSize)
                    .gameObject.AddComponent<ChefGridLoadingIndicator>();
                cell.Loading.sprite = loadingArtwork;
                cell.Loading.color = ChefGridTheme.Deep;
                cell.Loading.preserveAspect = true;
                cell.Loading.raycastTarget = false;

                cell.Failure = Label(root, "PortraitUnavailable", "!", 0f, 0f, side, side, 28, Ink, true);
                cell.Failure.enabled = false;

                cell.LockedShade = Box(root, "LockedShade", inset, inset, innerSide, innerSide, innerRadius,
                    ChefGridTheme.LockedTop, ChefGridTheme.LockedBottom);
                float lockSize = Mathf.Clamp(innerSide * 0.36f, 24f, 42f);
                cell.LockIcon = Box(cell.LockedShade.transform, "LockIcon", (innerSide - lockSize) * 0.5f, innerSide * 0.16f,
                    lockSize, lockSize, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.Lock);
                cell.Locked = Label(cell.LockedShade.transform, "LockedText", "", 4f, innerSide * 0.56f, innerSide - 8f, innerSide * 0.38f,
                    18, Color.white, false);
                cell.Locked.resizeTextForBestFit = true;
                cell.Locked.resizeTextMinSize = 10;
                cell.Locked.resizeTextMaxSize = 18;
                cell.LockedShade.gameObject.SetActive(false);

                float privBadge = 26f;
                cell.PrivateBadgeBg = Box(root, "PrivateBadge", side - inset - privBadge - 2f, inset + 2f,
                    privBadge, privBadge, privBadge * 0.5f, ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
                cell.PrivateBadgeIcon = Box(cell.PrivateBadgeBg.transform, "PrivateBadgeIcon", 5f, 4f,
                    privBadge - 10f, privBadge - 10f, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.Lock);
                cell.PrivateBadgeBg.gameObject.SetActive(false);
            }

            // Rounded capsule scrollbar track & thumb.
            ui.ScrollTrack = Box(frame, "ScrollTrack_" + id, l.ScrollLeft, l.GridTop, ChefGridPanelLayout.ScrollWidth, l.GridHeight,
                ChefGridPanelLayout.ScrollWidth * 0.5f, ChefGridTheme.ScrollTrack);
            ui.ScrollThumb = Box(frame, "ScrollThumb_" + id, l.ScrollLeft, l.GridTop, ChefGridPanelLayout.ScrollWidth, l.GridHeight,
                ChefGridPanelLayout.ScrollWidth * 0.5f, ChefGridTheme.ScrollThumb);
            ui.ScrollThumbRect = ui.ScrollThumb.rectTransform;
        }

        void BuildDetail(Transform frame, Panel ui, ChefGridPanelLayout l, string id, Sprite artwork)
        {
            // Live 3D preview stage (box matches detail column height; square RawImage stays centered inside).
            float stageRadius = l.SinglePlayer ? 20f : 16f;
            Box(frame, "PreviewStageDepth_" + id, l.PreviewLeft, l.PreviewTop + 4f, l.PreviewWidth, l.PreviewHeight,
                stageRadius, ChefGridTheme.PreviewStageDepth);
            Box(frame, "PreviewStage_" + id, l.PreviewLeft, l.PreviewTop, l.PreviewWidth, l.PreviewHeight,
                stageRadius, ChefGridTheme.PreviewStageTop, ChefGridTheme.PreviewStageBottom);
            float imgLeft = l.PreviewLeft + (l.PreviewWidth - l.PreviewSize) * 0.5f;
            float imgTop = l.PreviewTop + (l.PreviewHeight - l.PreviewSize) * 0.5f;
            ui.Detail = Rect(frame, "SelectedPortrait_" + id, imgLeft, imgTop, l.PreviewSize, l.PreviewSize)
                .gameObject.AddComponent<RawImage>();
            ui.Detail.raycastTarget = false;
            ui.PreviewSpinner = Rect(frame, "PreviewLoading_" + id, l.PreviewLeft + l.PreviewWidth - 38,
                l.PreviewTop + 10, 28, 28).gameObject.AddComponent<ChefGridLoadingIndicator>();
            ui.PreviewSpinner.sprite = artwork;
            ui.PreviewSpinner.color = ChefGridTheme.Deep;
            ui.PreviewSpinner.preserveAspect = true;
            ui.PreviewSpinner.raycastTarget = false;
            ui.PreviewSpinner.gameObject.SetActive(false);
            ui.Status = Label(frame, "PreviewStatus_" + id, "", l.PreviewLeft + 12f,
                l.PreviewTop + (l.PreviewHeight - 56f) * 0.5f, l.PreviewWidth - 24f, 56f, 20, Ink, false);
            ui.Status.resizeTextForBestFit = true;
            ui.Status.resizeTextMinSize = 12;
            ui.Status.resizeTextMaxSize = 20;

            // Divider line.
            Box(frame, "Divider_" + id, l.DividerLeft, l.DividerTop, l.DividerWidth, 2f, 1f, ChefGridTheme.Divider);

            // Chef name (OS bodyFont for full CJK/custom filename glyph coverage).
            int nameSize = l.SinglePlayer ? 34 : 26;
            ui.Name = Label(frame, "ChefName_" + id, "", l.DetailTextLeft, l.NameTop, l.DetailTextWidth, l.NameHeight,
                nameSize, Ink, false, l.SinglePlayer ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            ui.Name.resizeTextForBestFit = true;
            ui.Name.resizeTextMinSize = 16;
            ui.Name.resizeTextMaxSize = nameSize;

            // Kind pill (static badge for official chefs; clickable privacy toggle button for DIY chefs) + Position counter.
            float kindRadius = l.MetaHeight * 0.5f;
            ui.KindDepth = Box(frame, "KindDepth_" + id, l.KindLeft, l.MetaTop + 3f, l.KindWidth, l.MetaHeight,
                kindRadius, ChefGridTheme.TagCustomDepth);
            ui.KindPill = Box(frame, "KindPill_" + id, l.KindLeft, l.MetaTop, l.KindWidth, l.MetaHeight,
                kindRadius, ChefGridTheme.TagOfficialTop, ChefGridTheme.TagOfficialBottom);
            float kindIconSize = l.SinglePlayer ? 20f : 16f;
            ui.KindIcon = Box(ui.KindPill.transform, "KindPrivacyIcon", 12f, (l.MetaHeight - kindIconSize) * 0.5f,
                kindIconSize, kindIconSize, 0f, ChefGridTheme.TagCustomInk, ChefGridTheme.TagCustomInk, ChefGridGraphic.ShapeKind.Unlock);
            ui.Kind = Label(ui.KindPill.transform, "ChefKind", "", 10f, 0f, l.KindWidth - 20f, l.MetaHeight,
                l.SinglePlayer ? 18 : 14, Ink, false);
            ui.Kind.resizeTextForBestFit = true;
            ui.Kind.resizeTextMinSize = 10;
            ui.Kind.resizeTextMaxSize = l.SinglePlayer ? 18 : 14;
            ui.KindLabelRect = ui.Kind.rectTransform;

            ui.Position = Label(frame, "Position_" + id, "", l.PositionLeft, l.MetaTop, l.PositionWidth, l.MetaHeight,
                l.SinglePlayer ? 20 : 16, ChefGridTheme.SubInk, true, TextAnchor.MiddleRight);
            ui.Position.resizeTextForBestFit = true;
            ui.Position.resizeTextMinSize = 11;
            ui.Position.resizeTextMaxSize = l.SinglePlayer ? 20 : 16;

            // Three-pill (or four-pill with DIY hat privacy lock) elevated hat stepper.
            float hatRadius = l.SinglePlayer ? 15f : 12f;
            ChefGridActionRect prevR, midR, nextR, privR;
            l.ComputeHatRects(false, out prevR, out midR, out nextR, out privR);
            float chevSize = l.SinglePlayer ? 24f : l.HatHeight >= 46f ? 20f : 18f;

            ui.HatPrevDepth = Box(frame, "HatPrevDepth_" + id, prevR.X, prevR.Y + 4f, prevR.Width, prevR.Height,
                hatRadius, ChefGridTheme.ButtonDepth);
            ui.HatPrevFace = Box(frame, "HatPrevFace_" + id, prevR.X, prevR.Y, prevR.Width, prevR.Height,
                hatRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            ui.HatPrevIcon = Box(ui.HatPrevFace.transform, "HatPrevIcon", (prevR.Width - chevSize) * 0.5f, (prevR.Height - chevSize) * 0.5f,
                chevSize, chevSize, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.ChevronLeft);

            ui.HatMidDepth = Box(frame, "HatMidDepth_" + id, midR.X, midR.Y + 4f, midR.Width, midR.Height,
                hatRadius, ChefGridTheme.IdlePillDepth);
            ui.HatMidFace = Box(frame, "HatMidFace_" + id, midR.X, midR.Y, midR.Width, midR.Height,
                hatRadius, ChefGridTheme.IdlePillTop, ChefGridTheme.IdlePillBottom);
            ui.Hat = Label(ui.HatMidFace.transform, "HatValue", "", 10f, 0f, midR.Width - 20f, midR.Height,
                l.SinglePlayer ? 22 : l.HatHeight >= 46f ? 20 : 18, Ink, false);
            ui.Hat.resizeTextForBestFit = true;
            ui.Hat.resizeTextMinSize = 11;
            ui.Hat.resizeTextMaxSize = l.SinglePlayer ? 22 : l.HatHeight >= 46f ? 20 : 18;

            ui.HatNextDepth = Box(frame, "HatNextDepth_" + id, nextR.X, nextR.Y + 4f, nextR.Width, nextR.Height,
                hatRadius, ChefGridTheme.ButtonDepth);
            ui.HatNextFace = Box(frame, "HatNextFace_" + id, nextR.X, nextR.Y, nextR.Width, nextR.Height,
                hatRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            ui.HatNextIcon = Box(ui.HatNextFace.transform, "HatNextIcon", (nextR.Width - chevSize) * 0.5f, (nextR.Height - chevSize) * 0.5f,
                chevSize, chevSize, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.ChevronRight);

            ChefGridActionRect pPrev, pMid, pNext, pLock;
            l.ComputeHatRects(true, out pPrev, out pMid, out pNext, out pLock);
            float lockIconSize = l.SinglePlayer ? 24f : l.HatHeight >= 46f ? 21f : 18f;
            ui.HatLockDepth = Box(frame, "HatLockDepth_" + id, pLock.X, pLock.Y + 4f, pLock.Width, pLock.Height,
                hatRadius, ChefGridTheme.ButtonDepth);
            ui.HatLockFace = Box(frame, "HatLockFace_" + id, pLock.X, pLock.Y, pLock.Width, pLock.Height,
                hatRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            ui.HatLockIcon = Box(ui.HatLockFace.transform, "HatLockIcon", (pLock.Width - lockIconSize) * 0.5f, (pLock.Height - lockIconSize) * 0.5f,
                lockIconSize, lockIconSize, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.Unlock);
            ui.HatLockDepth.gameObject.SetActive(false);
            ui.HatLockFace.gameObject.SetActive(false);
            ui.HatHasPrivacy = false;

            // Hat cycle hint.
            ui.Hint = Label(frame, "CustomizeHint_" + id, "", l.DetailTextLeft, l.HintTop, l.DetailTextWidth, l.HintHeight,
                l.SinglePlayer ? 17 : 14, ChefGridTheme.SubInk, false, l.SinglePlayer ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            ui.Hint.resizeTextForBestFit = true;
            ui.Hint.resizeTextMinSize = 10;
            ui.Hint.resizeTextMaxSize = l.SinglePlayer ? 17 : 14;
        }

        void BuildPlayerPanel(Transform frame, Cursor cursor, Sprite loadingArtwork)
        {
            var l = cursor.Layout;
            var ui = cursor.UI = new Panel();
            string id = cursor.Player.ToString();
            BuildCard(frame, ui, l, id);
            ui.Player = Label(ui.HeaderFill.transform, "PlayerLabel", "P" + (cursor.Player + 1),
                18f, 0f, l.CardWidth - 72f, l.HeaderHeight, l.SinglePlayer ? 26 : 24, Color.white, true, TextAnchor.MiddleLeft);
            ui.Player.resizeTextForBestFit = true;
            ui.Player.resizeTextMinSize = 14;
            ui.Player.resizeTextMaxSize = l.SinglePlayer ? 26 : 24;

            float badgeSize = 32f;
            ui.ReadyBadgeBg = Box(ui.HeaderFill.transform, "ReadyBadge", l.CardWidth - badgeSize - 14f, (l.HeaderHeight - badgeSize) * 0.5f,
                badgeSize, badgeSize, badgeSize * 0.5f, ChefGridTheme.ReadyTop, ChefGridTheme.ReadyBottom);
            ui.ReadyCheck = Box(ui.ReadyBadgeBg.transform, "ReadyCheck", 4f, 4f, badgeSize - 8f, badgeSize - 8f, 0f,
                Color.white, Color.white, ChefGridGraphic.ShapeKind.Check);

            BuildCells(frame, ui, l, id, loadingArtwork);
            BuildDetail(frame, ui, l, id, loadingArtwork);
            if (cursor.Preview == null)
            {
                try { cursor.Preview = new ChefGridLivePreview(cursor.View, cursor.Player); }
                catch (Exception ex) { DIYChefPlugin.Warn("Live preview unavailable: " + ex); }
            }

            // One-click random-roll dice button beside the elevated confirm button.
            float confirmRadius = l.SinglePlayer ? 18f : 15f;
            float diceSize = l.SinglePlayer ? 36f : l.RandomPick.Height >= 54f ? 28f : 24f;
            ui.RandomDepth = Box(frame, "RandomDepth_" + cursor.Player, l.RandomPick.X, l.RandomPick.Y + 5f, l.RandomPick.Width, l.RandomPick.Height,
                confirmRadius, ChefGridTheme.ButtonDepth);
            ui.RandomFace = Box(frame, "RandomFace_" + cursor.Player, l.RandomPick.X, l.RandomPick.Y, l.RandomPick.Width, l.RandomPick.Height,
                confirmRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            ui.RandomIcon = Box(ui.RandomFace.transform, "RandomIcon", (l.RandomPick.Width - diceSize) * 0.5f, (l.RandomPick.Height - diceSize) * 0.5f,
                diceSize, diceSize, 0f, Color.white, Color.white, ChefGridGraphic.ShapeKind.Dice);

            // Elevated confirm button.
            ui.ConfirmDepth = Box(frame, "ConfirmDepth_" + cursor.Player, l.Confirm.X, l.Confirm.Y + 5f, l.Confirm.Width, l.Confirm.Height,
                confirmRadius, ChefGridTheme.ButtonDepth);
            ui.ConfirmFace = Box(frame, "ConfirmFace_" + cursor.Player, l.Confirm.X, l.Confirm.Y, l.Confirm.Width, l.Confirm.Height,
                confirmRadius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            BuildActionLabel(ui.ConfirmFace.transform, l.Confirm.Width, l.Confirm.Height, l.SinglePlayer ? 30 : 23,
                out ui.Accept, out ui.Icon, out ui.ConfirmKeyCap, out ui.Key);
            AddShadow(ui.Accept);
        }

        void Refresh()
        {
            heading.text = I18n.Format(TextKey.GridTitle, entries.Count);
            if (backLabel != null) backLabel.text = I18n.Get(TextKey.GridBack);

            RandomChefMode randomMode = RandomChef.Mode;
            editButton.Paint(I18n.Get(TextKey.EditList), hoverEdit);
            randomButton.Paint(I18n.Get(
                randomMode == RandomChefMode.OnStartup ? TextKey.GridRandomStartup :
                randomMode == RandomChefMode.PerLevel ? TextKey.GridRandomPerLevel :
                TextKey.GridRandomOff), hoverRandomMode, true, randomMode != RandomChefMode.Off);

            if (shareInfoFace != null && shareInfoDepth != null)
            {
                shareInfoFace.Fill(hoverShareInfo ? ChefGridTheme.HoverTop : ChefGridTheme.ButtonTop,
                    hoverShareInfo ? ChefGridTheme.HoverBottom : ChefGridTheme.ButtonBottom);
                shareInfoDepth.Fill(hoverShareInfo ? ChefGridTheme.HoverDepth : ChefGridTheme.ButtonDepth);
            }

            // Top global appearance-sharing toggle pill
            bool sharingOn = SteamAppearance.ShareAppearances;
            if (shareFace != null && shareDepth != null && shareIcon != null && shareText != null)
            {
                shareIcon.SetShape(sharingOn ? ChefGridGraphic.ShapeKind.Unlock : ChefGridGraphic.ShapeKind.Lock);
                shareText.text = I18n.Get(sharingOn ? TextKey.GridShareOn : TextKey.GridShareOff);
                if (hoverShare)
                {
                    shareFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                    shareDepth.Fill(ChefGridTheme.HoverDepth);
                }
                else if (sharingOn)
                {
                    shareFace.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                    shareDepth.Fill(ChefGridTheme.ButtonDepth);
                }
                else
                {
                    shareFace.Fill(ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
                    shareDepth.Fill(ChefGridTheme.PrivateDepth);
                }
            }

            // Top-right team readiness pill (multiplayer only)
            if (statusPillFace != null && statusPillDepth != null && statusPillText != null)
            {
                int readyCount = 0;
                foreach (var c in cursors) if (ready.IsConfirmed(c.Key)) readyCount++;
                bool allReady = readyCount == cursors.Count && cursors.Count > 0;
                statusPillFace.Fill(allReady ? ChefGridTheme.ReadyTop : ChefGridTheme.ButtonTop,
                    allReady ? ChefGridTheme.ReadyBottom : ChefGridTheme.ButtonBottom);
                statusPillDepth.Fill(allReady ? ChefGridTheme.ReadyDepth : ChefGridTheme.ButtonDepth);
                statusPillText.color = Color.white;
                statusPillText.text = I18n.Format(TextKey.GridTeamReady, readyCount, cursors.Count);
            }

            foreach (var cursor in cursors)
            {
                var ui = cursor.UI;
                var l = cursor.Layout;
                var swatch = ChefGridTheme.DerivePlayerSwatch(PlayerColour(cursor));
                bool confirmed = ready.IsConfirmed(cursor.Key);

                ui.HeaderFill.Fill(swatch.Top, swatch.Bottom);
                ui.Player.color = swatch.Text;
                ui.Player.text = I18n.Format(confirmed ? TextKey.GridPlayerReady : TextKey.GridPlayerSelecting, cursor.Player + 1);
                ui.ReadyBadgeBg.gameObject.SetActive(confirmed);

                RefreshCells(ui, l, entries, cursor.FirstRow, cursor.Index, swatch, cursor.HoverScroll);
                var selected = IsSelectable(cursor.Index) ? entries[cursor.Index] : null;
                RefreshDetail(ui, selected, cursor.Preview);
                string selectedChefKey = CustomChefDirectoryKey(selected);
                bool isCustom = selectedChefKey != null;
                bool chefPrivate = isCustom && DIYChefCustomisation.IsChefPrivate(selectedChefKey);
                ui.KindDepth.gameObject.SetActive(isCustom);
                ui.KindIcon.gameObject.SetActive(isCustom);
                if (isCustom)
                {
                    ui.KindIcon.SetShape(chefPrivate ? ChefGridGraphic.ShapeKind.Lock : ChefGridGraphic.ShapeKind.Unlock);
                    float iconReserve = l.SinglePlayer ? 36f : 30f;
                    PlaceRect(ui.KindLabelRect, iconReserve, 0f, l.KindWidth - iconReserve - 10f, l.MetaHeight);
                    if (cursor.HoverChefPrivacy)
                    {
                        ui.KindDepth.Fill(ChefGridTheme.HoverDepth);
                        ui.KindPill.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                        ui.KindIcon.Fill(Color.white);
                        ui.Kind.color = Color.white;
                    }
                    else if (chefPrivate)
                    {
                        ui.KindDepth.Fill(ChefGridTheme.PrivateDepth);
                        ui.KindPill.Fill(ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
                        ui.KindIcon.Fill(Color.white);
                        ui.Kind.color = Color.white;
                    }
                    else
                    {
                        ui.KindDepth.Fill(ChefGridTheme.TagCustomDepth);
                        ui.KindPill.Fill(ChefGridTheme.TagCustomTop, ChefGridTheme.TagCustomBottom);
                        ui.KindIcon.Fill(ChefGridTheme.TagCustomInk);
                        ui.Kind.color = ChefGridTheme.TagCustomInk;
                    }
                    ui.Kind.text = I18n.Get(chefPrivate ? TextKey.GridChefPrivate : TextKey.GridChefPublic);
                }
                else
                {
                    PlaceRect(ui.KindLabelRect, 10f, 0f, l.KindWidth - 20f, l.MetaHeight);
                    ui.KindPill.Fill(ChefGridTheme.TagOfficialTop, ChefGridTheme.TagOfficialBottom);
                    ui.Kind.color = Ink;
                    ui.Kind.text = selected == null ? "" : I18n.Get(TextKey.GridKindOriginal);
                }
                ui.Position.text = (cursor.Index + 1) + " / " + entries.Count;

                // Hat stepper styling: 3 pills for native/none hats, 4 pills (with privacy lock) for DIY hats
                string hat = PlayerHats.Get(ClientUserSystem.m_Users._items[cursor.Player]);
                string customHat = EffectiveCustomHat(selected, hat);
                bool hasCustomHat = customHat != null;
                bool hatPrivate = hasCustomHat && DIYChefCustomisation.IsHatPrivate(customHat);
                if (ui.HatHasPrivacy != hasCustomHat)
                {
                    ui.HatHasPrivacy = hasCustomHat;
                    ChefGridActionRect prevR, midR, nextR, privR;
                    l.ComputeHatRects(hasCustomHat, out prevR, out midR, out nextR, out privR);
                    PlaceRect(ui.HatMidDepth.rectTransform, midR.X, midR.Y + 4f, midR.Width, midR.Height);
                    PlaceRect(ui.HatMidFace.rectTransform, midR.X, midR.Y, midR.Width, midR.Height);
                    PlaceRect(ui.Hat.rectTransform, 10f, 0f, midR.Width - 20f, midR.Height);
                    PlaceRect(ui.HatNextDepth.rectTransform, nextR.X, nextR.Y + 4f, nextR.Width, nextR.Height);
                    PlaceRect(ui.HatNextFace.rectTransform, nextR.X, nextR.Y, nextR.Width, nextR.Height);
                    ui.HatLockDepth.gameObject.SetActive(hasCustomHat);
                    ui.HatLockFace.gameObject.SetActive(hasCustomHat);
                }

                ui.Hat.text = selected == null ? "" : HatLabel(hat);
                bool hatInteractive = !confirmed && selected != null;
                bool hoverPrev = hatInteractive && cursor.HoverHatPart == 0;
                bool hoverMid = hatInteractive && cursor.HoverHatPart == 1;
                bool hoverNext = hatInteractive && cursor.HoverHatPart == 2;
                bool hoverLock = hasCustomHat && cursor.HoverHatPart == 3;

                PaintHatArrow(ui.HatPrevDepth, ui.HatPrevFace, ui.HatPrevIcon, hatInteractive, hoverPrev);
                PaintHatArrow(ui.HatNextDepth, ui.HatNextFace, ui.HatNextIcon, hatInteractive, hoverNext);

                if (hasCustomHat)
                {
                    ui.HatLockIcon.SetShape(hatPrivate ? ChefGridGraphic.ShapeKind.Lock : ChefGridGraphic.ShapeKind.Unlock);
                    if (hoverLock)
                    {
                        ui.HatLockDepth.Fill(ChefGridTheme.HoverDepth);
                        ui.HatLockFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                        ui.HatLockIcon.Fill(Color.white);
                    }
                    else if (hatPrivate)
                    {
                        ui.HatLockDepth.Fill(ChefGridTheme.PrivateDepth);
                        ui.HatLockFace.Fill(ChefGridTheme.PrivateTop, ChefGridTheme.PrivateBottom);
                        ui.HatLockIcon.Fill(Color.white);
                    }
                    else
                    {
                        ui.HatLockDepth.Fill(ChefGridTheme.ButtonDepth);
                        ui.HatLockFace.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                        ui.HatLockIcon.Fill(Color.white);
                    }
                }

                PaintHatLabel(ui, hatInteractive, hoverMid);

                string button = ChefGridButtonPrompts.Describe(cursor.Input, cursor.Customize);
                if (selected == null)
                    ui.Hint.text = "";
                else if (cursor.HoverChefPrivacy)
                    ui.Hint.text = I18n.Get(chefPrivate ? TextKey.GridHintChefPrivate : TextKey.GridHintChefPublic);
                else if (hoverLock)
                    ui.Hint.text = I18n.Get(hatPrivate ? TextKey.GridHintHatPrivate : TextKey.GridHintHatPublic);
                else if (cursor.HoverRandom)
                    ui.Hint.text = I18n.Get(TextKey.GridHintRandomRoll);
                else if (hoverRandomMode)
                    ui.Hint.text = I18n.Get(
                        randomMode == RandomChefMode.OnStartup ? TextKey.GridHintRandomStartup :
                        randomMode == RandomChefMode.PerLevel ? TextKey.GridHintRandomPerLevel :
                        TextKey.GridHintRandomOff);
                else if (hoverShareInfo)
                    ui.Hint.text = I18n.Get(TextKey.GridHintShareInfo);
                else if (hoverShare && !sharingOn)
                    ui.Hint.text = I18n.Get(TextKey.GridHintShareGlobalOff);
                else
                    ui.Hint.text = I18n.Format(TextKey.GridHintCycleHat, button);

                // One-click random dice button state
                bool randomInteractive = !confirmed && selected != null;
                if (!randomInteractive)
                {
                    ui.RandomFace.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                    ui.RandomDepth.Fill(ChefGridTheme.MutedDepth);
                    ui.RandomIcon.Fill(ChefGridTheme.SubInk);
                }
                else if (cursor.HoverRandom)
                {
                    ui.RandomFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                    ui.RandomDepth.Fill(ChefGridTheme.HoverDepth);
                    ui.RandomIcon.Fill(Color.white);
                }
                else
                {
                    ui.RandomFace.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                    ui.RandomDepth.Fill(ChefGridTheme.ButtonDepth);
                    ui.RandomIcon.Fill(Color.white);
                }

                // Confirm button state
                if (selected == null)
                {
                    ui.ConfirmFace.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                    ui.ConfirmDepth.Fill(ChefGridTheme.MutedDepth);
                }
                else if (cursor.HoverConfirm)
                {
                    ui.ConfirmFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                    ui.ConfirmDepth.Fill(ChefGridTheme.HoverDepth);
                }
                else if (confirmed)
                {
                    ui.ConfirmFace.Fill(ChefGridTheme.ReadyTop, ChefGridTheme.ReadyBottom);
                    ui.ConfirmDepth.Fill(ChefGridTheme.ReadyDepth);
                }
                else
                {
                    ui.ConfirmFace.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                    ui.ConfirmDepth.Fill(ChefGridTheme.ButtonDepth);
                }

                ui.Accept.text = I18n.Get(selected == null ? TextKey.GridAcceptUnavailable : confirmed ? TextKey.GridAcceptEdit : TextKey.GridAcceptReady);
                ui.Prompts.Refresh(cursor.Input, cursor.Buttons[4], cursor.Buttons[5]);
                ShowPrompt(ui.Icon, ui.ConfirmKeyCap, ui.Key, ui.Prompts.Accept);
            }

            RefreshBack();
        }

        void RefreshCells(Panel ui, ChefGridPanelLayout l, List<ChefGridEntry> entries, int firstRow,
            int selectedIndex, ChefGridPlayerSwatch swatch, bool hoverScroll, ChefGridEntry hovered = null)
        {
            for (int slot = 0; slot < ui.Cells.Length; slot++)
            {
                var cell = ui.Cells[slot];
                int index = firstRow * l.Columns + slot;
                cell.Root.SetActive(index < entries.Count);
                if (index >= entries.Count) continue;

                var entry = entries[index];
                var texture = entry.Locked || portraits == null ? null : portraits.Get(entry);
                cell.Portrait.SetTexture(texture);
                cell.Portrait.enabled = texture != null;
                bool unavailable = portraits == null || portraits.Failed(entry);
                cell.Loading.gameObject.SetActive(!entry.Locked && texture == null && !unavailable);
                cell.Failure.enabled = !entry.Locked && texture == null && unavailable;
                if (cell.Failure.enabled && editor != null) cell.Failure.text = entry.Label;

                cell.LockedShade.gameObject.SetActive(entry.Locked);
                if (entry.Locked) cell.Locked.text = I18n.Get(TextKey.GridLocked);

                string entryKey = entry.Locked ? null : CustomChefDirectoryKey(entry);
                bool entryPrivate = entryKey != null && DIYChefCustomisation.IsChefPrivate(entryKey);
                cell.PrivateBadgeBg.gameObject.SetActive(entryPrivate);

                cell.Selected = !entry.Locked && index == selectedIndex;
                if (cell.Selected)
                {
                    cell.Depth.Fill(swatch.Depth);
                    cell.Face.Fill(swatch.Top, swatch.Bottom);
                    cell.InnerFrame.Fill(ChefGridTheme.CellSelectedTop, ChefGridTheme.CellSelectedBottom);
                    cell.Root.transform.SetAsLastSibling();
                }
                else if (entry == hovered)
                {
                    cell.Depth.Fill(ChefGridTheme.HoverDepth);
                    cell.Face.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                    cell.InnerFrame.Fill(ChefGridTheme.CellSelectedTop, ChefGridTheme.CellSelectedBottom);
                }
                else if (entry.Locked)
                {
                    cell.Depth.Fill(ChefGridTheme.MutedDepth);
                    cell.Face.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                    cell.InnerFrame.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                }
                else
                {
                    cell.Depth.Fill(ChefGridTheme.CardDepth);
                    cell.Face.Fill(ChefGridTheme.CellTop, ChefGridTheme.CellBottom);
                    cell.InnerFrame.Fill(ChefGridTheme.CellTop, ChefGridTheme.CellBottom);
                }
            }

            // Scrollbar thumb
            float height = l.ThumbHeight(entries.Count);
            ui.ScrollThumbRect.sizeDelta = new Vector2(ChefGridPanelLayout.ScrollWidth, height);
            ui.ScrollThumbRect.anchoredPosition = new Vector2(l.ScrollLeft + ChefGridPanelLayout.ScrollWidth * 0.5f,
                -l.ThumbTop(firstRow, entries.Count) - height * 0.5f);
            ui.ScrollThumb.Fill(hoverScroll || l.Dragging ? ChefGridTheme.ScrollThumbHover : ChefGridTheme.ScrollThumb);
        }

        void RefreshDetail(Panel ui, ChefGridEntry selected, ChefGridLivePreview preview, Texture fallback = null,
            string displayName = null)
        {
            bool unavailable = selected == null || preview == null || preview.Failed;
            var detail = ui.Frames.Resolve(unavailable ? null : preview.Image, fallback, unavailable, Time.unscaledTime);
            ui.PreviewSpinner.gameObject.SetActive(ui.Frames.ShowSpinner);
            if (detail != ui.Detail.texture && ui.Detail.texture == null) ui.ReadyAt = Time.unscaledTime;
            ui.Detail.texture = detail;
            ui.Detail.enabled = detail != null;
            if (detail != null) ui.Detail.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Time.unscaledTime - ui.ReadyAt) / 0.15f));
            ui.Status.enabled = detail == null;
            ui.Status.text = I18n.Get(selected == null ? TextKey.GridNoAvailableChefs :
                preview == null || preview.Failed ? TextKey.GridPreviewFailed : TextKey.GridPreviewLoading);

            ui.Name.text = selected == null ? "" : displayName ?? selected.Label;
        }

        static void PaintHatLabel(Panel ui, bool hatInteractive, bool hoverMid)
        {
            if (!hatInteractive)
            {
                ui.HatMidDepth.Fill(ChefGridTheme.MutedDepth);
                ui.HatMidFace.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                ui.Hat.color = ChefGridTheme.SubInk;
            }
            else if (hoverMid)
            {
                ui.HatMidDepth.Fill(ChefGridTheme.HoverDepth);
                ui.HatMidFace.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                ui.Hat.color = Color.white;
            }
            else
            {
                ui.HatMidDepth.Fill(ChefGridTheme.IdlePillDepth);
                ui.HatMidFace.Fill(ChefGridTheme.IdlePillTop, ChefGridTheme.IdlePillBottom);
                ui.Hat.color = Ink;
            }
        }

        void RefreshBack()
        {
            // Top-left Back pill hover styling & device-adaptive return prompt
            if (backFace != null && backDepth != null)
            {
                backFace.Fill(hoverBack ? ChefGridTheme.HoverTop : ChefGridTheme.ButtonTop,
                    hoverBack ? ChefGridTheme.HoverBottom : ChefGridTheme.ButtonBottom);
                backDepth.Fill(hoverBack ? ChefGridTheme.HoverDepth : ChefGridTheme.ButtonDepth);
                backPrompts.Refresh(backInput, null, backButton);
                ShowPrompt(backIcon, backKeyCap, backKey, backPrompts.Back);
            }
        }

        static void PaintHatArrow(ChefGridGraphic depth, ChefGridGraphic face, ChefGridGraphic icon, bool interactive, bool hovered)
        {
            if (!interactive)
            {
                depth.Fill(ChefGridTheme.MutedDepth);
                face.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                icon.Fill(ChefGridTheme.SubInk);
            }
            else if (hovered)
            {
                depth.Fill(ChefGridTheme.HoverDepth);
                face.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                icon.Fill(Color.white);
            }
            else
            {
                depth.Fill(ChefGridTheme.ButtonDepth);
                face.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                icon.Fill(Color.white);
            }
        }

        static Color PlayerColour(Cursor cursor)
        {
            var data = ClientUserSystem.m_Users._items[cursor.Player].SelectedChefData;
            if (data == null || data.Colour == null) return ChefGridTheme.ButtonTop;
            // MaskColour is the actual neckerchief dye, whereas UIColour is a
            // separate muted palette (its red is brown). Lift the dye for an
            // unlit UI swatch; the model receives lighting in its preview scene.
            const float exposure = 4f;
            var dye = data.Colour.MaskColour;
            return new Color(Mathf.Clamp01(dye.r * exposure), Mathf.Clamp01(dye.g * exposure),
                Mathf.Clamp01(dye.b * exposure), 1f);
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

        void RollRandomChef(Cursor cursor)
        {
            if (cursor == null || ready.IsConfirmed(cursor.Key) || entries == null || entries.Count == 0) return;
            var selectable = new List<int>(entries.Count);
            int currentSelectable = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Locked) continue;
                if (i == cursor.Index) currentSelectable = selectable.Count;
                selectable.Add(i);
            }
            if (selectable.Count == 0) return;

            var taken = new HashSet<int>();
            foreach (var other in cursors)
            {
                if (other == cursor || !IsSelectable(other.Index)) continue;
                int mapped = selectable.IndexOf(other.Index);
                if (mapped >= 0) taken.Add(mapped);
            }

            int pick = RandomChefPicker.PickIndex(selectable.Count, currentSelectable, taken, RandomChef.NextInt);
            if (pick < 0) return;
            if (Select(cursor, selectable[pick]))
                GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
        }

        static string CustomChefDirectoryKey(ChefGridEntry entry)
        {
            if (entry == null || entry.CustomID == ChefIdentity.Official) return null;
            var diy = entry.Avatar as DIYChefAvatarData;
            return diy != null ? diy.DirectoryKey : null;
        }

        static string EffectiveCustomHat(ChefGridEntry entry, string slotHat)
        {
            string effective = slotHat == PlayerHats.Inherit ? (entry == null ? "" : entry.Hat) : slotHat;
            return DIYChefCustomisation.IsCustomHatName(effective) ? ChefPreferenceDocument.NormalizeHatKey(effective) : null;
        }

        static void PlaceRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
        }

        void DestroyUI()
        {
            CloseEditor();
            selectionRoot = null;
            if (canvasObject != null) { canvasObject.SetActive(false); Object.Destroy(canvasObject); canvasObject = null; }
            frame = null;
            heading = null;
            statusPillText = null;
            editButton = randomButton = null;
            shareText = null;
            shareInfoText = null;
            backLabel = null;
            backKey = null;
            backIcon = null;
            statusPillDepth = statusPillFace = null;
            shareDepth = shareFace = shareIcon = null;
            shareInfoDepth = shareInfoFace = null;
            backDepth = backFace = backKeyCap = null;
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

        static Shadow AddShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.04f, 0.18f, 0.27f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -2f);
            return shadow;
        }

        void BuildActionLabel(Transform buttonTransform, float width, float height, int fontSize,
            out Text label, out Image icon, out ChefGridGraphic keyCap, out Text key)
        {
            float badgeW = Mathf.Clamp(width * 0.34f, 62f, 96f);
            float badgeH = Mathf.Clamp(height - 16f, 28f, 38f);
            float badgeX = width - badgeW - 12f;
            float badgeY = (height - badgeH) * 0.5f;

            label = Label(buttonTransform, "Label", "", 12f, 0f, badgeX - 18f, height, fontSize, Color.white, true, TextAnchor.MiddleCenter);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 13;
            label.resizeTextMaxSize = fontSize;

            keyCap = Box(buttonTransform, "KeyCap", badgeX, badgeY, badgeW, badgeH, 10f, ChefGridTheme.KeyCapTop, ChefGridTheme.KeyCapBottom);
            key = Label(keyCap.transform, "Key", "", 6f, 0f, badgeW - 12f, badgeH, 16, Ink, false);
            key.resizeTextForBestFit = true;
            key.resizeTextMinSize = 10;
            key.resizeTextMaxSize = 16;

            float iconSize = Mathf.Clamp(height - 14f, 28f, 40f);
            icon = Rect(buttonTransform, "KeyIcon", width - iconSize - 14f, (height - iconSize) * 0.5f, iconSize, iconSize)
                .gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        static void ShowPrompt(Image icon, ChefGridGraphic keyCap, Text key, ChefGridButtonPrompt prompt)
        {
            bool hasIcon = prompt.Icon != null;
            icon.sprite = prompt.Icon;
            icon.enabled = hasIcon;
            bool hasKey = !hasIcon && !string.IsNullOrEmpty(prompt.Key);
            keyCap.gameObject.SetActive(hasKey);
            key.text = hasKey ? prompt.Key : "";
        }

        internal void CloseGrid()
        {
            if (owner is FrontendChefMenu) ChefGridFrontendGuard.End(Time.frameCount);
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
        static bool suppressCameraTransition;
        static bool suppressedPushForward;
        static FrontendChefMenu skippedCameraMenu;

        internal static void RestoreCameraAfterFallback(FrontendChefMenu menu)
        {
            if (menu == null || skippedCameraMenu != menu) return;
            skippedCameraMenu = null;
            var flow = T17FrontendFlow.Instance;
            if (flow != null) flow.PushForwardCamera();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendRootMenu), "Update")]
        static void BeforeFrontendRootUpdate(FrontendRootMenu __instance)
        {
            ChefGridFrontendGuard.BeforeRootUpdate(__instance);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendRootMenu), "DoNavigateOnUICancel")]
        static bool CancelFrontendGrid()
        {
            if (ChefGridMenu.Active != null && ChefGridMenu.Active.IsOpen)
            {
                ChefGridMenu.Active.RequestCancel();
                return false;
            }
            return !ChefGridFrontendGuard.Blocking;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrontendRootMenu), "OnDestroy")]
        static void DestroyFrontendRoot()
        {
            ChefGridFrontendGuard.Shutdown();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(InGameRootMenu), "DoNavigateOnUICancel")]
        static bool CancelInGameGrid()
        {
            if (ChefGridMenu.Active == null || !ChefGridMenu.Active.IsOpen) return true;
            ChefGridMenu.Active.RequestCancel();
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(GamepadEngagementManager), "Update")]
        static void GuardEngagement(GamepadEngagementManager __instance, ILogicalButton[] ___m_cancelButtons)
        {
            ChefGridEngagementGuard.BeforeUpdate(__instance, ___m_cancelButtons);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendChefMenu), "Show")]
        static void ShowPrefix()
        {
            suppressedPushForward = false;
            suppressCameraTransition = ChefGridMenu.Enabled;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(T17FrontendFlow), "PushForwardCamera")]
        static bool SkipPushForwardCamera()
        {
            if (!suppressCameraTransition) return true;
            suppressedPushForward = true;
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FrontendChefMenu), "Hide")]
        static void HidePrefix(FrontendChefMenu __instance)
        {
            suppressCameraTransition = skippedCameraMenu == __instance;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(T17FrontendFlow), "PullBackCamera")]
        static bool SkipPullBackCamera()
        {
            return !suppressCameraTransition;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrontendChefMenu), "Show")]
        static void Show(FrontendChefMenu __instance, bool __result)
        {
            bool skipped = suppressedPushForward;
            suppressCameraTransition = false;
            suppressedPushForward = false;
            if (__result)
            {
                ChefGridMenu.Show(__instance);
                var grid = __instance.GetComponent<ChefGridMenu>();
                if (grid != null && grid.IsOpen)
                {
                    if (skipped) skippedCameraMenu = __instance;
                    if (T17FrontendFlow.Instance != null)
                        ChefGridFrontendUpdate.Arm(T17FrontendFlow.Instance.m_Rootmenu);
                }
                else if (skipped && T17FrontendFlow.Instance != null)
                {
                    // Grid fell back to the native carousel; restore the native camera push-in.
                    T17FrontendFlow.Instance.PushForwardCamera();
                }
            }
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(FrontendChefMenu), "Show")]
        static void ShowFinalizer()
        {
            suppressCameraTransition = false;
            suppressedPushForward = false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrontendChefMenu), "Hide")]
        static void Hide(FrontendChefMenu __instance, bool __result)
        {
            suppressCameraTransition = false;
            if (__result)
            {
                if (skippedCameraMenu == __instance) skippedCameraMenu = null;
                var grid = __instance.GetComponent<ChefGridMenu>();
                if (grid != null) grid.CloseGrid();
            }
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(FrontendChefMenu), "Hide")]
        static void HideFinalizer()
        {
            suppressCameraTransition = false;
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
        static bool SuppressOriginalPlayerMenu(FrontendChefCustomisation __instance)
        {
            return ChefGridMenu.Active == null || !ChefGridMenu.Active.Owns(__instance);
        }
    }

    // Prevents FrontendRootMenu.Update from observing the JustReleased edge of the
    // Esc/B press that closed the instant-dismiss chef grid (which would otherwise
    // pop up the native main-menu Quit Game dialog).
    internal static class ChefGridFrontendGuard
    {
        static readonly FieldInfo cancelButtonField = AccessTools.Field(typeof(FrontendRootMenu), "m_uiCancelButton");
        static readonly List<Suppressor> suppressors = new List<Suppressor>();
        static readonly HashSet<T17EventSystem> suppressed = new HashSet<T17EventSystem>();
        static readonly List<ILogicalButton> watched = new List<ILogicalButton>();
        static bool open, blocking;
        static int closedFrame, releaseFrame = -1;

        internal static bool Blocking { get { return blocking; } }

        internal static void Begin(BaseMenuBehaviour owner)
        {
            open = true;
            blocking = true;
            releaseFrame = -1;
            if (owner != null) Suppress(owner.CachedEventSystem);
            var flow = T17FrontendFlow.Instance;
            var root = flow != null ? flow.m_Rootmenu : null;
            if (root != null) Suppress(root.CachedEventSystem);
            var manager = T17EventSystemsManager.Instance;
            var playerManager = GameUtils.RequestManager<PlayerManager>();
            watched.Clear();
            var users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
            {
                var user = users._items[i];
                if (!user.IsLocal) continue;
                if (manager != null && user.GamepadUser != null)
                    Suppress(manager.GetEventSystemForGamepadUser(user.GamepadUser));
                if (playerManager != null)
                {
                    var mapping = user.PadSide == PadSide.Both ? playerManager.UnsidedAmbiMapping : playerManager.SidedAmbiMapping;
                    var input = new PlayerGameInput((ControlPadInput.PadNum)user.Engagement, user.PadSide, mapping);
                    watched.Add(PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UICancel, input));
                    watched.Add(PlayerInputLookup.GetFixedButton(PlayerInputLookup.LogicalButtonID.UISelect, input));
                }
            }
            DrainCancel(root);
        }

        internal static void End(int frame)
        {
            if (!open) return;
            open = false;
            closedFrame = frame;
            releaseFrame = -1;
            var flow = T17FrontendFlow.Instance;
            DrainCancel(flow != null ? flow.m_Rootmenu : null);
        }

        internal static void BeforeRootUpdate(FrontendRootMenu root)
        {
            if (!blocking) return;
            DrainCancel(root);
        }

        internal static void UpdateFrame()
        {
            if (!blocking || open) return;
            var flow = T17FrontendFlow.Instance;
            var root = flow != null ? flow.m_Rootmenu : null;
            DrainCancel(root);
            if (IsClosingInputHeld(root))
            {
                releaseFrame = -1;
                return;
            }
            if (Time.frameCount <= closedFrame) return;
            if (releaseFrame < 0)
            {
                releaseFrame = Time.frameCount;
                return;
            }
            if (Time.frameCount > releaseFrame) Release();
        }

        internal static void Shutdown()
        {
            open = false;
            Release();
        }

        static bool IsClosingInputHeld(FrontendRootMenu root)
        {
            if (Input.GetMouseButton(0) || Input.GetKey(KeyCode.Escape) ||
                Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space))
                return true;
            var rootCancel = root == null || cancelButtonField == null ? null : cancelButtonField.GetValue(root) as ILogicalButton;
            if (rootCancel != null && rootCancel.IsDown()) return true;
            for (int i = 0; i < watched.Count; i++)
                if (watched[i] != null && watched[i].IsDown()) return true;
            return false;
        }

        static void DrainCancel(FrontendRootMenu root)
        {
            var button = root == null || cancelButtonField == null ? null : cancelButtonField.GetValue(root) as ILogicalButton;
            Claim(button);
            for (int i = 0; i < watched.Count; i++) Claim(watched[i]);
        }

        static void Claim(ILogicalButton button)
        {
            if (button == null) return;
            button.HasUnclaimedPressEvent();
            button.ClaimPressEvent();
            button.HasUnclaimedReleaseEvent();
            button.ClaimReleaseEvent();
        }

        static void Suppress(T17EventSystem events)
        {
            var token = DIYChefPlugin.Instance;
            if (events == null || token == null || !suppressed.Add(events)) return;
            suppressors.Add(events.Disable(token));
        }

        static void Release()
        {
            blocking = false;
            releaseFrame = -1;
            for (int i = 0; i < suppressors.Count; i++)
                if (suppressors[i] != null) suppressors[i].Release();
            suppressors.Clear();
            suppressed.Clear();
            watched.Clear();
        }
    }
}
