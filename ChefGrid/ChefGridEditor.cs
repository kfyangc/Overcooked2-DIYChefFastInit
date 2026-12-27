using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    public sealed partial class ChefGridMenu
    {
        ChefGridActionRect EditButton
        {
            get { return new ChefGridActionRect(864, 66, ChefGridPanelLayout.RandomMode(cursors.Count).X - 876, 54); }
        }
        const int PageSize = 10;
        RectTransform editor;
        bool editorCancel;
        int editorClosedFrame = -1;
        string source;
        int activePage, inactivePage, editorRevision;
        readonly List<EditAction> actions = new List<EditAction>();

        sealed class EditAction
        {
            internal ChefGridActionRect Bounds;
            internal Action Run;
            internal ChefGridGraphic Face;
            internal bool Hover;
        }

        ChefGridGraphic EditorLabel(Transform parent, string value, float x, float y, float w, float h, bool button)
        {
            var box = Box(parent, "Preference", x, y, w, h, 14,
                button ? ChefGridTheme.ButtonTop : ChefGridTheme.BoardRim,
                button ? ChefGridTheme.ButtonBottom : ChefGridTheme.BoardRim);
            var label = Label(box.transform, "Label", value, 8, 0, w - 16, h, 24,
                button ? Color.white : Ink, false);
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = 24;
            return box;
        }

        void Control(string value, float x, float y, float width, Action run = null, int arrow = 0)
        {
            var face = EditorLabel(editor, value, x, y, width, 56, run != null);
            if (arrow != 0)
                Box(face.transform, "Arrow", (width - 30) / 2, 15, 30, 26, 0, Color.white, Color.white,
                    ChefGridGraphic.ShapeKind.BackArrow).transform.localRotation = Quaternion.Euler(0, 0, arrow);
            if (run != null) actions.Add(new EditAction {
                Bounds = new ChefGridActionRect(x, y, width, 56), Run = run, Face = face });
        }

        void CloseEditor()
        {
            actions.Clear();
            if (editor != null)
            {
                editorClosedFrame = Time.frameCount;
                editorCancel = false;
                editor.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(editor.gameObject);
                editor = null;
            }
        }

        void TickEditor(bool back)
        {
            if (editorCancel || back || Input.GetKeyDown(KeyCode.Escape)) { CloseEditor(); return; }
            if (editorRevision != DIYChefCustomisation.PreferenceRevision) { OpenEditor(TextKey.EditChanged); return; }
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, Input.mousePosition, null, out p)) return;
            float x = p.x + 960, y = 540 - p.y;
            foreach (var a in actions)
            {
                bool hit = a.Bounds.Contains(x, y);
                if (hit && Input.GetMouseButtonDown(0)) { a.Run(); return; }
                if (hit == a.Hover) continue;
                a.Hover = hit;
                a.Face.Fill(hit ? ChefGridTheme.HoverTop : ChefGridTheme.ButtonTop,
                    hit ? ChefGridTheme.HoverBottom : ChefGridTheme.ButtonBottom);
            }
        }

        void SavePreference(string updated)
        {
            try
            {
                if (!DIYChefCustomisation.Preferences.SaveEdit(source, updated))
                {
                    OpenEditor(TextKey.EditChanged);
                    return;
                }
                int revision = DIYChefCustomisation.PreferenceRevision;
                DIYChefCustomisation.UpdatePreferences();
                OpenEditor(revision == DIYChefCustomisation.PreferenceRevision ? TextKey.EditError : TextKey.EditSaved);
            }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("prefer.txt edit failed: " + ex);
                OpenEditor(TextKey.EditError);
            }
        }

        void OpenEditor(TextKey status = TextKey.Count)
        {
            CloseEditor();
            editorRevision = DIYChefCustomisation.PreferenceRevision;
            editor = Rect(frame, "Preferences", 0, 0, 1920, 1080);
            Box(editor, "Shade", -1600, -800, 5120, 2680, 0, new Color(0, 0.1f, 0.2f, 0.85f));
            Box(editor, "Board", 50, 52, 1820, 976, 32, ChefGridTheme.BoardTop, ChefGridTheme.BoardBottom);
            Control(I18n.Get(TextKey.GridBack), 90, 84, 200, CloseEditor);
            Control(I18n.Get(TextKey.EditReload), 1600, 84, 220, () => OpenEditor());
            try
            {
                source = DIYChefCustomisation.Preferences.ReadForEdit();
                BuildLists();
            }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("Cannot read preferences: " + ex);
                status = TextKey.EditError;
            }
            Control(status == TextKey.Count ? "prefer.txt" : I18n.Get(status), 310, 84, 780);
        }

        void BuildLists()
        {
            var doc = ChefPreferenceDocument.Parse(source);
            Control(I18n.Get(TextKey.EditLobby) + (doc.LobbySwitch ? "  [+]" : "  [-]"), 1110, 84, 470,
                () => SavePreference(ChefPreferenceDocument.Edit(source, lobby: !doc.LobbySwitch)));
            var available = new List<string>();
            var official = new HashSet<string>();
            var installed = DIYChefCustomisation.Catalog.Installed;
            foreach (var chef in GameUtils.GetMetaGameProgress().GetUnlockedAvatars())
                if (!installed.ContainsKey(chef.HeadName) && official.Add(chef.HeadName)) available.Add(chef.HeadName);
            var all = GameUtils.GetAvatarDirectoryData().Avatars;
            foreach (var key in installed.Keys)
                if (!Array.Exists(all, a => a.HeadName == key) &&
                    key.IndexOfAny(new[] { ' ', '\t' }) < 0 && ChefPreferenceDocument.Parse(key).Chefs.Length == 1)
                    available.Add(key);

            var active = new List<string>();
            var hats = new Dictionary<string, string>();
            string baseline = source;
            int originals = 0;
            foreach (var pair in doc.Chefs)
            {
                int index = available.FindIndex(k => k == pair.Key ||
                    (installed.ContainsKey(k) && string.Equals(k, pair.Key, StringComparison.OrdinalIgnoreCase)));
                if (index < 0) continue;
                if (official.Contains(pair.Key)) originals++;
                active.Add(pair.Key);
                hats.Add(pair.Key, pair.Value);
                available.RemoveAt(index);
            }
            if (doc.Chefs.Length == 0)
            {
                foreach (var key in available)
                    if (official.Contains(key)) { active.Add(key); hats.Add(key, ""); originals++; }
                available.RemoveAll(official.Contains);
                baseline += Environment.NewLine + string.Join(Environment.NewLine, active.ToArray());
            }
            activePage = Page(activePage, active.Count, 90, 1110, TextKey.EditActive, p => activePage = p);
            inactivePage = Page(inactivePage, available.Count, 1230, 590, TextKey.EditInactive, p => inactivePage = p);
            var choices = PlayerHats.Choices();
            choices[0] = "";
            choices.RemoveAll(h => h.IndexOfAny(new[] { ' ', '\t' }) >= 0);
            for (int r = 0; r < PageSize; r++)
            {
                int y = 242 + 68 * r;
                int j = inactivePage * PageSize + r;
                if (j < available.Count)
                {
                    string add = available[j];
                    Control(add, 1230, y, 506);
                    Control("+", 1746, y, 74, () => SavePreference(ChefPreferenceDocument.Edit(baseline, add)));
                }
                int i = activePage * PageSize + r;
                if (i >= active.Count) continue;
                string key = active[i], hat = hats[key];
                Control((i + 1) + "   " + key, 90, y, 390);
                Control(HatLabel(hat.Length == 0 ? PlayerHats.Inherit : hat), 490, y, 284, () =>
                    SavePreference(ChefPreferenceDocument.Edit(baseline, key,
                        hat: choices[(choices.IndexOf(hat) + 1) % choices.Count])));
                if (i > 0)
                {
                    Control(I18n.Get(TextKey.EditFirst), 784, y, 170, () => {
                        activePage = 0;
                        SavePreference(ChefPreferenceDocument.Edit(baseline, key, before: active[0]));
                    });
                    Control("", 964, y, 72, () => {
                        activePage = (i - 1) / PageSize;
                        SavePreference(ChefPreferenceDocument.Edit(baseline, key, before: active[i - 1]));
                    }, -90);
                }
                if (i + 1 < active.Count)
                    Control("", 1046, y, 72, () => {
                        activePage = (i + 1) / PageSize;
                        SavePreference(ChefPreferenceDocument.Edit(baseline, active[i + 1], before: key));
                    }, 90);
                Control("-", 1128, y, 72, () => {
                    if (active.Count == 1 || (originals == 1 && official.Contains(key))) OpenEditor(TextKey.EditKeep);
                    else SavePreference(ChefPreferenceDocument.Edit(baseline, key, disable: true));
                });
            }
        }

        int Page(int page, int count, int x, int width, TextKey title, Action<int> change)
        {
            int last = Math.Max(0, (count - 1) / PageSize);
            page = Math.Min(last, page);
            Control(I18n.Get(title) + "  " + count, x, 166, width);
            if (page > 0) Control("<", x, 936, 86, () => { change(page - 1); OpenEditor(); });
            Control((page + 1) + " / " + (last + 1), x + 96, 936, width - 192);
            if (page < last) Control(">", x + width - 86, 936, 86, () => { change(page + 1); OpenEditor(); });
            return page;
        }
    }
}
