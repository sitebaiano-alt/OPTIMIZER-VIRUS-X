#nullable enable
using System.Drawing.Drawing2D;

namespace NexusSupply;

// ───────── EFEITOS VISUAIS, BANNERS TEMÁTICOS, TOASTS SUPERIORES E MODAL CARREGANDO->CONCLUÍDO ─────────
public partial class MainForm
{
    private Bitmap? bgCache;
    private string bgKey = "";

    private void EnsureBackground()
    {
        string key = $"{ClientSize.Width}x{ClientSize.Height}|{cfg.Accent}|{cfg.Grid}|{cfg.Opacity:0.00}|{cfg.GlowIntensity:0.00}";
        if (bgCache != null && key == bgKey) return;
        bgKey = key;
        bgCache?.Dispose();
        bgCache = new Bitmap(ClientSize.Width, ClientSize.Height);
        using var g = Graphics.FromImage(bgCache);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);
        g.TranslateTransform(origin.X, origin.Y);
        g.ScaleTransform(scale, scale);

        var all = new RectangleF(0, 0, W, H);
        using (var bg = new LinearGradientBrush(all, Theme.Bg, Theme.Bg2, 55f)) g.FillRectangle(bg, all);

        int glowMul = (int)(44 * cfg.GlowIntensity);
        Theme.RadialGlow(g, new RectangleF(760, -240, 860, 580), Accent, Math.Min(90, glowMul));
        Theme.RadialGlow(g, new RectangleF(160, 480, 980, 600), Theme.Mix(Accent, Theme.Purple, .35f), Math.Min(70, (int)(glowMul * .65f)));
        Theme.RadialGlow(g, new RectangleF(-200, -180, 560, 460), Theme.Mix(Accent, Theme.Cyan, .4f), Math.Min(60, (int)(glowMul * .5f)));

        if (cfg.Grid)
        {
            using var grid = new Pen(Theme.Alpha(Accent, 11));
            for (int x = 0; x <= W; x += 64) g.DrawLine(grid, x, 0, x, H);
            for (int y = 0; y <= H; y += 64) g.DrawLine(grid, 0, y, W, y);
        }

        using var vpath = new GraphicsPath();
        vpath.AddRectangle(all);
        using var vignette = new PathGradientBrush(vpath)
        {
            CenterColor = Color.FromArgb(0, 0, 0, 0),
            SurroundColors = new[] { Color.FromArgb(145, 0, 0, 0) },
            FocusScales = new PointF(.65f, .65f)
        };
        g.FillRectangle(vignette, all);
    }

    private void DrawBackground(Graphics g)
    {
        if (!cfg.Dust) return;
        const float Reach = 145f;
        using (var pen = new Pen(Color.Transparent, 1f))
            for (int i = 0; i < dust.Count; i++)
                for (int j = i + 1; j < dust.Count; j++)
                {
                    float dx = dust[i].X - dust[j].X, dy = dust[i].Y - dust[j].Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > Reach * Reach) continue;
                    float k = 1f - (float)Math.Sqrt(d2) / Reach;
                    pen.Color = Theme.Alpha(Accent, (int)(44 * k * cfg.GlowIntensity));
                    g.DrawLine(pen, dust[i].X, dust[i].Y, dust[j].X, dust[j].Y);
                }

        foreach (var p in dust)
        {
            float f = .5f + .5f * (float)Math.Sin(time * 2f + p.Phase * 4f);
            using var halo = new SolidBrush(Theme.Alpha(Accent, 12 + (int)(16 * f)));
            g.FillEllipse(halo, p.X - p.Size, p.Y - p.Size, p.Size * 3f, p.Size * 3f);
            using var core = new SolidBrush(Theme.Alpha(Theme.Mix(Accent, Color.White, .35f), 85 + (int)(105 * f)));
            g.FillEllipse(core, p.X, p.Y, p.Size, p.Size);
        }
    }

    private void BorderRunner(Graphics g, RectangleF r, float radius, Color? tint = null)
    {
        if (!cfg.Anim) return;
        Color c = Theme.Mix(tint ?? Accent, Color.White, .35f);
        using var path = Theme.Rounded(r, radius);
        using var brush = new LinearGradientBrush(r, Color.Transparent, Color.Transparent, (time * 55f) % 360f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = new[] { 0f, .38f, .5f, .62f, 1f },
                Colors = new[] { Theme.Alpha(c, 0), Theme.Alpha(c, 0), Theme.Alpha(c, 225), Theme.Alpha(c, 0), Theme.Alpha(c, 0) }
            }
        };
        using var pen = new Pen(brush, 1.8f);
        g.DrawPath(pen, path);
    }

    // ───────── BANNER TEMÁTICO DA PÁGINA (INSPIRADO NAS REFERÊNCIAS) ─────────
    private void DrawBanner(Graphics g)
    {
        var navItem = Nav.First(n => n.Page == page);
        Color bannerBase = Theme.Mix(navItem.BannerColor, Accent, .22f);
        Color bannerDark = Theme.Mix(bannerBase, Color.Black, .55f);
        var r = new RectangleF(ContentX, TopBarH + 12f, ContentW, 98f);

        using (var path = Theme.Rounded(r, 14))
        {
            using (var grad = new LinearGradientBrush(r, bannerDark, bannerBase, 15f))
                g.FillPath(grad, path);

            // Formas orgânicas fluidas no fundo do banner
            GraphicsState st = g.Save();
            g.SetClip(path);
            float waveShift = cfg.Anim ? (float)Math.Sin(time * .8f) * 14f : 0f;
            using (var w1 = new SolidBrush(Theme.Alpha(Color.White, 18)))
                g.FillEllipse(w1, r.X + r.Width * .28f + waveShift, r.Y - 40f, r.Width * .55f, 190f);
            using (var w2 = new SolidBrush(Theme.Alpha(Theme.Mix(bannerBase, Color.White, .4f), 26)))
                g.FillEllipse(w2, r.X + r.Width * .62f - waveShift * .7f, r.Y - 30f, r.Width * .48f, 170f);
            using (var shine = new LinearGradientBrush(r, Color.FromArgb(24, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillPath(shine, path);
            g.Restore(st);

            using var border = new Pen(Theme.Alpha(Theme.Mix(bannerBase, Color.White, .4f), 90), 1f);
            g.DrawPath(border, path);
        }

        string title = (page == Page.Home ? "OLÁ, " + ShownName : I18n.T(navItem.Key)).ToUpperInvariant();
        string subKey = page switch
        {
            Page.Home => "home.sub", Page.Clean => "clean.sub", Page.FiveM => "fivem.sub",
            Page.Opt => "opt.sub", Page.Tweaks => "tweaks.sub", Page.Diag => "diag.sub",
            Page.Hardware => "hardware.sub", Page.Monitor => "monitor.sub", Page.Backup => "backup.sub",
            Page.Logs => "logs.sub", Page.Settings => "settings.sub", _ => "about.sub"
        };
        string sub = I18n.T(subKey);

        Write(g, title, 23, true, Color.White, new RectangleF(r.X + 26, r.Y + 18, r.Width - 260, 32));
        Write(g, sub, 12, false, Theme.Alpha(Color.White, 195), new RectangleF(r.X + 26, r.Y + 54, r.Width - 260, 24));

        // Relógio discreto + emblema circular com halo pontilhado giratório à direita
        WriteMono(g, DateTime.Now.ToString("HH:mm:ss"), 13, true, Theme.Alpha(Color.White, 210),
            new RectangleF(r.Right - 220, r.Y + 28, 95, 20), StringAlignment.Far);
        Write(g, DateTime.Now.ToString("dd/MM/yyyy"), 10.5f, false, Theme.Alpha(Color.White, 145),
            new RectangleF(r.Right - 220, r.Y + 50, 95, 18), StringAlignment.Far);

        float cx = r.Right - 64f, cy = r.Y + r.Height / 2f;
        var ring = new RectangleF(cx - 33, cy - 33, 66, 66);
        float rot = cfg.Anim ? (time * 24f) % 360f : 0f;
        using (var dots = new Pen(Theme.Alpha(Color.White, 140), 2f) { DashStyle = DashStyle.Dot })
            g.DrawArc(dots, ring, rot, 360f);
        using (var inner = new SolidBrush(Theme.Alpha(Color.Black, 55)))
            g.FillEllipse(inner, cx - 23, cy - 23, 46, 46);
        navItem.Icon(g, cx, cy, 22, Color.White);
    }

    // ───────── TOASTS SUPERIORES PERSONALIZADOS (CARREGANDO, PROCESSANDO, SUCESSO, CONCLUÍDO) ─────────
    private void DrawToasts(Graphics g)
    {
        var list = toasts.Items.Where(i => !i.Closed).ToList();
        if (list.Count == 0) return;

        float right = W - 22f;
        float y = TopBarH + 14f;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var it = list[i];
            float ease = Theme.EaseOutCubic(it.Anim);
            float slide = (1f - ease) * 380f;
            var r = new RectangleF(right - 344f + slide, y, 344f, 60f);
            y += 68f;
            DrawToast(g, it, r, ease);
        }
    }

    private void DrawToast(Graphics g, ToastHost.Item it, RectangleF r, float alphaMul)
    {
        bool isLoading = it.Kind == ToastHost.Kind.Loading || it.Kind == ToastHost.Kind.Processing;
        Color tint = it.Kind switch
        {
            ToastHost.Kind.Loading    => Theme.Cyan,
            ToastHost.Kind.Processing => Theme.Gold,
            ToastHost.Kind.Success    => Theme.Green,
            ToastHost.Kind.Complete   => Theme.Blue,
            ToastHost.Kind.Warning    => Theme.Orange,
            _                         => Accent
        };

        int a = (int)(242 * alphaMul);
        for (int i = 2; i >= 1; i--)
        {
            var sr = new RectangleF(r.X - i * 2, r.Y - i * 2 + 4, r.Width + i * 4, r.Height + i * 4);
            using var sp = Theme.Rounded(sr, 12 + i * 2);
            using var sb = new SolidBrush(Color.FromArgb((int)(22 * alphaMul), 0, 0, 0));
            g.FillPath(sb, sp);
        }

        using (var path = Theme.Rounded(r, 12))
        {
            using (var fill = new LinearGradientBrush(r, Color.FromArgb(a, 18, 22, 32), Color.FromArgb(a, 11, 14, 21), 90f))
                g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Alpha(tint, (int)((isLoading ? 200 : 230) * alphaMul)), 1.4f))
                g.DrawPath(pen, path);

            // Barra lateral luminosa
            GraphicsState st = g.Save();
            g.SetClip(path);
            using var side = new SolidBrush(Theme.Alpha(tint, (int)(210 * alphaMul)));
            g.FillRectangle(side, r.X, r.Y, 4, r.Height);
            g.Restore(st);
        }

        var icon = new RectangleF(r.X + 16, r.Y + r.Height / 2f - 14, 28, 28);
        if (isLoading)
            Theme.Spinner(g, icon, tint, time, 3f);
        else
        {
            Theme.SoftGlow(g, RectangleF.Inflate(icon, 6, 6), tint, (int)(65 * alphaMul), 3);
            using var ib = new SolidBrush(Theme.Alpha(tint, (int)(45 * alphaMul)));
            g.FillEllipse(ib, icon);
            using var ip = new Pen(Theme.Alpha(tint, (int)(200 * alphaMul)), 1.3f);
            g.DrawEllipse(ip, icon);
            if (it.Kind == ToastHost.Kind.Warning)
                Write(g, "!", 14, true, tint, icon, StringAlignment.Center);
            else if (it.Kind == ToastHost.Kind.Info)
                Write(g, "i", 13, true, tint, icon, StringAlignment.Center);
            else
                Icons.Check(g, icon.X + 14, icon.Y + 14, 12, Color.White);
        }

        Write(g, it.Title, 11.5f, true, Theme.Alpha(tint, (int)(255 * alphaMul)), new RectangleF(r.X + 54, r.Y + 8, r.Width - 84, 18));
        Write(g, it.Message, 11f, false, Theme.Alpha(Theme.Text, (int)(230 * alphaMul)), new RectangleF(r.X + 54, r.Y + 27, r.Width - 84, 20));

        if (it.Progress >= 0f)
        {
            var tr = new RectangleF(r.X + 54, r.Bottom - 8, r.Width - 72, 3.5f);
            using (var tp = Theme.Rounded(tr, 2)) using (var tb = new SolidBrush(Color.FromArgb(65, 255, 255, 255))) g.FillPath(tb, tp);
            var fill = new RectangleF(tr.X, tr.Y, Math.Max(4, tr.Width * it.Progress), tr.Height);
            using var p = Theme.Rounded(fill, 2);
            using var b = new LinearGradientBrush(fill, tint, Theme.Mix(tint, Color.White, .3f), 0f);
            g.FillPath(b, p);
        }

        if (it.Dismissable)
        {
            var cr = new RectangleF(r.Right - 24, r.Y + 8, 16, 16);
            TopButton(g, "toast_" + it.GetHashCode(), cr, x => Icons.Cross(g, x.X + 8, x.Y + 8, 8, Theme.Muted), tint,
                () => { it.Closed = true; dirty = true; });
        }
    }

    // ───────── HISTÓRICO DE NOTIFICAÇÕES (POPOVER DO SINO) ─────────
    private void DrawNotificationDrawer(Graphics g)
    {
        var r = new RectangleF(W - 390, TopBarH + 8, 366, 330);
        Card(g, r, 14, .6f, false, Accent);
        Write(g, "HISTÓRICO DE NOTIFICAÇÕES", 11.5f, true, Theme.Text, new RectangleF(r.X + 16, r.Y + 12, 240, 22));
        Btn(g, "notif_clear", new RectangleF(r.Right - 90, r.Y + 10, 74, 24), "Limpar", false, () =>
        {
            foreach (var it in toasts.Items.ToList()) toasts.Close(it);
            notifDrawerOpen = false;
        }, Accent, 10.5f);

        var hist = toasts.History;
        if (hist.Count == 0)
        {
            Write(g, "Nenhuma notificação recente.", 11.5f, false, Theme.Muted, new RectangleF(r.X + 16, r.Y + 60, r.Width - 32, 30));
            return;
        }
        float y = r.Y + 46;
        for (int i = 0; i < Math.Min(6, hist.Count); i++)
        {
            var it = hist[i];
            var row = new RectangleF(r.X + 12, y, r.Width - 24, 42);
            using (var rp = Theme.Rounded(row, 8))
            using (var rb = new SolidBrush(Color.FromArgb(95, 22, 28, 42))) g.FillPath(rb, rp);
            Write(g, it.Title, 10.5f, true, AccentLight, new RectangleF(row.X + 10, row.Y + 4, row.Width - 80, 16));
            WriteMono(g, it.Created.ToLocalTime().ToString("HH:mm:ss"), 9.5f, false, Theme.Dim,
                new RectangleF(row.Right - 74, row.Y + 4, 64, 16), StringAlignment.Far);
            Write(g, it.Message, 10.5f, false, Theme.Muted, new RectangleF(row.X + 10, row.Y + 20, row.Width - 20, 18));
            y += 46f;
        }
        hits.Add(new Hit { Id = "notif_bg", Area = r, Click = () => { } });
    }

    // ───────── BUSCA GLOBAL DROPDOWN ─────────
    private void DrawSearchDropdown(Graphics g)
    {
        var results = SearchGlobal(searchQuery).Take(7).ToList();
        float dw = Math.Max(420f, lastSearchRect.Width);
        float dx = Math.Min(lastSearchRect.X, W - dw - 16f);
        var r = new RectangleF(dx, TopBarH + 6, dw, Math.Max(64f, 40f + results.Count * 42f));
        Card(g, r, 12, .7f, false, Accent);
        Write(g, "RESULTADOS DA BUSCA", 10, true, Theme.Muted, new RectangleF(r.X + 14, r.Y + 8, 220, 18));
        if (results.Count == 0)
        {
            Write(g, I18n.T("search.empty"), 11.5f, false, Theme.Dim, new RectangleF(r.X + 14, r.Y + 30, r.Width - 28, 24));
            return;
        }
        float y = r.Y + 30f;
        for (int i = 0; i < results.Count; i++)
        {
            var res = results[i];
            var row = new RectangleF(r.X + 10, y, r.Width - 20, 36);
            float h = Hover("sres_" + i);
            using (var rp = Theme.Rounded(row, 8))
            using (var rb = new SolidBrush(Theme.Alpha(Accent, 18 + (int)(65 * h)))) g.FillPath(rb, rp);
            Write(g, res.Title, 11.5f, true, Theme.Text, new RectangleF(row.X + 12, row.Y + 2, row.Width - 130, 18));
            Write(g, res.Subtitle, 10f, false, Theme.Muted, new RectangleF(row.X + 12, row.Y + 18, row.Width - 130, 16));
            Write(g, res.Badge, 10f, true, AccentLight, new RectangleF(row.Right - 115, row.Y, 105, row.Height), StringAlignment.Far);
            hits.Add(new Hit { Id = "sres_" + i, Area = row, Click = () => { searchFocus = false; res.Activate(); } });
            y += 40f;
        }
    }

    // ───────── MODAL FUTURISTA: CARREGANDO -> PROCESSANDO -> CONCLUÍDO ─────────
    private void DrawOverlay(Graphics g)
    {
        float k = Theme.EaseOutCubic(overlayFade);
        using (var scrim = new SolidBrush(Color.FromArgb((int)(195 * k), 4, 6, 12)))
            g.FillRectangle(scrim, 0, 0, W, H);

        Color stateCol = OverlayCompleted ? Theme.Green : AccentLight;
        var card = new RectangleF(W / 2f - 275f, H / 2f - 118f, 550f, 236f);

        for (int i = 4; i >= 1; i--)
        {
            var sr = new RectangleF(card.X - i * 3, card.Y - i * 3 + 6, card.Width + i * 6, card.Height + i * 6);
            using var sp = Theme.Chamfered(sr, 16 + i * 2);
            using var sb = new SolidBrush(Color.FromArgb((int)(24 * k), 0, 0, 0));
            g.FillPath(sb, sp);
        }

        using (var path = Theme.Chamfered(card, 16))
        {
            using (var fill = new LinearGradientBrush(card,
                Color.FromArgb((int)(248 * k), 16, 20, 32),
                Color.FromArgb((int)(248 * k), 9, 12, 20), 90f))
                g.FillPath(fill, path);

            Theme.SoftGlow(g, new RectangleF(card.X + 40, card.Y - 40, card.Width - 80, 120), stateCol, (int)(38 * k), 4);
            using (var pen = new Pen(Theme.Alpha(stateCol, (int)(210 * k)), 1.6f))
                g.DrawPath(pen, path);
        }
        if (cfg.Anim) Theme.Shimmer(g, card, 16, Theme.Mix(stateCol, Color.White, .35f), time);

        // Anel / Check à esquerda
        var ring = new RectangleF(card.X + 34, card.Y + 46, 118, 118);
        if (OverlayCompleted)
        {
            Theme.ProgressRing(g, ring, 1f, Theme.Green, 6.5f, true, 0f);
            Theme.SoftGlow(g, RectangleF.Inflate(ring, 12, 12), Theme.Green, 75, 4);
            Icons.Check(g, ring.X + ring.Width / 2f, ring.Y + ring.Height / 2f, 38, Color.White);
        }
        else
        {
            Theme.ProgressRing(g, ring, shownOverlayProgress, AccentLight, 6.5f, true, (time * 180f) % 360f);
            string pctText = ((int)Math.Round(shownOverlayProgress * 100f)) + "%";
            Write(g, pctText, 22, true, Color.White, ring, StringAlignment.Center);
        }

        // Cabeçalho do estado
        string headerBadge = OverlayCompleted
            ? I18n.T("done.banner")
            : $"{I18n.T("toast.processing")} • {OverlayTitle.ToUpperInvariant()}";
        Write(g, headerBadge, 11.5f, true, stateCol, new RectangleF(card.X + 178, card.Y + 42, card.Width - 204, 20));
        Write(g, OverlayCompleted ? "CONCLUÍDO - CONCLUÍDO" : OverlayTitle, 20, true, Color.White,
            new RectangleF(card.X + 178, card.Y + 64, card.Width - 204, 30));
        Write(g, string.IsNullOrEmpty(OverlayStep) ? "…" : OverlayStep, 12, false, Theme.Muted,
            new RectangleF(card.X + 178, card.Y + 98, card.Width - 204, 24));

        // Barra de progresso chanfrada/neon (como na referência)
        var tr = new RectangleF(card.X + 178, card.Y + 136, card.Width - 204, 10);
        using (var tp = Theme.Rounded(tr, 4))
        using (var tb = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
            g.FillPath(tb, tp);
        float fillW = Math.Max(10f, tr.Width * (OverlayCompleted ? 1f : Math.Clamp(shownOverlayProgress, 0.02f, 1f)));
        var fr = new RectangleF(tr.X, tr.Y, fillW, tr.Height);
        using (var fp = Theme.Rounded(fr, 4))
        using (var fb = new LinearGradientBrush(fr, stateCol, Theme.Mix(stateCol, Color.White, .35f), 0f))
            g.FillPath(fb, fp);
        Theme.SoftGlow(g, new RectangleF(fr.Right - 14, tr.Y - 10, 28, 30), stateCol, 85, 3);

        if (!OverlayCompleted && OverlayCancel != null)
        {
            Btn(g, "ovcancel", new RectangleF(card.Right - 118, card.Bottom - 48, 96, 32), I18n.T("cancel"), false,
                () => { OverlayCancel?.Invoke(); dirty = true; }, Theme.Red, 11);
        }
        else if (!OverlayCompleted)
        {
            Write(g, I18n.T("wait"), 10.5f, false, Theme.Muted, new RectangleF(card.Right - 130, card.Bottom - 44, 108, 22), StringAlignment.Far);
        }

        hits.Add(new Hit { Id = "scrim", Area = new RectangleF(0, 0, W, H), Click = () => { } });
    }
}
