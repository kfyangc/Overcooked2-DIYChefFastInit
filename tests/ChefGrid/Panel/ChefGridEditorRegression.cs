using System;
using System.Collections.Generic;
using OC2DIYChef;

static class ChefGridEditorRegression
{
    static int checks;

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }

    internal static int Run()
    {
        checks = 0;
        CheckLayout();
        CheckRoster();
        return checks;
    }

    static void CheckLayout()
    {
        for (int players = 1; players <= 4; players++)
        {
            var edit = ChefGridPanelLayout.EditList(players);
            var random = ChefGridPanelLayout.RandomMode(players);
            var back = ChefGridPanelLayout.Back;
            float titleEnd = back.X + back.Width + 16 + ChefGridPanelLayout.BannerWidth(players, 80);
            Check(titleEnd < edit.X && edit.X + edit.Width < random.X && edit.Y == random.Y &&
                edit.Height == random.Height && edit.Width >= 200, "edit and random pills fit alongside the longest banner");
        }
        foreach (var density in new[] { ChefGridDensity.Comfortable, ChefGridDensity.Compact })
        {
            var left = ChefGridPanelLayout.EditorColumn(0, density);
            var right = ChefGridPanelLayout.EditorColumn(1, density);
            var preview = new ChefGridPanelLayout(0, 1);
            Check(left.CardLeft + left.CardWidth < right.CardLeft &&
                right.CardLeft + right.CardWidth < preview.CardLeft, "editor cards do not cover the live preview");
            foreach (var l in new[] { left, right })
            {
                Check(l.GridTop > l.CardTop + l.HeaderHeight && l.GridTop + l.GridHeight + 5 < l.CardTop + l.CardHeight - 68 &&
                    l.GridLeft > l.CardLeft && l.ScrollLeft + ChefGridPanelLayout.ScrollWidth < l.CardLeft + l.CardWidth,
                    "visible portraits stay clear of headers, footer controls and neighbor cards");
                const int count = 133;
                int row = l.LastFirstRow(count);
                for (int i = 0; i < l.VisibleCount; i++)
                {
                    var r = l.Cell(i);
                    int index = row * l.Columns + i;
                    Check(l.HitTest(r.X + 0.25f, r.Y + 0.25f, row, count) == (index < count ? index : -1),
                        "each portrait points at its own entry even on the last partial page");
                    Check(l.HitTest(r.X + r.Size, r.Y + 2, row, count) == -1, "no selection inside cell gaps");
                }
                Check(l.BeginScroll(l.ScrollLeft + 3, l.GridTop + 5, 0, count) &&
                    l.DragScroll(l.GridTop + l.GridHeight, count) == row, "large lists can reach the last chef by dragging");
                l.EndScroll();
            }
        }
    }

    static void CheckRoster()
    {
        var fox = new ChefAvatarData { HeadName = "Chef_Fox" };
        var cat = new ChefAvatarData { HeadName = "Chef_Cat" };
        var locked = new ChefAvatarData { HeadName = "Chef_Locked" };
        var diy = new DIYChefAvatarData { HeadName = "Chef_Chef_Special", LocalID = 33 };
        var all = new[] { fox, cat, locked };
        var installed = new Dictionary<string, DIYChefAvatarData>(StringComparer.OrdinalIgnoreCase)
        {
            { "Special", diy }, { "Chef_Locked", new DIYChefAvatarData() }, { "bad key", new DIYChefAvatarData() }
        };
        var shared = new ChefGridEntry { Avatar = cat, Hat = "Fancy" };
        var previous = new List<ChefGridEntry> { shared };
        Func<string, ChefGridEditRoster> read = text => new ChefGridEditRoster(text, all, new[] { fox, cat },
            installed, new List<string> { "", "None", "Fancy", "Santa", "Wizard" }, previous);
        const string initial = "# Note\r\nChef_Locked\r\nChef_Cat HAT=Fancy\r\nmissing\r\nChef_Fox\r\n" +
            "# DIYChef-OFF special HAT=Wizard PRIVATE\r\nLOBBYSWITCHCHEF=TRUE\r\n";
        var roster = read(initial);
        Check(roster.Lobby && roster.Enabled.Count == 2 && roster.Disabled.Count == 1 &&
            roster.Enabled[0] == shared, "reuse existing thumbnail and omit locked, missing or unrepresentable entries");
        var b = roster.Disabled[0];
        Check(b.Avatar == diy && b.CustomID == 33 && b.Hat == "Wizard" && roster.Source == initial,
            "disabled DIY previews use the installed avatar and saved hat without enabling it");
        Check(roster.ChangeHat(b, 1) == initial && roster.Move(b, 0) == initial, "browsing inactive list does not edit the file");
        previous.Add(b);
        roster = read(roster.Toggle(b));
        Check(roster.Find(diy) == b && roster.Enabled[2] == b && roster.Disabled.Count == 0,
            "enable preserves the selected chef, thumbnail identity and original folder casing");
        roster = read(roster.Move(b, 0));
        Check(roster.Enabled[0] == b && roster.Source.Contains("special HAT=Wizard PRIVATE\r\nChef_Cat"),
            "making a DIY chef first uses its original file key");
        roster = read(roster.Move(b, 1));
        Check(roster.Enabled[1] == b, "move later");
        roster = read(roster.Move(b, 2));
        Check(roster.Enabled[2] == b && roster.Source.Contains("Chef_Locked\r\n") && roster.Lobby,
            "moving to the end preserves hidden entries and lobby preference");
        roster = read(roster.ChangeHat(b, 1));
        Check(roster.Find(diy) != b && roster.Find(diy).Hat == "" && roster.Find(cat) == shared,
            "only a changed outfit needs a new portrait");
        roster = read(roster.ChangeHat(roster.Find(diy), -1));
        Check(roster.Find(diy).Hat == "Wizard", "backward hat step wraps");
        roster = read(roster.ChangeHat(roster.Find(diy), 0));
        Check(roster.Find(diy).Hat == "" && roster.Source.Contains("special PRIVATE"), "center hat action clears default while preserving privacy");
        roster = read(roster.Toggle(roster.Find(cat)));
        Check(!roster.CanDisable(roster.Find(fox)) && roster.Toggle(roster.Find(fox)) == roster.Source,
            "last unlocked original cannot be disabled");
        var implicitRoster = read("# Empty");
        Check(implicitRoster.Enabled.Count == 2 && implicitRoster.Disabled.Count == 1 && implicitRoster.Source == "# Empty",
            "missing roster previews unlocked originals without writing");
        Check(read(implicitRoster.Toggle(implicitRoster.Find(diy))).Enabled.Count == 3,
            "first enable preserves the implicit official roster");
    }
}
