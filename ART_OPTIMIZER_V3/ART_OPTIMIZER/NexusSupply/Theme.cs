using System.Drawing.Drawing2D;

namespace NexusSupply;

// ───────── CORES, PALETAS E AJUDANTES VISUAIS ─────────
// Identidade futurista dark glass com neon dinâmico, banners temáticos por módulo,
// chanfros, brilhos radiais, shimmer e anéis animados.
internal static class Theme
{
    // fundos base
    public static readonly Color Bg = Color.FromArgb(7, 9, 14);
    public static readonly Color Bg2 = Color.FromArgb(14, 17, 26);
    public static readonly Color Panel = Color.FromArgb(12, 14, 21);     // topbar / sidebar
    public static readonly Color Panel2 = Color.FromArgb(18, 21, 31);    // cards elevados
    public static readonly Color CardBg = Color.FromArgb(15, 18, 26);
    public static readonly Color Input = Color.FromArgb(11, 13, 19);

    // texto
    public static readonly Color Text = Color.FromArgb(244, 247, 255);
    public static readonly Color Muted = Color.FromArgb(154, 165, 188);
    public static readonly Color Dim = Color.FromArgb(94, 104, 126);

    // estados semânticos
    public static readonly Color Red = Color.FromArgb(255, 52, 78);
    public static readonly Color Green = Color.FromArgb(46, 214, 134);
    public static readonly Color Gold = Color.FromArgb(255, 194, 68);
    public static readonly Color Ember = Color.FromArgb(255, 96, 68);
    public static readonly Color Cyan = Color.FromArgb(36, 210, 255);
    public static readonly Color Magenta = Color.FromArgb(224, 72, 232);
    public static readonly Color Blue = Color.FromArgb(56, 168, 255);
    public static readonly Color Purple = Color.FromArgb(136, 84, 255);
    public static readonly Color Teal = Color.FromArgb(28, 178, 170);
    public static readonly Color Orange = Color.FromArgb(240, 124, 48);

    // glass simulado
    public static Color Glass => Color.FromArgb(34, 22, 28, 42);
    public static Color GlassHi => Color.FromArgb(58, 255, 255, 255);
    public static Color GlassBorder => Color.FromArgb(80, 130, 160, 210);

    public static Font Font(float px, bool bold = false) =>
        new("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    public static Font Font(float px, bool bold, float scale) =>
        new("Segoe UI", Math.Max(8f, px * scale), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    public static Font MonoFont(float px, bool bold = false, float scale = 1f) =>
        new("Consolas", Math.Max(8f, px * scale), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0.5f || r.Height <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Retângulo futurista com cantos chanfrados (usado no modal CARREGANDO/CONCLUÍDO)
    public static GraphicsPath Chamfered(RectangleF r, float cut = 14f)
    {
        var path = new GraphicsPath();
        float c = Math.Min(cut, Math.Min(r.Width, r.Height) * 0.35f);
        path.AddPolygon(new[]
        {
            new PointF(r.X + c, r.Y),
            new PointF(r.Right - c, r.Y),
            new PointF(r.Right, r.Y + c),
            new PointF(r.Right, r.Bottom - c),
            new PointF(r.Right - c, r.Bottom),
            new PointF(r.X + c, r.Bottom),
            new PointF(r.X, r.Bottom - c),
            new PointF(r.X, r.Y + c),
        });
        return path;
    }

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    public static Color Alpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c);

    public static float EaseOutCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    public static float EaseInOutCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3) / 2f;
    }

    public static void RadialGlow(Graphics g, RectangleF r, Color c, int alpha)
    {
        if (r.Width < 2 || r.Height < 2 || alpha <= 0) return;
        using var path = new GraphicsPath();
        path.AddEllipse(r);
        using var brush = new PathGradientBrush(path)
        {
            CenterColor = Alpha(c, Math.Clamp(alpha, 0, 255)),
            SurroundColors = new[] { Alpha(c, 0) }
        };
        g.FillPath(brush, path);
    }

    public static void SoftGlow(Graphics g, RectangleF r, Color c, int alpha, int layers = 6)
    {
        if (alpha <= 0 || r.Width < 2 || r.Height < 2) return;
        int a = Math.Max(1, alpha * 13 / (layers * 10));
        for (int i = 0; i < layers; i++)
        {
            float k = 1f - i / (float)layers;
            float w = r.Width * k, h = r.Height * k;
            using var b = new SolidBrush(Alpha(c, a));
            g.FillEllipse(b, r.X + (r.Width - w) / 2f, r.Y + (r.Height - h) / 2f, w, h);
        }
    }

    public static void GlassFill(Graphics g, RectangleF r, float radius, Color tint, int alpha = 38)
    {
        if (r.Width < 2 || r.Height < 2) return;
        using var path = Rounded(r, radius);
        using (var fill = new SolidBrush(Color.FromArgb(Math.Clamp(alpha, 0, 255), tint))) g.FillPath(fill, path);
        using (var hi = new SolidBrush(Color.FromArgb(Math.Clamp((int)(alpha * .7f), 0, 255), Color.White)))
            g.FillPath(hi, Rounded(new RectangleF(r.X, r.Y, r.Width, r.Height * .45f), radius));
        using (var edge = new Pen(Color.FromArgb(70, 255, 255, 255), 1f)) g.DrawPath(edge, path);
    }

    public static void Shimmer(Graphics g, RectangleF r, float radius, Color c, float time)
    {
        if (r.Width < 4 || r.Height < 4) return;
        using var path = Rounded(r, radius);
        using var brush = new LinearGradientBrush(r, Color.Transparent, Color.Transparent, (time * 65f) % 360f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = new[] { 0f, .42f, .5f, .58f, 1f },
                Colors = new[] { Alpha(c, 0), Alpha(c, 0), Alpha(c, 210), Alpha(c, 0), Alpha(c, 0) }
            }
        };
        using var pen = new Pen(brush, 1.8f);
        g.DrawPath(pen, path);
    }

    public static void Spinner(Graphics g, RectangleF r, Color c, float time, float thickness = 3.5f)
    {
        using (var track = new Pen(Color.FromArgb(42, 255, 255, 255), thickness)) g.DrawEllipse(track, r);
        float sweep = 105f;
        float start = (time * 300f) % 360f;
        using (var pen = new Pen(c, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pen, r, start, sweep);
        SoftGlow(g, RectangleF.Inflate(r, 5, 5), c, 55, 3);
    }

    public static void ProgressRing(Graphics g, RectangleF r, float t, Color c, float thickness = 6f, bool glow = true, float spinOffset = 0f)
    {
        t = Math.Clamp(t, 0f, 1f);
        using (var track = new Pen(Color.FromArgb(36, 255, 255, 255), thickness)) g.DrawEllipse(track, r);
        if (glow) SoftGlow(g, RectangleF.Inflate(r, 10, 10), c, 55, 4);
        if (t > 0.005f)
        {
            using var pen = new Pen(c, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(pen, r, -90f, 360f * t);
        }
        using var accentArc = new Pen(Alpha(Mix(c, Color.White, .35f), 110), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(accentArc, RectangleF.Inflate(r, 8, 8), spinOffset, 60f);
    }

    public static int DaysToChristmas()
    {
        DateTime today = DateTime.Today, xmas = new(today.Year, 12, 25);
        if (today > xmas) xmas = xmas.AddYears(1);
        return (xmas - today).Days;
    }
}
