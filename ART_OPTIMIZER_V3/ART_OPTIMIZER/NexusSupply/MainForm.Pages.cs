#nullable enable
using System.Drawing.Drawing2D;
using System.Text;

namespace NexusSupply;

// ───────── DESENHO DE TODAS AS PÁGINAS (RESPONSIVO A ContentX / ContentW) ─────────
public partial class MainForm
{
    private void DrawProgressBar(Graphics g, RectangleF r, float pct, Color col, bool glow = true)
    {
        pct = Math.Clamp(pct, 0f, 1f);
        using (var tp = Theme.Rounded(r, r.Height / 2f))
        using (var tb = new SolidBrush(Color.FromArgb(65, 255, 255, 255)))
            g.FillPath(tb, tp);
        if (pct > 0.005f)
        {
            var fr = new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * pct), r.Height);
            using var fp = Theme.Rounded(fr, r.Height / 2f);
            using var fb = new LinearGradientBrush(fr, col, Theme.Mix(col, Color.White, .28f), 0f);
            g.FillPath(fb, fp);
            if (glow) Theme.SoftGlow(g, new RectangleF(fr.Right - 10, r.Y - 6, 20, r.Height + 12), col, 55, 3);
        }
    }

    // ───────── 1. INÍCIO (HOME) ─────────
    public float DrawHome(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        float heroW = w * 0.40f;
        float sumW = w - heroW - 14f;

        var hero = new RectangleF(x, top, heroW, 212);
        Card(g, hero, 14, .4f, true);
        BorderRunner(g, hero, 14);
        Write(g, "CENTRO DE DESEMPENHO", 10.5f, true, AccentLight, new RectangleF(hero.X + 20, hero.Y + 16, hero.Width - 40, 18));
        Write(g, "Seu PC no máximo.", 24, true, Theme.Text, new RectangleF(hero.X + 20, hero.Y + 40, hero.Width - 40, 32));
        Write(g, "Otimização segura, reversível e em tempo real.", 11.5f, false, Theme.Muted, new RectangleF(hero.X + 20, hero.Y + 76, hero.Width - 40, 22));
        float b1W = (hero.Width - 50) * 0.62f;
        float b2W = (hero.Width - 50) * 0.38f;
        Btn(g, "extreme", new RectangleF(hero.X + 20, hero.Bottom - 58, b1W, 40), "✦  MODO EXTREMO", true, RunExtremeOverlay, Accent, 12);
        Btn(g, "restore", new RectangleF(hero.X + 20 + b1W + 10, hero.Bottom - 58, b2W, 40), "RESTAURAR", false, RestoreAll, Theme.Gold, 11.5f);

        var sum = new RectangleF(hero.Right + 14, top, sumW, 212);
        Card(g, sum, 14);
        Write(g, "RESUMO DO SISTEMA", 11.5f, true, Theme.Text, new RectangleF(sum.X + 20, sum.Y + 14, 240, 20));
        Write(g, "●  TEMPO REAL", 10, true, Theme.Green, new RectangleF(sum.Right - 140, sum.Y + 14, 120, 20), StringAlignment.Far);
        float gxStep = sum.Width / 3f;
        DrawGauge(g, sum.X + gxStep * 0.5f, top + 92, "CPU", shownCpu, cpuAvailable, "Processador");
        DrawGauge(g, sum.X + gxStep * 1.5f, top + 92, "RAM", shownRam, ramAvailable, ramText);
        DrawGauge(g, sum.X + gxStep * 2.5f, top + 92, "DISCO C:", shownDisk, diskAvailable, diskText);

        float row2Y = top + 226f;
        float chartW = w * 0.65f;
        float actW = w - chartW - 14f;
        var chart = new RectangleF(x, row2Y, chartW, 224);
        Card(g, chart, 14);
        Write(g, "USO DA CPU AO VIVO", 11.5f, true, Theme.Text, new RectangleF(chart.X + 20, chart.Y + 14, 240, 20));
        Write(g, cpuAvailable ? $"{cpu:0}% atual" : "...", 10.5f, true, AccentLight, new RectangleF(chart.Right - 130, chart.Y + 14, 110, 20), StringAlignment.Far);
        DrawSparkline(g, new RectangleF(chart.X + 54, chart.Y + 46, chart.Width - 76, chart.Height - 64));

        var act = new RectangleF(chart.Right + 14, row2Y, actW, 224);
        Card(g, act, 14);
        Write(g, "ATIVIDADE RECENTE", 11.5f, true, Theme.Text, new RectangleF(act.X + 18, act.Y + 14, act.Width - 36, 20));
        for (int i = 0; i < Math.Min(5, activity.Count); i++)
            Write(g, activity[i], 10.5f, false, i == 0 ? Theme.Text : Theme.Muted, new RectangleF(act.X + 18, act.Y + 42 + i * 21, act.Width - 36, 19));
        using (var line = new Pen(Theme.Alpha(Accent, 45))) g.DrawLine(line, act.X + 18, act.Bottom - 62, act.Right - 18, act.Bottom - 62);
        Write(g, "Ping (1.1.1.1)", 10.5f, false, Theme.Muted, new RectangleF(act.X + 18, act.Bottom - 54, 120, 20));
        Write(g, pingText, 11f, true, AccentLight, new RectangleF(act.Right - 130, act.Bottom - 54, 112, 20), StringAlignment.Far);
        Write(g, "Uptime", 10.5f, false, Theme.Muted, new RectangleF(act.X + 18, act.Bottom - 30, 120, 20));
        Write(g, UptimeText(), 11f, true, Theme.Text, new RectangleF(act.Right - 130, act.Bottom - 30, 112, 20), StringAlignment.Far);

        float row3Y = row2Y + 238f;
        Write(g, "ACESSO RÁPIDO", 10.5f, true, Theme.Muted, new RectangleF(x, row3Y, 260, 18));
        (Page P, string Label, Color Col)[] quick =
        {
            (Page.Clean,  "Limpeza Segura",      Theme.Green),
            (Page.Tweaks, "Tweaks & FPS Boost",  Theme.Blue),
            (Page.FiveM,  "FiveM Optimizer",     Theme.Orange),
            (Page.Diag,   "Diagnóstico & Bench", Theme.Red),
        };
        float qw = (w - 36f) / 4f;
        for (int i = 0; i < quick.Length; i++)
        {
            var q = quick[i];
            Btn(g, "qhome_" + i, new RectangleF(x + i * (qw + 12f), row3Y + 24, qw, 46), q.Label + " →", false, () => Go(q.P), q.Col, 12);
        }
        return row3Y + 84f;
    }

    private void DrawGauge(Graphics g, float cx, float cy, string title, float value, bool available, string caption)
    {
        var ring = new RectangleF(cx - 44, cy - 44, 88, 88);
        using (var track = new Pen(Color.FromArgb(42, 255, 255, 255), 8.5f)) g.DrawEllipse(track, ring);
        if (available)
        {
            Color c = value >= 90 ? Theme.Red : value >= 70 ? Theme.Gold : AccentLight;
            float sweep = Math.Max(2f, 3.6f * value);
            using (var halo = new Pen(Theme.Alpha(c, 45), 14f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(halo, ring, -90, sweep);
            using var arc = new Pen(c, 8.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arc, ring, -90, sweep);
        }
        Write(g, available ? value.ToString("0") + "%" : "--", 20, true, Theme.Text, new RectangleF(ring.X, ring.Y + 18, ring.Width, 28), StringAlignment.Center);
        Write(g, title, 9.5f, true, Theme.Muted, new RectangleF(ring.X, ring.Y + 46, ring.Width, 16), StringAlignment.Center);
        Write(g, caption, 10f, false, Theme.Muted, new RectangleF(cx - 78, cy + 52, 156, 18), StringAlignment.Center);
    }

    private void DrawSparkline(Graphics g, RectangleF r)
    {
        using (var grid = new Pen(Color.FromArgb(28, 255, 255, 255)))
            for (int i = 0; i <= 4; i++)
            {
                float y = r.Y + r.Height * i / 4f;
                g.DrawLine(grid, r.X, y, r.Right, y);
                Write(g, (100 - 25 * i) + "%", 9.5f, false, Theme.Dim, new RectangleF(r.X - 38, y - 8, 34, 16), StringAlignment.Far);
            }
        if (cpuHistory.Count < 2) return;
        float step = r.Width / (HistorySize - 1f);
        var pts = new List<PointF>();
        for (int i = 0; i < cpuHistory.Count; i++)
            pts.Add(new PointF(r.Right - (cpuHistory.Count - 1 - i) * step, r.Bottom - r.Height * cpuHistory[i] / 100f));
        var area = new List<PointF>(pts) { new PointF(pts[^1].X, r.Bottom), new PointF(pts[0].X, r.Bottom) };
        using (var fill = new LinearGradientBrush(r, Theme.Alpha(Accent, 85), Theme.Alpha(Accent, 0), 90f)) g.FillPolygon(fill, area.ToArray());
        using (var glow = new Pen(Theme.Alpha(Accent, 55), 7f) { LineJoin = LineJoin.Round }) g.DrawLines(glow, pts.ToArray());
        using (var line = new Pen(AccentLight, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(line, pts.ToArray());

        PointF head = pts[^1];
        Theme.SoftGlow(g, new RectangleF(head.X - 14, head.Y - 14, 28, 28), AccentLight, 95, 4);
        g.FillEllipse(Brushes.White, head.X - 4, head.Y - 4, 8, 8);
    }

    // ───────── 2. LIMPEZA (INSPIRADO NA IMAGEM LIMPEZA) ─────────
    public float DrawClean(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        var card = new RectangleF(x, top, w, 390);
        Card(g, card, 14);
        Write(g, "SELECIONE OS ITENS PARA LIMPEZA SEGURA", 12, true, Theme.Text, new RectangleF(card.X + 22, card.Y + 18, 500, 22));
        Btn(g, "clean_allchk", new RectangleF(card.Right - 220, card.Y + 14, 96, 28), "Marcar todos", false,
            () => { foreach (var c in cleanOptions) c.Checked = true; }, Accent, 10.5f);
        Btn(g, "clean_nonechk", new RectangleF(card.Right - 116, card.Y + 14, 96, 28), "Desmarcar", false,
            () => { foreach (var c in cleanOptions) c.Checked = false; }, Theme.Muted, 10.5f);

        float cy = card.Y + 54f;
        foreach (var opt in cleanOptions)
        {
            string badge = opt.RequiresAdmin ? "[admin]" : "";
            Checkbox(g, opt.Id, new RectangleF(card.X + 24, cy, w - 48, 30), opt.Checked, opt.Label,
                () => opt.Checked = !opt.Checked, badge);
            cy += 34f;
        }

        Btn(g, "clean_sel", new RectangleF(card.X + 24, card.Bottom - 58, 190, 40), "Limpar selecionados", true,
            () => RunSelectedClean(false), Accent, 12.5f);
        Btn(g, "clean_full", new RectangleF(card.X + 228, card.Bottom - 58, 180, 40), "Limpeza Completa", false,
            () => RunSelectedClean(true), Theme.Green, 12.5f);
        Btn(g, "clean_mgr", new RectangleF(card.Right - 220, card.Bottom - 58, 196, 40), "Limpeza de Disco Windows", false,
            () => RunQuickAction("Limpeza de Disco", () => { Sys.Open("cleanmgr.exe"); return "Ferramenta cleanmgr aberta."; }), Theme.Muted, 11.5f);

        return card.Bottom + 20f;
    }

    // ───────── 3. FIVEM (INSPIRADO NAS IMAGENS FIVEM + DROPDOWN CITIZENS) ─────────
    public float DrawFiveM(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;

        // Card 1: Limpeza de Cache & Arquivos
        var c1 = new RectangleF(x, top, w, 152);
        Card(g, c1, 14);
        Write(g, "Limpeza de Cache & Arquivos", 14, true, Theme.Text, new RectangleF(c1.X + 22, c1.Y + 16, 400, 24));
        Write(g, "•  Limpa cache local, server-cache e priv (resolve travamentos e texturas invisíveis)", 11.5f, false, Theme.Muted, new RectangleF(c1.X + 26, c1.Y + 44, w - 50, 20));
        Write(g, "•  Remove logs antigos do jogo e registros de crashes", 11.5f, false, Theme.Muted, new RectangleF(c1.X + 26, c1.Y + 66, w - 50, 20));
        Btn(g, "fm_clean", new RectangleF(c1.X + 22, c1.Bottom - 52, 195, 38), "Otimizar FiveM agora", true,
            () => RunWithOverlay("Otimizar FiveM", new (string, Func<string>)[]
            {
                ("Limpando cache, logs e crashes", Sys.FiveMCleanAll),
                ("Limpando shader cache CitizenFX", Sys.FiveMClearShaderCache),
            }), Theme.Blue, 12);
        Btn(g, "fm_folder", new RectangleF(c1.X + 228, c1.Bottom - 52, 165, 38), "Abrir pasta FiveM", false, () =>
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM");
            if (Directory.Exists(p)) Sys.Open("explorer.exe", p);
            else PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Pasta do FiveM não encontrada.");
        }, Accent, 11.5f);

        // Card 2: Diagnóstico & Otimização Avançada
        var c2 = new RectangleF(x, c1.Bottom + 14, w, 204);
        Card(g, c2, 14);
        Write(g, "Diagnóstico & Otimização Avançada", 14, true, Theme.Text, new RectangleF(c2.X + 22, c2.Y + 16, 450, 22));
        Write(g, "Analisa o FiveM (cache, disco SSD/HDD, integridade) e aplica otimizações seguras de energia, memória e GPU.", 11.5f, false, Theme.Muted, new RectangleF(c2.X + 22, c2.Y + 40, w - 44, 20));

        Btn(g, "fm_analise", new RectangleF(c2.X + 22, c2.Y + 68, 160, 36), "Analisar Sistema", true,
            () => { RefreshFiveMAsync(); PushToast(ToastHost.Kind.Info, I18n.T("toast.info"), "Analisando instalação do FiveM..."); }, Theme.Blue, 12);
        Btn(g, "fm_full", new RectangleF(c2.X + 194, c2.Y + 68, 180, 36), "Otimização Completa", false,
            () => RunWithOverlay("Otimização Completa FiveM", new (string, Func<string>)[]
            {
                ("Limpando cache e shaders", Sys.FiveMCleanAll),
                ("Prioridade Alta no FiveM", Sys.FiveMHighPriority),
                ("Ativando Modo de Jogo e Energia Máxima", () => { Sys.GameMode(); return Sys.PowerMax(); }),
                ("Aplicando CitizenConfig otimizado", () => Sys.ApplyFiveMPreset(Sys.FiveMPresets[fivemPresetIdx].Id)),
            }), Theme.Cyan, 12);
        Btn(g, "fm_rest", new RectangleF(c2.X + 386, c2.Y + 68, 130, 36), "Restaurar", false,
            () => RunWithOverlay("Restaurar FiveM", new (string, Func<string>)[]
            {
                ("Revertendo arquivos e registro", () => Undo.RestoreMatching(e => e.Label.Contains("FiveM") || e.Label.Contains("Citizen")) + " item(ns) restaurado(s)."),
            }), Theme.Gold, 12);

        Write(g, "Cache do FiveM", 11, false, Theme.Muted, new RectangleF(c2.X + 22, c2.Y + 114, 200, 18));
        Write(g, fivemStatus.Installed ? Sys.Fmt(fivemStatus.CacheBytes) : "Não instalado", 11, true, Theme.Text,
            new RectangleF(c2.Right - 220, c2.Y + 114, 198, 18), StringAlignment.Far);
        DrawProgressBar(g, new RectangleF(c2.X + 22, c2.Y + 134, w - 44, 6),
            Math.Clamp(fivemStatus.CacheBytes / (2f * 1024f * 1024f * 1024f), 0f, 1f), Theme.Orange);

        Write(g, "Disco", 11, false, Theme.Muted, new RectangleF(c2.X + 22, c2.Y + 148, 200, 18));
        Write(g, fivemStatus.DriveInfoText, 11, true, Theme.Text, new RectangleF(c2.Right - 260, c2.Y + 148, 238, 18), StringAlignment.Far);
        DrawProgressBar(g, new RectangleF(c2.X + 22, c2.Y + 168, w - 44, 6), (100f - fivemStatus.DriveFreePct) / 100f, AccentLight);
        Write(g, "•  " + fivemStatus.SsdNote, 11, false, fivemStatus.OnSsd ? Theme.Green : Theme.Gold, new RectangleF(c2.X + 22, c2.Y + 180, w - 44, 18));

        // Card 3: Presets & Citizens Otimizados
        var c3 = new RectangleF(x, c2.Bottom + 14, w, 178);
        Card(g, c3, 14);
        Write(g, "Presets Gráficos & CitizenConfig (Otimização Real)", 14, true, Theme.Text, new RectangleF(c3.X + 22, c3.Y + 16, 520, 22));
        Write(g, "Escolha um perfil otimizado para seu PC. Faz backup automático em Undo antes de aplicar.", 11, false, Theme.Muted, new RectangleF(c3.X + 22, c3.Y + 40, w - 44, 18));

        var selPreset = Sys.FiveMPresets[fivemPresetIdx];
        var ddRect = new RectangleF(c3.X + 22, c3.Y + 66, w - 44, 36);
        using (var dp = Theme.Rounded(ddRect, 8))
        {
            using var df = new SolidBrush(Color.FromArgb(200, 12, 16, 24)); g.FillPath(df, dp);
            using var db = new Pen(Theme.Alpha(Accent, fivemDropdownOpen ? 220 : 90)); g.DrawPath(db, dp);
        }
        Write(g, selPreset.Name, 12, true, Theme.Text, new RectangleF(ddRect.X + 14, ddRect.Y, ddRect.Width - 44, ddRect.Height));
        Write(g, fivemDropdownOpen ? "▲" : "▼", 11, true, Theme.Muted, new RectangleF(ddRect.Right - 34, ddRect.Y, 24, ddRect.Height), StringAlignment.Center);
        RegisterHit("fivem_preset_btn", ddRect, () => { fivemDropdownOpen = !fivemDropdownOpen; dirty = true; });

        Write(g, selPreset.Desc, 11, false, Theme.Muted, new RectangleF(c3.X + 22, c3.Y + 108, w - 44, 18));
        Btn(g, "fm_apply_preset", new RectangleF(c3.X + 22, c3.Bottom - 46, 220, 34), "Instalar: " + selPreset.Name, true,
            () => RunQuickAction("Preset FiveM", () => Sys.ApplyFiveMPreset(selPreset.Id), true, $"Aplicar perfil '{selPreset.Name}' (com backup automático)?"), Theme.Blue, 11.5f);

        // Cards lado a lado PC Fraco / PC Médio
        float halfW = (w - 14f) / 2f;
        float rowCardsY = c3.Bottom + 14f;
        var cf1 = new RectangleF(x, rowCardsY, halfW, 130);
        Card(g, cf1, 14);
        Write(g, "PC Fraco (Sem Água / Máx FPS)", 13.5f, true, Theme.Text, new RectangleF(cf1.X + 20, cf1.Y + 16, cf1.Width - 40, 22));
        Write(g, "Otimizado para ganho máximo de FPS reduzindo sombras, reflexos e água.", 11, false, Theme.Muted, new RectangleF(cf1.X + 20, cf1.Y + 42, cf1.Width - 40, 34), StringAlignment.Near, StringAlignment.Near);
        Btn(g, "fm_low", new RectangleF(cf1.X + 20, cf1.Bottom - 46, 175, 34), "Aplicar (PC Fraco)", true,
            () => RunQuickAction("Preset PC Fraco", () => Sys.ApplyFiveMPreset("low_water"), true), Theme.Blue, 11.5f);

        var cf2 = new RectangleF(cf1.Right + 14, rowCardsY, halfW, 130);
        Card(g, cf2, 14);
        Write(g, "PC Médio (Equilibrado)", 13.5f, true, Theme.Text, new RectangleF(cf2.X + 20, cf2.Y + 16, cf2.Width - 40, 22));
        Write(g, "Mantém efeitos visuais essenciais melhorando estabilidade e carregamento de texturas.", 11, false, Theme.Muted, new RectangleF(cf2.X + 20, cf2.Y + 42, cf2.Width - 40, 34), StringAlignment.Near, StringAlignment.Near);
        Btn(g, "fm_med", new RectangleF(cf2.X + 20, cf2.Bottom - 46, 175, 34), "Aplicar (PC Médio)", true,
            () => RunQuickAction("Preset PC Médio", () => Sys.ApplyFiveMPreset("med_water"), true), Theme.Blue, 11.5f);

        // Dropdown menu aberto por cima
        if (fivemDropdownOpen)
        {
            var menu = new RectangleF(ddRect.X, ddRect.Bottom + 4, ddRect.Width, Sys.FiveMPresets.Length * 34f + 8f);
            Card(g, menu, 10, .8f, false, Accent);
            for (int i = 0; i < Sys.FiveMPresets.Length; i++)
            {
                int idx = i;
                var itemR = new RectangleF(menu.X + 6, menu.Y + 4 + i * 34f, menu.Width - 12, 30f);
                bool sel = i == fivemPresetIdx;
                float hv = Hover("fivem_dd_" + i);
                if (sel || hv > .05f)
                {
                    using var ip = Theme.Rounded(itemR, 6);
                    using var ib = new SolidBrush(Theme.Alpha(Accent, sel ? 95 : (int)(55 * hv)));
                    g.FillPath(ib, ip);
                }
                Write(g, Sys.FiveMPresets[i].Name, 11.5f, sel, Theme.Text, new RectangleF(itemR.X + 12, itemR.Y, itemR.Width - 24, itemR.Height));
                RegisterHit("fivem_dd_" + i, itemR, () => { fivemPresetIdx = idx; fivemDropdownOpen = false; });
            }
        }

        return rowCardsY + 144f;
    }

    // ───────── 4. OTIMIZAÇÃO & SERVIÇOS (INSPIRADO NAS IMAGENS OTIMIZACAO) ─────────
    public float DrawOpt(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;

        // Card 1: Ações rápidas
        var qCard = new RectangleF(x, top, w, 72);
        Card(g, qCard, 14);
        Btn(g, "opt_ram", new RectangleF(qCard.X + 18, qCard.Y + 17, 130, 38), "Liberar RAM", true,
            () => RunQuickAction("Liberar RAM", Sys.FreeRam), Theme.Blue, 12);
        Btn(g, "opt_dns", new RectangleF(qCard.X + 158, qCard.Y + 17, 120, 38), "Flush DNS", false,
            () => RunQuickAction("Flush DNS", Sys.FlushDns), Accent, 12);
        Btn(g, "opt_ip", new RectangleF(qCard.X + 288, qCard.Y + 17, 120, 38), "Renovar IP", false,
            () => RunQuickAction("Renovar IP", Sys.RenewIp, true, "Renovar IP pode desconectar por alguns segundos. Continuar?"), Accent, 12);
        Btn(g, "opt_arp", new RectangleF(qCard.X + 418, qCard.Y + 17, 120, 38), "Limpar ARP", false,
            () => RunQuickAction("Limpar ARP", Sys.FlushArp), Accent, 12);
        Btn(g, "opt_ping", new RectangleF(qCard.X + 548, qCard.Y + 17, 130, 38), "Testar Ping", false,
            () => RunQuickAction("Ping 1.1.1.1", Sys.PingTest), Theme.Cyan, 12);

        // Card 2: Serviços seguros para desativar
        float svcBoxH = Math.Max(260f, servicesList.Count * 32f + 175f);
        var sCard = new RectangleF(x, qCard.Bottom + 14, w, svcBoxH);
        Card(g, sCard, 14);
        Write(g, "Serviços (seguros para desativar)", 14, true, Theme.Text, new RectangleF(sCard.X + 20, sCard.Y + 16, 420, 22));
        Write(g, "Apenas serviços que não afetam a usabilidade do Windows (telemetria, fax, Xbox, mapas offline). Backup automático salvo.",
            11, false, Theme.Muted, new RectangleF(sCard.X + 20, cY(sCard, 40), w - 40, 18));

        float listStartY = sCard.Y + 68f;
        if (!Sys.IsAdmin())
        {
            Write(g, "Você não está como administrador — alterar serviços exige elevação.", 11, true, Theme.Gold,
                new RectangleF(sCard.X + 20, listStartY, w - 40, 20));
            Btn(g, "opt_readmin", new RectangleF(sCard.X + 20, listStartY + 24, 220, 34), "Reiniciar como administrador", true,
                Sys.RestartAsAdmin, Theme.Gold, 11.5f);
            listStartY += 66f;
        }

        Btn(g, "opt_svcref", new RectangleF(sCard.X + 20, listStartY, 130, 30), "Atualizar lista", false, RefreshServicesAsync, Accent, 11);
        float sy = listStartY + 40f;
        if (!servicesLoaded)
        {
            Write(g, "Carregando serviços do Windows...", 11.5f, false, Theme.Muted, new RectangleF(sCard.X + 24, sy, 320, 24));
        }
        else
        {
            foreach (var sv in servicesList)
            {
                Checkbox(g, "svc_" + sv.ServiceName, new RectangleF(sCard.X + 22, sy, w - 200, 26), sv.Selected,
                    sv.DisplayName, () => sv.Selected = !sv.Selected);
                Color stC = sv.IsDisabled ? Theme.Dim : sv.IsRunning ? Theme.Green : Theme.Muted;
                Write(g, sv.StatusText, 10.5f, true, stC, new RectangleF(sCard.Right - 170, sy, 145, 26), StringAlignment.Far);
                sy += 31f;
            }
        }
        Btn(g, "opt_svcdis", new RectangleF(sCard.X + 20, sCard.Bottom - 50, 185, 36), "Desativar selecionados", true, () =>
        {
            var sel = servicesList.Where(s => s.Selected).ToList();
            if (sel.Count == 0) { PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Marque ao menos um serviço."); return; }
            if (!Sys.IsAdmin()) { PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Reinicie como Administrador para alterar serviços."); return; }
            if (!Ask($"Desativar {sel.Count} serviço(s) selecionado(s)?")) return;
            RunWithOverlay("Desativar Serviços", sel.Select(s => (s.DisplayName, (Func<string>)(() => Sys.SetServiceDisabled(s.ServiceName, s.DisplayName, true)))));
            RefreshServicesAsync();
        }, Theme.Gold, 11.5f);

        Btn(g, "opt_svcen", new RectangleF(sCard.X + 216, sCard.Bottom - 50, 185, 36), "Reativar selecionados", false, () =>
        {
            var sel = servicesList.Where(s => s.Selected).ToList();
            if (sel.Count == 0) return;
            if (!Sys.IsAdmin()) { PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Reinicie como Administrador."); return; }
            RunWithOverlay("Reativar Serviços", sel.Select(s => (s.DisplayName, (Func<string>)(() => Sys.SetServiceDisabled(s.ServiceName, s.DisplayName, false)))));
            RefreshServicesAsync();
        }, Theme.Green, 11.5f);

        // Card 3: Programas na Inicialização
        float stH = Math.Max(140f, startupList.Count * 42f + 98f);
        var stCard = new RectangleF(x, sCard.Bottom + 14, w, stH);
        Card(g, stCard, 14);
        Write(g, "Programas na Inicialização", 14, true, Theme.Text, new RectangleF(stCard.X + 20, stCard.Y + 16, 400, 22));
        Write(g, "Aplicativos que iniciam com o Windows. Desative os desnecessários para acelerar o boot.", 11, false, Theme.Muted, new RectangleF(stCard.X + 20, stCard.Y + 38, w - 40, 18));
        Btn(g, "opt_stref", new RectangleF(stCard.Right - 145, stCard.Y + 16, 125, 30), "Atualizar lista", false, RefreshStartupAsync, Accent, 11);

        float iy = stCard.Y + 68f;
        if (startupList.Count == 0)
            Write(g, "Nenhum item de inicialização detectado no Registro.", 11.5f, false, Theme.Muted, new RectangleF(stCard.X + 20, iy, w - 40, 24));
        else
        {
            for (int i = 0; i < startupList.Count; i++)
            {
                var item = startupList[i];
                var row = new RectangleF(stCard.X + 20, iy, w - 40, 36);
                using (var rp = Theme.Rounded(row, 8))
                using (var rb = new SolidBrush(Color.FromArgb(90, 20, 26, 38))) g.FillPath(rb, rp);
                Write(g, $"{item.Name}  [{item.Hive}]", 12, true, Theme.Text, new RectangleF(row.X + 12, row.Y + 2, row.Width - 135, 18));
                Write(g, item.Command, 9.5f, false, Theme.Dim, new RectangleF(row.X + 12, row.Y + 18, row.Width - 135, 16));
                Btn(g, "st_dis_" + i, new RectangleF(row.Right - 110, row.Y + 5, 98, 26), "Desativar", false, () =>
                {
                    RunQuickAction("Inicialização", () =>
                    {
                        string msg = Sys.DisableStartupItem(item);
                        RefreshStartupAsync();
                        return msg;
                    }, true, $"Desativar '{item.Name}' da inicialização? (Backup salvo no Undo)");
                }, Theme.Red, 10.5f);
                iy += 42f;
            }
        }

        // Card 4: Integridade do Windows (SFC + DISM)
        var intCard = new RectangleF(x, stCard.Bottom + 14, w, 116);
        Card(g, intCard, 14);
        Write(g, "Integridade do Windows", 14, true, Theme.Text, new RectangleF(intCard.X + 20, intCard.Y + 16, 360, 22));
        Write(g, "Executa SFC /SCANNOW + DISM RestoreHealth para reparar arquivos corrompidos. Requer administrador.", 11, false, Theme.Muted, new RectangleF(intCard.X + 20, intCard.Y + 40, w - 40, 18));
        Btn(g, "opt_sfc", new RectangleF(intCard.X + 20, intCard.Bottom - 48, 175, 36), "Rodar SFC + DISM", true, () =>
        {
            if (!Ask("Executar DISM RestoreHealth e SFC /scannow? Pode levar alguns minutos.")) return;
            RunWithOverlay("Integridade do Windows", new (string, Func<string>)[]
            {
                ("Executando DISM RestoreHealth", () => { Sys.Exec("DISM.exe", "/Online /Cleanup-Image /RestoreHealth", !Sys.IsAdmin()); return "DISM concluído."; }),
                ("Executando SFC /SCANNOW",       () => { Sys.Exec("sfc.exe", "/scannow", !Sys.IsAdmin()); return "SFC concluído."; }),
            });
        }, Theme.Gold, 12);

        return intCard.Bottom + 20f;
    }

    private static float cY(RectangleF r, float offset) => r.Y + offset;

    // ───────── 5. TWEAKS (7 SUB-ABAS COMO NAS IMAGENS) ─────────
    public float DrawTweaks(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;

        // Pílulas das 7 sub-abas
        float pillW = (w - (TweakTabs.Length - 1) * 10f) / TweakTabs.Length;
        for (int i = 0; i < TweakTabs.Length; i++)
        {
            int idx = i;
            bool active = activeTweakTab == i;
            var pr = new RectangleF(x + i * (pillW + 10f), top, pillW, 34);
            Btn(g, "twtab_" + i, pr, I18n.T(TweakTabs[i].Key), active, () => { activeTweakTab = idx; dirty = true; }, Theme.Blue, 11.5f);
        }

        float bodyY = top + 48f;
        string cat = TweakTabs[activeTweakTab].Category;

        if (cat == "Processos")
        {
            var pCard = new RectangleF(x, bodyY, w, 154);
            Card(g, pCard, 14);
            Write(g, "Limpeza de Processos Ativos", 14.5f, true, Theme.Text, new RectangleF(pCard.X + 22, pCard.Y + 18, 400, 22));
            Write(g, "Encerra com segurança processos secundários ociosos (OneDrive, Widgets, GameBar, EdgeUpdate) e devolve RAM ao Windows.",
                11.5f, false, Theme.Muted, new RectangleF(pCard.X + 22, pCard.Y + 46, w - 44, 32), StringAlignment.Near, StringAlignment.Near);
            Btn(g, "tw_cleanproc", new RectangleF(pCard.X + 22, pCard.Bottom - 54, 220, 40), "Otimizar Processos Ativos", true,
                () => RunQuickAction("Limpar Processos", Sys.CleanActiveProcesses), Theme.Blue, 12);
            return pCard.Bottom + 20f;
        }

        var items = tweaksCatalog.Where(t => t.Category == cat).ToList();
        float cardH = Math.Max(220f, items.Count * 38f + 108f);
        var card = new RectangleF(x, bodyY, w, cardH);
        Card(g, card, 14);

        Write(g, $"Categoria: {cat}", 13, true, AccentLight, new RectangleF(card.X + 22, card.Y + 16, 300, 22));
        Btn(g, "tw_selall", new RectangleF(card.Right - 220, card.Y + 12, 96, 26), "Marcar todos", false,
            () => { foreach (var t in items) t.Selected = true; }, Accent, 10.5f);
        Btn(g, "tw_unsel", new RectangleF(card.Right - 116, card.Y + 12, 96, 26), "Desmarcar", false,
            () => { foreach (var t in items) t.Selected = false; }, Theme.Muted, 10.5f);

        float ty = card.Y + 50f;
        foreach (var tw in items)
        {
            string badge = tw.RequiresAdmin ? "[admin]" : "";
            Checkbox(g, tw.Id, new RectangleF(card.X + 22, ty, w - 44, 34), tw.Selected,
                tw.Title + (badge.Length > 0 ? "  " + badge : ""), () => tw.Selected = !tw.Selected, null, tw.Description);
            ty += 38f;
        }

        Btn(g, "tw_apply", new RectangleF(card.X + 22, card.Bottom - 52, 185, 38), "Aplicar selecionados", true,
            () => RunSelectedTweaks(false), Theme.Blue, 12);
        Btn(g, "tw_rev", new RectangleF(card.X + 218, card.Bottom - 52, 185, 38), "Reverter selecionados", false,
            () => RunSelectedTweaks(true), Theme.Gold, 12);

        return card.Bottom + 20f;
    }

    // ───────── 6. DIAGNÓSTICO & BENCHMARK (INSPIRADO NA IMAGEM DIAGNOSTICO) ─────────
    public float DrawDiag(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        Btn(g, "diag_run", new RectangleF(x, top, 180, 40), "Rodar Diagnóstico", true, RunDiagnosticAsync, Theme.Blue, 12.5f);
        Btn(g, "diag_bench", new RectangleF(x + 194, top, 145, 40), "Benchmark", false, RunBenchmarkAsync, Accent, 12.5f);

        var card = new RectangleF(x, top + 56f, w, 300);
        Card(g, card, 14);
        Write(g, "Resultado da Análise", 14.5f, true, Theme.Text, new RectangleF(card.X + 22, card.Y + 18, 300, 24));

        int score = lastDiag?.Score ?? 100;
        Color barCol = score >= 80 ? Theme.Green : score >= 55 ? Theme.Gold : Theme.Red;
        Write(g, "Nota de saúde", 11.5f, false, Theme.Muted, new RectangleF(card.X + 22, card.Y + 52, 200, 18));
        Write(g, lastDiag == null ? "--" : $"{score}%", 12, true, barCol, new RectangleF(card.Right - 100, card.Y + 52, 78, 18), StringAlignment.Far);
        DrawProgressBar(g, new RectangleF(card.X + 22, card.Y + 74, w - 44, 7), lastDiag == null ? 0f : score / 100f, barCol);

        string metrics = lastDiag == null
            ? $"CPU: {cpu:0}%   |   RAM: {ram:0}%   |   Clique em 'Rodar Diagnóstico' para análise completa."
            : $"CPU: {lastDiag.CpuPct:0}%   |   RAM: {lastDiag.RamPct:0}%   |   Energia: {lastDiag.PowerPlan}   |   {lastDiag.PingStr}";
        Write(g, metrics, 11.5f, false, Theme.Text, new RectangleF(card.X + 22, card.Y + 94, w - 44, 22));

        if (!string.IsNullOrEmpty(lastBenchResult))
            Write(g, lastBenchResult, 12, true, Theme.Cyan, new RectangleF(card.X + 22, card.Y + 120, w - 44, 22));

        Write(g, "Recomendações:", 12, true, AccentLight, new RectangleF(card.X + 22, card.Y + 150, 260, 20));
        float ry = card.Y + 176f;
        if (lastDiag == null)
            Write(g, "•  Execute o diagnóstico para receber recomendações personalizadas de otimização.", 11.5f, false, Theme.Muted, new RectangleF(card.X + 26, ry, w - 52, 22));
        else
            foreach (var rec in lastDiag.Recommendations)
            {
                Write(g, "•  " + rec, 11.5f, false, Theme.Text, new RectangleF(card.X + 26, ry, w - 52, 22));
                ry += 24f;
            }

        return card.Bottom + 20f;
    }

    // ───────── 7. HARDWARE (INSPIRADO NA IMAGEM HARDWARE) ─────────
    public float DrawHardware(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        var rows = new List<(string Label, string Val)>
        {
            ("CPU",            hardwareInfo.Cpu),
            ("Núcleos/Threads",hardwareInfo.CoresThreads),
            ("GPU",            hardwareInfo.Gpu),
            ("Placa-mãe",      hardwareInfo.Board),
            ("RAM",            hardwareInfo.Ram),
            ("Sistema",        hardwareInfo.Os),
            ("Rede",           hardwareInfo.NetworkInfo),
        };
        foreach (var d in hardwareInfo.Drives) rows.Add(("Armazenamento", d));
        rows.Add(("Uptime", UptimeText()));

        float cardH = Math.Max(300f, rows.Count * 28f + 92f);
        var card = new RectangleF(x, top, w, cardH);
        Card(g, card, 14);
        Btn(g, "hw_detect", new RectangleF(card.X + 22, card.Y + 18, 175, 36), "Detectar Hardware", true,
            () => { RefreshHardwareAsync(); PushToast(ToastHost.Kind.Info, I18n.T("toast.info"), "Inventário atualizado."); }, Theme.Blue, 12);

        float ry = card.Y + 72f;
        foreach (var (lbl, val) in rows)
        {
            Write(g, lbl, 11.5f, false, Theme.Muted, new RectangleF(card.X + 24, ry, 140, 22));
            Write(g, string.IsNullOrEmpty(val) ? "Detectando..." : val, 11.5f, true, Theme.Text, new RectangleF(card.X + 174, ry, w - 200, 22));
            ry += 28f;
        }
        return card.Bottom + 20f;
    }

    // ───────── 8. MONITOR (INSPIRADO NA IMAGEM MONITOR) ─────────
    public float DrawMonitor(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        float barH = Math.Max(220f, 120f + driveBars.Count * 42f);
        var card = new RectangleF(x, top, w, barH);
        Card(g, card, 14);

        float ry = card.Y + 22f;
        Write(g, "CPU", 12, true, Theme.Text, new RectangleF(card.X + 22, ry, 200, 20));
        Write(g, cpuAvailable ? $"{shownCpu:0}%" : "--", 12, true, Theme.Green, new RectangleF(card.Right - 100, ry, 76, 20), StringAlignment.Far);
        DrawProgressBar(g, new RectangleF(card.X + 22, ry + 24, w - 44, 7), shownCpu / 100f, Theme.Green);
        ry += 44f;

        Write(g, "Memória (RAM)", 12, true, Theme.Text, new RectangleF(card.X + 22, ry, 240, 20));
        Write(g, ramAvailable ? $"{shownRam:0}%" : "--", 12, true, Theme.Cyan, new RectangleF(card.Right - 100, ry, 76, 20), StringAlignment.Far);
        DrawProgressBar(g, new RectangleF(card.X + 22, ry + 24, w - 44, 7), shownRam / 100f, Theme.Cyan);
        Write(g, ramText, 11, false, Theme.Muted, new RectangleF(card.X + 22, ry + 36, 300, 18));
        ry += 62f;

        foreach (var d in driveBars)
        {
            Write(g, d.Label, 12, true, Theme.Text, new RectangleF(card.X + 22, ry, 180, 20));
            Write(g, $"{d.UsedPct:0}% ({d.Detail})", 11, false, Theme.Muted, new RectangleF(card.Right - 320, ry, 296, 20), StringAlignment.Far);
            DrawProgressBar(g, new RectangleF(card.X + 22, ry + 24, w - 44, 7), d.UsedPct / 100f, Theme.Green);
            ry += 42f;
        }

        // Top 5 processos consumindo RAM
        var pCard = new RectangleF(x, card.Bottom + 14, w, 210);
        Card(g, pCard, 14);
        Write(g, "TOP PROCESSOS (MEMÓRIA RAM)", 12.5f, true, Theme.Text, new RectangleF(pCard.X + 22, pCard.Y + 16, 340, 22));
        Btn(g, "mon_freeram", new RectangleF(pCard.Right - 154, pCard.Y + 12, 132, 30), "Liberar RAM", true,
            () => RunQuickAction("Liberar RAM", Sys.FreeRam), Theme.Blue, 11);

        float py = pCard.Y + 52f;
        if (topProcs.Count == 0)
            Write(g, "Coletando processos ativos...", 11.5f, false, Theme.Muted, new RectangleF(pCard.X + 22, py, 300, 22));
        else
            foreach (var pr in topProcs)
            {
                Write(g, pr.Name + ".exe", 11.5f, true, Theme.Text, new RectangleF(pCard.X + 22, py, 300, 24));
                WriteMono(g, $"{pr.Mb:0.0} MB", 11.5f, true, AccentLight, new RectangleF(pCard.Right - 140, py, 116, 24), StringAlignment.Far);
                py += 28f;
            }

        return pCard.Bottom + 20f;
    }

    // ───────── 9. RESTAURAR / BACKUP (UNDO DETALHADO) ─────────
    public float DrawBackup(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        var entries = Undo.GetEntries();

        var topCard = new RectangleF(x, top, w, 108);
        Card(g, topCard, 14);
        Write(g, $"Alterações protegidas pelo Undo: {entries.Count} item(ns)", 14, true, Theme.Text, new RectangleF(topCard.X + 22, topCard.Y + 16, 520, 22));
        Write(g, "Toda modificação no Registro, arquivos de config, serviços e energia é salva antes de ser aplicada.", 11, false, Theme.Muted, new RectangleF(topCard.X + 22, topCard.Y + 40, w - 44, 18));

        Btn(g, "bk_restall", new RectangleF(topCard.X + 22, topCard.Bottom - 44, 185, 34), "Restaurar Tudo", true, RestoreAll, Theme.Gold, 11.5f);
        Btn(g, "bk_point", new RectangleF(topCard.X + 218, topCard.Bottom - 44, 210, 34), "Criar Ponto de Restauração", false, () =>
        {
            RunQuickAction("Ponto de Restauração", () =>
            {
                int code = Sys.Exec("powershell.exe",
                    "-NoProfile -Command \"Checkpoint-Computer -Description 'ART OTIMIZER' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop\"",
                    !Sys.IsAdmin());
                return code == 0 ? "Ponto de restauração criado no Windows." : "Não foi possível criar (verifique se a Proteção do Sistema está ativa).";
            }, true, "Criar um ponto de restauração do Windows agora?");
        }, Accent, 11.5f);
        Btn(g, "bk_open", new RectangleF(topCard.X + 438, topCard.Bottom - 44, 175, 34), "Abrir pasta de backup", false,
            () => Sys.Open("explorer.exe", AppSettings.DataDir), Accent, 11.5f);

        float listH = Math.Max(220f, entries.Count * 42f + 64f);
        var listCard = new RectangleF(x, topCard.Bottom + 14, w, listH);
        Card(g, listCard, 14);
        Write(g, "HISTÓRICO REVERSÍVEL (UNDO)", 12, true, AccentLight, new RectangleF(listCard.X + 22, listCard.Y + 16, 300, 20));
        if (entries.Count == 0)
        {
            Write(g, I18n.T("undo.empty"), 12, false, Theme.Muted, new RectangleF(listCard.X + 22, listCard.Y + 52, w - 44, 24));
        }
        else
        {
            float ey = listCard.Y + 48f;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var en = entries[i];
                var row = new RectangleF(listCard.X + 20, ey, w - 40, 36);
                using (var rp = Theme.Rounded(row, 8))
                using (var rb = new SolidBrush(Color.FromArgb(90, 20, 26, 38))) g.FillPath(rb, rp);
                Write(g, en.Label, 11.5f, true, Theme.Text, new RectangleF(row.X + 12, row.Y + 2, row.Width - 220, 18));
                Write(g, $"[{en.Kind.ToUpperInvariant()}] {en.CreatedAt}", 9.5f, false, Theme.Dim, new RectangleF(row.X + 12, row.Y + 18, row.Width - 220, 16));
                Btn(g, "bk_one_" + en.Id, new RectangleF(row.Right - 108, row.Y + 5, 96, 26), "Reverter", false, () =>
                {
                    RunQuickAction("Reverter Item", () => Undo.RestoreEntry(en.Id) ? $"'{en.Label}' revertido." : "Falha ao reverter.");
                }, Theme.Gold, 10.5f);
                ey += 42f;
            }
        }
        return listCard.Bottom + 20f;
    }

    // ───────── 10. LOGS (INSPIRADO NA IMAGEM LOGS) ─────────
    public float DrawLogs(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        var card = new RectangleF(x, top, w, 520);
        Card(g, card, 14);

        Checkbox(g, "logs_sfx", new RectangleF(card.X + 22, card.Y + 16, 340, 28), cfg.SoundFx,
            "Ativar efeitos sonoros do sistema", () => { cfg.SoundFx = !cfg.SoundFx; SoundFx.Enabled = cfg.SoundFx; cfg.Save(); });

        Btn(g, "logs_clr", new RectangleF(card.X + 22, card.Y + 52, 115, 32), "Limpar log", false,
            () => { logs.Clear(); dirty = true; }, Theme.Muted, 11.5f);
        Btn(g, "logs_exp", new RectangleF(card.X + 148, card.Y + 52, 145, 32), "Exportar .txt", false, () =>
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ART-logs.txt");
            var sb = new StringBuilder();
            foreach (var l in logs) sb.AppendLine($"[{l.Time}] {l.Message}");
            File.WriteAllText(p, sb.ToString(), Encoding.UTF8);
            PushToast(ToastHost.Kind.Success, I18n.T("toast.success"), "Logs salvos na Área de Trabalho.");
        }, Accent, 11.5f);
        Btn(g, "logs_rep", new RectangleF(card.X + 304, card.Y + 52, 185, 32), "Relatório do Sistema", false,
            () => RunQuickAction("Relatório do Sistema", Sys.SaveReport), Theme.Cyan, 11.5f);

        var term = new RectangleF(card.X + 22, card.Y + 96, w - 44, card.Height - 116);
        using (var tp = Theme.Rounded(term, 10))
        {
            using var tb = new SolidBrush(Color.FromArgb(225, 6, 8, 12)); g.FillPath(tb, tp);
            using var tpen = new Pen(Theme.Alpha(Accent, 55)); g.DrawPath(tpen, tp);
        }

        int maxRows = 18;
        int start = Math.Max(0, logs.Count - maxRows);
        float ly = term.Y + 12f;
        for (int i = start; i < logs.Count; i++)
        {
            var l = logs[i];
            WriteMono(g, $"[{l.Time}] {l.Message}", 11f, false, l.Color, new RectangleF(term.X + 14, ly, term.Width - 28, 20));
            ly += 21f;
        }
        return card.Bottom + 20f;
    }

    // ───────── 11. PERSONALIZAÇÃO & CONTA DISCORD ─────────
    public float DrawSettings(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        float y = top;

        // Cartão de Perfil Discord + KeyAuth
        var prof = new RectangleF(x, y, w, 104);
        Card(g, prof, 14, .4f, false, Accent);
        DrawAvatarWithStatus(g, new RectangleF(prof.X + 20, prof.Y + 18, 66, 66), 24);
        Write(g, ShownName, 17, true, Theme.Text, new RectangleF(prof.X + 102, prof.Y + 18, 360, 26));
        string dcSub = DiscordSession.Connected
            ? $"Discord conectado (@{DiscordSession.Handle})  •  ID {DiscordSession.UserId}"
            : "Discord não detectado localmente (abra o app do Discord para sincronizar)";
        Write(g, dcSub, 11, false, DiscordSession.Connected ? Theme.Green : Theme.Muted, new RectangleF(prof.X + 102, prof.Y + 46, 460, 18));
        Write(g, $"KeyAuth: {UserSession.Username}  •  Validade: {UserSession.KeyTitle} ({UserSession.KeySubtitle})",
            10.5f, false, Theme.Dim, new RectangleF(prof.X + 102, prof.Y + 66, 480, 18));

        Btn(g, "set_dcrefresh", new RectangleF(prof.Right - 275, prof.Y + 32, 155, 36), "Sincronizar Discord", false, () =>
        {
            PushToast(ToastHost.Kind.Loading, I18n.T("toast.loading"), "Lendo perfil local do Discord...");
            _ = DiscordSession.ConnectAsync();
        }, Accent, 11.5f);
        Btn(g, "set_logout", new RectangleF(prof.Right - 110, prof.Y + 32, 90, 36), "Sair", false, () =>
        {
            if (Ask("Sair da conta e voltar para a tela de login?")) { WantsLogout = true; Close(); }
        }, Theme.Red, 11.5f);
        y = prof.Bottom + 20f;

        // Cor de destaque
        DrawSection(g, ref y, I18n.T("set.accent"), "Personalize o brilho neon, bordas e botões de todo o painel.");
        int perRow = 5;
        float swW = (w - (perRow - 1) * 10f) / perRow;
        for (int i = 0; i < AppSettings.Accents.Length; i++)
        {
            int idx = i;
            int col = i % perRow, row = i / perRow;
            Color c = AppSettings.Accents[i].Color;
            var r = new RectangleF(x + col * (swW + 10f), y + row * 50f, swW, 42);
            bool on = cfg.Accent == i;
            float hv = Hover("acc_" + i);
            using (var p = Theme.Rounded(r, 10))
            {
                using var fill = new SolidBrush(Theme.Alpha(c, (on ? 85 : 28) + (int)(38 * hv))); g.FillPath(fill, p);
                using var pen = new Pen(on ? Color.White : Theme.Alpha(c, 165), on ? 2f : 1.1f); g.DrawPath(pen, p);
                if (on) Theme.SoftGlow(g, RectangleF.Inflate(r, 5, 5), c, 55, 3);
            }
            Write(g, AppSettings.Accents[i].Name, 11.5f, true, Color.White, r, StringAlignment.Center);
            RegisterHit("acc_" + i, r, () => { cfg.Accent = idx; cfg.Save(); bgKey = ""; });
        }
        y += ((AppSettings.Accents.Length + perRow - 1) / perRow) * 50f + 16f;

        // Idioma
        DrawSection(g, ref y, I18n.T("set.lang"), "Traduz navegação, botões, notificações e categorias instantaneamente.");
        for (int i = 0; i < AppSettings.Languages.Length; i++)
        {
            string code = AppSettings.Languages[i].Code;
            string label = AppSettings.Languages[i].Label;
            var r = new RectangleF(x + i * 172f, y, 160, 38);
            bool on = cfg.Lang == code;
            Btn(g, "lang_" + i, r, label, on, () => { cfg.Lang = code; I18n.SetLang(code); cfg.Save(); }, Accent, 12);
        }
        y += 56f;

        // Sliders
        float slW = w - 90f;
        DrawSliderRow(g, ref y, I18n.T("set.panel"), "Escala da janela (85% – 115%)",
            (int)Math.Round(cfg.PanelScale * 100) + "%", "sl_panel", (cfg.PanelScale - .85f) / .3f,
            px => { cfg.PanelScale = Math.Clamp(.85f + (px - x) / slW * .3f, .85f, 1.15f); ApplyPanelScale(); }, slW);

        DrawSliderRow(g, ref y, I18n.T("set.font"), "Escala de fontes sem quebrar alinhamento (90% – 125%)",
            (int)Math.Round(cfg.FontScale * 100) + "%", "sl_font", (cfg.FontScale - .9f) / .35f,
            px => cfg.FontScale = Math.Clamp(.9f + (px - x) / slW * .35f, .9f, 1.25f), slW);

        DrawSliderRow(g, ref y, I18n.T("set.opacity"), "Transparência dos cartões e vidro",
            (int)Math.Round(cfg.Opacity * 100) + "%", "sl_opac", (cfg.Opacity - .25f) / .71f,
            px => { cfg.Opacity = Math.Clamp(.25f + (px - x) / slW * .71f, .25f, .96f); bgKey = ""; }, slW);

        DrawSliderRow(g, ref y, I18n.T("set.glow"), "Intensidade das luzes neon e bordas",
            (int)Math.Round(cfg.GlowIntensity * 100) + "%", "sl_glow", (cfg.GlowIntensity - .4f) / 1.1f,
            px => { cfg.GlowIntensity = Math.Clamp(.4f + (px - x) / slW * 1.1f, .4f, 1.5f); bgKey = ""; }, slW);

        // Toggles de efeitos
        DrawSection(g, ref y, I18n.T("set.fx"), "Controle fino de animações, partículas, grade e efeitos sonoros.");
        (string Label, bool Val, Action Toggle)[] fxRows =
        {
            ("Animações suaves e shimmer", cfg.Anim, () => cfg.Anim = !cfg.Anim),
            ("Partículas (constelação de fundo)", cfg.Dust, () => cfg.Dust = !cfg.Dust),
            ("Grade futurista de fundo", cfg.Grid, () => { cfg.Grid = !cfg.Grid; bgKey = ""; }),
            ("Efeitos sonoros do painel", cfg.SoundFx, () => { cfg.SoundFx = !cfg.SoundFx; SoundFx.Enabled = cfg.SoundFx; }),
            ("Barra lateral compacta (somente ícones)", cfg.CompactSidebar, () => cfg.CompactSidebar = !cfg.CompactSidebar),
        };
        for (int i = 0; i < fxRows.Length; i++)
        {
            var row = fxRows[i];
            Write(g, row.Label, 12.5f, true, Theme.Text, new RectangleF(x, y, w - 80, 28));
            Toggle(g, "fx_tog_" + i, new RectangleF(x + w - 58, y, 54, 28), row.Val, () => { row.Toggle(); cfg.Save(); });
            y += 38f;
        }

        y += 10f;
        Btn(g, "set_save", new RectangleF(x, y, w, 44), "✦  SALVAR PREFERÊNCIAS", true,
            () => { cfg.Save(); PushToast(ToastHost.Kind.Success, I18n.T("toast.success"), "Preferências salvas com sucesso."); }, Accent, 13);

        return y + 64f;
    }

    private void DrawSection(Graphics g, ref float y, string title, string subtitle)
    {
        Write(g, title, 11.5f, true, AccentLight, new RectangleF(ContentX, y, ContentW, 18));
        Write(g, subtitle, 10.5f, false, Theme.Dim, new RectangleF(ContentX, y + 17, ContentW, 16));
        using (var pen = new Pen(Theme.Alpha(Accent, 32))) g.DrawLine(pen, ContentX, y + 38, ContentX + ContentW, y + 38);
        y += 46f;
    }

    private void DrawSliderRow(Graphics g, ref float y, string title, string sub, string valText,
        string id, float normVal, Action<float> drag, float slW)
    {
        Write(g, title, 11.5f, true, Theme.Text, new RectangleF(ContentX, y, slW - 40, 18));
        Write(g, sub, 10f, false, Theme.Dim, new RectangleF(ContentX, y + 16, slW - 40, 16));
        WriteMono(g, valText, 12, true, AccentLight, new RectangleF(ContentX + slW + 10, y + 6, 80, 24), StringAlignment.Far);
        Slider(g, id, new RectangleF(ContentX, y + 34, slW, 24), normVal, drag);
        y += 66f;
    }

    // ───────── 12. SOBRE ─────────
    public float DrawAbout(Graphics g, float top)
    {
        float x = ContentX, w = ContentW;
        var card = new RectangleF(x, top, w, 260);
        Card(g, card, 14, .4f, true);
        Brand.Draw(g, new RectangleF(card.X + 34, card.Y + 34, 185, 185), Accent, time, scale);

        Write(g, "ART OTIMIZER PRO • v4.0", 22, true, Theme.Text, new RectangleF(card.X + 245, card.Y + 34, 520, 32));
        Write(g, "Suíte profissional de otimização Windows, latência, hardware, FiveM e reversão segura.", 12.5f, false, Theme.Muted,
            new RectangleF(card.X + 245, card.Y + 70, w - 280, 24));

        string[] info =
        {
            "Engine: .NET 8 WinForms (GDI+ Acelerado em 1280x800 escalável)",
            "Preferências: %AppData%\\NexusSupply\\config.json",
            "Sistema de Undo (HKCU / HKLM / Arquivos / Serviços / Energia): undo.json",
            "Autenticação: KeyAuth API 1.3 + Credential Manager DPAPI",
            "Discord RPC Local: Nome, @handle e avatar em tempo real"
        };
        for (int i = 0; i < info.Length; i++)
            Write(g, "•  " + info[i], 11f, false, Theme.Muted, new RectangleF(card.X + 245, card.Y + 114 + i * 22, w - 280, 20));

        float bw = (w - 28f) / 3f;
        float by = card.Bottom + 16f;
        Btn(g, "ab_rep", new RectangleF(x, by, bw, 44), "Gerar Relatório na Área de Trabalho", false,
            () => RunQuickAction("Relatório do Sistema", Sys.SaveReport), Accent, 11.5f);
        Btn(g, "ab_undo", new RectangleF(x + bw + 14, by, bw, 44), $"Itens no Undo: {Undo.Count}", false,
            () => Go(Page.Backup), Theme.Gold, 11.5f);
        Btn(g, "ab_dir", new RectangleF(x + (bw + 14) * 2, by, bw, 44), "Abrir %AppData%\\NexusSupply", false,
            () => Sys.Open("explorer.exe", AppSettings.DataDir), Accent, 11.5f);

        return by + 64f;
    }
}
