using System;
using System.Collections.Generic;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    public sealed partial class ChefGridMenu
    {
        sealed class EditColumn
        {
            internal readonly Panel UI = new Panel();
            internal ChefGridPanelLayout Layout;
            internal List<ChefGridEntry> Items = new List<ChefGridEntry>();
            internal int FirstRow;
            internal GridButton Previous, Next;
            internal Text Count, Range, Empty;
            internal bool Scrollable = true;
        }

        sealed class Editor
        {
            internal RectTransform Root;
            internal readonly EditColumn Active = new EditColumn(), Inactive = new EditColumn();
            internal readonly Panel Detail = new Panel();
            internal readonly ChefGridPanelLayout Layout = new ChefGridPanelLayout(0, 1);
            internal GridButton Reload, Lobby, Earlier, Later, First, Toggle;
            internal RectTransform SwitchKnob;
            internal ChefGridGraphic Star;
            internal ChefGridGraphic Ghost, GhostPortrait, DropSlot;
            internal Text GhostName, DragHint, DropNumber;
            internal readonly ChefGridReorder Reorder = new ChefGridReorder();
            internal Text Message;
            internal ChefGridEditRoster Roster;
            internal readonly ChefGridEditPreview Preview = new ChefGridEditPreview();
            internal ChefGridEntry Selected, Hovered;
            internal int Revision, RowBeforeDrag;
            internal TextKey Status;
            internal float StatusUntil;
        }

        Editor editor;
        bool editorCancel;
        int editorClosedFrame = -1;

        void OpenEditor()
        {
            hoverBack = hoverEdit = false;
            selectionRoot.gameObject.SetActive(false);
            editor = new Editor();
            var e = editor;
            var root = e.Root = Rect(frame, "Preferences", 0, 0, ChefGridPanelLayout.CanvasWidth, ChefGridPanelLayout.CanvasHeight);
            e.Message = FittedLabel(root, "Status", 868, 66, 296, 54, 21, Ink);
            e.Reload = BuildButton(root, "Reload", new ChefGridActionRect(1178, 66, 204, 54));
            e.Lobby = BuildButton(root, "Lobby", new ChefGridActionRect(1402, 66, 434, 54));
            PlaceRect(e.Lobby.Label.rectTransform, 14, 0, 330, 54);
            var track = Box(e.Lobby.Face.transform, "Switch", 354, 11, 62, 32, 16, ChefGridTheme.ButtonDepth);
            e.SwitchKnob = Box(track.transform, "Knob", 4, 4, 24, 24, 12, Color.white).rectTransform;

            var artwork = ChefGridLoadingIndicator.FindArtwork();
            BuildColumn(e.Active, 0, artwork);
            BuildColumn(e.Inactive, 1, artwork);
            var badge = Box(e.Active.UI.Cells[0].Root.transform, "Default", 4, 4, 30, 30, 15,
                ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
            Box(badge.transform, "Star", 3, 3, 24, 24, 0, Color.white, Color.white, ChefGridGraphic.ShapeKind.Star);
            e.Star = badge;

            var l = e.Layout;
            var ui = e.Detail;
            BuildCard(root, ui, l, "Preview");
            ui.Player = FittedLabel(ui.HeaderFill.transform, "PreviewTitle", 18, 0, l.CardWidth - 36, l.HeaderHeight, 26, Color.white);
            BuildDetail(root, ui, l, "Preview", artwork);
            ui.Frames = focused.UI.Frames;
            ui.KindIcon.gameObject.SetActive(false);
            ui.KindDepth.gameObject.SetActive(false);
            ui.Name.supportRichText = ui.Hat.supportRichText = false;
            float y = l.HintTop + 10;
            float x = l.DetailTextLeft;
            e.Earlier = BuildButton(root, "Earlier", new ChefGridActionRect(x, y, 98, 54), size: 20, radius: 15);
            e.First = BuildButton(root, "First", new ChefGridActionRect(x + 106, y, l.DetailTextWidth - 212, 54),
                ChefGridGraphic.ShapeKind.Star, 20, 15);
            e.Later = BuildButton(root, "Later", new ChefGridActionRect(x + l.DetailTextWidth - 98, y, 98, 54), size: 20, radius: 15);
            e.Toggle = BuildButton(root, "Toggle", new ChefGridActionRect(x, l.Confirm.Y, l.DetailTextWidth, l.Confirm.Height),
                size: 30, radius: 18);
            PlaceRect(ui.Hint.rectTransform, x, y, l.DetailTextWidth, 54);
            BuildDragFeedback();
            ReloadEditor(TextKey.Count);
            TickEditor(false, false);
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
        }

        void BuildColumn(EditColumn column, int index, Sprite artwork)
        {
            var l = column.Layout = ChefGridPanelLayout.EditorColumn(index, Density);
            var ui = column.UI;
            string id = index == 0 ? "Active" : "Inactive";
            BuildCard(editor.Root, ui, l, id);
            if (index == 0) ui.HeaderFill.Fill(ChefGridTheme.ReadyTop, ChefGridTheme.ReadyBottom);
            var header = ui.HeaderFill.transform;
            ui.Player = FittedLabel(header, "Title", 22, 0, l.CardWidth - 150, l.HeaderHeight, 26, Color.white, TextAnchor.MiddleLeft);
            AddShadow(ui.Player);
            var count = Box(header, "Count", l.CardWidth - 102, 9, 84, 34, 17, new Color(0, 0, 0, 0.18f));
            column.Count = FittedLabel(count.transform, "Number", 6, 0, 72, 34, 21, Color.white);
            BuildCells(editor.Root, ui, l, id, artwork);
            foreach (var cell in ui.Cells)
            {
                cell.Failure.supportRichText = false;
                cell.Failure.resizeTextForBestFit = true;
                cell.Failure.resizeTextMinSize = 10;
                cell.Failure.resizeTextMaxSize = 17;
                PlaceRect(cell.Failure.rectTransform, 6, 6, l.Side - 12, l.Side - 12);
            }
            column.Empty = FittedLabel(editor.Root, "Empty", l.GridLeft, l.GridTop, l.GridWidth, l.GridHeight, 23, ChefGridTheme.SubInk);

            float y = l.CardTop + l.CardHeight - 68;
            float center = l.CardLeft + l.CardWidth * 0.5f;
            column.Previous = BuildButton(editor.Root, id + "Previous", new ChefGridActionRect(center - 166, y, 58, 46),
                ChefGridGraphic.ShapeKind.ChevronLeft, radius: 15, iconOnly: true);
            column.Next = BuildButton(editor.Root, id + "Next", new ChefGridActionRect(center + 108, y, 58, 46),
                ChefGridGraphic.ShapeKind.ChevronRight, radius: 15, iconOnly: true);
            column.Range = FittedLabel(editor.Root, "Range", center - 104, y, 208, 46, 20, Ink);
        }

        void BuildDragFeedback()
        {
            var e = editor;
            var l = e.Active.Layout;
            e.DragHint = FittedLabel(e.Active.UI.HeaderFill.transform, "DragHint", l.CardWidth - 354, 0, 232,
                l.HeaderHeight, 18, Color.white, TextAnchor.MiddleRight);
            float size = l.Side - 12;
            e.DropSlot = Box(e.Root, "DropSlot", 0, 0, size, size, 11, ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
            e.DropNumber = FittedLabel(e.DropSlot.transform, "Position", 4, 0, size - 8, size, 30, Color.white);
            AddShadow(e.DropNumber);
            e.Ghost = Box(e.Root, "DraggedChef", 0, 0, l.Side, l.Side, 15, ChefGridTheme.BoardDepth);
            var rim = Box(e.Ghost.transform, "Rim", 0, -5, l.Side, l.Side, 15, ChefGridTheme.BoardRim);
            Box(rim.transform, "Fill", 6, 6, size, size, 11, ChefGridTheme.CellSelectedTop, ChefGridTheme.CellSelectedBottom);
            e.GhostPortrait = Box(rim.transform, "Portrait", 6, 6, size, size, 11, Color.white);
            e.GhostName = Label(rim.transform, "Name", "", 6, 6, size, size, 16, Ink, false);
            e.GhostName.supportRichText = false;
            e.GhostName.resizeTextForBestFit = true;
            e.GhostName.resizeTextMinSize = 10;
            e.GhostName.resizeTextMaxSize = 16;
            e.Ghost.gameObject.SetActive(false);
            e.DropSlot.gameObject.SetActive(false);
        }

        void EndReorder(bool dropped = false)
        {
            var e = editor;
            if (!e.Reorder.Pressed) return;
            if (!dropped) e.Active.FirstRow = e.RowBeforeDrag;
            e.Active.Items = e.Roster.Enabled;
            e.Reorder.Cancel();
            e.Ghost.gameObject.SetActive(false);
            e.GhostPortrait.SetTexture(null);
            e.DropSlot.gameObject.SetActive(false);
        }

        void DragChef(float x, float y)
        {
            var e = editor;
            var drag = e.Reorder;
            bool held = Input.GetMouseButton(0);
            bool released = Input.GetMouseButtonUp(0);
            if ((!held && !released) || Input.GetMouseButtonDown(1)) { EndReorder(); return; }
            var column = e.Active;
            var l = column.Layout;
            drag.Move(l, e.Roster.Enabled, ref column.FirstRow, x, y, Time.unscaledTime,
                -Math.Sign(Input.mouseScrollDelta.y), held);
            if (released)
            {
                int target = drag.Target;
                bool moved = target >= 0 && target != drag.Source;
                EndReorder(moved);
                if (moved) SavePreference(e.Roster.Move(e.Selected, target));
                return;
            }
            if (!drag.Dragging) return;
            column.Items = drag.Draft;
            e.Ghost.gameObject.SetActive(true);
            PlaceRect(e.Ghost.rectTransform, x + 12, y + 12, l.Side, l.Side);
            var texture = portraits == null ? null : portraits.Get(e.Selected);
            e.GhostPortrait.SetTexture(texture);
            e.GhostPortrait.enabled = texture != null;
            e.GhostName.text = texture == null ? e.Selected.Label : "";
            e.DropSlot.gameObject.SetActive(drag.Target >= 0);
            if (drag.Target >= 0)
            {
                var cell = l.Cell(drag.Target - column.FirstRow * l.Columns);
                PlaceRect(e.DropSlot.rectTransform, cell.X + 6, cell.Y + 6, cell.Size - 12, cell.Size - 12);
                e.DropNumber.text = (drag.Target + 1).ToString();
            }
        }

        void CloseEditor()
        {
            if (editor == null) return;
            editorClosedFrame = Time.frameCount;
            editorCancel = hoverBack = false;
            lastMouse = Input.mousePosition;
            editor.Root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(editor.Root.gameObject);
            editor = null;
            if (portraits != null) portraits.Refresh(entries);
            selectionRoot.gameObject.SetActive(true);
        }

        void ReportEdit(TextKey status)
        {
            editor.Status = status;
            editor.StatusUntil = Time.unscaledTime + 3f;
        }

        void ReloadEditor(TextKey status)
        {
            EndReorder();
            var e = editor;
            e.Revision = DIYChefCustomisation.PreferenceRevision;
            var selected = e.Selected != null ? e.Selected.Avatar :
                IsSelectable(focused.Index) ? entries[focused.Index].Avatar : null;
            e.Hovered = null;
            try
            {
                var existing = new List<ChefGridEntry>(e.Active.Items);
                existing.AddRange(e.Inactive.Items);
                existing.AddRange(entries);
                var hats = PlayerHats.Choices();
                hats[0] = "";
                hats.RemoveAll(h => h.IndexOfAny(new[] { ' ', '\t' }) >= 0);
                e.Roster = new ChefGridEditRoster(DIYChefCustomisation.Preferences.ReadForEdit(),
                    GameUtils.GetAvatarDirectoryData().Avatars, GameUtils.GetMetaGameProgress().GetUnlockedAvatars(),
                    DIYChefCustomisation.Catalog.Installed, hats, existing);
                e.Active.Items = e.Roster.Enabled;
                e.Inactive.Items = e.Roster.Disabled;
                e.Selected = e.Roster.Find(selected);
                e.Preview.Target(e.Selected, null, true, Time.unscaledTime);
                FollowSelection(e.Active);
                FollowSelection(e.Inactive);
                if (portraits != null)
                {
                    var keep = new List<ChefGridEntry>(entries);
                    keep.AddRange(e.Active.Items);
                    keep.AddRange(e.Inactive.Items);
                    portraits.Refresh(keep);
                }
                ReportEdit(status);
            }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("Cannot read preferences: " + ex);
                ReportEdit(TextKey.EditReadError);
            }
        }

        void FollowSelection(EditColumn column)
        {
            var layout = column.Layout;
            layout.EndScroll();
            int i = column.Items.IndexOf(editor.Selected);
            column.FirstRow = Math.Min(column.FirstRow, layout.LastFirstRow(column.Items.Count));
            int start = column.FirstRow * layout.Columns;
            if (i >= 0 && (i < start || i >= start + layout.VisibleCount))
                column.FirstRow = layout.Follow(column.FirstRow, i, column.Items.Count);
        }

        void SavePreference(string updated)
        {
            var roster = editor.Roster;
            if (updated == roster.Source) return;
            try
            {
                if (!DIYChefCustomisation.Preferences.SaveEdit(roster.Source, updated))
                {
                    ReloadEditor(TextKey.EditChanged);
                    return;
                }
                int revision = DIYChefCustomisation.PreferenceRevision;
                DIYChefCustomisation.UpdatePreferences();
                RefreshPreferences();
                if (editor != null)
                    ReloadEditor(revision == DIYChefCustomisation.PreferenceRevision ? TextKey.EditApplyError : TextKey.EditSaved);
            }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("prefer.txt edit failed: " + ex);
                if (editor != null) ReloadEditor(TextKey.EditError);
                return;
            }
            GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
        }

        void TickEditor(bool enabled, bool back)
        {
            var e = editor;
            if (enabled && (editorCancel || back || Input.GetKeyDown(KeyCode.Escape)))
            {
                if (!e.Reorder.Pressed) { CloseEditor(); return; }
                editorCancel = false;
                editorClosedFrame = Time.frameCount;
                enabled = false;
            }
            if (e.Revision != DIYChefCustomisation.PreferenceRevision)
            {
                ReloadEditor(TextKey.EditChanged);
                enabled = false;
            }

            float x = -1, y = -1;
            Vector2 p;
            if (enabled && RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, Input.mousePosition, null, out p))
            {
                x = p.x + ChefGridPanelLayout.CanvasWidth * 0.5f;
                y = ChefGridPanelLayout.CanvasHeight * 0.5f - p.y;
            }
            else EndReorder();
            hoverBack = ChefGridPanelLayout.Back.Contains(x, y);
            e.Hovered = null;
            if (enabled)
            {
                bool click = Input.GetMouseButtonDown(0);
                if (click && hoverBack) { CloseEditor(); return; }
                if (e.Reorder.Pressed) DragChef(x, y);
                else if (e.Inactive.Layout.Dragging) HandleColumn(e.Inactive, x, y, click);
                else if (!HandleColumn(e.Active, x, y, click) && !HandleColumn(e.Inactive, x, y, click) && click)
                    EditAction(x, y);
                if (editor == null) return;
            }

            bool pin = !enabled || e.Reorder.Pressed || Input.GetMouseButtonDown(0) || x >= e.Layout.CardLeft;
            var shown = e.Preview.Target(e.Selected, e.Hovered, pin, Time.unscaledTime);
            if (shown != null && focused.Preview != null)
                focused.Preview.Select(shown.Avatar, ClientUserSystem.m_Users._items[focused.Player], shown.Hat);
            if (portraits != null)
            {
                wanted.Clear();
                if (shown != null) wanted.Add(shown);
                WantColumn(e.Active, shown);
                WantColumn(e.Inactive, shown);
                portraits.Tick(wanted);
            }
            heading.text = I18n.Get(TextKey.EditList);
            RefreshBack();
            bool transient = e.Status == TextKey.EditSaved || e.Status == TextKey.EditKeep;
            e.Message.text = e.Status == TextKey.Count || (transient && Time.unscaledTime > e.StatusUntil) ? "" : I18n.Get(e.Status);
            e.Reload.Paint(I18n.Get(TextKey.EditReload), e.Reload.Bounds.Contains(x, y));
            bool lobby = e.Roster != null && e.Roster.Lobby;
            e.Lobby.Paint(I18n.Get(TextKey.EditLobby), e.Lobby.Bounds.Contains(x, y), e.Roster != null, lobby);
            PlaceRect(e.SwitchKnob, lobby ? 34 : 4, 4, 24, 24);
            var swatch = ChefGridTheme.DerivePlayerSwatch(PlayerColour(focused));
            e.DragHint.text = e.Active.Items.Count > 1 ? I18n.Get(TextKey.EditDrag) : "";
            PaintColumn(e.Active, swatch, x, y);
            PaintColumn(e.Inactive, swatch, x, y);
            e.Star.gameObject.SetActive(e.Active.FirstRow == 0 && e.Active.Items.Count > 0);
            PaintEditorDetail(shown, swatch, x, y);
        }

        void WantColumn(EditColumn column, ChefGridEntry shown)
        {
            int start = column.FirstRow * column.Layout.Columns;
            int end = Math.Min(start + column.Layout.VisibleCount, column.Items.Count);
            for (int i = start; i < end; i++)
                if (column.Items[i] != shown) wanted.Add(column.Items[i]);
        }

        bool HandleColumn(EditColumn column, float x, float y, bool click)
        {
            var l = column.Layout;
            int count = column.Items.Count;
            if (l.Dragging)
            {
                if (Input.GetMouseButton(0)) column.FirstRow = l.DragScroll(y, count);
                else l.EndScroll();
                return true;
            }
            if (x < l.Left || x >= l.Left + l.Width || y < l.Top || y >= l.Top + l.Height) return false;
            if (click && l.BeginScroll(x, y, column.FirstRow, count))
            {
                column.FirstRow = l.DragScroll(y, count);
                return true;
            }
            int rows = -Math.Sign(Input.mouseScrollDelta.y);
            if (click && column.Previous.Bounds.Contains(x, y)) rows = -l.Rows;
            if (click && column.Next.Bounds.Contains(x, y)) rows = l.Rows;
            column.FirstRow = Math.Max(0, Math.Min(l.LastFirstRow(count), column.FirstRow + rows));
            int hit = l.HitTest(x, y, column.FirstRow, count);
            if (hit >= 0)
            {
                editor.Hovered = column.Items[hit];
                if (click)
                {
                    editor.Selected = editor.Hovered;
                    if (column == editor.Active && count > 1)
                    {
                        editor.RowBeforeDrag = column.FirstRow;
                        editor.Reorder.Press(hit, x, y);
                    }
                    GameUtils.TriggerAudio(GameOneShotAudioTag.UIButtonDown, LayerMask.NameToLayer("Administration"));
                }
            }
            return true;
        }

        void EditAction(float x, float y)
        {
            var e = editor;
            var roster = e.Roster;
            if (e.Reload.Bounds.Contains(x, y)) { ReloadEditor(TextKey.Count); return; }
            if (roster == null) return;
            if (e.Lobby.Bounds.Contains(x, y))
            {
                SavePreference(ChefPreferenceDocument.Edit(roster.Source, lobby: !roster.Lobby));
                return;
            }
            var selected = e.Selected;
            if (selected == null) return;
            int i = e.Active.Items.IndexOf(selected);
            if (e.Toggle.Bounds.Contains(x, y))
            {
                if (i >= 0 && !roster.CanDisable(selected)) ReportEdit(TextKey.EditKeep);
                else SavePreference(roster.Toggle(selected));
                return;
            }
            if (i < 0) return;
            int hat = e.Layout.HatAction(x, y);
            if (hat >= 0) SavePreference(roster.ChangeHat(selected, hat - 1));
            else if (e.First.Bounds.Contains(x, y)) SavePreference(roster.Move(selected, 0));
            else if (e.Earlier.Bounds.Contains(x, y)) SavePreference(roster.Move(selected, i - 1));
            else if (e.Later.Bounds.Contains(x, y)) SavePreference(roster.Move(selected, i + 1));
        }

        void PaintColumn(EditColumn column, ChefGridPlayerSwatch swatch, float x, float y)
        {
            var l = column.Layout;
            int count = column.Items.Count;
            column.UI.Player.text = I18n.Get(column == editor.Active ? TextKey.EditActive : TextKey.EditInactive);
            column.Count.text = count.ToString();
            column.Empty.text = count == 0 ? I18n.Get(TextKey.GridNoAvailableChefs) : "";
            RefreshCells(column.UI, l, column.Items, column.FirstRow, column.Items.IndexOf(editor.Selected),
                swatch, l.ContainsScrollTrack(x, y), editor.Hovered);
            int start = column.FirstRow * l.Columns;
            bool scrollable = l.LastFirstRow(count) > 0;
            if (column.Scrollable != scrollable)
            {
                column.Scrollable = scrollable;
                column.UI.ScrollTrack.gameObject.SetActive(scrollable);
                column.UI.ScrollThumb.gameObject.SetActive(scrollable);
                column.Previous.Show(scrollable);
                column.Next.Show(scrollable);
                float width = scrollable ? 208 : l.CardWidth - 40;
                PlaceRect(column.Range.rectTransform, l.CardLeft + (l.CardWidth - width) * 0.5f, l.CardTop + l.CardHeight - 68, width, 46);
            }
            if (!scrollable)
            {
                column.Range.text = count == 0 ? "" : I18n.Get(TextKey.EditHover);
                return;
            }
            column.Previous.Paint(null, column.Previous.Bounds.Contains(x, y), column.FirstRow > 0);
            column.Next.Paint(null, column.Next.Bounds.Contains(x, y), column.FirstRow < l.LastFirstRow(count));
            column.Range.text = (start + 1) + " - " + Math.Min(count, start + l.VisibleCount) + " / " + count;
        }

        void PaintEditorDetail(ChefGridEntry shown, ChefGridPlayerSwatch swatch, float x, float y)
        {
            var e = editor;
            var ui = e.Detail;
            ui.HeaderFill.Fill(swatch.Top, swatch.Bottom);
            ui.Player.color = swatch.Text;
            ui.Player.text = I18n.Get(shown == e.Selected ? TextKey.EditPreview : TextKey.EditHover);
            bool custom = shown != null && shown.CustomID != ChefIdentity.Official;
            var preview = focused.Preview;
            bool failed = preview == null || preview.Failed;
            var portrait = failed && portraits != null && shown != null ? portraits.Get(shown) : null;
            RefreshDetail(ui, shown, preview, portrait, CustomChefDirectoryKey(shown));
            ui.KindPill.Fill(custom ? ChefGridTheme.TagCustomTop : ChefGridTheme.TagOfficialTop,
                custom ? ChefGridTheme.TagCustomBottom : ChefGridTheme.TagOfficialBottom);
            ui.Kind.color = custom ? ChefGridTheme.TagCustomInk : Ink;
            ui.Kind.text = shown == null ? "" : I18n.Get(custom ? TextKey.GridKindCustom : TextKey.GridKindOriginal);
            int index = e.Active.Items.IndexOf(shown);
            bool active = index >= 0;
            ui.Position.text = shown == null ? "" : active ? (index + 1) + " / " + e.Active.Items.Count : I18n.Get(TextKey.EditInactive);
            int hat = e.Layout.HatAction(x, y);
            ui.Hat.text = shown == null ? "" : HatLabel(shown.Hat.Length == 0 ? PlayerHats.Inherit : shown.Hat);
            PaintHatArrow(ui.HatPrevDepth, ui.HatPrevFace, ui.HatPrevIcon, active, hat == 0);
            PaintHatArrow(ui.HatNextDepth, ui.HatNextFace, ui.HatNextIcon, active, hat == 2);
            PaintHatLabel(ui, active, hat == 1);
            ui.Hint.text = shown != null && !active ? I18n.Get(TextKey.EditInactiveHint) : "";
            e.Earlier.Show(active);
            e.First.Show(active);
            e.Later.Show(active);
            if (active)
            {
                e.Earlier.Paint(I18n.Get(TextKey.EditEarlier), e.Earlier.Bounds.Contains(x, y), index > 0);
                e.First.Paint(I18n.Get(index == 0 ? TextKey.EditDefault : TextKey.EditFirst), e.First.Bounds.Contains(x, y), index > 0);
                e.Later.Paint(I18n.Get(TextKey.EditLater), e.Later.Bounds.Contains(x, y), index + 1 < e.Active.Items.Count);
            }
            e.Toggle.Paint(I18n.Get(active ? TextKey.EditDisable : TextKey.EditEnable), e.Toggle.Bounds.Contains(x, y),
                shown != null && (!active || e.Roster.CanDisable(shown)), !active);
        }
    }
}
