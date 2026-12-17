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
            Check,
            ChevronLeft,
            ChevronRight,
            LegendRibbon,
            BackArrow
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
                case ShapeKind.Check:
                    PopulateCheck(vh, box);
                    return;
                case ShapeKind.ChevronLeft:
                    PopulateChevron(vh, box, true);
                    return;
                case ShapeKind.ChevronRight:
                    PopulateChevron(vh, box, false);
                    return;
                case ShapeKind.LegendRibbon:
                    PopulateLegendRibbon(vh, box);
                    return;
                case ShapeKind.BackArrow:
                    PopulateBackArrow(vh, box);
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

        void PopulateLegendRibbon(VertexHelper vh, Rect box)
        {
            Vector4 uv = new Vector4(0f, 0f, 1f, 1f);
            float slant = Mathf.Clamp(Radius, 0f, box.width * 0.25f);
            Vector2 bl = new Vector2(box.xMin, box.yMin);
            Vector2 tl = new Vector2(box.xMin, box.yMax);
            Vector2 tr = new Vector2(box.xMax, box.yMax);
            Vector2 br = new Vector2(box.xMax - slant, box.yMin);

            // Core ribbon quad (0..3).
            AddPoint(vh, box, uv, bl, false);
            AddPoint(vh, box, uv, tl, false);
            AddPoint(vh, box, uv, tr, false);
            AddPoint(vh, box, uv, br, false);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);

            // Antialiased 1.1px feather on top, slanted right, and bottom edges.
            Vector2 rightNormal = new Vector2(box.height, -slant).normalized * 1.1f;
            Vector2 topOuter = new Vector2(0f, 1.1f);
            Vector2 botOuter = new Vector2(0f, -1.1f);
            int baseIdx = vh.currentVertCount;
            AddPoint(vh, box, uv, tl + topOuter, true);          // +0
            AddPoint(vh, box, uv, tr + topOuter, true);          // +1
            AddPoint(vh, box, uv, tr + rightNormal, true);       // +2
            AddPoint(vh, box, uv, br + rightNormal, true);       // +3
            AddPoint(vh, box, uv, br + botOuter, true);          // +4
            AddPoint(vh, box, uv, bl + botOuter, true);          // +5

            // Top edge feather
            vh.AddTriangle(1, baseIdx + 0, baseIdx + 1);
            vh.AddTriangle(1, baseIdx + 1, 2);
            // Top-right corner join
            vh.AddTriangle(2, baseIdx + 1, baseIdx + 2);
            // Slanted right edge feather
            vh.AddTriangle(2, baseIdx + 2, baseIdx + 3);
            vh.AddTriangle(2, baseIdx + 3, 3);
            // Bottom-right corner join
            vh.AddTriangle(3, baseIdx + 3, baseIdx + 4);
            // Bottom edge feather
            vh.AddTriangle(3, baseIdx + 4, baseIdx + 5);
            vh.AddTriangle(3, baseIdx + 5, 0);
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
