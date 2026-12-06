#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Timer = System.Windows.Forms.Timer;

namespace NexusSupply;

// ───────── ÁUDIO FUTURISTA SUTIL (SEM ARQUIVOS EXTERNOS) ─────────
internal static class SoundFx
{
    public static bool Enabled { get; set; } = true;

    private static readonly byte[] ClickWav = BuildChime(new[] { (660f, 0.035f, 0.14f) });
    private static readonly byte[] StartWav = BuildChime(new[] { (523.25f, 0.055f, 0.16f), (659.25f, 0.07f, 0.16f) });
    private static readonly byte[] DoneWav = BuildChime(new[] { (587.33f, 0.06f, 0.16f), (783.99f, 0.07f, 0.18f), (1046.5f, 0.12f, 0.16f) });
    private static readonly byte[] WarnWav = BuildChime(new[] { (440f, 0.07f, 0.16f), (370f, 0.09f, 0.16f) });

    public static void Click() => Play(ClickWav);
    public static void Start() => Play(StartWav);
    public static void Done() => Play(DoneWav);
    public static void Warn() => Play(WarnWav);

    private static void Play(byte[] wav)
    {
        if (!Enabled) return;
        try { Native.PlaySound(wav, IntPtr.Zero, 0x0005); } // SND_MEMORY | SND_ASYNC
        catch (Exception) { }
    }

    private static byte[] BuildChime((float Freq, float Sec, float Vol)[] notes)
    {
        const int rate = 22050;
        int totalSamples = 0;
        foreach (var n in notes) totalSamples += (int)(rate * n.Sec);
        int dataBytes = totalSamples * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms);

        bw.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        bw.Write(36 + dataBytes);
        bw.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
        bw.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(rate);
        bw.Write(rate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        bw.Write(dataBytes);

        foreach (var (freq, sec, vol) in notes)
        {
            int count = (int)(rate * sec);
            for (int i = 0; i < count; i++)
            {
                float env = (float)Math.Sin(Math.PI * i / count);
                float sample = (float)Math.Sin(2.0 * Math.PI * freq * i / rate) * env * vol;
                bw.Write((short)(sample * short.MaxValue));
            }
        }
        return ms.ToArray();
    }
}

// ───────── ÍCONES VETORIAIS ─────────
internal static class Icons
{
    private static Pen P(Color c, float w) =>
        new(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    public static void User(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawEllipse(pen, cx - s * .22f, cy - s * .5f, s * .44f, s * .44f);
        g.DrawArc(pen, cx - s * .42f, cy + s * .02f, s * .84f, s * .8f, 200, 140);
    }

    public static void Lock(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        using (var body = Theme.Rounded(new RectangleF(cx - s * .36f, cy - s * .05f, s * .72f, s * .5f), s * .1f))
            g.DrawPath(pen, body);
        g.DrawArc(pen, cx - s * .22f, cy - s * .48f, s * .44f, s * .8f, 180, 180);
        using var dot = new SolidBrush(c);
        g.FillEllipse(dot, cx - s * .06f, cy + s * .14f, s * .12f, s * .12f);
    }

    public static void Key(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawEllipse(pen, cx - s * .46f, cy - s * .2f, s * .4f, s * .4f);
        g.DrawLine(pen, cx - s * .06f, cy, cx + s * .46f, cy);
        g.DrawLine(pen, cx + s * .3f, cy, cx + s * .3f, cy + s * .2f);
        g.DrawLine(pen, cx + s * .44f, cy, cx + s * .44f, cy + s * .16f);
    }

    public static void Eye(Graphics g, float cx, float cy, float s, Color c, bool slashed)
    {
        using var pen = P(c, 1.8f);
        g.DrawBezier(pen, cx - s * .5f, cy, cx - s * .22f, cy - s * .46f, cx + s * .22f, cy - s * .46f, cx + s * .5f, cy);
        g.DrawBezier(pen, cx - s * .5f, cy, cx - s * .22f, cy + s * .46f, cx + s * .22f, cy + s * .46f, cx + s * .5f, cy);
        g.DrawEllipse(pen, cx - s * .14f, cy - s * .14f, s * .28f, s * .28f);
        if (slashed) g.DrawLine(pen, cx - s * .4f, cy - s * .42f, cx + s * .4f, cy + s * .42f);
    }

    public static void Login(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.9f);
        g.DrawLines(pen, new[] { new PointF(cx + s * .1f, cy - s * .45f), new PointF(cx + s * .45f, cy - s * .45f),
                                 new PointF(cx + s * .45f, cy + s * .45f), new PointF(cx + s * .1f, cy + s * .45f) });
        g.DrawLine(pen, cx - s * .45f, cy, cx + s * .15f, cy);
        g.DrawLines(pen, new[] { new PointF(cx - s * .05f, cy - s * .22f), new PointF(cx + s * .17f, cy), new PointF(cx - s * .05f, cy + s * .22f) });
    }

    public static void Exit(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.9f);
        g.DrawLines(pen, new[] { new PointF(cx - s * .1f, cy - s * .45f), new PointF(cx - s * .45f, cy - s * .45f),
                                 new PointF(cx - s * .45f, cy + s * .45f), new PointF(cx - s * .1f, cy + s * .45f) });
        g.DrawLine(pen, cx + s * .45f, cy, cx - s * .15f, cy);
        g.DrawLines(pen, new[] { new PointF(cx + s * .05f, cy - s * .22f), new PointF(cx - s * .17f, cy), new PointF(cx + s * .05f, cy + s * .22f) });
    }

    public static void Shield(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        using var path = new GraphicsPath();
        path.AddLine(cx, cy - s * .5f, cx + s * .4f, cy - s * .32f);
        path.AddLine(cx + s * .4f, cy - s * .32f, cx + s * .4f, cy + s * .05f);
        path.AddBezier(cx + s * .4f, cy + s * .05f, cx + s * .4f, cy + s * .3f, cx + s * .15f, cy + s * .42f, cx, cy + s * .5f);
        path.AddBezier(cx, cy + s * .5f, cx - s * .15f, cy + s * .42f, cx - s * .4f, cy + s * .3f, cx - s * .4f, cy + s * .05f);
        path.AddLine(cx - s * .4f, cy + s * .05f, cx - s * .4f, cy - s * .32f);
        path.CloseFigure();
        g.DrawPath(pen, path);
    }

    public static void Arrow(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawLine(pen, cx - s * .4f, cy, cx + s * .4f, cy);
        g.DrawLines(pen, new[] { new PointF(cx + s * .12f, cy - s * .28f), new PointF(cx + s * .4f, cy), new PointF(cx + s * .12f, cy + s * .28f) });
    }

    public static void Check(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 2.3f);
        g.DrawLines(pen, new[] { new PointF(cx - s * .32f, cy + s * .02f), new PointF(cx - s * .08f, cy + s * .28f), new PointF(cx + s * .34f, cy - s * .26f) });
    }

    public static void Cross(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 2f);
        g.DrawLines(pen, new[] { new PointF(cx - s * .26f, cy - s * .26f), new PointF(cx + s * .26f, cy + s * .26f) });
        g.DrawLines(pen, new[] { new PointF(cx - s * .26f, cy + s * .26f), new PointF(cx + s * .26f, cy - s * .26f) });
    }

    public static void Search(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.9f);
        g.DrawEllipse(pen, cx - s * .36f, cy - s * .36f, s * .56f, s * .56f);
        g.DrawLine(pen, cx + s * .14f, cy + s * .14f, cx + s * .42f, cy + s * .42f);
    }

    public static void Bell(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        g.DrawArc(pen, cx - s * .34f, cy - s * .36f, s * .68f, s * .62f, 200, 140);
        g.DrawLines(pen, new[] { new PointF(cx - s * .36f, cy + s * .14f), new PointF(cx + s * .36f, cy + s * .14f) });
        g.DrawArc(pen, cx - s * .1f, cy + s * .16f, s * .2f, s * .14f, 0, 180);
        using var dot = new SolidBrush(c);
        g.FillEllipse(dot, cx - s * .04f, cy - s * .46f, s * .08f, s * .08f);
    }

    public static void Globe(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        g.DrawEllipse(pen, cx - s * .46f, cy - s * .46f, s * .92f, s * .92f);
        g.DrawEllipse(pen, cx - s * .2f, cy - s * .46f, s * .4f, s * .92f);
        g.DrawLine(pen, cx - s * .46f, cy, cx + s * .46f, cy);
    }

    public static void Chevron(Graphics g, float cx, float cy, float s, Color c, bool right = true)
    {
        using var pen = P(c, 1.8f);
        if (right) g.DrawLines(pen, new[] { new PointF(cx - s * .18f, cy - s * .28f), new PointF(cx + s * .18f, cy), new PointF(cx - s * .18f, cy + s * .28f) });
        else g.DrawLines(pen, new[] { new PointF(cx + s * .18f, cy - s * .28f), new PointF(cx - s * .18f, cy), new PointF(cx + s * .18f, cy + s * .28f) });
    }

    public static void Home(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawLines(pen, new[] { new PointF(cx - s * .5f, cy - s * .02f), new PointF(cx, cy - s * .46f), new PointF(cx + s * .5f, cy - s * .02f) });
        g.DrawLines(pen, new[] { new PointF(cx - s * .36f, cy - s * .12f), new PointF(cx - s * .36f, cy + s * .44f),
                                 new PointF(cx + s * .36f, cy + s * .44f), new PointF(cx + s * .36f, cy - s * .12f) });
        g.DrawLines(pen, new[] { new PointF(cx - s * .1f, cy + s * .44f), new PointF(cx - s * .1f, cy + s * .14f),
                                 new PointF(cx + s * .1f, cy + s * .14f), new PointF(cx + s * .1f, cy + s * .44f) });
    }

    public static void Bolt(Graphics g, float cx, float cy, float s, Color c)
    {
        using var brush = new SolidBrush(c);
        g.FillPolygon(brush, new[]
        {
            new PointF(cx + s * .14f, cy - s * .5f), new PointF(cx - s * .3f, cy + s * .06f), new PointF(cx - s * .02f, cy + s * .06f),
            new PointF(cx - s * .14f, cy + s * .5f), new PointF(cx + s * .3f, cy - s * .08f), new PointF(cx + s * .02f, cy - s * .08f)
        });
    }

    public static void Broom(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawLine(pen, cx - s * .4f, cy + s * .4f, cx + s * .08f, cy - s * .08f);
        using var box = Theme.Rounded(new RectangleF(cx - s * .02f, cy - s * .44f, s * .46f, s * .32f), 3);
        g.DrawPath(pen, box);
    }

    public static void Cpu(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        var box = new RectangleF(cx - s * .32f, cy - s * .32f, s * .64f, s * .64f);
        g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
        g.DrawRectangle(pen, cx - s * .14f, cy - s * .14f, s * .28f, s * .28f);
        for (int i = -1; i <= 1; i++)
        {
            float p = i * s * .18f;
            g.DrawLine(pen, box.X - s * .14f, cy + p, box.X, cy + p);
            g.DrawLine(pen, box.Right, cy + p, box.Right + s * .14f, cy + p);
            g.DrawLine(pen, cx + p, box.Y - s * .14f, cx + p, box.Y);
            g.DrawLine(pen, cx + p, box.Bottom, cx + p, box.Bottom + s * .14f);
        }
    }

    public static void Pulse(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawLines(pen, new[]
        {
            new PointF(cx - s * .5f, cy),
            new PointF(cx - s * .24f, cy),
            new PointF(cx - s * .1f, cy - s * .36f),
            new PointF(cx + s * .1f, cy + s * .38f),
            new PointF(cx + s * .24f, cy),
            new PointF(cx + s * .5f, cy)
        });
    }

    public static void Monitor(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        using (var screen = Theme.Rounded(new RectangleF(cx - s * .48f, cy - s * .4f, s * .96f, s * .64f), s * .08f)) g.DrawPath(pen, screen);
        g.DrawLine(pen, cx, cy + s * .24f, cx, cy + s * .4f);
        g.DrawLine(pen, cx - s * .26f, cy + s * .42f, cx + s * .26f, cy + s * .42f);
    }

    public static void Logs(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        using (var doc = Theme.Rounded(new RectangleF(cx - s * .36f, cy - s * .44f, s * .72f, s * .88f), s * .1f)) g.DrawPath(pen, doc);
        g.DrawLine(pen, cx - s * .18f, cy - s * .16f, cx + s * .18f, cy - s * .16f);
        g.DrawLine(pen, cx - s * .18f, cy + s * .04f, cx + s * .18f, cy + s * .04f);
        g.DrawLine(pen, cx - s * .18f, cy + s * .24f, cx + s * .08f, cy + s * .24f);
    }

    public static void FiveM(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawEllipse(pen, cx - s * .44f, cy - s * .44f, s * .88f, s * .88f);
        g.DrawLine(pen, cx - s * .22f, cy, cx + s * .22f, cy);
        g.DrawLine(pen, cx, cy - s * .22f, cx, cy + s * .22f);
    }

    public static void Save(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        g.DrawArc(pen, cx - s * .4f, cy - s * .4f, s * .8f, s * .8f, 40, 290);
        g.DrawLines(pen, new[] { new PointF(cx + s * .06f, cy - s * .46f), new PointF(cx + s * .32f, cy - s * .32f), new PointF(cx + s * .14f, cy - s * .14f) });
    }

    public static void Sliders(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        for (int i = 0; i < 3; i++)
        {
            float y = cy - s * .32f + i * s * .32f;
            g.DrawLine(pen, cx - s * .42f, y, cx + s * .42f, y);
            float kx = cx - s * .42f + (i == 0 ? s * .56f : i == 1 ? s * .28f : s * .72f);
            using var b = new SolidBrush(c);
            g.FillEllipse(b, kx - s * .07f, y - s * .07f, s * .14f, s * .14f);
        }
    }

    public static void Info(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawEllipse(pen, cx - s * .44f, cy - s * .44f, s * .88f, s * .88f);
        using var b = new SolidBrush(c);
        g.FillEllipse(b, cx - s * .05f, cy - s * .22f, s * .1f, s * .1f);
        g.FillRectangle(b, cx - s * .05f, cy - s * .04f, s * .1f, s * .28f);
    }

    public static void Gear(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.7f);
        g.DrawEllipse(pen, cx - s * .18f, cy - s * .18f, s * .36f, s * .36f);
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
            g.DrawLine(pen, cx + dx * s * .3f, cy + dy * s * .3f, cx + dx * s * .46f, cy + dy * s * .46f);
        }
        g.DrawEllipse(pen, cx - s * .3f, cy - s * .3f, s * .6f, s * .6f);
    }

    public static void Refresh(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawArc(pen, cx - s * .38f, cy - s * .38f, s * .76f, s * .76f, -30, 270);
        g.DrawLines(pen, new[] { new PointF(cx + s * .18f, cy - s * .44f), new PointF(cx + s * .38f, cy - s * .2f), new PointF(cx + s * .12f, cy - s * .12f) });
    }

    public static void Trash(Graphics g, float cx, float cy, float s, Color c)
    {
        using var pen = P(c, 1.8f);
        g.DrawLine(pen, cx - s * .42f, cy - s * .28f, cx + s * .42f, cy - s * .28f);
        g.DrawLines(pen, new[] { new PointF(cx - s * .12f, cy - s * .28f), new PointF(cx - s * .12f, cy - s * .44f),
                                 new PointF(cx + s * .12f, cy - s * .44f), new PointF(cx + s * .12f, cy - s * .28f) });
        g.DrawLines(pen, new[] { new PointF(cx - s * .3f, cy - s * .28f), new PointF(cx - s * .24f, cy + s * .44f),
                                 new PointF(cx + s * .24f, cy + s * .44f), new PointF(cx + s * .3f, cy - s * .28f) });
    }

    public static void Volume(Graphics g, float cx, float cy, float s, Color c, bool on)
    {
        using var pen = P(c, 1.8f);
        g.DrawPolygon(pen, new[]
        {
            new PointF(cx - s * .38f, cy - s * .14f),
            new PointF(cx - s * .16f, cy - s * .14f),
            new PointF(cx + s * .08f, cy - s * .34f),
            new PointF(cx + s * .08f, cy + s * .34f),
            new PointF(cx - s * .16f, cy + s * .14f),
            new PointF(cx - s * .38f, cy + s * .14f),
        });
        if (on)
        {
            g.DrawArc(pen, cx + s * .08f, cy - s * .22f, s * .22f, s * .44f, -60, 120);
            g.DrawArc(pen, cx + s * .14f, cy - s * .34f, s * .32f, s * .68f, -60, 120);
        }
        else
        {
            g.DrawLine(pen, cx + s * .18f, cy - s * .14f, cx + s * .42f, cy + s * .14f);
            g.DrawLine(pen, cx + s * .42f, cy - s * .14f, cx + s * .18f, cy + s * .14f);
        }
    }
}

// ───────── MARCA: logo ART STORE ─────────
internal static class Brand
{
    private static Image? logo;
    private static bool tried;
    private static readonly Dictionary<string, Bitmap> scaled = new();

    public static Image? Logo
    {
        get
        {
            if (tried) return logo;
            tried = true;
            try
            {
                string p = Path.Combine(AppContext.BaseDirectory, "logo.png");
                Stream? stream = File.Exists(p) ? File.OpenRead(p) : typeof(Brand).Assembly.GetManifestResourceStream("logo.png");
                if (stream != null)
                {
                    using (stream)
                    using (var img = Image.FromStream(stream))
                        logo = new Bitmap(img);
                }
            }
            catch (Exception) { logo = null; }
            return logo;
        }
    }

    public static void DrawLogo(Graphics g, RectangleF r, float pixelScale = 1f)
    {
        Image? img = Logo;
        if (img == null) return;
        float k = Math.Min(r.Width / img.Width, r.Height / img.Height);
        float w = img.Width * k, h = img.Height * k;
        int pw = Math.Max(1, (int)Math.Round(w * pixelScale)), ph = Math.Max(1, (int)Math.Round(h * pixelScale));
        string key = pw + "x" + ph;
        if (!scaled.TryGetValue(key, out var bmp))
        {
            bmp = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(bmp))
            {
                gg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                gg.DrawImage(img, 0, 0, pw, ph);
            }
            scaled[key] = bmp;
        }
        g.DrawImage(bmp, r.X + (r.Width - w) / 2f, r.Y + (r.Height - h) / 2f, w, h);
    }

    public static void Draw(Graphics g, RectangleF r, Color accent, float time, float pixelScale = 1f)
    {
        if (Logo == null) { DrawEmblem(g, r, accent, time); return; }
        float pulse = .5f + .5f * (float)Math.Sin(time * 1.8f);
        Theme.SoftGlow(g, RectangleF.Inflate(r, r.Width * .15f, r.Height * .22f), accent, 44 + (int)(26 * pulse), 5);
        DrawLogo(g, r, pixelScale);
    }

    public static void DrawEmblem(Graphics g, RectangleF r, Color accent, float time)
    {
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, rad = Math.Min(r.Width, r.Height) / 2f;
        float pulse = .5f + .5f * (float)Math.Sin(time * 1.8f);
        Theme.SoftGlow(g, RectangleF.Inflate(r, rad * .5f, rad * .5f), accent, 60 + (int)(40 * pulse), 5);
        var hex = new PointF[6];
        for (int i = 0; i < 6; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 3;
            hex[i] = new PointF(cx + (float)Math.Cos(a) * rad * .82f, cy + (float)Math.Sin(a) * rad * .82f);
        }
        var box = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        using (var fill = new LinearGradientBrush(box, Color.FromArgb(40, 22, 36), Color.FromArgb(14, 16, 26), 90f))
            g.FillPolygon(fill, hex);
        using (var edge = new LinearGradientBrush(box, Theme.Mix(accent, Color.White, .35f), Theme.Mix(accent, Color.Black, .45f), 90f))
        using (var pen = new Pen(edge, Math.Max(1.6f, rad * .055f)) { LineJoin = LineJoin.Round })
            g.DrawPolygon(pen, hex);
        using var letter = new LinearGradientBrush(box, Color.White, Theme.Mix(accent, Color.White, .3f), 90f);
        using var lp = new Pen(letter, Math.Max(2.4f, rad * .13f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(lp, new[] { new PointF(cx - rad * .34f, cy + rad * .38f), new PointF(cx, cy - rad * .42f), new PointF(cx + rad * .34f, cy + rad * .38f) });
        g.DrawLine(lp, cx - rad * .16f, cy + rad * .12f, cx + rad * .16f, cy + rad * .12f);
    }
}

// ───────── BOTÃO NEON (USADO EM COMPONENTES AUXILIARES) ─────────
internal sealed class NeonButton : Control
{
    private readonly Timer timer = new() { Interval = 20 };
    private float glow;
    private bool over;
    public bool Primary { get; set; } = true;
    public Color Tint { get; set; } = AppSettings.Accents[0].Color;

    public NeonButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.Font(14, true);
        Size = new Size(140, 40);
        Cursor = Cursors.Hand;
        timer.Tick += (_, _) =>
        {
            float target = over ? 1f : 0f;
            glow += (target - glow) * .25f;
            if (Math.Abs(glow - target) < .02f) { glow = target; timer.Stop(); }
            Invalidate();
        };
    }

    protected override void OnMouseEnter(EventArgs e) { over = true; timer.Start(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; timer.Start(); base.OnMouseLeave(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var r = new RectangleF(3, 3, Width - 7, Height - 7);
        using var path = Theme.Rounded(r, 10);
        for (int i = 3; i >= 1; i--)
            using (var halo = new Pen(Theme.Alpha(Tint, (int)(30 * glow)), i * 2f)) g.DrawPath(halo, path);
        Color a = Primary ? Theme.Mix(Tint, Color.White, .1f) : Theme.Alpha(Tint, 40 + (int)(60 * glow));
        Color b = Primary ? Theme.Mix(Tint, Color.Black, .5f) : Theme.Alpha(Tint, 16 + (int)(40 * glow));
        using (var fill = new LinearGradientBrush(r, a, b, 90f)) g.FillPath(fill, path);
        using (var border = new Pen(Theme.Alpha(Tint, 130 + (int)(120 * glow)))) g.DrawPath(border, path);
        using var brush = new SolidBrush(Enabled ? Color.White : Theme.Muted);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Text, Font, brush, r, format);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

// ───────── TOAST HOST SUPERIOR ANIMADO ─────────
// Notificações superiores direitas: CARREGANDO, PROCESSANDO, SUCESSO, CONCLUÍDO, INFO, AVISO.
public sealed class ToastHost
{
    public enum Kind { Loading, Processing, Success, Complete, Info, Warning }

    public sealed class Item
    {
        public Kind Kind;
        public string Title = "";
        public string Message = "";
        public float Progress = -1f; // 0..1
        public float Anim = 0f;       // 0..1 slide/fade de entrada
        public DateTime Created;
        public TimeSpan Lifetime;
        public bool Dismissable;
        public bool Closed;
    }

    private readonly List<Item> items = new();
    private readonly List<Item> history = new();

    public IReadOnlyList<Item> Items => items;
    public IReadOnlyList<Item> History => history;

    public Item Push(Kind k, string title, string message = "", float progress = -1f, TimeSpan? life = null)
    {
        var it = new Item
        {
            Kind = k,
            Title = title,
            Message = message,
            Progress = progress,
            Anim = 0f,
            Created = DateTime.UtcNow,
            Lifetime = life ?? (k == Kind.Loading || k == Kind.Processing ? TimeSpan.FromSeconds(45) : TimeSpan.FromSeconds(4.5)),
            Dismissable = k != Kind.Loading && k != Kind.Processing
        };
        items.Add(it);
        if (items.Count > 4) items.RemoveAt(0);
        history.Insert(0, new Item { Kind = k, Title = title, Message = message, Created = it.Created });
        if (history.Count > 25) history.RemoveAt(history.Count - 1);
        return it;
    }

    public void UpdateProgress(Item? it, float p, string? newMessage = null)
    {
        if (it == null || it.Closed) return;
        it.Progress = Math.Clamp(p, 0f, 1f);
        if (newMessage != null) it.Message = newMessage;
    }

    public void Close(Item? it)
    {
        if (it != null) { it.Closed = true; items.Remove(it); }
    }

    public void TickAnimations()
    {
        foreach (var it in items)
            if (it.Anim < 1f) it.Anim = Math.Min(1f, it.Anim + 0.14f);
    }

    public void ClearDone()
    {
        items.RemoveAll(i =>
        {
            if (i.Closed) return true;
            if (i.Kind != Kind.Loading && i.Kind != Kind.Processing)
                return DateTime.UtcNow - i.Created > i.Lifetime;
            return false;
        });
    }
}
