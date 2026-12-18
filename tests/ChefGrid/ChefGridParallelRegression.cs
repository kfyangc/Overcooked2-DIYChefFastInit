using System;
using OC2DIYChef;

// User-visible contracts for independent local panels, rather than a copy of layout formulas.
static class ChefGridParallelRegression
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
        ReadyIndependently();
        LayoutAndScrolling();
        IndependentInputEdges();
        return checks;
    }

    static void ReadyIndependently()
    {
        long[] identities = { 0, 1, 1L << 32, 2L << 32 };
        // All confirmation orders are allowed, including P4 before P1.
        foreach (long a in identities)
            foreach (long b in identities)
                foreach (long c in identities)
                    foreach (long d in identities)
                    {
                        if (a == b || a == c || a == d || b == c || b == d || c == d) continue;
                        var ready = new ChefGridReadySet();
                        ready.Sync(identities);
                        foreach (long key in new[] { a, b, c })
                            Check(ready.Confirm(key) && ready.IsConfirmed(key) && !ready.Complete,
                                "Any local player can confirm without waiting; the menu remains open for others");
                        Check(ready.Confirm(d) && ready.Complete, "Only all participants being ready permits commit");
                        ready.Sync(new[] { d, c, b, a });
                        Check(ready.Complete, "User index reorder does not undo readiness while native closing is deferred");
                        Check(ready.Reopen(b) && !ready.IsConfirmed(b) && !ready.Complete &&
                            ready.IsConfirmed(a) && ready.IsConfirmed(c) && ready.IsConfirmed(d),
                            "Editing one ready panel cannot reopen another player's selection");
                        ready.Sync(new[] { a, c, d });
                        Check(ready.Complete && !ready.IsConfirmed(b), "A departing unready user cannot block the remaining ready users");
                        ready.Sync(identities);
                        Check(!ready.Complete && !ready.IsConfirmed(b), "A newly joined identity must confirm independently");
                        Check(!ready.Confirm(999) && !ready.Reopen(999), "Unknown identities cannot alter confirmation state");
                        ready.Sync(new long[0]);
                        Check(!ready.Complete && !ready.Confirm(a), "An empty roster must not trigger an automatic successful commit");
                    }
        var duplicate = new ChefGridReadySet();
        duplicate.Sync(new[] { identities[0], identities[0], identities[1] });
        Check(duplicate.Confirm(identities[1]) && !duplicate.Complete &&
            duplicate.Confirm(identities[0]) && duplicate.Complete,
            "Duplicate stable keys create no extra panels or impossible extra confirmations");
    }

    static void LayoutAndScrolling()
    {
        // Verify single-player density presets (Comfortable 9x6 and Compact 10x7).
        VerifySinglePlayer(ChefGridDensity.Comfortable, 9, 6);
        VerifySinglePlayer(ChefGridDensity.Compact, 10, 7);

        // Verify 2, 3, and 4 parallel player panels share the same 124px portrait cell size as 1P Comfortable.
        float uniformSide = new ChefGridPanelLayout(0, 1, ChefGridDensity.Comfortable).Side;
        for (int participants = 2; participants <= 4; participants++)
        {
            ChefGridPanelLayout previous = null;
            int expectedColumns = new[] { 0, 6, 4, 3 }[participants - 1];
            for (int player = 0; player < participants; player++)
            {
                var panel = new ChefGridPanelLayout(player, participants);
                Check(!panel.SinglePlayer && panel.Rows == 4 && panel.Columns == expectedColumns &&
                    Math.Abs(panel.Side - uniformSide) < 0.001f && panel.VisibleCount == panel.Columns * panel.Rows,
                    "Multiplayer panels keep four-row grids with the same 124px portrait cell size as 1P Comfortable");
                VerifyPanelContracts(panel, player, previous);
                previous = panel;
            }
        }

        // Verify first-run share consent dialog layout bounds and hit-testing.
        var cb = ShareConsentLayout.Board;
        var ct = ShareConsentLayout.TermsCard;
        var cg = ShareConsentLayout.GuideCard;
        var cr = ShareConsentLayout.ToggleRow;
        var cs = ShareConsentLayout.SwitchTrack;
        var cc = ShareConsentLayout.Confirm;
        Check(cb.X > 0f && cb.Y > 0f &&
            cb.X + cb.Width < ShareConsentLayout.CanvasWidth &&
            cb.Y + cb.Height < ShareConsentLayout.CanvasHeight,
            "Consent dialog board fits inside 1920x1080 canvas");
        Check(ct.X > cb.X && ct.X + ct.Width < cb.X + cb.Width &&
            cg.Y > ct.Y + ct.Height &&
            cr.Y > cg.Y + cg.Height &&
            cc.Y > cr.Y + cr.Height &&
            cc.Y + cc.Height < cb.Y + cb.Height,
            "Consent dialog cards, toggle row, and confirm button stack cleanly without overlap");
        Check(cs.X > cr.X && cs.X + cs.Width < cr.X + cr.Width &&
            cs.Y > cr.Y && cs.Y + cs.Height < cr.Y + cr.Height,
            "Consent switch track sits cleanly inside the toggle row");
        Check(ShareConsentLayout.HitTest(cr.X + 20f, cr.Y + cr.Height * 0.5f) == 0 &&
            ShareConsentLayout.HitTest(cs.X + cs.Width * 0.5f, cs.Y + cs.Height * 0.5f) == 0 &&
            ShareConsentLayout.HitTest(cc.X + cc.Width * 0.5f, cc.Y + cc.Height * 0.5f) == 1 &&
            ShareConsentLayout.HitTest(ct.X + 20f, ct.Y + 20f) == -1 &&
            ShareConsentLayout.HitTest(10f, 10f) == -1,
            "Consent dialog hit-test accurately separates toggle row, confirm button, and non-interactive areas");

        // Verify RandomChefPicker avoids repeating current chef and avoids local duplicates.
        Check(RandomChefPicker.PickIndex(0, -1, null, n => 0) == -1 &&
            RandomChefPicker.PickIndex(1, 0, null, n => 0) == 0,
            "RandomChefPicker handles empty and singleton pools cleanly");
        for (int curr = 0; curr < 5; curr++)
            for (int r = 0; r < 10; r++)
            {
                int pick = RandomChefPicker.PickIndex(5, curr, null, n => r % n);
                Check(pick >= 0 && pick < 5 && pick != curr,
                    "RandomChefPicker never repeats the current chef when >= 2 chefs are available");
            }
        var taken = new System.Collections.Generic.HashSet<int> { 0, 2, 4 };
        Check(RandomChefPicker.PickIndex(5, 1, taken, n => 0) == 3,
            "RandomChefPicker avoids both current chef and other local players' chefs when possible");
        var allOthers = new System.Collections.Generic.HashSet<int> { 0, 1, 2 };
        Check(RandomChefPicker.PickIndex(3, 1, allOthers, n => 0) != 1,
            "RandomChefPicker falls back cleanly to non-current chef if all entries are taken");
        Check(RandomChefPicker.PickIndex(4, 0, null, n => -7) >= 1,
            "RandomChefPicker safely clamps negative RNG values");
    }

    static void VerifySinglePlayer(ChefGridDensity density, int expectedCols, int expectedRows)
    {
        var panel = new ChefGridPanelLayout(0, 1, density);
        Check(panel.SinglePlayer && panel.Density == density &&
            panel.Columns == expectedCols && panel.Rows == expectedRows &&
            panel.VisibleCount == expectedCols * expectedRows,
            "Single-player density produces expected grid dimensions");
        Check(panel.GridLeft + panel.GridWidth < panel.ScrollLeft &&
            panel.ScrollLeft + ChefGridPanelLayout.ScrollWidth < panel.CardLeft,
            "Single-player grid and scrollbar stay cleanly left of the detail card");
        Check(panel.PreviewLeft >= panel.CardLeft &&
            panel.PreviewLeft + panel.PreviewSize <= panel.CardLeft + panel.CardWidth &&
            panel.PreviewSize >= 280f &&
            panel.NameTop > panel.PreviewTop + panel.PreviewSize &&
            panel.MetaTop > panel.NameTop + panel.NameHeight &&
            panel.DividerTop > panel.MetaTop + panel.MetaHeight &&
            panel.HatTop > panel.DividerTop &&
            panel.HintTop > panel.HatTop + panel.HatHeight &&
            panel.HintTop + panel.HintHeight < panel.Confirm.Y,
            "Single-player detail card stacks preview, name, metadata, divider, hat control, hint, and confirm button without overlap");
        VerifyPanelContracts(panel, 0, null);
    }

    static void VerifyPanelContracts(ChefGridPanelLayout panel, int player, ChefGridPanelLayout previous)
    {
        Check(panel.Left >= ChefGridPanelLayout.BoardLeft &&
            panel.Left + panel.Width <= ChefGridPanelLayout.BoardLeft + ChefGridPanelLayout.BoardWidth &&
            panel.Top >= ChefGridPanelLayout.BoardTop &&
            panel.Top + panel.Height <= ChefGridPanelLayout.BoardTop + ChefGridPanelLayout.BoardHeight,
            "Every player panel fits inside the 1920x1080 main board");

        if (!panel.SinglePlayer)
        {
            Check(panel.DividerTop > panel.GridTop + panel.GridHeight &&
                panel.PreviewTop >= panel.DividerTop &&
                panel.PreviewTop + panel.PreviewHeight <= panel.CardTop + panel.CardHeight &&
                panel.PreviewSize >= 190f &&
                panel.DetailTextLeft > panel.PreviewLeft + panel.PreviewWidth &&
                panel.DetailTextLeft + panel.DetailTextWidth <= panel.CardLeft + panel.CardWidth &&
                panel.DetailTextWidth >= 180f &&
                panel.DetailTextWidth <= 360.001f &&
                panel.MetaTop > panel.NameTop + panel.NameHeight &&
                panel.HatTop > panel.MetaTop + panel.MetaHeight &&
                panel.HintTop > panel.HatTop + panel.HatHeight &&
                panel.HintTop + panel.HintHeight < panel.Confirm.Y &&
                Math.Abs(panel.RandomPick.X - panel.DetailTextLeft) < 0.001f &&
                panel.RandomPick.X + panel.RandomPick.Width < panel.Confirm.X &&
                Math.Abs(panel.Confirm.X + panel.Confirm.Width - (panel.DetailTextLeft + panel.DetailTextWidth)) < 0.001f,
                "Multiplayer detail section keeps large preview beside text stack and aligns random + confirm under the text column");
        }

        var confirm = panel.Confirm;
        var randPick = panel.RandomPick;
        float confirmX = confirm.X + confirm.Width * 0.5f;
        float confirmY = confirm.Y + confirm.Height * 0.5f;
        Check(randPick.X >= panel.CardLeft && randPick.Width >= 48f && randPick.Height >= 48f &&
            randPick.X + randPick.Width < confirm.X &&
            randPick.Contains(randPick.X + randPick.Width * 0.5f, randPick.Y + randPick.Height * 0.5f) &&
            !randPick.Contains(confirmX, confirmY) &&
            confirm.X >= panel.CardLeft && confirm.X + confirm.Width <= panel.CardLeft + panel.CardWidth &&
            confirm.Y + confirm.Height <= panel.CardTop + panel.CardHeight && confirm.Height >= 48f &&
            confirm.Contains(confirmX, confirmY) && !confirm.Contains(confirm.X + confirm.Width, confirmY) &&
            !confirm.Contains(confirmX, confirm.Y + confirm.Height),
            "Random-roll dice button and confirmation have distinct usable hit rectangles inside their elevated card");
        Check(panel.HitTest(confirmX, confirmY, 0, 109) == -1 && panel.HatAction(confirmX, confirmY) == -1,
            "Clicking confirmation cannot select a thumbnail or change its hat");

        if (player == 0)
        {
            var back = ChefGridPanelLayout.Back;
            Check(back.X >= 0f &&
                back.Y >= 0f &&
                back.Y + back.Height < panel.Top &&
                back.Contains(back.X + back.Width * 0.5f, back.Y + back.Height * 0.5f) &&
                !back.Contains(confirmX, confirmY),
                "Back sits cleanly in the top-left header above the cards without overlapping P1 confirmation");

            int participantSample = panel.SinglePlayer ? 1 : 2;
            var randMode = ChefGridPanelLayout.RandomMode(participantSample);
            var info = ChefGridPanelLayout.ShareInfo(participantSample);
            var share = ChefGridPanelLayout.ShareToggle(participantSample);
            Check(randMode.X > back.X + back.Width + 560f &&
                randMode.X + randMode.Width < info.X &&
                info.X + info.Width < share.X &&
                randMode.Y + randMode.Height < panel.Top &&
                info.Y + info.Height < panel.Top &&
                share.Y + share.Height < panel.Top &&
                randMode.Contains(randMode.X + randMode.Width * 0.5f, randMode.Y + randMode.Height * 0.5f) &&
                info.Contains(info.X + info.Width * 0.5f, info.Y + info.Height * 0.5f) &&
                share.Contains(share.X + share.Width * 0.5f, share.Y + share.Height * 0.5f),
                "Random mode pill, share info '?' button, and global share toggle sit cleanly in the top header clear of banner and cards");
            if (panel.SinglePlayer)
            {
                Check(share.X + share.Width <= ChefGridPanelLayout.ContentRight,
                    "Single-player top header controls fit within ContentRight");
            }
            else
            {
                var status = ChefGridPanelLayout.StatusPill(participantSample);
                Check(share.X + share.Width < status.X &&
                    status.X + status.Width <= ChefGridPanelLayout.ContentRight,
                    "Multiplayer top header controls sit cleanly left of the team readiness pill");
            }
        }

        var chefPriv = panel.ChefPrivacy;
        Check(chefPriv.X >= panel.DetailTextLeft &&
            chefPriv.X + chefPriv.Width < panel.PositionLeft &&
            panel.PositionWidth >= 55f &&
            chefPriv.Y >= panel.MetaTop &&
            chefPriv.Y + chefPriv.Height < panel.HatTop &&
            chefPriv.Contains(chefPriv.X + chefPriv.Width * 0.5f, chefPriv.Y + chefPriv.Height * 0.5f),
            "Chef privacy toggle fits inside the metadata row beside the position counter without overlapping hat controls");

        if (previous != null)
        {
            Check(panel.Left >= previous.Left + previous.Width &&
                panel.GridTop == previous.GridTop &&
                panel.Side == previous.Side,
                "Multiplayer cards sit side by side without overlap");
        }

        foreach (int count in new[] { 1, 9, 50, 109, 507 })
        {
            int last = panel.LastFirstRow(count);
            Check(last >= 0 && panel.Follow(-100, 0, count) == 0 &&
                panel.Follow(int.MaxValue, count - 1, count) == last,
                "Independent scroll positions clamp at both roster ends");
            float previousThumb = float.MinValue;
            for (int first = 0; first <= last; first++)
            {
                float thumb = panel.ThumbTop(first, count);
                Check(thumb >= previousThumb && panel.ThumbHeight(count) > 0,
                    "Each panel's scrollbar advances monotonically through the roster");
                previousThumb = thumb;
                for (int slot = 0; slot < panel.VisibleCount; slot++)
                {
                    var cell = panel.Cell(slot);
                    Check(cell.X >= panel.Left && cell.X + cell.Size <= panel.Left + panel.Width + 0.001f &&
                        cell.Y >= panel.GridTop && cell.Size > 0,
                        "Thumbnail rectangles stay within their own player's panel");
                    int expected = first * panel.Columns + slot;
                    Check(panel.HitTest(cell.X + cell.Size * 0.5f, cell.Y + cell.Size * 0.5f, first, count) ==
                        (expected < count ? expected : -1),
                        "Scrolled thumbnail hit testing selects its actual chef and rejects empty final cells");
                    if (slot % panel.Columns + 1 < panel.Columns)
                    {
                        var next = panel.Cell(slot + 1);
                        Check(Math.Abs(next.X - cell.X - cell.Size - panel.Gap) < 0.001f &&
                            panel.HitTest(cell.X + cell.Size + panel.Gap * 0.5f, cell.Y + 1f, first, count) == -1,
                            "Horizontal gaps separate thumbnails without selecting either neighbor");
                    }
                    if (slot / panel.Columns + 1 < panel.Rows)
                    {
                        var below = panel.Cell(slot + panel.Columns);
                        Check(Math.Abs(below.Y - cell.Y - cell.Size - panel.Gap) < 0.001f &&
                            panel.HitTest(cell.X + 1f, cell.Y + cell.Size + panel.Gap * 0.5f, first, count) == -1,
                            "Vertical gaps do not select chefs in adjacent rows");
                    }
                }
            }
            for (int index = 0; index < count; index++)
            {
                int first = panel.Follow(0, index, count), row = index / panel.Columns;
                Check(first >= 0 && first <= last && row >= first && row < first + panel.Rows,
                    "Directional following keeps the local selection visible without wrapping");
                for (int step = -1; step <= 1; step += 2)
                {
                    int next = ChefGridNavigation.Move(index, count, panel.Columns, 0, step);
                    int scroll = panel.Follow(first, next, count);
                    Check(Math.Abs(scroll - first) <= 1 && (next - index) * step >= 0,
                        "Vertical movement never wraps or scrolls by more than one row");
                    var cell = panel.Cell(next - scroll * panel.Columns);
                    Check(panel.HitTest(cell.X + cell.Size / 2, cell.Y + cell.Size / 2, scroll, count) == next,
                        "Keyboard and mouse target the same chef after scrolling");
                }
                if (first > 0 && first < last)
                    Check(row >= first + 1 && row <= first + panel.Rows - 2,
                        "Away from list ends the cursor stays in the middle rows");
            }
        }

        var origin = panel.Cell(0);
        Check(panel.HitTest(origin.X - 0.01f, origin.Y + 1f, 0, 109) == -1 &&
            panel.HitTest(origin.X + 1f, origin.Y - 0.01f, 0, 109) == -1 &&
            panel.HitTest(origin.X + 1f, origin.Y + 1f, 0, 0) == -1,
            "Panel margins and an empty roster do not hover-select a chef");

        Check(panel.HatAction(panel.HatLeft + 2f, panel.HatTop + 2f) == 0 &&
            panel.HatAction(panel.HatLeft + panel.HatArrowWidth + panel.HatGap * 0.5f, panel.HatTop + 2f) == -1 &&
            panel.HatAction(panel.HatLeft + panel.HatWidth * 0.5f, panel.HatTop + 2f) == 1 &&
            panel.HatAction(panel.HatLeft + panel.HatWidth - panel.HatArrowWidth - panel.HatGap * 0.5f, panel.HatTop + 2f) == -1 &&
            panel.HatAction(panel.HatLeft + panel.HatWidth - 2f, panel.HatTop + 2f) == 2,
            "Hat controls retain independent previous, default and next pills separated by non-interactive gaps");
        ChefGridActionRect pPrev, pMid, pNext, pLock;
        panel.ComputeHatRects(true, out pPrev, out pMid, out pNext, out pLock);
        Check(pMid.Width >= 85f &&
            pPrev.X + pPrev.Width < pMid.X &&
            pMid.X + pMid.Width < pNext.X &&
            pNext.X + pNext.Width < pLock.X &&
            pLock.X + pLock.Width <= panel.HatLeft + panel.HatWidth + 0.001f &&
            panel.HatAction(pPrev.X + 2f, pPrev.Y + 2f, true) == 0 &&
            panel.HatAction(pPrev.X + pPrev.Width + panel.HatGap * 0.5f, pPrev.Y + 2f, true) == -1 &&
            panel.HatAction(pMid.X + pMid.Width * 0.5f, pMid.Y + 2f, true) == 1 &&
            panel.HatAction(pMid.X + pMid.Width + panel.HatGap * 0.5f, pMid.Y + 2f, true) == -1 &&
            panel.HatAction(pNext.X + 2f, pNext.Y + 2f, true) == 2 &&
            panel.HatAction(pNext.X + pNext.Width + panel.HatGap * 0.5f, pNext.Y + 2f, true) == -1 &&
            panel.HatAction(pLock.X + pLock.Width * 0.5f, pLock.Y + 2f, true) == 3,
            "DIY hat privacy mode adds a fourth non-overlapping lock pill with clean dead-zone gaps");
        Check(panel.HatAction(panel.HatLeft + 2f, panel.HatTop + panel.HatHeight + 2f) == -1 &&
            panel.HatAction(panel.PreviewLeft + 2f, panel.PreviewTop + 2f) == -1 &&
            panel.HatAction(panel.Left, panel.GridTop) == -1,
            "The preview and outside areas do not trigger hat actions");

        float trackX = panel.ScrollLeft + ChefGridPanelLayout.ScrollWidth * 0.5f;
        Check(panel.BeginScroll(trackX, panel.GridTop + 1f, 0, 109) && panel.Dragging &&
            panel.DragScroll(panel.GridTop - 1000f, 109) == 0 &&
            panel.DragScroll(panel.GridTop + panel.GridHeight + 1000f, 109) == panel.LastFirstRow(109),
            "Each independent scrollbar can be grabbed and dragged to both list ends, including beyond its bounds");
        panel.EndScroll();
        Check(!panel.Dragging && !panel.BeginScroll(trackX, panel.GridTop + 1f, 0, 1),
            "Releasing a panel drag ends ownership and a roster fitting in one viewport cannot drag");

        if (previous != null)
        {
            var other = previous.Cell(0);
            Check(panel.HitTest(other.X + other.Size * 0.5f, other.Y + other.Size * 0.5f, 0, 109) == -1,
                "A pointer over a neighboring player's chef cannot select this player's chef");
            Check(!previous.Dragging && !previous.BeginScroll(trackX, panel.GridTop + 1f, 0, 109),
                "Dragging one player's track cannot capture another player's scrollbar");
            int heldPosition = previous.Follow(0, 80, 109);
            panel.Follow(0, 0, 109);
            Check(previous.Follow(heldPosition, 80, 109) == heldPosition,
                "Following another panel cannot change an existing player's scroll position");
        }
    }

    static void IndependentInputEdges()
    {
        var first = new ChefGridControls();
        var second = new ChefGridControls();
        first.Poll(-1, true, false, 0, false);
        second.Poll(-1, false, false, 0, false);
        Check(!first.Poll(-1, true, false, 1, true).Accept && second.Poll(3, true, false, 1, true).Accept,
            "Holding P1's opening confirm cannot prevent P2 from selecting and confirming independently");
        first.Poll(-1, false, false, 2, true);
        second.Poll(-1, false, false, 2, true);
        var a = first.Poll(0, true, false, 3, true);
        var b = second.Poll(3, true, false, 3, true);
        Check(a.Direction == 0 && b.Direction == 3 && a.Accept && b.Accept,
            "Two local devices can move different cursors and confirm during the same frame");
        Check(!first.Poll(0, true, false, 3.01f, true).Accept &&
            !second.Poll(3, true, false, 3.01f, true).Accept,
            "Parallel confirmation still uses press edges rather than held-button repetition");
    }
}
