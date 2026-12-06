#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Timer = System.Windows.Forms.Timer;

namespace NexusSupply;

// ───────── TELA DE CARREGAMENTO (BOOT) ─────────
// Janela fullscreen preta, aberta DEPOIS do login. A logo da loja é o elemento
// principal (hero), com bloom, reflexo e anéis orbitais. A barra de progresso
// reflete o progresso REAL das tarefas de inicialização — nunca chega em 100%
// antes de tudo terminar e nunca fica travada em 97%.
//
// A carga real é dividida em passos com peso; o progresso é
//     (peso dos passos concluídos + fração real do passo ativo) / peso total
// A animação só suaviza o caminho até esse valor real — ela não inventa etapas.
internal sealed class BootScreen : Form
{
    private const float VW = 1080f, VH = 680f;

    private sealed class Particle
    {
        public float X, Y, Z, Size, Phase, Speed, Drift;
    }

    private sealed class Orbiter
    {
        public float Angle, Radius, Speed, Size, Phase;
    }

    private sealed class BootStep
    {
        public string Label = "";
        public string Phase = "";
        public int State;          // 0 pendente, 1 ativo, 2 concluído
        public float Fraction;     // progresso interno real (0..1)
        public float Weight = 1f;
    }

    private readonly Timer timer = new() { Interval = 16 };
    private readonly List<Particle> particles = new();
    private readonly List<Orbiter> orbiters = new();
    private readonly List<BootStep> steps = new();
    private readonly Dictionary<string, Font> fonts = new();
    private readonly Random rnd = new(20261205);
    private readonly AppSettings cfg = AppSettings.Load();

    private float time;
    private float intro;          // 0..1 (entrada cinematográfica)
    private float outro;          // 0..1 (saída cinematográfica)
    private float progress;       // exibido (suavizado)
    private float target;         // real
    private float formFade = 1f;
    private float sweep;          // feixe de varredura
    private string phase = "";
    private string stepText = "";
    private bool english;
    private bool workDone;
    private bool exiting;

    private Color Accent => AppSettings.Accents[cfg.Accent].Color;
    private Color AccentLight => Theme.Mix(Accent, Color.White, .32f);
    private Color AccentDeep => Theme.Mix(Accent, Color.Black, .55f);

    public BootScreen()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

        Rectangle wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, VW, VH);
        Bounds = wa;

        english = cfg.Lang.StartsWith("en", StringComparison.OrdinalIgnoreCase);

        // partículas com profundidade (3 camadas)
        for (int i = 0; i < 150; i++)
        {
            float z = rnd.NextDouble() < .5f ? .35f : rnd.NextDouble() < .75f ? .7f : 1f;
            particles.Add(new Particle
            {
                X = (float)(rnd.NextDouble() * VW),
                Y = (float)(rnd.NextDouble() * VH),
                Z = z,
                Size = .8f + z * 2.4f,
                Phase = (float)(rnd.NextDouble() * 6.283),
                Speed = .08f + z * .22f,
                Drift = (float)(rnd.NextDouble() - .5) * .18f
            });
        }
        for (int i = 0; i < 14; i++)
            orbiters.Add(new Orbiter
            {
                Angle = (float)(rnd.NextDouble() * 360),
                Radius = 150f + (float)(rnd.NextDouble() * 120),
                Speed = (rnd.NextDouble() < .5f ? -1f : 1f) * (8f + (float)rnd.NextDouble() * 22f),
                Size = 1.4f + (float)rnd.NextDouble() * 2.4f,
                Phase = (float)(rnd.NextDouble() * 6.283)
            });

        timer.Tick += (_, _) => OnTick();
        Shown += (_, _) => { timer.Start(); _ = RunBootAsync(); };
        FormClosed += (_, _) => { timer.Stop(); foreach (var f in fonts.Values) f.Dispose(); };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) e.Handled = true; }; // não aborta a abertura
    }

    private string Tr(string pt, string en) => english ? en : pt;

    // ───────── passos reais de inicialização ─────────

    private void BuildSteps()
    {
        steps.Add(new BootStep { Label = Tr("Lendo configurações", "Reading settings"),      Phase = Tr("INICIALIZANDO SISTEMA", "INITIALIZING SYSTEM"), Weight = 8 });
        steps.Add(new BootStep { Label = Tr("Carregando identidade visual", "Loading visual identity"), Phase = Tr("INICIALIZANDO SISTEMA", "INITIALIZING SYSTEM"), Weight = 12 });
        steps.Add(new BootStep { Label = Tr("Detectando processador", "Detecting CPU"),          Phase = Tr("CARREGANDO RECURSOS", "LOADING RESOURCES"), Weight = 10 });
        steps.Add(new BootStep { Label = Tr("Detectando placa de vídeo", "Detecting GPU"),        Phase = Tr("CARREGANDO RECURSOS", "LOADING RESOURCES"), Weight = 10 });
        steps.Add(new BootStep { Label = Tr("Detectando placa-mãe", "Detecting motherboard"),  Phase = Tr("CARREGANDO RECURSOS", "LOADING RESOURCES"), Weight = 8 });
        steps.Add(new BootStep { Label = Tr("Lendo memória e sistema", "Reading memory and OS"), Phase = Tr("CARREGANDO RECURSOS", "LOADING RESOURCES"), Weight = 10 });
        steps.Add(new BootStep { Label = Tr("Conectando ao Discord", "Connecting to Discord"),   Phase = Tr("CARREGANDO RECURSOS", "LOADING RESOURCES"), Weight = 22 });
        steps.Add(new BootStep { Label = Tr("Preparando monitoramento", "Preparing monitoring"),  Phase = Tr("PREPARANDO SEU PAINEL", "PREPARING YOUR PANEL"), Weight = 10 });
        steps.Add(new BootStep { Label = Tr("Finalizando", "Finalizing"),                      Phase = Tr("PREPARANDO SEU PAINEL", "PREPARING YOUR PANEL"), Weight = 10 });
    }

    private float TotalWeight => steps.Sum(s => s.Weight);

    private void RecalcTarget()
    {
        if (steps.Count == 0) return;
        float done = steps.Where(s => s.State == 2).Sum(s => s.Weight);
        float active = steps.Where(s => s.State == 1).Sum(s => s.Weight * Math.Clamp(s.Fraction, 0f, 1f));
        float pending = steps.Where(s => s.State == 0).Sum(s => s.Weight);
        // o que falta entra como peso "contabilizado" só quando concluído — nunca antes
        target = Math.Clamp((done + active) / TotalWeight, 0f, 1f);
        if (done + active >= TotalWeight - .0001f && steps.All(s => s.State == 2)) target = 1f;
        _ = pending;
    }

    private async Task RunBootAsync()
    {
        BuildSteps();
        phase = steps[0].Phase;
        stepText = steps[0].Label;

        // 1) configurações
        await Step(0, async () =>
        {
            cfg.Save();                       // garante que o arquivo existe e está legível
            await Task.Delay(30);
            return 1f;
        });

        // 2) identidade visual (logo embutida / ao lado do .exe)
        await Step(1, () =>
        {
            _ = Brand.Logo;                   // força o decode real do recurso
            return Task.FromResult(1f);
        });

        // 3..6) hardware real
        await Step(2, () => { _ = Sys.HardwareCpu(); return Task.FromResult(1f); });
        await Step(3, () => { _ = Sys.HardwareGpu(); return Task.FromResult(1f); });
        await Step(4, () => { _ = Sys.HardwareBoard(); return Task.FromResult(1f); });
        await Step(5, () =>
        {
            _ = Sys.MemTotal();
            _ = RuntimeInformation.OSDescription;
            return Task.FromResult(1f);
        });

        // 7) Discord — trabalho real, com limite de tempo
        await Step(6, async () =>
        {
            Task connect = DiscordSession.ConnectAsync();
            Task done = await Task.WhenAny(connect, Task.Delay(5500));
            if (done != connect)
            {
                DiscordSession.Cancel();
                return .85f;                  // connect excedeu o limite: segue sem foto
            }
            await connect;
            return 1f;
        });

        // 8) monitoramento real
        await Step(7, async () =>
        {
            await Task.Run(() =>
            {
                try { _ = Sys.MemTotal(); } catch (Exception) { }
            });
            await Task.Delay(40);
            return 1f;
        });

        // 9) finalização
        await Step(8, async () =>
        {
            _ = Undo.Count;                   // lê o log de undo (I/O real)
            await Task.Delay(40);
            return 1f;
        });

        workDone = true;
        stepText = Tr("Tudo pronto", "All set");
    }

    // Executa um passo real e atualiza o progresso conforme a fração devolvida.
    private async Task Step(int index, Func<Task<float>> work)
    {
        if (index < 0 || index >= steps.Count) return;
        BootStep s = steps[index];
        s.State = 1;
        s.Fraction = 0f;
        phase = s.Phase;
        stepText = s.Label;
        RecalcTarget();

        try
        {
            float frac = await work();
            s.Fraction = Math.Clamp(frac, 0f, 1f);
        }
        catch (Exception)
        {
            s.Fraction = 1f;                  // falha não trava a abertura
        }
        s.State = 2;
        RecalcTarget();
    }

    // ───────── animação ─────────

    private void OnTick()
    {
        if (IsDisposed) return;
        time += .016f;

        // entrada: 1.15 s com leve overshoot
        if (intro < 1f) intro = Math.Min(1f, intro + .016f / 1.15f);

        // suavização do progresso (o alvo é sempre o valor real)
        if (Math.Abs(target - progress) > .0004f)
        {
            progress += (target - progress) * .12f;
            if (Math.Abs(target - progress) < .0006f) progress = target;
        }

        sweep = (sweep + .006f) % 1f;

        // saída só começa quando o trabalho acabou E a entrada terminou
        if (workDone && intro >= 1f && !exiting)
        {
            exiting = true;
            _ = ExitSequence();
        }
        if (exiting && outro < 1f)
        {
            outro = Math.Min(1f, outro + .016f / .75f);
            if (outro >= 1f) formFade = Math.Max(0f, formFade - .016f / .28f);
            if (formFade <= 0f)
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
        }

        foreach (var p in particles)
        {
            p.Y -= p.Speed;
            p.X += p.Drift + (float)Math.Sin(time * .6f + p.Phase) * .12f;
            if (p.Y < -12) { p.Y = VH + 12; p.X = (float)(rnd.NextDouble() * VW); }
            if (p.X < -12) p.X = VW + 12; else if (p.X > VW + 12) p.X = -12;
        }
        foreach (var o in orbiters) o.Angle = (o.Angle + o.Speed * .016f) % 360f;

        Invalidate();
    }

    private async Task ExitSequence()
    {
        await Task.Delay(340);   // respiro com o painel pronto e a barra em 100%
    }

    // ───────── pintura ─────────

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float S = Math.Min(ClientSize.Width / VW, ClientSize.Height / VH);
        float cx = ClientSize.Width / 2f;
        float cy = ClientSize.Height * .335f;

        // fade geral (saída) — opacidade real da janela
        if (formFade < 1f) Opacity = formFade;

        DrawBackdrop(g, cx, cy, S);
        DrawParticles(g, S);
        DrawRings(g, cx, cy, S);
        DrawLogoHero(g, cx, cy, S);
        DrawHeadline(g, cx, S);
        DrawProgress(g, cx, S);
        DrawSteps(g, S);
        DrawFooter(g, S);
        DrawSweep(g, S);
        DrawVignette(g);
    }

    // fundo preto profundo com brilhos que derivam
    private void DrawBackdrop(Graphics g, float cx, float cy, float S)
    {
        var all = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
        using (var bg = new LinearGradientBrush(all, Color.Black, Color.FromArgb(10, 4, 8), 90f))
            g.FillRectangle(bg, all);

        // auroras: 3 massas de luz que se movem devagar
        float t = time * .22f;
        Theme.RadialGlow(g, new RectangleF(cx - 520 * S + (float)Math.Cos(t) * 60 * S, cy - 430 * S + (float)Math.Sin(t * .8f) * 40 * S, 1040 * S, 860 * S), Accent, 34);
        Theme.RadialGlow(g, new RectangleF(cx + 120 * S + (float)Math.Cos(t * .6f + 2f) * 90 * S, cy + 180 * S, 720 * S, 620 * S), Theme.Mix(Accent, Theme.Cyan, .45f), 20);
        Theme.RadialGlow(g, new RectangleF(cx - 620 * S + (float)Math.Sin(t * .7f + 1f) * 70 * S, cy + 60 * S, 640 * S, 560 * S), Theme.Mix(Accent, Theme.Magenta, .35f), 16);

        // grade hexagonal de fundo (bem sutil)
        using (var pen = new Pen(Color.FromArgb(9, 255, 255, 255), 1f))
        {
            float step = 74 * S;
            for (float x = -step; x < ClientSize.Width + step; x += step)
                for (float y = -step; y < ClientSize.Height + step; y += step * 1.2f)
                    g.DrawEllipse(pen, x, y, 2.4f * S, 2.4f * S);
        }
    }

    private void DrawParticles(Graphics g, float S)
    {
        foreach (var p in particles)
        {
            float tw = .45f + .55f * (float)Math.Sin(time * 1.6f + p.Phase);
            int a = (int)(18 + 90 * p.Z) * (int)(.35f + .65f * tw);
            float x = p.X * S, y = p.Y * S;
            using (var halo = new SolidBrush(Theme.Alpha(Theme.Mix(Accent, Color.White, .35f), (int)(a * .35f))))
                g.FillEllipse(halo, x - p.Size * 2.2f * S, y - p.Size * 2.2f * S, p.Size * 4.4f * S, p.Size * 4.4f * S);
            using (var core = new SolidBrush(Theme.Alpha(Theme.Mix(Accent, Color.White, .5f), a)))
                g.FillEllipse(core, x - p.Size * .5f * S, y - p.Size * .5f * S, p.Size * S, p.Size * S);
        }
    }

    // anéis orbitais ao redor da logo
    private void DrawRings(Graphics g, float cx, float cy, float S)
    {
        float k = EaseOutBack(intro);
        float alpha = intro * (1f - outro);
        if (alpha <= .01f) return;

        // anel externo tracejado (horário)
        float r1 = 232f * S * (.86f + .14f * k);
        using (var pen = new Pen(Theme.Alpha(Accent, (int)(70 * alpha)), 1.2f * S) { DashStyle = DashStyle.Dash })
            g.DrawEllipse(pen, cx - r1, cy - r1, r1 * 2, r1 * 2);

        // anel médio com ticks (anti-horário)
        float r2 = 268f * S * (.86f + .14f * k);
        float rot = -time * 14f;
        using (var pen = new Pen(Theme.Alpha(AccentLight, (int)(46 * alpha)), 1f * S))
            for (int i = 0; i < 48; i++)
            {
                double a = (rot + i * (360.0 / 48)) * Math.PI / 180.0;
                float x1 = cx + (float)Math.Cos(a) * r2, y1 = cy + (float)Math.Sin(a) * r2;
                float x2 = cx + (float)Math.Cos(a) * (r2 + (i % 4 == 0 ? 13f : 6f) * S);
                float y2 = cy + (float)Math.Sin(a) * (r2 + (i % 4 == 0 ? 13f : 6f) * S);
                g.DrawLine(pen, x1, y1, x2, y2);
            }

        // anel interno: arco que acompanha o progresso real
        float r3 = 196f * S * (.86f + .14f * k);
        using (var track = new Pen(Theme.Alpha(Color.White, (int)(26 * alpha)), 2.2f * S))
            g.DrawEllipse(track, cx - r3, cy - r3, r3 * 2, r3 * 2);
        if (progress > .001f)
        {
            using (var glow = new Pen(Theme.Alpha(Accent, (int)(70 * alpha)), 9f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(glow, cx - r3, cy - r3, r3 * 2, r3 * 2, -90, 360f * progress);
            using (var arc = new Pen(Theme.Alpha(AccentLight, (int)(235 * alpha)), 2.6f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(arc, cx - r3, cy - r3, r3 * 2, r3 * 2, -90, 360f * progress);
        }

        // orbitadores
        foreach (var o in orbiters)
        {
            float rr = o.Radius * S * (.86f + .14f * k);
            double a = (o.Angle + Math.Sin(time * .8f + o.Phase) * 6f) * Math.PI / 180.0;
            float x = cx + (float)Math.Cos(a) * rr, y = cy + (float)Math.Sin(a) * rr;
            float pulse = .6f + .4f * (float)Math.Sin(time * 2.2f + o.Phase);
            using (var halo = new SolidBrush(Theme.Alpha(Accent, (int)(70 * pulse * alpha))))
                g.FillEllipse(halo, x - o.Size * 3f * S, y - o.Size * 3f * S, o.Size * 6f * S, o.Size * 6f * S);
            using (var core = new SolidBrush(Theme.Alpha(Theme.Mix(Accent, Color.White, .45f), (int)(220 * alpha))))
                g.FillEllipse(core, x - o.Size * .5f * S, y - o.Size * .5f * S, o.Size * S, o.Size * S);
        }
    }

    // logo da loja como hero: bloom, entrada com overshoot e reflexo
    private void DrawLogoHero(Graphics g, float cx, float cy, float S)
    {
        float k = EaseOutBack(Math.Clamp(intro * 1.15f, 0f, 1f));
        float alpha = Math.Clamp(intro * 1.4f - .2f, 0f, 1f) * (1f - outro * .85f);
        if (alpha <= .01f) return;

        float size = 208f * S * (.55f + .45f * k);
        float floatY = (float)Math.Sin(time * 1.1f) * 5f * S;
        float bx = cx - size / 2f, by = cy - size / 2f + floatY;

        // bloom pulsante
        float pulse = .5f + .5f * (float)Math.Sin(time * 1.7f);
        Theme.SoftGlow(g, new RectangleF(bx - size * .3f, by - size * .3f, size * 1.6f, size * 1.6f),
                       Accent, (int)((40 + 26 * pulse) * alpha), 6);
        Theme.SoftGlow(g, new RectangleF(bx - size * .1f, by - size * .1f, size * 1.2f, size * 1.2f),
                       Theme.Mix(Accent, Color.White, .5f), (int)(46 * alpha), 4);

        // reflexo (logo invertida, desvanecendo)
        DrawReflection(g, bx, by + size, size, alpha);

        // logo
        Image bmp = Brand.Logo;
        if (bmp != null)
        {
            using var attrs = new ImageAttributes();
            var cm = new ColorMatrix();
            cm.Matrix33 = alpha;
            attrs.SetColorMatrix(cm);
            g.DrawImage(bmp, new RectangleF(bx, by, size, size), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attrs);
        }
        else
        {
            Brand.DrawEmblem(g, new RectangleF(bx, by, size, size), Accent, time);
        }

        // base de luz (mesa) sob a logo
        using (var ellipse = new GraphicsPath())
        {
            ellipse.AddEllipse(new RectangleF(cx - size * .62f, by + size * .96f, size * 1.24f, size * .2f));
            using var brush = new PathGradientBrush(ellipse)
            {
                CenterColor = Theme.Alpha(Accent, (int)(70 * alpha)),
                SurroundColors = new[] { Theme.Alpha(Accent, 0) }
            };
            g.FillPath(brush, ellipse);
        }
    }

    // reflexo: logo invertida em fatias, cada uma com menos alpha (falloff real)
    private void DrawReflection(Graphics g, float bx, float by, float size, float alpha)
    {
        Image src = Brand.Logo;
        if (src == null) return;
        const int slices = 26;
        float sliceH = size / slices;
        for (int i = 0; i < slices; i++)
        {
            float t = i / (float)slices;
            float a = (1f - t) * (1f - t) * .34f * alpha;
            if (a <= .003f) continue;
            var dest = new RectangleF(bx, by + i * sliceH, size, sliceH + 1f);
            var srcRect = new RectangleF(0, src.Height * (1f - (i + 1f) / slices), src.Width, src.Height / slices);
            using var attrs = new ImageAttributes();
            var cm = new ColorMatrix();
            cm.Matrix33 = a;
            attrs.SetColorMatrix(cm);
            g.DrawImage(src, dest, srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height, GraphicsUnit.Pixel, attrs);
        }
    }

    // título da fase + passo atual
    private void DrawHeadline(Graphics g, float cx, float S)
    {
        float alpha = Math.Clamp((intro - .35f) / .55f, 0f, 1f) * (1f - outro);
        if (alpha <= .01f) return;
        float slide = (1f - EaseOut(alpha)) * 26f * S;

        float y = ClientSize.Height * .585f + slide;

        // brilho atrás do texto
        Theme.SoftGlow(g, new RectangleF(cx - 330 * S, y - 24 * S, 660 * S, 48 * S), Accent, (int)(26 * alpha), 4);

        DrawTracked(g, phase, F(30 * S, true), Theme.Alpha(Color.White, (int)(255 * alpha)), cx, y, 5.5f * S);

        // régua de acento
        float ruleW = 120f * S * EaseOut(alpha);
        using (var pen = new Pen(Theme.Alpha(Accent, (int)(190 * alpha)), 1.6f * S))
            g.DrawLine(pen, cx - ruleW / 2f, y + 24f * S, cx + ruleW / 2f, y + 24f * S);

        // passo atual
        DrawTracked(g, stepText.ToUpperInvariant(), F(13 * S, false), Theme.Alpha(Theme.Muted, (int)(235 * alpha)), cx, y + 44f * S, 2.6f * S);
    }

    // barra neon + porcentagem + marcadores de etapa
    private void DrawProgress(Graphics g, float cx, float S)
    {
        float alpha = Math.Clamp((intro - .5f) / .45f, 0f, 1f) * (1f - outro);
        if (alpha <= .01f) return;

        float barW = 660f * S, barH = 9f * S;
        float y = ClientSize.Height * .705f;
        var bar = new RectangleF(cx - barW / 2f, y, barW, barH);

        // trilho
        using (var path = Theme.Rounded(bar, barH / 2f))
        {
            using (var back = new SolidBrush(Color.FromArgb((int)(34 * alpha), 255, 255, 255))) g.FillPath(back, path);
            using (var edge = new Pen(Theme.Alpha(Accent, (int)(80 * alpha)), 1f * S)) g.DrawPath(edge, path);
        }

        // preenchimento neon
        float fw = Math.Max(barH * 1.2f, barW * Math.Clamp(progress, 0f, 1f));
        var fillRect = new RectangleF(bar.X, bar.Y, fw, barH);
        using (var path = Theme.Rounded(fillRect, barH / 2f))
        {
            using (var brush = new LinearGradientBrush(fillRect, AccentDeep, AccentLight, 0f))
                g.FillPath(brush, path);
        }
        // shimmer dentro da barra
        if (progress > .01f)
        {
            GraphicsState st = g.Save();
            using (var clip = Theme.Rounded(fillRect, barH / 2f)) g.SetClip(clip);
            float sx = bar.X + ((time * .55f) % 1f) * (barW + 200 * S) - 100 * S;
            using (var band = new LinearGradientBrush(new RectangleF(sx, bar.Y, 110 * S, barH),
                       Color.FromArgb(0, 255, 255, 255), Color.FromArgb((int)(120 * alpha), 255, 255, 255), 0f))
            {
                var b2 = new LinearGradientBrush(new RectangleF(sx, bar.Y, 110 * S, barH),
                           Color.FromArgb(0, 255, 255, 255), Color.FromArgb((int)(120 * alpha), 255, 255, 255), 0f);
                using (var path = Theme.Rounded(fillRect, barH / 2f)) g.FillPath(b2, path);
            }
            g.Restore(st);
        }

        // cabeça brilhante
        if (progress > .005f)
        {
            float hx = bar.X + fw;
            Theme.SoftGlow(g, new RectangleF(hx - 26 * S, bar.Y - 17 * S, 52 * S, 52 * S), AccentLight, (int)(120 * alpha), 5);
            using (var dot = new SolidBrush(Color.White)) g.FillEllipse(dot, hx - 3.2f * S, bar.Y + barH / 2f - 3.2f * S, 6.4f * S, 6.4f * S);
        }

        // porcentagem
        string pct = ((int)Math.Round(progress * 100f)).ToString() + "%";
        DrawTracked(g, pct, F(17 * S, true), Theme.Alpha(Color.White, (int)(240 * alpha)), bar.Right + 44f * S, y + barH / 2f, 1.5f * S, StringAlignment.Far);

        // marcadores de etapa (um por passo real)
        int n = steps.Count;
        if (n > 0)
        {
            float dotY = y + 26f * S;
            float gap = 16f * S;
            float totalW = (n - 1) * gap;
            for (int i = 0; i < n; i++)
            {
                float x = cx - totalW / 2f + i * gap;
                BootStep s = steps[i];
                float rr = 3.4f * S;
                if (s.State == 2)
                {
                    using (var b = new SolidBrush(Theme.Alpha(Accent, (int)(225 * alpha)))) g.FillEllipse(b, x - rr, dotY - rr, rr * 2, rr * 2);
                }
                else if (s.State == 1)
                {
                    float pl = .6f + .4f * (float)Math.Sin(time * 4.2f);
                    Theme.SoftGlow(g, new RectangleF(x - rr * 3, dotY - rr * 3, rr * 6, rr * 6), Accent, (int)(80 * pl * alpha), 3);
                    using (var b = new SolidBrush(Theme.Alpha(AccentLight, (int)(240 * alpha)))) g.FillEllipse(b, x - rr, dotY - rr, rr * 2, rr * 2);
                }
                else
                {
                    using (var b = new SolidBrush(Theme.Alpha(Color.White, (int)(48 * alpha)))) g.FillEllipse(b, x - rr * .6f, dotY - rr * .6f, rr * 1.2f, rr * 1.2f);
                }
            }
        }
    }

    // etapa X / N
    private void DrawSteps(Graphics g, float S)
    {
        float alpha = Math.Clamp((intro - .6f) / .4f, 0f, 1f) * (1f - outro);
        if (alpha <= .01f || steps.Count == 0) return;

        int done = steps.Count(s => s.State == 2);
        int activeIdx = steps.FindIndex(s => s.State == 1);
        if (activeIdx < 0) activeIdx = steps.Count - 1;
        int cur = activeIdx + 1;

        string txt = Tr("ETAPA ", "STEP ") + cur + " / " + steps.Count;
        DrawTracked(g, txt, F(11 * S, true), Theme.Alpha(Theme.Dim, (int)(230 * alpha)), cxLeft(), ClientSize.Height * .645f, 3f * S);

        // status do Discord no canto
        string status = DiscordSession.Connected
            ? Tr("DISCORD CONECTADO", "DISCORD CONNECTED")
            : DiscordSession.State == DiscordState.Connecting
                ? Tr("CONECTANDO AO DISCORD", "CONNECTING TO DISCORD")
                : Tr("DISCORD INDISPONÍVEL", "DISCORD UNAVAILABLE");
        Color sc = DiscordSession.Connected ? Theme.Green : DiscordSession.State == DiscordState.Connecting ? Theme.Gold : Theme.Dim;
        float sx = ClientSize.Width - 34f * S;
        using (var dot = new SolidBrush(Theme.Alpha(sc, (int)(220 * alpha))))
            g.FillEllipse(dot, sx - 96f * S, ClientSize.Height * .645f - 3.4f * S, 6.8f * S, 6.8f * S);
        DrawTracked(g, status, F(10 * S, true), Theme.Alpha(sc, (int)(220 * alpha)), sx, ClientSize.Height * .645f, 2.2f * S, StringAlignment.Far);
    }

    private float cxLeft() => 34f * (Math.Min(ClientSize.Width / VW, ClientSize.Height / VH));

    private void DrawFooter(Graphics g, float S)
    {
        float alpha = Math.Clamp((intro - .7f) / .3f, 0f, 1f) * (1f - outro);
        if (alpha <= .01f) return;
        float y = ClientSize.Height - 34f * S;

        DrawTracked(g, "ART OPTIMIZER 3.1", F(10.5f * S, true), Theme.Alpha(Theme.Dim, (int)(200 * alpha)), 34f * S, y, 3f * S);
        DrawTracked(g, "ART STORE", F(10.5f * S, true), Theme.Alpha(Accent, (int)(210 * alpha)), ClientSize.Width - 34f * S, y, 3f * S, StringAlignment.Far);
    }

    // feixe de varredura vertical (profundidade)
    private void DrawSweep(Graphics g, float S)
    {
        float alpha = .06f * intro * (1f - outro);
        if (alpha <= .001f) return;
        float y = sweep * (ClientSize.Height + 300f * S) - 150f * S;
        using (var brush = new LinearGradientBrush(new RectangleF(0, y - 130f * S, ClientSize.Width, 260f * S),
                   Color.FromArgb(0, Accent), Color.FromArgb((int)(255 * alpha), Accent), 90f))
        {
            g.FillRectangle(brush, new RectangleF(0, y - 130f * S, ClientSize.Width, 260f * S));
        }
    }

    private void DrawVignette(Graphics g)
    {
        var all = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
        using (var path = new GraphicsPath())
        {
            path.AddRectangle(all);
            using var v = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(0, 0, 0, 0),
                SurroundColors = new[] { Color.FromArgb(185, 0, 0, 0) },
                FocusScales = new PointF(.55f, .55f)
            };
            g.FillRectangle(v, all);
        }
    }

    // ───────── helpers ─────────

    private Font F(float px, bool bold)
    {
        string key = ((int)px) + (bold ? "b" : "r");
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = Theme.Font(px, bold);
        return f;
    }

    // texto com espaçamento entre letras (tracking)
    private void DrawTracked(Graphics g, string text, Font font, Color color, float x, float y, float tracking,
        StringAlignment align = StringAlignment.Center)
    {
        if (string.IsNullOrEmpty(text)) return;
        var fmt = new StringFormat(StringFormat.GenericTypographic) { Alignment = align, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(color);
        float total = 0f;
        var sizes = new float[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            sizes[i] = g.MeasureString(text[i].ToString(), font, 1000, fmt).Width;
            total += sizes[i] + (i < text.Length - 1 ? tracking : 0);
        }
        float cx = align == StringAlignment.Far ? x - total
                 : align == StringAlignment.Near ? x
                 : x - total / 2f;
        for (int i = 0; i < text.Length; i++)
        {
            g.DrawString(text[i].ToString(), font, brush, cx, y - font.GetHeight() / 2f, fmt);
            cx += sizes[i] + tracking;
        }
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - (float)Math.Pow(1f - t, 3f);
    }

    private static float EaseOutBack(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
