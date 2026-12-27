using System;

namespace OC2DIYChef
{
    public enum ChefGridDensity
    {
        Spacious = 4,
        Cozy = 5,
        Standard = 6
    }

    internal struct ChefGridCellRect
    {
        internal float X, Y, Size;
    }

    internal struct ChefGridActionRect
    {
        internal readonly float X, Y, Width, Height;
        internal ChefGridActionRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
        internal bool Contains(float x, float y)
        {
            return x >= X && x < X + Width && y >= Y && y < Y + Height;
        }
    }

    // Pure managed 1920x1080 layout geometry shared by UI rendering and pointer hit-testing.
    internal sealed class ChefGridPanelLayout
    {
        internal const float CanvasWidth = 1920f, CanvasHeight = 1080f;
        internal const float BoardLeft = 48f, BoardTop = 44f, BoardWidth = 1824f, BoardHeight = 1000f;
        internal const float ContentLeft = 84f, ContentTop = 140f, ContentRight = 1836f, ContentBottom = 1020f;
        internal const float ScrollWidth = 12f;
        internal static readonly ChefGridActionRect Back = new ChefGridActionRect(30f, 34f, 248f, 76f);

        internal static ChefGridActionRect StatusPill(int count)
        {
            return count > 1
                ? new ChefGridActionRect(1576f, 66f, ContentRight - 1576f, 54f)
                : new ChefGridActionRect(0f, 0f, 0f, 0f);
        }

        internal static ChefGridActionRect ShareToggle(int count)
        {
            return count <= 1
                ? new ChefGridActionRect(1496f, 66f, 340f, 54f)
                : new ChefGridActionRect(1296f, 66f, 268f, 54f);
        }

        internal static ChefGridActionRect ShareInfo(int count)
        {
            var toggle = ShareToggle(count);
            return new ChefGridActionRect(toggle.X - 12f - toggle.Height, toggle.Y, toggle.Height, toggle.Height);
        }

        internal static ChefGridActionRect RandomMode(int count)
        {
            var info = ShareInfo(count);
            return new ChefGridActionRect(info.X - 12f - 252f, info.Y, 252f, info.Height);
        }

        internal static ChefGridActionRect EditList(int count)
        {
            var random = RandomMode(count);
            return new ChefGridActionRect(random.X - 228f, random.Y, 216f, random.Height);
        }

        internal static float BannerWidth(int players, int titleLength)
        {
            float room = EditList(players).X - (Back.X + Back.Width + 32f);
            return Math.Min(room, Math.Max(440f, Math.Min(560f, 220f + titleLength * 26f)));
        }

        internal readonly bool SinglePlayer;
        internal readonly ChefGridDensity Density;

        // Overall interactive zone for this player (used to route pointer events).
        internal readonly float Left, Top, Width, Height;

        // Elevated card container bounds: in 1P this is the right-hand detail card;
        // in 2-4P this is the player's own elevated card containing both grid and detail.
        internal readonly float CardLeft, CardTop, CardWidth, CardHeight;
        internal readonly float HeaderHeight;

        // Chef thumbnail grid and its vertical scrollbar.
        internal readonly float GridLeft, GridTop, Side, Gap, ScrollLeft;
        internal readonly int Columns, Rows;
        internal float GridWidth { get { return Columns * Side + (Columns - 1) * Gap; } }
        internal float GridHeight { get { return Rows * Side + (Rows - 1) * Gap; } }
        internal int VisibleCount { get { return Rows * Columns; } }

        // Live preview stage (box bounds + square RawImage size) and detail metadata/controls.
        internal readonly float PreviewLeft, PreviewTop, PreviewWidth, PreviewHeight, PreviewSize;
        internal readonly float DividerLeft, DividerTop, DividerWidth;
        internal readonly float DetailTextLeft, DetailTextWidth;
        internal readonly float NameTop, NameHeight;
        internal readonly float MetaTop, MetaHeight;
        internal readonly float KindLeft, KindWidth, PositionLeft, PositionWidth;
        internal readonly float HatLeft, HatTop, HatWidth, HatHeight, HatArrowWidth, HatGap;
        internal readonly float HintTop, HintHeight;

        internal readonly ChefGridActionRect ChefPrivacy;
        internal readonly ChefGridActionRect RandomPick;
        internal readonly ChefGridActionRect Confirm;

        internal bool Dragging { get; private set; }
        float grab;

        // Two independently scrollable portrait lists occupy the 1P grid zone.
        // The editor keeps the exact same right-hand detail card as 1P.
        internal static ChefGridPanelLayout EditorColumn(int index)
        {
            return new ChefGridPanelLayout(index);
        }

        ChefGridPanelLayout(int index)
        {
            Density = ChefGridDensity.Standard;
            Left = CardLeft = ContentLeft + index * 654f;
            Top = CardTop = ContentTop;
            Width = CardWidth = 640f;
            Height = CardHeight = ContentBottom - ContentTop;
            HeaderHeight = 52f;
            Columns = 5;
            Rows = 6;
            Side = 110f;
            Gap = 10f;
            GridLeft = CardLeft + (CardWidth - GridWidth - 10f - ScrollWidth) * 0.5f;
            GridTop = CardTop + HeaderHeight + (CardHeight - HeaderHeight - 74f - GridHeight) * 0.5f;
            ScrollLeft = GridLeft + GridWidth + 10f;
        }

        internal ChefGridPanelLayout(int index, int count, ChefGridDensity density = ChefGridDensity.Standard)
        {
            count = Math.Max(1, Math.Min(4, count));
            index = Math.Max(0, Math.Min(count - 1, index));
            Density = density;
            SinglePlayer = count == 1;

            if (SinglePlayer)
            {
                Left = ContentLeft;
                Top = ContentTop;
                Width = ContentRight - ContentLeft;
                Height = ContentBottom - ContentTop;

                CardLeft = 1402f;
                CardTop = ContentTop;
                CardWidth = ContentRight - CardLeft;
                CardHeight = Height;
                HeaderHeight = 52f;

                if (density == ChefGridDensity.Spacious)
                {
                    Columns = 6;
                    Rows = 4;
                    Side = 188f;
                    Gap = 18f;
                }
                else if (density == ChefGridDensity.Cozy)
                {
                    Columns = 7;
                    Rows = 5;
                    Side = 156f;
                    Gap = 14f;
                }
                else
                {
                    Columns = 9;
                    Rows = 6;
                    Side = 124f;
                    Gap = 12f;
                }

                float gridZoneWidth = CardLeft - 24f - ContentLeft;
                float scrollGap = 14f;
                float totalGridBlock = GridWidth + scrollGap + ScrollWidth;
                GridLeft = ContentLeft + (gridZoneWidth - totalGridBlock) * 0.5f;
                GridTop = ContentTop + (Height - GridHeight) * 0.5f;
                ScrollLeft = GridLeft + GridWidth + scrollGap;

                const float pad = 24f;
                DetailTextLeft = CardLeft + pad;
                DetailTextWidth = CardWidth - pad * 2f;

                PreviewSize = DetailTextWidth;
                PreviewWidth = PreviewSize;
                PreviewHeight = PreviewSize;
                PreviewLeft = DetailTextLeft;
                PreviewTop = CardTop + HeaderHeight + 24f;

                NameTop = PreviewTop + PreviewSize + 18f;
                NameHeight = 48f;

                MetaTop = NameTop + NameHeight + 10f;
                MetaHeight = 36f;
                KindLeft = DetailTextLeft;
                KindWidth = 248f;
                PositionLeft = KindLeft + KindWidth + 12f;
                PositionWidth = DetailTextLeft + DetailTextWidth - PositionLeft;
                ChefPrivacy = new ChefGridActionRect(KindLeft, MetaTop, KindWidth, MetaHeight);

                DividerLeft = DetailTextLeft;
                DividerTop = MetaTop + MetaHeight + 18f;
                DividerWidth = DetailTextWidth;

                HatLeft = DetailTextLeft;
                HatTop = DividerTop + 20f;
                HatWidth = DetailTextWidth;
                HatHeight = 54f;
                HatArrowWidth = 48f;
                HatGap = 6f;

                HintTop = HatTop + HatHeight + 12f;
                HintHeight = 28f;

                float confirmY = CardTop + CardHeight - 28f - 76f;
                const float actionGap = 8f;
                RandomPick = new ChefGridActionRect(DetailTextLeft, confirmY, 76f, 76f);
                Confirm = new ChefGridActionRect(DetailTextLeft + 76f + actionGap, confirmY, DetailTextWidth - 76f - actionGap, 76f);
            }
            else
            {
                const float cardGap = 12f;
                const float multiLeft = 68f;
                const float multiRight = 1852f;
                const float multiTop = 136f;
                const float multiBottom = 1024f;
                float totalWidth = multiRight - multiLeft;
                CardWidth = (totalWidth - cardGap * (count - 1)) / count;
                CardLeft = multiLeft + index * (CardWidth + cardGap);
                CardTop = multiTop;
                CardHeight = multiBottom - multiTop;
                HeaderHeight = 44f;

                Left = CardLeft;
                Top = CardTop;
                Width = CardWidth;
                Height = CardHeight;

                Rows = 4;
                Side = 124f;
                Gap = count == 2 ? 10f : 8f;
                Columns = count == 2 ? 6 : count == 3 ? 4 : 3;

                float scrollGap = count == 2 ? 10f : 8f;
                float totalGridBlock = GridWidth + scrollGap + ScrollWidth;
                GridLeft = CardLeft + (CardWidth - totalGridBlock) * 0.5f;
                GridTop = CardTop + HeaderHeight + 10f;
                ScrollLeft = GridLeft + GridWidth + scrollGap;

                float pad = count == 4 ? 12f : 16f;
                DividerLeft = CardLeft + pad;
                DividerTop = GridTop + GridHeight + 10f;
                DividerWidth = CardWidth - pad * 2f;

                float detailZoneTop = DividerTop + 10f;
                float detailZoneBottom = CardTop + CardHeight - 12f;
                float detailZoneHeight = detailZoneBottom - detailZoneTop;

                float previewGap = count == 2 ? 32f : count == 3 ? 16f : 10f;
                NameHeight = count == 2 ? 38f : 36f;
                MetaHeight = count == 2 ? 28f : 26f;
                HatHeight = count == 2 ? 46f : 42f;
                HintHeight = 24f;
                float confirmHeight = count == 2 ? 54f : 48f;
                float hatTopGap = count == 2 ? 12f : 10f;
                float hintTopGap = count == 2 ? 8f : 6f;
                float confirmTopGap = count == 2 ? 14f : 12f;
                float rightStackHeight = NameHeight + 6f + MetaHeight + hatTopGap + HatHeight + hintTopGap + HintHeight + confirmTopGap + confirmHeight;

                PreviewWidth = count == 2 ? 264f : count == 3 ? 236f : 196f;
                PreviewHeight = Math.Min(detailZoneHeight, Math.Max(PreviewWidth, rightStackHeight));
                PreviewSize = Math.Min(PreviewWidth, PreviewHeight);

                float blockHeight = Math.Max(PreviewHeight, rightStackHeight);
                float blockTop = detailZoneTop + (detailZoneHeight - blockHeight) * 0.5f;

                float maxInnerWidth = CardWidth - pad * 2f;
                DetailTextWidth = Math.Min(maxInnerWidth - PreviewWidth - previewGap, 360f);
                float detailBlockWidth = PreviewWidth + previewGap + DetailTextWidth;
                PreviewLeft = CardLeft + (CardWidth - detailBlockWidth) * 0.5f;
                PreviewTop = blockTop + (blockHeight - PreviewHeight) * 0.5f;

                DetailTextLeft = PreviewLeft + PreviewWidth + previewGap;

                float textTop = blockTop + (blockHeight - rightStackHeight) * 0.5f;
                NameTop = textTop;
                MetaTop = NameTop + NameHeight + 6f;
                KindLeft = DetailTextLeft;
                KindWidth = count == 2 ? 224f : count == 3 ? Math.Min(DetailTextWidth * 0.64f, 198f) : Math.Min(DetailTextWidth * 0.67f, 142f);
                PositionLeft = KindLeft + KindWidth + 6f;
                PositionWidth = DetailTextLeft + DetailTextWidth - PositionLeft;
                ChefPrivacy = new ChefGridActionRect(KindLeft, MetaTop, KindWidth, MetaHeight);

                HatLeft = DetailTextLeft;
                HatTop = MetaTop + MetaHeight + hatTopGap;
                HatWidth = DetailTextWidth;
                HatArrowWidth = count == 2 ? 44f : count == 3 ? 38f : 34f;
                HatGap = count == 4 ? 4f : 6f;

                HintTop = HatTop + HatHeight + hintTopGap;
                float confirmY = HintTop + HintHeight + confirmTopGap;
                const float actionGap = 8f;
                RandomPick = new ChefGridActionRect(DetailTextLeft, confirmY, confirmHeight, confirmHeight);
                Confirm = new ChefGridActionRect(DetailTextLeft + confirmHeight + actionGap, confirmY, DetailTextWidth - confirmHeight - actionGap, confirmHeight);
            }
        }

        internal ChefGridCellRect Cell(int slot)
        {
            return new ChefGridCellRect
            {
                X = GridLeft + slot % Columns * (Side + Gap),
                Y = GridTop + slot / Columns * (Side + Gap),
                Size = Side
            };
        }

        internal int HitTest(float x, float y, int firstRow, int count)
        {
            if (x < GridLeft || x >= GridLeft + GridWidth || y < GridTop || y >= GridTop + GridHeight) return -1;
            float localX = x - GridLeft;
            float localY = y - GridTop;
            float pitch = Side + Gap;
            if (localX % pitch >= Side || localY % pitch >= Side) return -1;
            int value = firstRow * Columns + (int)(localY / pitch) * Columns + (int)(localX / pitch);
            return value >= 0 && value < count ? value : -1;
        }

        int RowCount(int count)
        {
            return (Math.Max(0, count) + Columns - 1) / Columns;
        }

        internal int LastFirstRow(int count)
        {
            return Math.Max(0, RowCount(count) - Rows);
        }

        internal int Follow(int first, int index, int count)
        {
            int row = Math.Max(0, Math.Min(Math.Max(0, count - 1), index)) / Columns;
            if (row < first + 1) first = row - 1;
            else if (row > first + Rows - 2) first = row - Rows + 2;
            return Math.Max(0, Math.Min(LastFirstRow(count), first));
        }

        internal float ThumbHeight(int count)
        {
            return RowCount(count) <= Rows ? GridHeight : Math.Max(36f, GridHeight * Rows / RowCount(count));
        }

        internal float ThumbTop(int first, int count)
        {
            int last = LastFirstRow(count);
            if (last == 0) return GridTop;
            return GridTop + (GridHeight - ThumbHeight(count)) * Math.Max(0, Math.Min(last, first)) / last;
        }

        internal bool ContainsScrollTrack(float x, float y)
        {
            return x >= ScrollLeft - 4f && x < ScrollLeft + ScrollWidth + 4f && y >= GridTop && y < GridTop + GridHeight;
        }

        internal bool BeginScroll(float x, float y, int first, int count)
        {
            if (LastFirstRow(count) == 0 || !ContainsScrollTrack(x, y)) return false;
            float top = ThumbTop(first, count);
            float height = ThumbHeight(count);
            grab = y >= top && y < top + height ? y - top : height * 0.5f;
            Dragging = true;
            return true;
        }

        internal int DragScroll(float y, int count)
        {
            float travel = GridHeight - ThumbHeight(count);
            if (travel <= 0f) return 0;
            return (int)Math.Floor(Math.Max(0f, Math.Min(1f, (y - GridTop - grab) / travel)) * LastFirstRow(count) + 0.5f);
        }

        internal void EndScroll()
        {
            Dragging = false;
        }

        internal void ComputeHatRects(bool hasCustomHat, out ChefGridActionRect prev, out ChefGridActionRect mid,
            out ChefGridActionRect next, out ChefGridActionRect privacy)
        {
            float arrowW = HatArrowWidth;
            float gap = HatGap;
            prev = new ChefGridActionRect(HatLeft, HatTop, arrowW, HatHeight);
            if (hasCustomHat)
            {
                float lockX = HatLeft + HatWidth - arrowW;
                float nextX = lockX - gap - arrowW;
                float midX = HatLeft + arrowW + gap;
                float midW = nextX - gap - midX;
                mid = new ChefGridActionRect(midX, HatTop, midW, HatHeight);
                next = new ChefGridActionRect(nextX, HatTop, arrowW, HatHeight);
                privacy = new ChefGridActionRect(lockX, HatTop, arrowW, HatHeight);
            }
            else
            {
                float nextX = HatLeft + HatWidth - arrowW;
                float midX = HatLeft + arrowW + gap;
                float midW = nextX - gap - midX;
                mid = new ChefGridActionRect(midX, HatTop, midW, HatHeight);
                next = new ChefGridActionRect(nextX, HatTop, arrowW, HatHeight);
                privacy = new ChefGridActionRect(0f, 0f, 0f, 0f);
            }
        }

        // 0 = previous hat, 1 = restore prefer.txt default, 2 = next hat, 3 = toggle DIY hat privacy.
        internal int HatAction(float x, float y, bool hasCustomHat = false)
        {
            ChefGridActionRect prev, mid, next, privacy;
            ComputeHatRects(hasCustomHat, out prev, out mid, out next, out privacy);
            if (prev.Contains(x, y)) return 0;
            if (mid.Contains(x, y)) return 1;
            if (next.Contains(x, y)) return 2;
            if (hasCustomHat && privacy.Contains(x, y)) return 3;
            return -1;
        }
    }
}
