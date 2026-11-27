using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Chess
{
    // Real 3D rendering of the pieces (no image files), done with a small ray tracer.
    // The camera looks at the piece slightly from above, like a player sitting at the board.
    // Pawn, rook, bishop, queen and king are solids of revolution ("turned on a lathe") plus a few
    // spheres and rods. The knight's head is its glyph shape "inflated" into 3D, standing on a turned foot.
    // Light: sky/ground ambient, a key light from the upper left, a fill light, glossy highlights and rim light.
    public static class Render3D
    {
        // ---------- shapes (y = 0 top, 1 bottom; x = 0 is the axis; z towards the viewer) ----------

        abstract class Shape
        {
            public abstract bool Inside(float x, float y, float z);
            public abstract void Normal(float x, float y, float z, out float nx, out float ny, out float nz);
        }

        class Lathe : Shape
        {
            const int N = 1200;
            readonly float y0, y1;
            readonly float[] radius = new float[N + 1], slope = new float[N + 1];
            public Func<float, float, float, bool> Cut; // optional: cut away parts (rook battlements), args: x, y, z

            public Lathe(params float[] pts)
            {
                int n = pts.Length / 2;
                float[] ys = new float[n], rs = new float[n];
                for (int i = 0; i < n; i++) { ys[i] = pts[2 * i]; rs[i] = pts[2 * i + 1]; }
                y0 = ys[0]; y1 = ys[n - 1];
                for (int k = 0; k <= N; k++) radius[k] = Spline(ys, rs, y0 + (y1 - y0) * k / N);
                for (int k = 0; k <= N; k++)
                {
                    int a = Math.Max(0, k - 2), b = Math.Min(N, k + 2);
                    slope[k] = (radius[b] - radius[a]) / ((y1 - y0) * (b - a) / N);
                }
            }

            static float Spline(float[] ys, float[] rs, float y)
            {
                int i = 0;
                while (i < ys.Length - 2 && y > ys[i + 1]) i++;
                float t = Math.Max(0, Math.Min(1, (y - ys[i]) / Math.Max(1e-6f, ys[i + 1] - ys[i])));
                float p0 = rs[Math.Max(0, i - 1)], p1 = rs[i], p2 = rs[i + 1], p3 = rs[Math.Min(rs.Length - 1, i + 2)];
                float t2 = t * t, t3 = t2 * t;
                return 0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
            }

            int Index(float y) { return (int)((y - y0) / (y1 - y0) * N + 0.5f); }

            public float MaxRadius
            {
                get { float m = 0; foreach (float r in radius) m = Math.Max(m, r); return m; }
            }

            public override bool Inside(float x, float y, float z)
            {
                if (y < y0 || y > y1) return false;
                float r = radius[Index(y)];
                float rho2 = x * x + z * z;
                if (r <= 0 || rho2 >= r * r) return false;
                if (Cut != null && Cut(x, y, z)) return false;
                return true;
            }

            public override void Normal(float x, float y, float z, out float nx, out float ny, out float nz)
            {
                int k = Math.Max(0, Math.Min(N, Index(y)));
                float rho = (float)Math.Sqrt(x * x + z * z) + 1e-6f;
                // flat top (e.g. rook) when the point is near the upper end and well inside
                if (y - y0 < 0.004f && rho < radius[k] * 0.97f) { nx = 0; ny = -1; nz = 0; return; }
                nx = x / rho; ny = -slope[k]; nz = z / rho;
                float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= l; ny /= l; nz /= l;
            }
        }

        class Sphere : Shape
        {
            readonly float cx, cy, r;
            public Sphere(float cx, float cy, float r) { this.cx = cx; this.cy = cy; this.r = r; }
            public override bool Inside(float x, float y, float z)
            {
                float dx = x - cx, dy = y - cy;
                return dx * dx + dy * dy + z * z < r * r;
            }
            public override void Normal(float x, float y, float z, out float nx, out float ny, out float nz)
            {
                float dx = x - cx, dy = y - cy, l = (float)Math.Sqrt(dx * dx + dy * dy + z * z) + 1e-6f;
                nx = dx / l; ny = dy / l; nz = z / l;
            }
        }

        // horizontal rod along x (arm of the king's cross)
        class Rod : Shape
        {
            readonly float cy, half, r;
            public Rod(float cy, float half, float r) { this.cy = cy; this.half = half; this.r = r; }
            public override bool Inside(float x, float y, float z)
            {
                float dy = y - cy;
                return Math.Abs(x) < half && dy * dy + z * z < r * r;
            }
            public override void Normal(float x, float y, float z, out float nx, out float ny, out float nz)
            {
                float dy = y - cy, l = (float)Math.Sqrt(dy * dy + z * z) + 1e-6f;
                nx = Math.Abs(x) > half - r * 0.5f ? Math.Sign(x) * 0.6f : 0; ny = dy / l; nz = z / l;
                float n = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= n; ny /= n; nz /= n;
            }
        }

        static Lathe Foot()
        {
            return new Lathe(0.80f, 0.20f, 0.85f, 0.25f, 0.885f, 0.27f, 0.925f, 0.28f, 0.965f, 0.27f, 1.0f, 0.245f);
        }

        static List<Shape> Build(int type)
        {
            List<Shape> s = new List<Shape>();
            switch (type)
            {
                case Rules.P:
                    s.Add(new Sphere(0, 0.25f, 0.135f));
                    s.Add(new Lathe(0.36f, 0.06f, 0.40f, 0.155f, 0.43f, 0.155f, 0.46f, 0.08f, 0.56f, 0.10f, 0.68f, 0.15f, 0.78f, 0.20f, 0.82f, 0.21f));
                    break;
                case Rules.R:
                    Lathe tower = new Lathe(0.05f, 0.21f, 0.17f, 0.21f, 0.20f, 0.17f, 0.24f, 0.15f, 0.40f, 0.145f, 0.58f, 0.155f, 0.72f, 0.19f, 0.81f, 0.22f);
                    // battlements: four notches around the top ring
                    tower.Cut = delegate(float x, float y, float z)
                    {
                        if (y > 0.115f) return false;
                        double ang = Math.Atan2(x, z) + Math.PI / 4;           // notch centred in front
                        double m = ang - Math.Floor(ang / (Math.PI / 2)) * (Math.PI / 2);
                        return Math.Abs(m - Math.PI / 4) < 0.3;
                    };
                    s.Add(tower);
                    break;
                case Rules.B:
                    s.Add(new Sphere(0, 0.075f, 0.045f));
                    s.Add(new Lathe(0.10f, 0.03f, 0.14f, 0.10f, 0.21f, 0.145f, 0.29f, 0.135f, 0.35f, 0.09f, 0.38f, 0.05f));
                    s.Add(new Lathe(0.37f, 0.06f, 0.40f, 0.14f, 0.43f, 0.14f, 0.46f, 0.075f, 0.58f, 0.095f, 0.70f, 0.14f, 0.78f, 0.19f, 0.82f, 0.21f));
                    break;
                case Rules.Q:
                    s.Add(new Sphere(0, 0.06f, 0.05f));
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        s.Add(new SphereZ((float)Math.Sin(a) * 0.16f, 0.12f, (float)Math.Cos(a) * 0.16f, 0.035f));
                    }
                    s.Add(new Lathe(0.11f, 0.11f, 0.16f, 0.175f, 0.20f, 0.17f, 0.26f, 0.14f, 0.33f, 0.10f, 0.37f, 0.09f));
                    s.Add(new Lathe(0.36f, 0.08f, 0.39f, 0.16f, 0.42f, 0.16f, 0.45f, 0.09f, 0.58f, 0.105f, 0.70f, 0.15f, 0.78f, 0.20f, 0.82f, 0.22f));
                    break;
                case Rules.K:
                    s.Add(new Lathe(0.0f, 0.032f, 0.02f, 0.034f, 0.15f, 0.034f, 0.17f, 0.03f));
                    s.Add(new Rod(0.065f, 0.085f, 0.032f));
                    s.Add(new Lathe(0.14f, 0.09f, 0.18f, 0.175f, 0.22f, 0.175f, 0.28f, 0.145f, 0.34f, 0.105f, 0.38f, 0.095f));
                    s.Add(new Lathe(0.37f, 0.085f, 0.40f, 0.165f, 0.43f, 0.165f, 0.46f, 0.095f, 0.58f, 0.11f, 0.70f, 0.155f, 0.78f, 0.205f, 0.82f, 0.225f));
                    break;
            }
            s.Add(Foot());
            return s;
        }

        // sphere that is not on the axis (queen's crown points)
        class SphereZ : Shape
        {
            readonly float cx, cy, cz, r;
            public SphereZ(float cx, float cy, float cz, float r) { this.cx = cx; this.cy = cy; this.cz = cz; this.r = r; }
            public override bool Inside(float x, float y, float z)
            {
                float dx = x - cx, dy = y - cy, dz = z - cz;
                return dx * dx + dy * dy + dz * dz < r * r;
            }
            public override void Normal(float x, float y, float z, out float nx, out float ny, out float nz)
            {
                float dx = x - cx, dy = y - cy, dz = z - cz, l = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) + 1e-6f;
                nx = dx / l; ny = dy / l; nz = dz / l;
            }
        }

        // ---------- camera and light ----------

        const float Tilt = 0.40f; // radians the camera looks down (about 23 degrees)
        static readonly float Dy = (float)Math.Sin(Tilt), Dz = -(float)Math.Cos(Tilt); // view direction (0, Dy, Dz)
        static readonly float Uy = -(float)Math.Cos(Tilt), Uz = -(float)Math.Sin(Tilt); // screen "up" in the scene
        static readonly float[] Key = Norm(-0.55f, -0.75f, 0.45f), Fill = Norm(0.7f, -0.2f, 0.5f);

        static float[] Norm(float x, float y, float z)
        {
            float l = (float)Math.Sqrt(x * x + y * y + z * z);
            return new[] { x / l, y / l, z / l };
        }

        static int Shade(Color c, float nx, float ny, float nz, float occlusion)
        {
            float vx = 0, vy = -Dy, vz = -Dz; // towards the camera
            float sky = (1 - ny) * 0.5f;      // ny < 0 faces up
            float amb = 0.10f + 0.24f * sky;
            float key = Math.Max(0, nx * Key[0] + ny * Key[1] + nz * Key[2]);
            float fill = Math.Max(0, nx * Fill[0] + ny * Fill[1] + nz * Fill[2]);
            float hx = Key[0] + vx, hy = Key[1] + vy, hz = Key[2] + vz, hl = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
            float nh = Math.Max(0, (nx * hx + ny * hy + nz * hz) / hl);
            float spec = (float)Math.Pow(nh, 55) * 1.1f + (float)Math.Pow(nh, 8) * 0.16f;
            float nv = Math.Max(0, nx * vx + ny * vy + nz * vz);
            float fresnel = (float)Math.Pow(1 - nv, 4) * 0.35f;
            float light = (amb + 0.95f * key + 0.16f * fill) * occlusion;
            float add = 255 * (spec + fresnel * sky);
            return (255 << 24) | (Clamp(c.R * light + add) << 16) | (Clamp(c.G * light + add) << 8) | Clamp(c.B * light + add * 0.95f);
        }

        static int Clamp(float v) { return v < 0 ? 0 : v > 255 ? 255 : (int)v; }

        // ---------- rendering + cache ----------

        const int Res = 220; // every piece is rendered once at this size and scaled when drawn
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly object sync = new object();

        static Bitmap Get(int type, Color color)
        {
            string key = type + "|" + color.ToArgb();
            lock (sync)
            {
                Bitmap b;
                if (!cache.TryGetValue(key, out b))
                {
                    b = Render(type, color);
                    cache[key] = b;
                }
                return b;
            }
        }

        // Renders all pieces of a color pair in the background, so the first board paint is quick
        public static void Warmup(Color white, Color black)
        {
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                for (int type = 1; type <= 6; type++) { Get(type, white); Get(type, black); }
            });
            t.IsBackground = true;
            t.Priority = System.Threading.ThreadPriority.BelowNormal;
            t.Start();
        }

        public static void Draw(Graphics g, sbyte v, RectangleF rect, Color whiteColor, Color blackColor)
        {
            int type = Math.Abs((int)v);
            Bitmap bmp = Get(type, v > 0 ? whiteColor : blackColor);
            float s = Math.Min(rect.Width, rect.Height);
            float cx = rect.X + rect.Width / 2, by = rect.Y + rect.Height / 2 + s * 0.4f;
            using (GraphicsPath e = new GraphicsPath())
            {
                e.AddEllipse(cx - s * 0.32f, by - s * 0.07f, s * 0.66f, s * 0.15f);
                using (PathGradientBrush pg = new PathGradientBrush(e))
                {
                    pg.CenterColor = Color.FromArgb(130, 0, 0, 0);
                    pg.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                    g.FillPath(pg, e);
                }
            }
            InterpolationMode old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(bmp, new RectangleF(rect.X + (rect.Width - s) / 2, rect.Y + (rect.Height - s) / 2, s, s));
            g.InterpolationMode = old;
        }

        // Screen pixel -> point in the scene: the piece spans 86% of the image height
        const float Top = 0.05f, Height = 0.88f;

        static Bitmap Render(int type, Color color)
        {
            int S = Res;
            int[] px = new int[S * S];
            List<Shape> shapes = type == Rules.N ? new List<Shape> { Foot() } : Build(type);
            float maxR = 0.3f;
            // centre of the piece in the scene, so that it fits the picture when seen from above
            float cy = 0.52f;

            for (int py = 0; py < S; py++)
                for (int qx = 0; qx < S; qx++)
                {
                    float sx = ((qx + 0.5f) / S - 0.5f) / Height;
                    float sy = ((py + 0.5f) / S - 0.5f) / Height;
                    // ray origin on a plane in front of the piece
                    float ox = sx, oy = cy - sy * Uy - 2f * Dy, oz = -sy * Uz - 2f * Dz;
                    // only march where the ray passes through the cylinder |z| <= maxR
                    float t0 = (oz - maxR) / -Dz, t1 = (oz + maxR) / -Dz;
                    if (Math.Abs(sx) > maxR) continue;
                    const float step = 0.006f;
                    float hitT = -1;
                    Shape hit = null;
                    for (float t = t0; t <= t1; t += step)
                    {
                        float x = ox, y = oy + t * Dy, z = oz + t * Dz;
                        if (y < -0.05f || y > 1.01f) continue;
                        foreach (Shape sh in shapes)
                            if (sh.Inside(x, y, z)) { hit = sh; hitT = t; break; }
                        if (hit != null) break;
                    }
                    if (hit == null) continue;
                    // refine the surface position
                    float lo = hitT - step, hi = hitT;
                    for (int k = 0; k < 10; k++)
                    {
                        float mid = (lo + hi) / 2;
                        if (hit.Inside(ox, oy + mid * Dy, oz + mid * Dz)) hi = mid; else lo = mid;
                    }
                    float hx = ox, hy = oy + hi * Dy, hz = oz + hi * Dz;
                    float nx, ny, nz;
                    hit.Normal(hx, hy, hz, out nx, out ny, out nz);
                    float occ = 1 - Math.Max(0, hy - 0.93f) * 4f;
                    px[py * S + qx] = Shade(color, nx, ny, nz, occ);
                }

            if (type == Rules.N) RenderKnightBody(px, S, color);

            Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            bmp.UnlockBits(d);
            return bmp;
        }

        // The knight's head and body: its glyph silhouette, "inflated" into 3D, standing on the foot
        static void RenderKnightBody(int[] px, int S, Color color)
        {
            bool[] inside = new bool[S * S];
            using (Bitmap m = new Bitmap(S, S, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(m))
                using (GraphicsPath glyph = Gfx.GlyphPath(Gfx.Solid[4], new RectangleF(0, 0, S, S), FillMode.Winding))
                {
                    RectangleF gb = glyph.GetBounds();
                    float top = S * 0.04f, bottom = S * 0.80f;
                    float scale = (bottom - top) / gb.Height;
                    using (Matrix mx = new Matrix())
                    {
                        mx.Translate(S / 2f, top);
                        mx.Scale(scale, scale);
                        mx.Translate(-(gb.X + gb.Width / 2), -gb.Y);
                        glyph.Transform(mx);
                    }
                    g.Clear(Color.Transparent);
                    using (GraphicsPathIterator it = new GraphicsPathIterator(glyph))
                    using (GraphicsPath sub = new GraphicsPath())
                    {
                        bool closed;
                        while (it.NextSubpath(sub, out closed) > 0) { g.FillPath(Brushes.White, sub); sub.Reset(); }
                    }
                }
                BitmapData d = m.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] a = new int[S * S];
                Marshal.Copy(d.Scan0, a, 0, a.Length);
                m.UnlockBits(d);
                for (int i = 0; i < a.Length; i++) inside[i] = ((a[i] >> 24) & 0xFF) > 127;
            }

            float[] dist = new float[S * S];
            for (int i = 0; i < dist.Length; i++) dist[i] = inside[i] ? 1e9f : 0;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int i = y * S + x;
                    if (dist[i] == 0) continue;
                    float v = dist[i];
                    if (x > 0) v = Math.Min(v, dist[i - 1] + 1);
                    if (y > 0) v = Math.Min(v, dist[i - S] + 1);
                    if (x > 0 && y > 0) v = Math.Min(v, dist[i - S - 1] + 1.414f);
                    if (x < S - 1 && y > 0) v = Math.Min(v, dist[i - S + 1] + 1.414f);
                    dist[i] = v;
                }
            for (int y = S - 1; y >= 0; y--)
                for (int x = S - 1; x >= 0; x--)
                {
                    int i = y * S + x;
                    if (dist[i] == 0) continue;
                    float v = dist[i];
                    if (x < S - 1) v = Math.Min(v, dist[i + 1] + 1);
                    if (y < S - 1) v = Math.Min(v, dist[i + S] + 1);
                    if (x < S - 1 && y < S - 1) v = Math.Min(v, dist[i + S + 1] + 1.414f);
                    if (x > 0 && y < S - 1) v = Math.Min(v, dist[i + S - 1] + 1.414f);
                    dist[i] = v;
                }

            float D = S * 0.1f;
            float[] hgt = new float[S * S];
            for (int i = 0; i < hgt.Length; i++)
            {
                if (!inside[i]) continue;
                float t = Math.Min(1, dist[i] / D);
                hgt[i] = D * (float)Math.Sqrt(1 - (1 - t) * (1 - t));
            }
            for (int y = 1; y < S - 1; y++)
                for (int x = 1; x < S - 1; x++)
                {
                    int i = y * S + x;
                    if (!inside[i]) continue;
                    // keep the foot in front where it covers the body
                    if (px[i] != 0 && y > S * 0.72f) continue;
                    float gx = (hgt[i + 1] - hgt[i - 1]) * 0.5f, gy = (hgt[i + S] - hgt[i - S]) * 0.5f;
                    float nx = -gx, ny = -gy, nz = 1;
                    float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    px[i] = Shade(color, nx / l, ny / l, nz / l, 1);
                }
        }
    }
}
