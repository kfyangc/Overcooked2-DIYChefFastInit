using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    // Procedural antialiased rounded-rect, gradient, and vector-icon graphic.
    // Shares the standard UI shader with zero extra textures or stencil masks.
    internal sealed class ChefGridGraphic : MaskableGraphic
    {
        internal enum ShapeKind
        {
            Box,
            TopBox,
            Lock,
            Unlock,
            Check,
            ChevronLeft,
            ChevronRight,
            BackArrow,
            List,
            Star,
            Dice
        }

        internal ShapeKind Shape = ShapeKind.Box;
        internal float Radius;
        Color bottomColor = Color.white;
        Texture contentTexture;

        public override Texture mainTexture
        {
            get { return contentTexture != null ? contentTexture : Texture2D.whiteTexture; }
        }

        internal void Fill(Color solid)
        {
            Fill(solid, solid);
        }

        internal void Fill(Color top, Color bottom)
        {
            if (color == top && bottomColor == bottom) return;
            color = top;
            bottomColor = bottom;
            SetVerticesDirty();
        }

        internal void SetShape(ShapeKind shape)
        {
            if (Shape == shape) return;
            Shape = shape;
            SetVerticesDirty();
        }

        internal void SetTexture(Texture texture)
        {
            if (contentTexture == texture) return;
            contentTexture = texture;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect box = rectTransform.rect;
            if (box.width <= 0f || box.height <= 0f) return;

            switch (Shape)
            {
                case ShapeKind.TopBox:
                    PopulateTopRoundedBox(vh, box);
                    return;
                case ShapeKind.Lock:
                    PopulateLock(vh, box);
                    return;
                case ShapeKind.Unlock:
                    PopulateUnlock(vh, box);
                    return;
                case ShapeKind.Check:
                    PopulateCheck(vh, box);
                    return;
                case ShapeKind.ChevronLeft:
                    PopulateChevron(vh, box, true);
                    return;
                case ShapeKind.ChevronRight:
                    PopulateChevron(vh, box, false);
                    return;
                case ShapeKind.BackArrow:
                    PopulateBackArrow(vh, box);
                    return;
                case ShapeKind.List:
                    for (int i = -1; i <= 1; i++)
                    {
                        float unit = box.width / 8f;
                        float y = box.center.y + (i * 2.5f - 0.5f) * unit;
                        AddQuadRect(vh, new Rect(box.xMin, y, unit, unit), color);
                        AddQuadRect(vh, new Rect(box.xMin + 2 * unit, y, 6 * unit, unit), color);
                    }
                    return;
                case ShapeKind.Star:
                    vh.AddVert(box.center, color, Vector2.zero);
                    for (int i = 0; i < 10; i++)
                    {
                        float angle = i * Mathf.PI / 5f;
                        float radius = box.width * (i % 2 == 0 ? 0.5f : 0.255f);
                        vh.AddVert(box.center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius, color, Vector2.zero);
                    }
                    for (int i = 0; i < 10; i++) vh.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
                    return;
                case ShapeKind.Dice:
                    PopulateDice(vh, box);
                    return;
                default:
                    PopulateRoundedBox(vh, box);
                    return;
            }
        }

        Vector4 ComputeUv(Rect box)
        {
            var uv = new Vector4(0f, 0f, 1f, 1f);
            if (contentTexture == null || contentTexture.width <= 0 || contentTexture.height <= 0) return uv;
            float ratio = box.width * contentTexture.height / (box.height * contentTexture.width);
            if (ratio < 1f)
            {
                float dx = (1f - ratio) * 0.5f;
                uv.x += dx;
                uv.z -= dx;
            }
            else if (ratio > 1f)
            {
                float dy = (1f - 1f / ratio) * 0.5f;
                uv.y += dy;
                uv.w -= dy;
            }
            return uv;
        }

        void PopulateRoundedBox(VertexHelper vh, Rect box)
        {
            Vector4 uv = ComputeUv(box);
            float half = Mathf.Min(box.width, box.height) * 0.5f;
            float r = Mathf.Clamp(Radius, 0f, half);
            if (r <= 0.01f)
            {
                AddPoint(vh, box, uv, new Vector2(box.xMin, box.yMin), false);
                AddPoint(vh, box, uv, new Vector2(box.xMin, box.yMax), false);
                AddPoint(vh, box, uv, new Vector2(box.xMax, box.yMax), false);
                AddPoint(vh, box, uv, new Vector2(box.xMax, box.yMin), false);
                vh.AddTriangle(0, 1, 2);
                vh.AddTriangle(0, 2, 3);
                return;
            }

            const int steps = 36;
            Vector2 center = box.center;
            AddPoint(vh, box, uv, center, false);
            for (int i = 0; i < steps; i++)
            {
                int corner = i / 9;
                float a = (corner + (i % 9) / 8f) * Mathf.PI * 0.5f;
                Vector2 normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 p = new Vector2(
                    corner == 0 || corner == 3 ? box.xMax - r : box.xMin + r,
                    corner < 2 ? box.yMax - r : box.yMin + r) + normal * r;
                AddPoint(vh, box, uv, p, false);
                AddPoint(vh, box, uv, p + normal * 1.1f, true);
            }
            for (int i = 0; i < steps; i++)
            {
                int from = 1 + i * 2;
                int to = 1 + ((i + 1) % steps) * 2;
                vh.AddTriangle(0, to, from);
                vh.AddTriangle(from, to, to + 1);
                vh.AddTriangle(from, to + 1, from + 1);
            }
        }

        void PopulateTopRoundedBox(VertexHelper vh, Rect box)
        {
            Vector4 uv = ComputeUv(box);
            float r = Mathf.Clamp(Radius, 0f, Mathf.Min(box.width * 0.5f, box.height));
            if (r <= 0.01f)
            {
                Radius = 0f;
                PopulateRoundedBox(vh, box);
                return;
            }

            // Counter-clockwise perimeter: top-right arc (9), top-left arc (9), bottom-left (1), bottom-right (1).
            const int arcSteps = 9;
            const int total = arcSteps * 2 + 2;
            Vector2 center = box.center;
            AddPoint(vh, box, uv, center, false);

            for (int i = 0; i < arcSteps; i++)
            {
                float a = (i / 8f) * Mathf.PI * 0.5f;
                Vector2 normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 p = new Vector2(box.xMax - r, box.yMax - r) + normal * r;
                AddPoint(vh, box, uv, p, false);
                AddPoint(vh, box, uv, p + normal * 1.1f, true);
            }
            for (int i = 0; i < arcSteps; i++)
            {
                float a = (1f + i / 8f) * Mathf.PI * 0.5f;
                Vector2 normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 p = new Vector2(box.xMin + r, box.yMax - r) + normal * r;
                AddPoint(vh, box, uv, p, false);
                AddPoint(vh, box, uv, p + normal * 1.1f, true);
            }

            Vector2 bl = new Vector2(box.xMin, box.yMin);
            AddPoint(vh, box, uv, bl, false);
            AddPoint(vh, box, uv, bl + new Vector2(-0.8f, -0.8f), true);

            Vector2 br = new Vector2(box.xMax, box.yMin);
            AddPoint(vh, box, uv, br, false);
            AddPoint(vh, box, uv, br + new Vector2(0.8f, -0.8f), true);

            for (int i = 0; i < total; i++)
            {
                int from = 1 + i * 2;
                int to = 1 + ((i + 1) % total) * 2;
                vh.AddTriangle(0, to, from);
                vh.AddTriangle(from, to, to + 1);
                vh.AddTriangle(from, to + 1, from + 1);
            }
        }

        void PopulateLock(VertexHelper vh, Rect box)
        {
            float side = Mathf.Min(box.width, box.height);
            Vector2 c = box.center;

            // Rounded lock body in lower half.
            float bodyW = side * 0.64f;
            float bodyH = side * 0.46f;
            Rect body = new Rect(c.x - bodyW * 0.5f, c.y - side * 0.42f, bodyW, bodyH);
            AddQuadRect(vh, body, color);

            // Shackle arch in upper half.
            float outerR = side * 0.24f;
            float innerR = side * 0.14f;
            Vector2 archCenter = new Vector2(c.x, body.yMax + side * 0.06f);
            const int segs = 16;
            int start = vh.currentVertCount;
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.PI * i / segs;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(archCenter + dir * outerR, color, Vector2.zero);
                vh.AddVert(archCenter + dir * innerR, color, Vector2.zero);
                if (i == 0) continue;
                int idx = start + i * 2;
                vh.AddTriangle(idx - 2, idx - 1, idx);
                vh.AddTriangle(idx, idx - 1, idx + 1);
            }
            // Shackle legs down into the lock body.
            float legW = outerR - innerR;
            float legH = archCenter.y - body.yMax + side * 0.04f;
            AddQuadRect(vh, new Rect(archCenter.x - outerR, body.yMax - side * 0.02f, legW, legH), color);
            AddQuadRect(vh, new Rect(archCenter.x + innerR, body.yMax - side * 0.02f, legW, legH), color);
        }

        void PopulateUnlock(VertexHelper vh, Rect box)
        {
            float side = Mathf.Min(box.width, box.height);
            Vector2 c = box.center;

            // Rounded lock body in lower half (identical proportion to Lock).
            float bodyW = side * 0.64f;
            float bodyH = side * 0.46f;
            Rect body = new Rect(c.x - bodyW * 0.5f, c.y - side * 0.42f, bodyW, bodyH);
            AddQuadRect(vh, body, color);

            // Open shackle arch shifted right so the right leg floats above the lock body.
            float outerR = side * 0.24f;
            float innerR = side * 0.14f;
            float legW = outerR - innerR;
            Vector2 archCenter = new Vector2(c.x + side * 0.06f, body.yMax + side * 0.10f);
            const int segs = 16;
            int start = vh.currentVertCount;
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.PI * i / segs;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(archCenter + dir * outerR, color, Vector2.zero);
                vh.AddVert(archCenter + dir * innerR, color, Vector2.zero);
                if (i == 0) continue;
                int idx = start + i * 2;
                vh.AddTriangle(idx - 2, idx - 1, idx);
                vh.AddTriangle(idx, idx - 1, idx + 1);
            }
            // Only the left leg connects into the lock body; right end stays open and raised.
            float leftLegH = archCenter.y - body.yMax + side * 0.04f;
            AddQuadRect(vh, new Rect(archCenter.x - outerR, body.yMax - side * 0.02f, legW, leftLegH), color);
        }

        void PopulateCheck(VertexHelper vh, Rect box)
        {
            float side = Mathf.Min(box.width, box.height);
            Vector2 c = box.center;
            float thickness = Mathf.Max(2f, side * 0.17f);
            Vector2 p0 = c + new Vector2(-side * 0.34f, -side * 0.02f);
            Vector2 p1 = c + new Vector2(-side * 0.08f, -side * 0.28f);
            Vector2 p2 = c + new Vector2(side * 0.36f, side * 0.26f);
            AddStroke(vh, p0, p1, thickness);
            AddStroke(vh, p1, p2, thickness);
        }

        void PopulateChevron(VertexHelper vh, Rect box, bool left)
        {
            float side = Mathf.Min(box.width, box.height);
            Vector2 c = box.center;
            float thickness = Mathf.Max(2f, side * 0.16f);
            float sign = left ? -1f : 1f;
            Vector2 tip = c + new Vector2(sign * side * 0.18f, 0f);
            Vector2 top = c + new Vector2(-sign * side * 0.16f, side * 0.30f);
            Vector2 bot = c + new Vector2(-sign * side * 0.16f, -side * 0.30f);
            AddStroke(vh, top, tip, thickness);
            AddStroke(vh, tip, bot, thickness);
        }

        void PopulateBackArrow(VertexHelper vh, Rect box)
        {
            float w = box.width;
            float h = box.height;
            float cy = box.center.y;
            float headX = box.xMin + w * 0.48f;
            float neckX = box.xMin + w * 0.42f;

            // Left-pointing arrowhead triangle.
            int headStart = vh.currentVertCount;
            vh.AddVert(new Vector2(box.xMin, cy), color, Vector2.zero);
            vh.AddVert(new Vector2(headX, box.yMax), color, Vector2.zero);
            vh.AddVert(new Vector2(headX, box.yMin), color, Vector2.zero);
            vh.AddTriangle(headStart, headStart + 1, headStart + 2);

            // Gently tapered shaft matching Overcooked 2's stylized back arrow.
            int shaftStart = vh.currentVertCount;
            vh.AddVert(new Vector2(neckX, cy - h * 0.23f), color, Vector2.zero);
            vh.AddVert(new Vector2(neckX, cy + h * 0.23f), color, Vector2.zero);
            vh.AddVert(new Vector2(box.xMax, cy + h * 0.16f), color, Vector2.zero);
            vh.AddVert(new Vector2(box.xMax, cy - h * 0.16f), color, Vector2.zero);
            vh.AddTriangle(shaftStart, shaftStart + 1, shaftStart + 2);
            vh.AddTriangle(shaftStart, shaftStart + 2, shaftStart + 3);
        }

        void PopulateDice(VertexHelper vh, Rect box)
        {
            float side = Mathf.Min(box.width, box.height);
            Vector2 c = box.center;
            float outer = side * 0.86f;
            float half = outer * 0.5f;
            float border = Mathf.Max(2f, side * 0.11f);
            float left = c.x - half;
            float right = c.x + half;
            float bottom = c.y - half;
            float top = c.y + half;

            // Hollow square die frame.
            AddQuadRect(vh, new Rect(left, top - border, outer, border), color);
            AddQuadRect(vh, new Rect(left, bottom, outer, border), color);
            AddQuadRect(vh, new Rect(left, bottom + border, border, outer - border * 2f), color);
            AddQuadRect(vh, new Rect(right - border, bottom + border, border, outer - border * 2f), color);

            // Five classic pips (center + 4 corners).
            float pip = Mathf.Max(2.5f, side * 0.15f);
            float ph = pip * 0.5f;
            float offset = side * 0.21f;
            AddQuadRect(vh, new Rect(c.x - ph, c.y - ph, pip, pip), color);
            AddQuadRect(vh, new Rect(c.x - offset - ph, c.y + offset - ph, pip, pip), color);
            AddQuadRect(vh, new Rect(c.x + offset - ph, c.y + offset - ph, pip, pip), color);
            AddQuadRect(vh, new Rect(c.x - offset - ph, c.y - offset - ph, pip, pip), color);
            AddQuadRect(vh, new Rect(c.x + offset - ph, c.y - offset - ph, pip, pip), color);
        }

        void AddStroke(VertexHelper vh, Vector2 a, Vector2 b, float thickness)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 normal = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            Vector2 cap = dir * (thickness * 0.25f);
            Vector2 a0 = a - cap;
            Vector2 b0 = b + cap;
            int start = vh.currentVertCount;
            vh.AddVert(a0 - normal, color, Vector2.zero);
            vh.AddVert(a0 + normal, color, Vector2.zero);
            vh.AddVert(b0 + normal, color, Vector2.zero);
            vh.AddVert(b0 - normal, color, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        static void AddQuadRect(VertexHelper vh, Rect r, Color tint)
        {
            int start = vh.currentVertCount;
            vh.AddVert(new Vector2(r.xMin, r.yMin), tint, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, r.yMax), tint, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMax), tint, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMin), tint, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        void AddPoint(VertexHelper vh, Rect box, Vector4 uv, Vector2 point, bool edge)
        {
            float x = Mathf.Clamp01((point.x - box.xMin) / box.width);
            float y = Mathf.Clamp01((point.y - box.yMin) / box.height);
            Color tint = Color.Lerp(bottomColor, color, y);
            if (edge) tint.a = 0f;
            vh.AddVert(point, tint, new Vector2(Mathf.Lerp(uv.x, uv.z, x), Mathf.Lerp(uv.y, uv.w, y)));
        }
    }
}
