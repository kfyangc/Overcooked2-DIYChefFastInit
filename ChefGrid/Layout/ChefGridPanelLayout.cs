using System;

namespace OC2DIYChef
{
    public enum ChefGridDensity
    {
        Comfortable = 0,
        Compact = 1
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
        internal const float BoardLeft = 48f, BoardTop = 56f, BoardWidth = 1824f, BoardHeight = 888f;
        internal const float ContentLeft = 84f, ContentTop = 158f, ContentRight = 1836f, ContentBottom = 908f;
        internal const float ScrollWidth = 12f;
        internal static readonly ChefGridActionRect Back = new ChefGridActionRect(0f, 966f, 420f, 76f);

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

        internal readonly ChefGridActionRect Confirm;

        internal bool Dragging { get; private set; }
        float grab;

        internal ChefGridPanelLayout(int index, int count, ChefGridDensity density = ChefGridDensity.Comfortable)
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

                if (density == ChefGridDensity.Compact)
                {
                    Columns = 9;
                    Rows = 6;
                    Side = 114f;
                    Gap = 12f;
                }
                else
                {
                    Columns = 9;
                    Rows = 5;
                    Side = 124f;
                    Gap = 14f;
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

                PreviewSize = 320f;
                PreviewWidth = PreviewSize;
                PreviewHeight = PreviewSize;
                PreviewLeft = CardLeft + (CardWidth - PreviewSize) * 0.5f;
                PreviewTop = CardTop + HeaderHeight + 18f;

                NameTop = PreviewTop + PreviewSize + 12f;
                NameHeight = 46f;

                MetaTop = NameTop + NameHeight + 8f;
                MetaHeight = 34f;
                KindLeft = DetailTextLeft;
                KindWidth = 196f;
                PositionLeft = KindLeft + KindWidth + 12f;
                PositionWidth = DetailTextLeft + DetailTextWidth - PositionLeft;

                DividerLeft = DetailTextLeft;
                DividerTop = MetaTop + MetaHeight + 12f;
                DividerWidth = DetailTextWidth;

                HatLeft = DetailTextLeft;
                HatTop = DividerTop + 14f;
                HatWidth = DetailTextWidth;
                HatHeight = 52f;
                HatArrowWidth = 48f;
                HatGap = 6f;

                HintTop = HatTop + HatHeight + 8f;
                HintHeight = 28f;

                Confirm = new ChefGridActionRect(DetailTextLeft, CardTop + CardHeight - 24f - 72f, DetailTextWidth, 72f);
            }
            else
            {
                const float cardGap = 12f;
                const float multiLeft = 68f;
                const float multiRight = 1852f;
                const float multiTop = 146f;
                const float multiBottom = 922f;
                float totalWidth = multiRight - multiLeft;
                CardWidth = (totalWidth - cardGap * (count - 1)) / count;
                CardLeft = multiLeft + index * (CardWidth + cardGap);
                CardTop = multiTop;
                CardHeight = multiBottom - multiTop;
                HeaderHeight = 46f;

                Left = CardLeft;
                Top = CardTop;
                Width = CardWidth;
                Height = CardHeight;

                Rows = 3;
                Side = 124f;
                Gap = count == 2 ? 10f : 8f;
                Columns = count == 2 ? 6 : count == 3 ? 4 : 3;

                float scrollGap = count == 2 ? 10f : 8f;
                float totalGridBlock = GridWidth + scrollGap + ScrollWidth;
                GridLeft = CardLeft + (CardWidth - totalGridBlock) * 0.5f;
                GridTop = CardTop + HeaderHeight + 12f;
                ScrollLeft = GridLeft + GridWidth + scrollGap;

                float pad = count == 4 ? 12f : 16f;
                DividerLeft = CardLeft + pad;
                DividerTop = GridTop + GridHeight + 12f;
                DividerWidth = CardWidth - pad * 2f;

                float detailZoneTop = DividerTop + 12f;
                float detailZoneBottom = CardTop + CardHeight - 14f;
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

                PreviewWidth = count == 2 ? 270f : count == 3 ? 236f : 196f;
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
                KindWidth = count == 2 ? 156f : Math.Min(DetailTextWidth * 0.56f, 164f);
                PositionLeft = KindLeft + KindWidth + 6f;
                PositionWidth = DetailTextLeft + DetailTextWidth - PositionLeft;

                HatLeft = DetailTextLeft;
                HatTop = MetaTop + MetaHeight + hatTopGap;
                HatWidth = DetailTextWidth;
                HatArrowWidth = count == 2 ? 44f : count == 3 ? 38f : 34f;
                HatGap = count == 4 ? 4f : 6f;

                HintTop = HatTop + HatHeight + hintTopGap;
                Confirm = new ChefGridActionRect(DetailTextLeft, HintTop + HintHeight + confirmTopGap, DetailTextWidth, confirmHeight);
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

        // 0 = previous hat, 1 = restore prefer.txt default, 2 = next hat.
        internal int HatAction(float x, float y)
        {
            if (x >= HatLeft && x < HatLeft + HatWidth && y >= HatTop && y < HatTop + HatHeight)
            {
                if (x < HatLeft + HatArrowWidth) return 0;
                if (x >= HatLeft + HatWidth - HatArrowWidth) return 2;
                float midLeft = HatLeft + HatArrowWidth + HatGap;
                float midRight = HatLeft + HatWidth - HatArrowWidth - HatGap;
                if (x >= midLeft && x < midRight) return 1;
            }
            return -1;
        }
    }
}
