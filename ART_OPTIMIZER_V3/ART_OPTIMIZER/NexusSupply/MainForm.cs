#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Timer = System.Windows.Forms.Timer;

namespace NexusSupply;

// ───────── PAINEL PRINCIPAL ART OTIMIZER ─────────
// Canvas virtual 1280 x 800 escalado dinamicamente com DPI / PanelScale / Maximizar.
// Inclui: TopBar com busca funcional e histórico de notificações, Sidebar retrátil
// com logo ART STORE e perfil Discord + KeyAuth, banners temáticos, toasts superiores
// animados e modal CARREGANDO -> PROCESSANDO -> CONCLUÍDO.
public partial class MainForm : Form
{
    private const int W = 1280, H = 800;
    private const float TopBarH = 68f;

    public enum Page
    {
        Home, Clean, FiveM, Opt, Tweaks, Diag, Hardware, Monitor, Backup, Logs, Settings, About
    }

    private static readonly (Page Page, string Key, Action<Graphics, float, float, float, Color> Icon, Color BannerColor)[] Nav =
    {
        (Page.Home,     "nav.home",     Icons.Home,    Color.FromArgb(36, 98, 196)),
        (Page.Clean,    "nav.clean",    Icons.Broom,   Color.FromArgb(20, 118, 72)),
        (Page.FiveM,    "nav.fivem",    Icons.FiveM,   Color.FromArgb(148, 66, 32)),
        (Page.Opt,      "nav.opt",      Icons.Gear,    Color.FromArgb(98, 42, 168)),
        (Page.Tweaks,   "nav.tweaks",   Icons.Sliders, Color.FromArgb(26, 92, 186)),
        (Page.Diag,     "nav.diag",     Icons.Pulse,   Color.FromArgb(156, 38, 54)),
        (Page.Hardware, "nav.hardware", Icons.Cpu,     Color.FromArgb(24, 114, 118)),
        (Page.Monitor,  "nav.monitor",  Icons.Monitor, Color.FromArgb(90, 38, 162)),
        (Page.Backup,   "nav.backup",   Icons.Save,    Color.FromArgb(148, 108, 28)),
        (Page.Logs,     "nav.logs",     Icons.Logs,    Color.FromArgb(58, 74, 96)),
        (Page.Settings, "nav.settings", Icons.Bolt,    Color.FromArgb(46, 86, 174)),
        (Page.About,    "nav.about",    Icons.Info,    Color.FromArgb(48, 64, 102)),
    };

    private sealed class Hit
    {
        public string Id = "";
        public string Tooltip = "";
        public RectangleF Area;
        public Action Click = () => { };
        public Action<float>? Drag;
        public Action<float>? DragY;
    }

    private sealed class Particle { public float X, Y, Vx, Vy, Size, Phase; }

    private readonly Timer frameTimer = new() { Interval = 28 }; // ~35 fps suave
    private readonly List<Hit> hits = new();
    private readonly Dictionary<string, float> hover = new();
    private readonly Dictionary<string, Font> fonts = new();
    private readonly List<Particle> dust = new();
    private readonly Random random = new(11);
    private readonly AppSettings cfg = AppSettings.Load();
    private readonly ToastHost toasts = new();

    private string hotId = "";
    private string hotTooltip = "";
    private PointF lastMouseVirtual;
    private Hit? dragging;
    private Page page = Page.Home;
    private float pageFade = 1f, scale = 1f;
    private float sidebarW = 232f;
    private float time;
    private PointF origin;
    private DateTime lastDraw = DateTime.MinValue;
    private bool dirty = true;

    // busca e popovers
    private string searchQuery = "";
    private bool searchFocus;
    private bool notifDrawerOpen;
    private bool fivemDropdownOpen;

    // overlay de loading (CARREGANDO -> PROCESSANDO -> CONCLUÍDO)
    public bool OverlayOpen { get; private set; }
    public bool OverlayCompleted { get; private set; }
    public string OverlayTitle { get; private set; } = "";
    public string OverlayStep { get; private set; } = "";
    public float OverlayProgress { get; private set; }
    private float shownOverlayProgress;
    private float overlayFade;
    public Action? OverlayCancel;

    public bool WantsLogout { get; private set; }

    private Color Accent => AppSettings.Accents[cfg.Accent].Color;
    private Color AccentLight => Theme.Mix(Accent, Color.White, .28f);
    private float ContentX => sidebarW + 16f;
    private float ContentW => W - ContentX - 18f;

    public MainForm()
    {
        Text = "ART OTIMIZER";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        KeyPreview = true;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        I18n.SetLang(cfg.Lang);
        SoundFx.Enabled = cfg.SoundFx;
        sidebarW = cfg.CompactSidebar ? 76f : 232f;
        ApplyPanelScale();

        for (int i = 0; i < 58; i++)
            dust.Add(new Particle
            {
                X = random.Next(W),
                Y = random.Next(H),
                Vx = (float)(random.NextDouble() - .5) * .34f,
                Vy = (float)(random.NextDouble() - .5) * .34f,
                Size = 1.3f + (float)random.NextDouble() * 1.8f,
                Phase = (float)random.NextDouble() * 6f
            });

        frameTimer.Tick += (_, _) => OnFrame();
        Activated += (_, _) => dirty = true;
        Shown += (_, _) =>
        {
            frameTimer.Start();
            StartMonitoring();
            Log("ArtOptimizer iniciado (" + UserSession.Username + ").");
            if (DiscordSession.Connected) Log("Discord conectado: " + DiscordSession.DisplayName);
            DiscordSession.Changed += OnDiscordChanged;
            if (!DiscordSession.Connected && DiscordSession.State != DiscordState.Connecting)
                _ = DiscordSession.ConnectAsync();
            if (!Sys.IsAdmin()) Log("Aviso: executando em modo padrão. Para serviços/HKLM, reinicie como Administrador.");
            PushToast(ToastHost.Kind.Success, I18n.T("toast.complete"), "ART OTIMIZER pronto para otimizar.");
            SoundFx.Done();
        };
        FormClosed += (_, _) =>
        {
            frameTimer.Stop();
            DiscordSession.Changed -= OnDiscordChanged;
            DiscordSession.Cancel();
            bgCache?.Dispose();
            foreach (var f in fonts.Values) f.Dispose();
        };
    }

    private void ApplyPanelScale()
    {
        if (WindowState == FormWindowState.Maximized) return;
        Rectangle area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, W, H);
        float fit = Math.Min(1f, Math.Min(area.Width / (float)W, area.Height / (float)H));
        float s = cfg.PanelScale * fit;
        ClientSize = new Size((int)(W * s), (int)(H * s));
        MinimumSize = new Size(960, 620);
    }

    // ───────── Entrada de teclado (Busca global funcional!) ─────────
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Control && (e.KeyCode == Keys.F || e.KeyCode == Keys.K))
        {
            searchFocus = true;
            notifDrawerOpen = false;
            dirty = true;
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }
        if (e.KeyCode == Keys.Escape)
        {
            if (OverlayOpen) { OverlayCancel?.Invoke(); e.Handled = true; return; }
            if (fivemDropdownOpen) { fivemDropdownOpen = false; dirty = true; e.Handled = true; return; }
            if (notifDrawerOpen) { notifDrawerOpen = false; dirty = true; e.Handled = true; return; }
            if (searchQuery.Length > 0) { searchQuery = ""; dirty = true; e.Handled = true; return; }
            if (searchFocus) { searchFocus = false; dirty = true; e.Handled = true; return; }
        }
        if (searchFocus)
        {
            if (e.KeyCode == Keys.Back && searchQuery.Length > 0)
            {
                searchQuery = searchQuery[..^1];
                PageScroll = 0f;
                dirty = true;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                ActivateTopSearchResult();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (!searchFocus || OverlayOpen) return;
        if (!char.IsControl(e.KeyChar) && searchQuery.Length < 48)
        {
            searchQuery += e.KeyChar;
            PageScroll = 0f;
            dirty = true;
            e.Handled = true;
        }
    }

    // ───────── Toast & Overlay helpers ─────────
    public ToastHost.Item PushToast(ToastHost.Kind k, string title, string msg = "", float p = -1f, TimeSpan? life = null)
    {
        var it = toasts.Push(k, title, msg, p, life);
        dirty = true;
        return it;
    }
    public void UpdateToast(ToastHost.Item? it, float p, string? msg = null) { toasts.UpdateProgress(it, p, msg); dirty = true; }
    public void CloseToast(ToastHost.Item? it) { toasts.Close(it); dirty = true; }

    public void BeginOverlay(string title)
    {
        OverlayOpen = true;
        OverlayCompleted = false;
        OverlayTitle = title;
        OverlayStep = I18n.T("toast.loading") + "...";
        OverlayProgress = 0.03f;
        shownOverlayProgress = 0f;
        overlayFade = 0f;
        OverlayCancel = null;
        dirty = true;
        SoundFx.Start();
    }

    public void SetOverlayStep(string step, float p)
    {
        OverlayStep = step;
        OverlayProgress = Math.Clamp(p, 0f, 1f);
        dirty = true;
    }

    public void CompleteOverlay(string doneMessage)
    {
        OverlayCompleted = true;
        OverlayProgress = 1f;
        OverlayStep = doneMessage;
        dirty = true;
        SoundFx.Done();
    }

    public void EndOverlay()
    {
        OverlayOpen = false;
        OverlayCompleted = false;
        OverlayCancel = null;
        dirty = true;
    }

    public void SetOverlayCancel(Action cancel) => OverlayCancel = cancel;

    // ───────── Loop de animação ─────────
    private void OnFrame()
    {
        if (WindowState == FormWindowState.Minimized) return;
        DateTime now = DateTime.UtcNow;
        bool active = ActiveForm == this;
        bool animate = cfg.Anim && (active || OverlayOpen);
        bool moving = false;

        foreach (var hit in hits)
        {
            float current = hover.TryGetValue(hit.Id, out var v) ? v : 0f;
            float target = hit.Id == hotId ? 1f : 0f;
            float next = current + (target - current) * .32f;
            if (Math.Abs(next - target) < .01f) next = target; else moving = true;
            hover[hit.Id] = next;
        }

        if (pageFade < 1f) { pageFade = Math.Min(1f, pageFade + .13f); moving = true; }

        float targetSideW = cfg.CompactSidebar ? 76f : 232f;
        if (Math.Abs(sidebarW - targetSideW) > .5f)
        {
            sidebarW += (targetSideW - sidebarW) * .28f;
            if (Math.Abs(sidebarW - targetSideW) < .8f) sidebarW = targetSideW;
            moving = true;
        }

        if (OverlayOpen)
        {
            overlayFade = Math.Min(1f, overlayFade + .16f);
            shownOverlayProgress += (OverlayProgress - shownOverlayProgress) * .22f;
            moving = true;
        }

        toasts.TickAnimations();
        if (toasts.Items.Any(i => i.Anim < 1f)) moving = true;

        if (animate)
        {
            time += .036f;
            if (cfg.Dust)
                foreach (var p in dust)
                {
                    p.X += p.Vx; p.Y += p.Vy;
                    if (p.X < -10) p.X = W + 10; else if (p.X > W + 10) p.X = -10;
                    if (p.Y < -10) p.Y = H + 10; else if (p.Y > H + 10) p.Y = -10;
                }
        }

        TickMonitoring();
        toasts.ClearDone();

        bool slow = (now - lastDraw).TotalMilliseconds > (active ? 400 : 1000);
        if (animate || moving || dirty || slow)
        {
            dirty = false;
            lastDraw = now;
            Invalidate();
        }
    }

    private PointF ToCanvas(Point p) => new((p.X - origin.X) / scale, (p.Y - origin.Y) / scale);

    private Hit? HitAt(Point location)
    {
        PointF p = ToCanvas(location);
        for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Area.Contains(p)) return hits[i];
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        lastMouseVirtual = ToCanvas(e.Location);
        if (dragging != null)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging.Drag?.Invoke(lastMouseVirtual.X);
                dragging.DragY?.Invoke(lastMouseVirtual.Y);
                dirty = true;
                return;
            }
            dragging = null;
        }
        var hit = HitAt(e.Location);
        string id = hit?.Id ?? "";
        string tip = hit?.Tooltip ?? "";
        if (id != hotId || tip != hotTooltip) { hotId = id; hotTooltip = tip; dirty = true; }
        bool clickable = id.Length > 0 && id != "content" && id != "scrim";
        Cursor = id == "search" ? Cursors.IBeam : clickable ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hotId = ""; hotTooltip = ""; dirty = true; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        dirty = true;
        PointF pt = ToCanvas(e.Location);
        Hit? hit = HitAt(e.Location);

        if (hit == null || hit.Id != "search") searchFocus = false;
        if (hit == null || (!hit.Id.StartsWith("notif") && hit.Id != "bell")) notifDrawerOpen = false;
        if (hit == null || (!hit.Id.StartsWith("fivem_dd") && hit.Id != "fivem_preset_btn")) fivemDropdownOpen = false;

        if (hit?.Drag != null || hit?.DragY != null)
        {
            dragging = hit;
            hit.Drag?.Invoke(pt.X);
            hit.DragY?.Invoke(pt.Y);
            return;
        }
        if (hit != null)
        {
            if (hit.Id != "content" && hit.Id != "scrim") SoundFx.Click();
            hit.Click();
            return;
        }
        if (pt.Y < TopBarH && WindowState == FormWindowState.Normal) Native.DragWindow(Handle);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragging != null) { dragging = null; cfg.Save(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (OverlayOpen) return;
        PageScroll -= e.Delta / 2.6f;
        PageScroll = Math.Clamp(PageScroll, 0f, PageScrollMax());
        dirty = true;
    }

    private float PageScroll = 0f;
    private float LastMeasuredHeight = 680f;
    private float PageScrollMax() => Math.Max(0f, LastMeasuredHeight - (H - TopBarH - 18f));

    private void Go(Page index)
    {
        if (index == page) return;
        page = index;
        pageFade = 0f;
        PageScroll = 0f;
        fivemDropdownOpen = false;
        hotId = "";
        dirty = true;
        OnPageEntered(index);
    }

    // ───────── Pintura ─────────
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (WindowState == FormWindowState.Minimized || Width < 10 || Height < 10) return;
        if (WindowState == FormWindowState.Maximized)
        {
            Region = null;
        }
        else
        {
            using var path = Theme.Rounded(new RectangleF(0, 0, Width, Height), 18);
            Region = new Region(path);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        scale = Math.Min(ClientSize.Width / (float)W, ClientSize.Height / (float)H);
        origin = new PointF((ClientSize.Width - W * scale) / 2f, (ClientSize.Height - H * scale) / 2f);

        EnsureBackground();
        g.DrawImageUnscaled(bgCache!, 0, 0);
        g.TranslateTransform(origin.X, origin.Y);
        g.ScaleTransform(scale, scale);
        hits.Clear();

        DrawBackground(g);
        DrawSidebar(g);
        DrawTopBar(g);

        // Área de conteúdo com recorte rígido abaixo da TopBar
        var contentClip = new RectangleF(sidebarW + 2f, TopBarH + 2f, W - sidebarW - 4f, H - TopBarH - 4f);
        GraphicsState st = g.Save();
        g.SetClip(contentClip);
        float slideY = (1f - Theme.EaseOutCubic(pageFade)) * 18f;
        currentHitOffsetY = slideY - PageScroll;
        g.TranslateTransform(0, currentHitOffsetY);
        DrawPage(g);
        currentHitOffsetY = 0f;
        g.Restore(st);

        DrawScrollbar(g);
        if (searchFocus && searchQuery.Trim().Length > 0) DrawSearchDropdown(g);
        if (notifDrawerOpen) DrawNotificationDrawer(g);
        DrawToasts(g);
        DrawTooltip(g);
        if (OverlayOpen) DrawOverlay(g);
    }

    private float currentHitOffsetY;
    private RectangleF lastSearchRect = new(560, 16, 400, 36);

    private void RegisterHit(string id, RectangleF area, Action click, Action<float>? drag = null, Action<float>? dragY = null, string tooltip = "")
    {
        var r = new RectangleF(area.X, area.Y + currentHitOffsetY, area.Width, area.Height);
        if (currentHitOffsetY != 0f)
        {
            if (r.Bottom < TopBarH + 2f || r.Y > H - 2f) return;
            float topClamp = Math.Max(r.Y, TopBarH + 2f);
            float botClamp = Math.Min(r.Bottom, H - 2f);
            r = new RectangleF(r.X, topClamp, r.Width, Math.Max(0f, botClamp - topClamp));
        }
        hits.Add(new Hit { Id = id, Area = r, Click = click, Drag = drag, DragY = dragY, Tooltip = tooltip });
    }

    // ───────── Fontes e primitivos ─────────
    private Font F(float px, bool bold = false)
    {
        string key = px + "_" + cfg.FontScale + (bold ? "b" : "r");
        if (!fonts.TryGetValue(key, out var font))
            fonts[key] = font = Theme.Font(px, bold, cfg.FontScale);
        return font;
    }

    private Font FM(float px, bool bold = false)
    {
        string key = "m_" + px + "_" + cfg.FontScale + (bold ? "b" : "r");
        if (!fonts.TryGetValue(key, out var font))
            fonts[key] = font = Theme.MonoFont(px, bold, cfg.FontScale);
        return font;
    }

    private float Hover(string id) => hover.TryGetValue(id, out var v) ? v : 0f;

    private void Write(Graphics g, string text, float px, bool bold, Color color, RectangleF area,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
    {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(text, F(px, bold), brush, area, format);
    }

    private void WriteMono(Graphics g, string text, float px, bool bold, Color color, RectangleF area,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
    {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(text, FM(px, bold), brush, area, format);
    }

    private void Card(Graphics g, RectangleF r, float radius = 14, float glow = 0f, bool shimmer = false, Color? edgeTint = null)
    {
        Color ec = edgeTint ?? Accent;
        for (int i = 3; i >= 1; i--)
        {
            var sr = new RectangleF(r.X - i * 2, r.Y - i * 2 + 4, r.Width + i * 4, r.Height + i * 4);
            using var sp = Theme.Rounded(sr, radius + i * 2);
            using var sb = new SolidBrush(Color.FromArgb(16, 0, 0, 0));
            g.FillPath(sb, sp);
        }
        using (var path = Theme.Rounded(r, radius))
        {
            int a = (int)(cfg.Opacity * 248);
            using (var fill = new LinearGradientBrush(r, Color.FromArgb(a, 18, 22, 32), Color.FromArgb(a, 11, 13, 20), 90f))
                g.FillPath(fill, path);
            using (var gloss = new LinearGradientBrush(r, Color.FromArgb(14, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillPath(gloss, path);
            int borderAlpha = Math.Clamp((int)((65 + 115 * glow) * cfg.GlowIntensity), 30, 240);
            using (var edge = new LinearGradientBrush(r, Theme.Alpha(ec, borderAlpha), Theme.Alpha(ec, Math.Max(22, borderAlpha / 3)), 90f))
            using (var pen = new Pen(edge, 1.15f))
                g.DrawPath(pen, path);
        }
        if (shimmer && cfg.Anim) Theme.Shimmer(g, r, radius, Theme.Mix(ec, Color.White, .4f), time);
    }

    private void Btn(Graphics g, string id, RectangleF r, string text, bool primary, Action click,
        Color? tint = null, float px = 13, bool enabled = true)
    {
        Color c = tint ?? Accent;
        float h = enabled ? Hover(id) : 0f;
        float pulse = primary && enabled && cfg.Anim ? .5f + .5f * (float)Math.Sin(time * 2.2f + id.Length) : 0f;
        using var path = Theme.Rounded(r, 9);
        if (enabled && (primary || h > .02f))
        {
            for (int i = 2; i >= 1; i--)
                using (var halo = new Pen(Theme.Alpha(c, (int)(((primary ? 8 + 8 * pulse : 0f) + 22 * h) * cfg.GlowIntensity)), i * 2.2f))
                    g.DrawPath(halo, path);
        }
        Color top = !enabled ? Color.FromArgb(40, 40, 48, 58)
                  : primary ? Theme.Mix(c, Color.White, .14f + .1f * h)
                  : Theme.Alpha(c, 22 + (int)(44 * h));
        Color bottom = !enabled ? Color.FromArgb(30, 24, 28, 36)
                     : primary ? Theme.Mix(c, Color.Black, .38f)
                     : Theme.Alpha(c, 10 + (int)(20 * h));
        using (var fill = new LinearGradientBrush(r, top, bottom, 90f)) g.FillPath(fill, path);

        if (primary && enabled)
        {
            var up = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height * .46f);
            using var tp = Theme.Rounded(up, 8);
            using var gloss = new LinearGradientBrush(up, Color.FromArgb(50, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(gloss, tp);

            if (cfg.Anim)
            {
                float prog = h > .05f ? (time * 1.15f) % 1f : (time * .28f + id.Length * .23f) % 3.2f;
                if (prog < 1f)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(path);
                    float sx = r.X - 60 + (r.Width + 120) * prog;
                    using var band = new SolidBrush(Color.FromArgb(h > .05f ? 48 : 30, 255, 255, 255));
                    g.FillPolygon(band, new[] { new PointF(sx, r.Bottom), new PointF(sx + 28, r.Bottom), new PointF(sx + 54, r.Y), new PointF(sx + 26, r.Y) });
                    g.Restore(st);
                }
            }
        }
        using (var border = new Pen(Theme.Alpha(Theme.Mix(c, Color.White, primary ? .25f : 0f), enabled ? 100 + (int)(130 * h) : 45)))
            g.DrawPath(border, path);
        Write(g, text, px, true, enabled ? Color.White : Theme.Dim, r, StringAlignment.Center);
        if (enabled) RegisterHit(id, r, click);
    }

    private void Checkbox(Graphics g, string id, RectangleF r, bool on, string label, Action click, string? badge = null, string? sub = null)
    {
        float h = Hover(id);
        var box = new RectangleF(r.X, r.Y + (sub != null ? 4f : (r.Height - 18f) / 2f), 18, 18);
        using (var path = Theme.Rounded(box, 5))
        {
            if (on)
            {
                using var fill = new LinearGradientBrush(box, AccentLight, Theme.Mix(Accent, Color.Black, .25f), 90f);
                g.FillPath(fill, path);
                Theme.SoftGlow(g, RectangleF.Inflate(box, 4, 4), Accent, (int)(45 * cfg.GlowIntensity), 3);
            }
            else
            {
                using var fill = new SolidBrush(Color.FromArgb(90, 20, 26, 38));
                g.FillPath(fill, path);
            }
            using var border = new Pen(Theme.Alpha(on ? AccentLight : Theme.Muted, on ? 240 : 120 + (int)(100 * h)), 1.3f);
            g.DrawPath(border, path);
        }
        if (on) Icons.Check(g, box.X + 9, box.Y + 9, 12, Color.White);

        float textX = box.Right + 12f;
        float textW = r.Width - 34f;
        if (sub != null)
        {
            Write(g, label, 12.5f, true, h > .1f || on ? Theme.Text : Theme.Muted, new RectangleF(textX, r.Y, textW, 20));
            Write(g, sub, 10.5f, false, Theme.Dim, new RectangleF(textX, r.Y + 18, textW, 18));
        }
        else
        {
            Write(g, label + (string.IsNullOrEmpty(badge) ? "" : "  " + badge), 12.5f, false,
                h > .1f || on ? Theme.Text : Theme.Muted, new RectangleF(textX, r.Y, textW, r.Height));
        }
        RegisterHit(id, r, click);
    }

    private void Toggle(Graphics g, string id, RectangleF r, bool on, Action click)
    {
        float h = Hover(id);
        using (var path = Theme.Rounded(r, r.Height / 2))
        {
            using (var fill = new LinearGradientBrush(r,
                on ? Theme.Mix(Accent, Color.White, .18f) : Color.FromArgb(90, 44, 52, 68),
                on ? Theme.Mix(Accent, Color.Black, .32f) : Color.FromArgb(90, 26, 32, 44), 90f))
                g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Alpha(on ? Accent : Theme.Muted, on ? 210 : 90 + (int)(80 * h))))
                g.DrawPath(pen, path);
        }
        float knob = r.Height - 6;
        float x = on ? r.Right - knob - 3 : r.X + 3;
        if (on) Theme.SoftGlow(g, new RectangleF(x - 6, r.Y - 3, knob + 12, knob + 12), Accent, 60, 3);
        using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(shadow, x, r.Y + 4f, knob, knob);
        g.FillEllipse(Brushes.White, x, r.Y + 3, knob, knob);
        RegisterHit(id, r, click);
    }

    private void Slider(Graphics g, string id, RectangleF track, float value, Action<float> setFromX)
    {
        value = Math.Clamp(value, 0f, 1f);
        var bar = new RectangleF(track.X, track.Y + track.Height / 2f - 3, track.Width, 6);
        using (var p = Theme.Rounded(bar, 3)) using (var b = new SolidBrush(Color.FromArgb(90, 40, 48, 66))) g.FillPath(b, p);
        var fillRect = new RectangleF(bar.X, bar.Y, Math.Max(6, bar.Width * value), bar.Height);
        using (var p = Theme.Rounded(fillRect, 3))
        using (var b = new LinearGradientBrush(fillRect, Theme.Mix(Accent, Color.Black, .25f), AccentLight, 0f)) g.FillPath(b, p);
        float kx = bar.X + bar.Width * value, ky = track.Y + track.Height / 2f;
        Theme.SoftGlow(g, new RectangleF(kx - 16, ky - 16, 32, 32), Accent, (int)(85 * cfg.GlowIntensity), 4);
        g.FillEllipse(Brushes.White, kx - 8.5f, ky - 8.5f, 17, 17);
        using (var ring = new Pen(Accent, 2.2f)) g.DrawEllipse(ring, kx - 4.5f, ky - 4.5f, 9, 9);
        RegisterHit(id, track, () => { }, setFromX);
    }

    private void TopButton(Graphics g, string id, RectangleF r, Action<RectangleF> icon, Color c, Action click,
        string? badge = null, string tooltip = "")
    {
        float h = Hover(id);
        using (var path = Theme.Rounded(r, 9))
        {
            using (var fill = new SolidBrush(Theme.Alpha(c, 22 + (int)(95 * h)))) g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Alpha(c, 55 + (int)(135 * h)))) g.DrawPath(pen, path);
        }
        icon(r);
        if (!string.IsNullOrEmpty(badge))
        {
            var br = new RectangleF(r.Right - 13, r.Y + 2, 16, 16);
            using var bb = new SolidBrush(Accent);
            g.FillEllipse(bb, br);
            Write(g, badge, 9.5f, true, Color.White, br, StringAlignment.Center);
        }
        hits.Add(new Hit { Id = id, Area = r, Click = click, Tooltip = tooltip });
    }

    // ───────── TopBar ─────────
    private void DrawTopBar(Graphics g)
    {
        float x0 = sidebarW;
        using (var top = new SolidBrush(Color.FromArgb(228, Theme.Panel))) g.FillRectangle(top, x0, 0, W - x0, TopBarH);

        // Status do sistema + badge Admin
        bool working = busy.Length > 0 || OverlayOpen;
        Color stColor = working ? Theme.Gold : Theme.Green;
        var statusPill = new RectangleF(x0 + 18, 17, 152, 34);
        using (var sp = Theme.Rounded(statusPill, 17))
        {
            using var sf = new SolidBrush(Theme.Alpha(stColor, 18)); g.FillPath(sf, sp);
            using var sb = new Pen(Theme.Alpha(stColor, 90)); g.DrawPath(sb, sp);
        }
        using (var dot = new SolidBrush(stColor)) g.FillEllipse(dot, statusPill.X + 12, statusPill.Y + 12, 9, 9);
        Theme.SoftGlow(g, new RectangleF(statusPill.X + 6, statusPill.Y + 6, 21, 21), stColor, 70, 3);
        Write(g, working ? I18n.T("status.busy") : I18n.T("status.online"), 10.5f, true, Theme.Text,
            new RectangleF(statusPill.X + 27, statusPill.Y, statusPill.Width - 32, statusPill.Height));

        bool isAdmin = Sys.IsAdmin();
        Color admCol = isAdmin ? Theme.Green : Theme.Gold;
        var admPill = new RectangleF(statusPill.Right + 10, 17, 134, 34);
        float ah = isAdmin ? 0f : Hover("admin_btn");
        using (var ap = Theme.Rounded(admPill, 17))
        {
            using var af = new SolidBrush(Theme.Alpha(admCol, 16 + (int)(36 * ah))); g.FillPath(af, ap);
            using var ab = new Pen(Theme.Alpha(admCol, 85 + (int)(110 * ah))); g.DrawPath(ab, ap);
        }
        Icons.Shield(g, admPill.X + 16, admPill.Y + 17, 13, admCol);
        Write(g, isAdmin ? I18n.T("admin.yes") : I18n.T("admin.no"), 10f, true, admCol,
            new RectangleF(admPill.X + 28, admPill.Y, admPill.Width - 34, admPill.Height));
        if (!isAdmin)
            hits.Add(new Hit { Id = "admin_btn", Area = admPill, Click = () => Sys.RestartAsAdmin(), Tooltip = I18n.T("admin.restart") });

        // Busca funcional (entre admPill e controles da direita)
        float searchLeft = admPill.Right + 14f;
        float rightClusterW = 286f;
        float searchW = Math.Max(200f, W - rightClusterW - searchLeft - 14f);
        DrawSearch(g, new RectangleF(searchLeft, 16, searchW, 36));

        // Botões da direita (sem sobreposição!)
        float rx = W - 278f;
        TopButton(g, "sound_top", new RectangleF(rx, 17, 34, 34),
            r => Icons.Volume(g, r.X + 17, r.Y + 17, 15, cfg.SoundFx ? AccentLight : Theme.Muted, cfg.SoundFx),
            Accent, () => { cfg.SoundFx = !cfg.SoundFx; SoundFx.Enabled = cfg.SoundFx; cfg.Save(); },
            tooltip: cfg.SoundFx ? "Som ativo" : "Som mudo");

        int histCount = toasts.History.Count;
        TopButton(g, "bell", new RectangleF(rx + 42, 17, 34, 34),
            r => Icons.Bell(g, r.X + 17, r.Y + 17, 15, Theme.Text), Accent,
            () => { notifDrawerOpen = !notifDrawerOpen; dirty = true; },
            badge: histCount > 0 ? Math.Min(histCount, 99).ToString() : null,
            tooltip: "Notificações");

        TopButton(g, "lang", new RectangleF(rx + 84, 17, 42, 34),
            r => Write(g, cfg.Lang.Split('-')[0].ToUpperInvariant(), 11, true, AccentLight, r, StringAlignment.Center),
            Accent, CycleLanguage, tooltip: "Idioma");

        // Controles de janela
        TopButton(g, "min", new RectangleF(W - 118, 17, 32, 34),
            r => Write(g, "—", 13, true, Theme.Text, r, StringAlignment.Center), Accent,
            () => WindowState = FormWindowState.Minimized, tooltip: "Minimizar");

        TopButton(g, "max", new RectangleF(W - 80, 17, 32, 34),
            r => Write(g, WindowState == FormWindowState.Maximized ? "❐" : "□", 13, true, Theme.Text, r, StringAlignment.Center), Accent,
            () => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized,
            tooltip: "Maximizar");

        TopButton(g, "close", new RectangleF(W - 42, 17, 32, 34),
            r => Write(g, "✕", 13, true, Theme.Text, r, StringAlignment.Center), Theme.Red,
            Close, tooltip: "Fechar");

        // Linha brilhante inferior da TopBar
        using (var line = new Pen(Theme.Alpha(Accent, 60))) g.DrawLine(line, x0, TopBarH, W, TopBarH);
        var glowLine = new RectangleF(x0, TopBarH - 1f, W - x0, 2f);
        using (var gl = new LinearGradientBrush(glowLine, Color.Black, Color.Black, 0f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = new[] { 0f, .5f, 1f },
                Colors = new[] { Theme.Alpha(Accent, 0), Theme.Alpha(Accent, (int)(160 * cfg.GlowIntensity)), Theme.Alpha(Accent, 0) }
            }
        }) g.FillRectangle(gl, glowLine);
    }

    private void DrawSearch(Graphics g, RectangleF r)
    {
        lastSearchRect = r;
        float h = searchFocus ? 1f : Hover("search");
        using (var path = Theme.Rounded(r, 18))
        {
            using (var fill = new SolidBrush(Color.FromArgb((int)(165 + 75 * h), 13, 16, 24))) g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Alpha(Accent, 70 + (int)(175 * h)), searchFocus ? 1.8f : 1f)) g.DrawPath(pen, path);
        }
        Icons.Search(g, r.X + 18, r.Y + r.Height / 2f, 14, searchFocus ? AccentLight : Theme.Muted);
        bool blink = searchFocus && ((int)(time * 2.5f) % 2 == 0);
        string q = searchFocus ? (searchQuery + (blink ? "|" : "")) : searchQuery;
        if (searchQuery.Length == 0 && !searchFocus)
            Write(g, I18n.T("search.ph"), 11.5f, false, Theme.Muted, new RectangleF(r.X + 38, r.Y, r.Width - 68, r.Height));
        else
            Write(g, q.Length == 0 ? "|" : q, 12f, true, Theme.Text, new RectangleF(r.X + 38, r.Y, r.Width - 68, r.Height));

        if (searchQuery.Length > 0)
        {
            var cr = new RectangleF(r.Right - 28, r.Y + 8, 20, 20);
            TopButton(g, "searchclr", cr, x => Icons.Cross(g, x.X + 10, x.Y + 10, 9, Theme.Muted), Accent,
                () => { searchQuery = ""; dirty = true; });
        }
        hits.Add(new Hit { Id = "search", Area = r, Click = () => { searchFocus = true; dirty = true; } });
    }

    private void CycleLanguage()
    {
        var langs = AppSettings.Languages;
        int idx = Array.FindIndex(langs, l => l.Code == cfg.Lang);
        idx = (idx + 1) % langs.Length;
        cfg.Lang = langs[idx].Code;
        I18n.SetLang(cfg.Lang);
        cfg.Save();
        PushToast(ToastHost.Kind.Success, I18n.T("toast.success"), langs[idx].Label);
    }

    // ───────── Sidebar moderna + Discord Profile ─────────
    private void DrawSidebar(Graphics g)
    {
        bool compact = sidebarW < 140f;
        using (var side = new LinearGradientBrush(new RectangleF(0, 0, sidebarW, H),
            Color.FromArgb(242, 10, 12, 18), Color.FromArgb(242, 7, 9, 14), 90f))
            g.FillRectangle(side, 0, 0, sidebarW, H);
        using (var line = new Pen(Theme.Alpha(Accent, 65))) g.DrawLine(line, sidebarW, 0, sidebarW, H);

        // Logo ART STORE no topo da Sidebar
        if (compact)
        {
            Brand.Draw(g, new RectangleF((sidebarW - 40) / 2f, 14, 40, 40), Accent, time, scale);
        }
        else
        {
            Brand.Draw(g, new RectangleF(16, 13, 42, 42), Accent, time, scale);
            Write(g, "ART", 17, true, Color.White, new RectangleF(66, 14, 60, 22));
            Write(g, "OTIMIZER", 17, true, AccentLight, new RectangleF(103, 14, 110, 22));
            Write(g, "PRO SUITE • v4.0", 9.5f, true, Theme.Dim, new RectangleF(66, 36, 140, 16));
        }

        // Botão retrair/expandir sidebar
        var togRect = compact ? new RectangleF(sidebarW - 22, 60, 18, 22) : new RectangleF(sidebarW - 30, 22, 22, 24);
        TopButton(g, "side_toggle", togRect, r => Icons.Chevron(g, r.X + r.Width / 2f, r.Y + r.Height / 2f, 11, Theme.Muted, compact),
            Accent, () => { cfg.CompactSidebar = !cfg.CompactSidebar; cfg.Save(); },
            tooltip: compact ? "Expandir menu" : "Recolher menu");

        // Itens de navegação
        float navTop = compact ? 90f : 78f;
        float rowH = 40f;
        float gap = 4f;
        for (int i = 0; i < Nav.Length; i++)
        {
            var (pg, key, icon, bCol) = Nav[i];
            string label = I18n.T(key);
            var r = compact
                ? new RectangleF(12, navTop + i * (rowH + gap), sidebarW - 24, rowH)
                : new RectangleF(12, navTop + i * (rowH + gap), sidebarW - 24, rowH);

            float h = Hover("nav" + i);
            bool active = page == pg;
            Color itemGlow = active ? Accent : AccentLight;

            if (active || h > .02f)
            {
                using var path = Theme.Rounded(r, 10);
                using var fill = new LinearGradientBrush(r,
                    Theme.Alpha(Accent, active ? 95 : (int)(55 * h)),
                    Theme.Alpha(Accent, active ? 18 : (int)(8 * h)), 0f);
                g.FillPath(fill, path);
                if (active)
                {
                    using var pen = new Pen(Theme.Alpha(AccentLight, 175), 1f);
                    g.DrawPath(pen, path);
                }
            }
            if (active)
            {
                var bar = new RectangleF(2, r.Y + 8, 4, r.Height - 16);
                using var bp = Theme.Rounded(bar, 2);
                using var bb = new SolidBrush(AccentLight);
                g.FillPath(bb, bp);
                Theme.SoftGlow(g, new RectangleF(bar.X - 6, bar.Y - 4, 18, bar.Height + 8), Accent, 85, 3);
            }

            float iconX = compact ? sidebarW / 2f : 32f;
            Color ic = active ? AccentLight : (h > .1f ? Theme.Text : Theme.Muted);
            icon(g, iconX, r.Y + r.Height / 2f, 16, ic);
            if (!compact)
                Write(g, label, 12.5f, active, active ? Theme.Text : (h > .1f ? Theme.Text : Theme.Muted),
                    new RectangleF(54, r.Y, r.Width - 62, r.Height));

            hits.Add(new Hit { Id = "nav" + i, Area = r, Click = () => Go(pg), Tooltip = compact ? label : "" });
        }

        // Cartão Discord na base da Sidebar
        if (compact)
        {
            var av = new RectangleF((sidebarW - 44) / 2f, H - 68, 44, 44);
            DrawAvatarWithStatus(g, av, 17);
            hits.Add(new Hit
            {
                Id = "user_compact",
                Area = av,
                Click = () => Go(Page.Settings),
                Tooltip = $"{ShownName} ({UserSession.KeyTitle})"
            });
        }
        else
        {
            DrawUserCard(g, new RectangleF(12, H - 154, sidebarW - 24, 140));
        }
    }

    private void DrawAvatarWithStatus(Graphics g, RectangleF r, float letterPx)
    {
        Image? photo = DiscordSession.Connected ? DiscordSession.Avatar : null;
        if (photo != null)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(r);
                GraphicsState st = g.Save();
                g.SetClip(path);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(photo, r);
                g.Restore(st);
            }
            using var ring = new Pen(Theme.Alpha(AccentLight, 220), 2f);
            g.DrawEllipse(ring, r);
        }
        else
        {
            using (var fill = new LinearGradientBrush(r, Accent, Theme.Mix(Accent, Color.Black, .55f), 45f))
                g.FillEllipse(fill, r);
            using (var pen = new Pen(Theme.Alpha(Color.White, 100), 1.5f))
                g.DrawEllipse(pen, r);
            string initial = ShownName.Length > 0 ? ShownName[..1].ToUpperInvariant() : "?";
            Write(g, initial, letterPx, true, Color.White, r, StringAlignment.Center);
        }

        // Indicador online do Discord
        Color stCol = DiscordSession.Connected ? Theme.Green
                    : DiscordSession.State == DiscordState.Connecting ? Theme.Gold
                    : Theme.Dim;
        var dot = new RectangleF(r.Right - 11, r.Bottom - 11, 11, 11);
        using (var bg = new SolidBrush(Theme.Panel)) g.FillEllipse(bg, RectangleF.Inflate(dot, 2, 2));
        using (var db = new SolidBrush(stCol)) g.FillEllipse(db, dot);
    }

    private void DrawUserCard(Graphics g, RectangleF r)
    {
        float h = Hover("user");
        using (var path = Theme.Rounded(r, 14))
        {
            using (var bg = new LinearGradientBrush(r, Color.FromArgb(235, 19, 24, 36), Color.FromArgb(235, 12, 15, 24), 90f))
                g.FillPath(bg, path);
            using (var fill = new SolidBrush(Theme.Alpha(Accent, 10 + (int)(26 * h))))
                g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Alpha(Accent, 95 + (int)(110 * h)), 1.15f))
                g.DrawPath(pen, path);
        }

        DrawAvatarWithStatus(g, new RectangleF(r.X + 12, r.Y + 12, 42, 42), 18);
        Write(g, Trunc(ShownName, 14), 13, true, Theme.Text, new RectangleF(r.X + 62, r.Y + 12, r.Width - 72, 20));
        string sub = DiscordSession.Connected && DiscordSession.Handle.Length > 0
            ? "@" + DiscordSession.Handle
            : (DiscordSession.State == DiscordState.Connecting ? "Conectando Discord..." : "@" + UserSession.Username);
        Write(g, Trunc(sub, 18), 10f, false, DiscordSession.Connected ? AccentLight : Theme.Muted,
            new RectangleF(r.X + 62, r.Y + 32, r.Width - 72, 18));

        using (var line = new Pen(Theme.Alpha(Accent, 45)))
            g.DrawLine(line, r.X + 12, r.Y + 64, r.Right - 12, r.Y + 64);

        Write(g, "LICENÇA KEYAUTH", 9f, true, Theme.Dim, new RectangleF(r.X + 12, r.Y + 71, 120, 15));
        string planTag = string.IsNullOrWhiteSpace(UserSession.Plan) ? "PRO" : UserSession.Plan.ToUpperInvariant();
        Write(g, planTag, 9f, true, AccentLight, new RectangleF(r.Right - 72, r.Y + 71, 60, 15), StringAlignment.Far);

        Write(g, UserSession.KeyTitle, 16, true, Theme.Text, new RectangleF(r.X + 12, r.Y + 87, r.Width - 24, 22));
        Write(g, Trunc(UserSession.KeySubtitle, 28), 9.5f, false, Theme.Muted, new RectangleF(r.X + 12, r.Y + 109, r.Width - 24, 15));

        var track = new RectangleF(r.X + 12, r.Bottom - 12, r.Width - 24, 4);
        using (var tp = Theme.Rounded(track, 2))
        using (var tb = new SolidBrush(Color.FromArgb(46, 255, 255, 255))) g.FillPath(tb, tp);
        float frac = UserSession.KeyFraction;
        if (frac > 0f)
        {
            var bar = new RectangleF(track.X, track.Y, Math.Max(6f, track.Width * frac), track.Height);
            using var bp = Theme.Rounded(bar, 2);
            using var bb = new LinearGradientBrush(bar, Accent, AccentLight, 0f);
            g.FillPath(bb, bp);
        }

        hits.Add(new Hit
        {
            Id = "user",
            Area = r,
            Click = () =>
            {
                if (!DiscordSession.Connected && DiscordSession.State != DiscordState.Connecting)
                {
                    PushToast(ToastHost.Kind.Loading, I18n.T("toast.loading"), "Conectando ao Discord local...");
                    _ = DiscordSession.ConnectAsync();
                }
                else Go(Page.Settings);
            },
            Tooltip = DiscordSession.Connected ? "Abrir Personalização / Conta" : "Clique para reconectar Discord"
        });
    }

    private static string Trunc(string s, int max) =>
        string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s[..(max - 1)] + "…";

    private static string ShownName =>
        DiscordSession.Connected && DiscordSession.DisplayName.Length > 0
            ? DiscordSession.DisplayName
            : UserSession.Username;

    private void OnDiscordChanged()
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke(() =>
            {
                dirty = true;
                switch (DiscordSession.State)
                {
                    case DiscordState.Connected:
                        Log("Discord conectado: " + DiscordSession.DisplayName);
                        PushToast(ToastHost.Kind.Success, I18n.T("toast.success"), "Discord: " + DiscordSession.DisplayName);
                        break;
                    case DiscordState.Error:
                    case DiscordState.NotConfigured:
                        Log("Discord: " + DiscordSession.Message);
                        break;
                }
            });
        }
        catch (InvalidOperationException) { }
    }

    private void DrawScrollbar(Graphics g)
    {
        float max = PageScrollMax();
        if (max <= 1f) return;
        float viewH = H - TopBarH - 18f;
        var track = new RectangleF(W - 9f, TopBarH + 8f, 4.5f, viewH);
        using (var tp = Theme.Rounded(track, 2.2f))
        using (var tb = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
            g.FillPath(tb, tp);

        float ratio = Math.Clamp(viewH / (viewH + max), 0.14f, 0.9f);
        float thumbH = viewH * ratio;
        float thumbY = track.Y + (viewH - thumbH) * (PageScroll / max);
        var thumb = new RectangleF(track.X, thumbY, track.Width, thumbH);
        using (var thp = Theme.Rounded(thumb, 2.2f))
        using (var thb = new SolidBrush(Theme.Alpha(AccentLight, 175)))
            g.FillPath(thb, thp);

        hits.Add(new Hit
        {
            Id = "scrollbar",
            Area = new RectangleF(W - 18f, track.Y, 16f, track.Height),
            DragY = y =>
            {
                float frac = Math.Clamp((y - track.Y - thumbH / 2f) / Math.Max(1f, viewH - thumbH), 0f, 1f);
                PageScroll = frac * max;
                dirty = true;
            }
        });
    }

    private void DrawTooltip(Graphics g)
    {
        if (string.IsNullOrEmpty(hotTooltip) || OverlayOpen) return;
        Font f = F(11, true);
        SizeF sz = g.MeasureString(hotTooltip, f);
        float w = sz.Width + 20f, h = 26f;
        float x = Math.Clamp(lastMouseVirtual.X + 14f, 8f, W - w - 8f);
        float y = Math.Clamp(lastMouseVirtual.Y - 12f, TopBarH + 4f, H - h - 8f);
        var r = new RectangleF(x, y, w, h);
        using var path = Theme.Rounded(r, 7);
        using (var bg = new SolidBrush(Color.FromArgb(240, 16, 20, 30))) g.FillPath(bg, path);
        using (var pen = new Pen(Theme.Alpha(Accent, 150))) g.DrawPath(pen, path);
        Write(g, hotTooltip, 11, true, Theme.Text, r, StringAlignment.Center);
    }

    // ───────── Delegação para Pages.cs ─────────
    private void DrawPage(Graphics g)
    {
        hits.Add(new Hit { Id = "content", Area = new RectangleF(ContentX, TopBarH + 8, ContentW, H) });
        DrawBanner(g);

        float bodyTop = TopBarH + 124f;
        float endY = page switch
        {
            Page.Home     => DrawHome(g, bodyTop),
            Page.Clean    => DrawClean(g, bodyTop),
            Page.FiveM    => DrawFiveM(g, bodyTop),
            Page.Opt      => DrawOpt(g, bodyTop),
            Page.Tweaks   => DrawTweaks(g, bodyTop),
            Page.Diag     => DrawDiag(g, bodyTop),
            Page.Hardware => DrawHardware(g, bodyTop),
            Page.Monitor  => DrawMonitor(g, bodyTop),
            Page.Backup   => DrawBackup(g, bodyTop),
            Page.Logs     => DrawLogs(g, bodyTop),
            Page.Settings => DrawSettings(g, bodyTop),
            Page.About    => DrawAbout(g, bodyTop),
            _             => bodyTop + 400f
        };
        LastMeasuredHeight = Math.Max(600f, endY - TopBarH + 24f);
    }
}
