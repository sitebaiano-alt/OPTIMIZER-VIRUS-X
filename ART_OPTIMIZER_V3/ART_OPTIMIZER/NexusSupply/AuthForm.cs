using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Timer = System.Windows.Forms.Timer;

namespace NexusSupply;

// Tela de login / cadastro (layout 676 x 537) + tela de CARREGANDO depois do login.
// Fundo preto, o resto vermelho forte. Tudo é desenhado aqui; só os campos de texto
// são controles reais. Posições em coordenadas virtuais (veja os retângulos "UserRect",
// "PassRect"... logo abaixo).
//
// LOGIN e CADASTRO usam o KeyAuth (KeyAuthClient.cs). No cadastro o terceiro campo é a KEY.
// A troca LOGIN <-> CADASTRO é animada: "modeT" vai de 0 (login) a 1 (cadastro) e todo o
// layout (campo da KEY, botões, textos) é calculado a partir dele a cada quadro.
//
// Depois do login válido a tela vira "CARREGANDO": anel girando + barra de progresso, enquanto
// o perfil do Discord (nome e foto) é lido. Os passos e os tempos estão em RunLoadingAsync.
internal sealed class AuthForm : Form
{
    private sealed class Spark { public float X, Y, Vy, Size, Phase; }

    private const float FW = 676f, FH = 509f, Extra = 28f;   // altura fixa = FH + Extra (sem redimensionar)
    private const float FieldX = 61f, FieldW = 552f, FieldH = 50f;
    private const float StepPerTick = .075f;                  // ~330 ms por transição
    private const string LoginTarget = "ART_OPTIMIZER_LOGIN"; // Gerenciador de Credenciais do Windows
    private static readonly Color FieldFill = Color.FromArgb(14, 14, 14);
    private static readonly StringFormat Tight = new(StringFormat.GenericTypographic)
    {
        LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces
    };

    private readonly Timer timer = new() { Interval = 25 };
    private readonly List<Spark> embers = new();
    private readonly Dictionary<string, float> hover = new();
    private readonly Dictionary<string, Font> fonts = new();
    private readonly Random random = new();
    private readonly AppSettings cfg = AppSettings.Load();
    private readonly TextBox inUser = new(), inPass = new(), inKey = new();
    private readonly float S;
    private bool register, showPass, remember, english, busy, messageOk;
    private string message = "", hot = "";
    private float time, modeT;

    // Vermelho forte fixo no login (não muda com a cor escolhida no painel).
    private static Color Accent => Theme.Red;
    private static Color AccentLight => Theme.Mix(Theme.Red, Color.White, .28f);

    // animação (suavizada)
    private float E => modeT * modeT * (3f - 2f * modeT);
    private float Dy => Extra * E;
    private float KeyAlpha => Math.Clamp((E - .35f) / .65f, 0f, 1f);
    private float CheckAlpha => Math.Clamp(1f - E * 2.5f, 0f, 1f);

    private RectangleF UserRect => new(FieldX, 134, FieldW, FieldH);
    private RectangleF PassRect => new(FieldX, 200, FieldW, FieldH);
    private RectangleF KeyRect => new(FieldX, 266 + (1f - KeyAlpha) * 12f, FieldW, FieldH);
    private RectangleF CheckRect => new(FieldX, 267 - E * 8f, 19, 19);
    private RectangleF ForgotRect => new(FieldX + FieldW - 130, 262 - E * 8f, 130, 28);
    private RectangleF SubmitRect => new(FieldX, 308 + Dy, FieldW, 50);
    private RectangleF AltRect => new(FieldX, 404 + Dy, FieldW, 40);
    private RectangleF LangRect => new(33, 24, 36, 36);
    private RectangleF ExitRect => new(605, 24, 36, 36);
    private static RectangleF EyeRect(RectangleF f) => new(f.Right - 48, f.Y + 5, 40, 40);

    private string Tr(string pt, string en) => english ? en : pt;
    private static Color Ak(Color c, float k) => Color.FromArgb(Math.Clamp((int)(c.A * k), 0, 255), c);

    public AuthForm()
    {
        S = Math.Max(1f, DeviceDpi / 96f);
        DiscordSession.Reset();   // sem nome/foto de uma sessão anterior
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        Text = "ART OTIMIZER";
        DoubleBuffered = true;
        KeyPreview = true;
        english = cfg.English || cfg.Lang == "en";
        ClientSize = new Size((int)Math.Round(FW * S), (int)Math.Round((FH + Extra) * S));

        for (int i = 0; i < 20; i++)
            embers.Add(new Spark
            {
                X = random.Next((int)FW), Y = random.Next((int)(FH + Extra)),
                Size = 1.4f + (float)random.NextDouble() * 2.2f,
                Vy = -.25f - (float)random.NextDouble() * .55f,
                Phase = (float)random.NextDouble() * 6f
            });

        Configure(inUser, false);
        Configure(inPass, true);
        Configure(inKey, false);
        inUser.TabIndex = 0; inPass.TabIndex = 1; inKey.TabIndex = 2;
        inKey.Visible = false;
        Controls.AddRange(new Control[] { inUser, inPass, inKey });

        LoadSavedLogin();

        timer.Tick += (_, _) => OnTick();
        timer.Start();
        LayoutBoxes();
        ApplyTexts();
        Shown += (_, _) => (inUser.Text.Length > 0 && inPass.Text.Length == 0 ? inPass : inUser).Focus();
    }

    // ───────── login salvo (Gerenciador de Credenciais do Windows) ─────────

    private void LoadSavedLogin()
    {
        if (CredStore.Load(LoginTarget, out string user, out string pass) && user.Length > 0)
        {
            inUser.Text = user;
            inPass.Text = pass;
            remember = true;
        }
        else if (cfg.Remember && !string.IsNullOrEmpty(cfg.LastUser))
        {
            // versões antigas só guardavam o usuário: a senha passa a ser salva no próximo login
            inUser.Text = cfg.LastUser;
            remember = true;
        }
    }

    private void OnTick()
    {
        float target = register ? 1f : 0f;
        bool animating = modeT != target;
        if (ActiveForm != this && !animating) return;   // em segundo plano não gasta CPU

        time += .04f;
        if (animating)
        {
            float diff = target - modeT;
            modeT = Math.Abs(diff) <= StepPerTick ? target : modeT + Math.Sign(diff) * StepPerTick;
            LayoutBoxes();
        }
        foreach (var z in Zones())
        {
            float cur = Hv(z.Id), goal = z.Id == hot ? 1f : 0f;
            hover[z.Id] = cur + (goal - cur) * .3f;
        }
        Focus3("f_user", inUser);
        Focus3("f_pass", inPass);
        Focus3("f_key", inKey);

        foreach (var p in embers)
        {
            p.Y += p.Vy;
            p.X += (float)Math.Sin(time * 1.2f + p.Phase) * .3f;
            if (p.Y < -8) { p.Y = FH + Extra + 8; p.X = random.Next((int)FW); }
        }
        Invalidate();
    }

    private void Focus3(string id, TextBox box)
    {
        float cur = Hv(id), goal = box.Focused ? 1f : 0f;
        hover[id] = cur + (goal - cur) * .3f;
    }

    private void Configure(TextBox t, bool password)
    {
        t.BorderStyle = BorderStyle.None;
        t.BackColor = FieldFill;
        t.ForeColor = Theme.Text;
        t.Font = Theme.Font(16f * S);
        t.MaxLength = 100;
        t.UseSystemPasswordChar = password;
        t.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _ = SubmitAsync(); }
        };
    }

    private void PlaceBox(TextBox t, RectangleF field, float rightPad)
    {
        int x = (int)Math.Round((field.X + 48) * S);
        int w = (int)Math.Round((field.Width - 48 - rightPad) * S);
        t.Width = w;
        int y = (int)Math.Round(field.Y * S) + ((int)Math.Round(field.Height * S) - t.Height) / 2;
        t.Location = new Point(x, y);
    }

    // Posiciona os campos reais conforme o estado da animação.
    private void LayoutBoxes()
    {
        PlaceBox(inUser, UserRect, 20);
        PlaceBox(inPass, PassRect, 64);
        PlaceBox(inKey, KeyRect, 20);
        bool showKey = KeyAlpha > .55f;
        if (inKey.Visible != showKey) inKey.Visible = showKey;
    }

    private void ApplyTexts()
    {
        inUser.PlaceholderText = Tr("Usuário", "Username");
        inPass.PlaceholderText = Tr("Senha", "Password");
        inKey.PlaceholderText = Tr("KEY de licença", "License KEY");
    }

    // Só muda o destino: o timer faz a animação.
    private void SetMode(bool reg)
    {
        if (register == reg) return;
        register = reg;
        message = "";
        if (!reg) inKey.Text = "";
        inUser.Focus();
    }

    private void Say(string text, bool ok) { message = text; messageOk = ok; }

    // ───────── interação ─────────

    private IEnumerable<(string Id, RectangleF Area)> Zones()
    {
        yield return ("lang", LangRect);
        yield return ("exit", ExitRect);
        yield return ("submit", SubmitRect);
        yield return ("alt", AltRect);
        yield return ("eye", EyeRect(PassRect));
        if (CheckAlpha > .5f)
        {
            yield return ("check", new RectangleF(CheckRect.X, CheckRect.Y - 4, 130, 27));
            yield return ("forgot", ForgotRect);
        }
    }

    private string HitAt(PointF p)
    {
        string found = "";
        foreach (var z in Zones()) if (z.Area.Contains(p)) found = z.Id;
        return found;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        hot = HitAt(new PointF(e.X / S, e.Y / S));
        Cursor = hot.Length > 0 ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = ""; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        string id = HitAt(new PointF(e.X / S, e.Y / S));
        switch (id)
        {
            case "lang":
                english = !english; cfg.English = english; cfg.Lang = english ? "en" : "pt-BR"; cfg.Save(); ApplyTexts(); break;
            case "exit":
                DialogResult = DialogResult.Cancel; Close(); break;
            case "check":
                remember = !remember;
                if (!remember)
                {
                    // desmarcou: apaga o login salvo do Windows na hora
                    CredStore.Delete(LoginTarget);
                    cfg.Remember = false; cfg.LastUser = ""; cfg.Save();
                    Say(Tr("Login salvo removido deste computador.", "Saved login removed from this computer."), true);
                }
                else Say("", true);
                break;
            case "forgot":
                Say(Tr("Para recuperar o acesso, fale com o suporte.",
                       "To recover your access, contact support."), false); break;
            case "eye":
                showPass = !showPass;
                inPass.UseSystemPasswordChar = !showPass; break;
            case "submit":
                _ = SubmitAsync(); break;
            case "alt":
                SetMode(!register); break;
            default:
                if (e.Y / S < 125f) Native.DragWindow(Handle);
                break;
        }
        Invalidate();
    }

    private async Task SubmitAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            string user = inUser.Text.Trim(), pass = inPass.Text, key = inKey.Text.Trim();
            Say("", true);
            if (register)
            {
                var res = await KeyAuthClient.RegisterAsync(user, pass, key);
                if (IsDisposed) return;
                if (!res.Success) { Say(res.Message, false); return; }
                inPass.Text = ""; inKey.Text = "";
                SetMode(false);
                inUser.Text = user;
                Say(Tr("Conta criada! Faça o login.", "Account created! Please sign in."), true);
            }
            else
            {
                var res = await KeyAuthClient.LoginAsync(user, pass);
                if (IsDisposed) return;
                if (!res.Success) { Say(res.Message, false); inPass.Text = ""; return; }

                // Só guarda a senha depois de ela ter sido validada.
                if (remember)
                {
                    if (!CredStore.Save(LoginTarget, user, pass))
                        MessageBox.Show(this, Tr("Não foi possível salvar o login no Gerenciador de Credenciais do Windows.",
                            "Could not save the login in Windows Credential Manager."), "ART OTIMIZER", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else CredStore.Delete(LoginTarget);
                cfg.Remember = remember;
                cfg.LastUser = "";
                cfg.Save();

                UserSession.Start(res, user);
                // A tela de carregamento premium é aberta pelo Program (BootScreen).
                if (IsDisposed) return;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        finally { busy = false; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 10 || Height < 10) return;
        using var path = Theme.Rounded(new RectangleF(0, 0, Width, Height), 20f * S);
        Region = new Region(path);
    }

    // ───────── pintura ─────────

    private float Hv(string id) => hover.TryGetValue(id, out var v) ? v : 0f;

    private Font F(float px, bool bold = false)
    {
        string key = px + (bold ? "b" : "r");
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = Theme.Font(px, bold);
        return f;
    }

    private static float Measure(Graphics g, string t, Font f) => g.MeasureString(t, f, 10000, Tight).Width;

    private static void Put(Graphics g, string t, Font f, Color c, float x, RectangleF band)
    {
        using var b = new SolidBrush(c);
        g.DrawString(t, f, b, new RectangleF(x, band.Y, 10000, band.Height), Tight);
    }

    // icon: 0 = usuário, 1 = cadeado, 2 = chave
    private void DrawField(Graphics g, RectangleF r, int icon, bool eye, string eyeId, string focusId, float k)
    {
        if (k <= .01f) return;
        float fv = Hv(focusId);
        using var path = Theme.Rounded(r, 14);
        for (int i = 4; i >= 1; i--)
            using (var halo = new Pen(Theme.Alpha(Accent, (int)((10 + 26 * fv) * k)), i * 2.6f)) g.DrawPath(halo, path);
        using (var fill = new SolidBrush(Ak(FieldFill, k))) g.FillPath(fill, path);
        using (var border = new Pen(Theme.Alpha(Accent, (int)((130 + 125 * fv) * k)), 1.2f + .8f * fv)) g.DrawPath(border, path);
        Color ic = Ak(Theme.Mix(Accent, AccentLight, fv), k);
        float cy = r.Y + r.Height / 2f;
        if (icon == 1) Icons.Lock(g, r.X + 25, cy, 20, ic);
        else if (icon == 2) Icons.Key(g, r.X + 25, cy, 20, ic);
        else Icons.User(g, r.X + 25, cy, 20, ic);
        if (eye) Icons.Eye(g, r.Right - 26, cy, 22, Ak(Theme.Alpha(Theme.Mix(Theme.Muted, Color.White, Hv(eyeId) * .6f), 210), k), !showPass);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(S, S);
        float h = FH + Extra;
        var all = new RectangleF(0, 0, FW, h);

        g.FillRectangle(Brushes.Black, all);   // fundo PRETO
        DrawGlows(g, h);
        DrawForm(g, h);

        // borda da janela
        using var edge = new Pen(Theme.Alpha(Accent, 210), 1.8f);
        using var wp = Theme.Rounded(new RectangleF(.9f, .9f, FW - 1.8f, h - 1.8f), 20);
        g.DrawPath(edge, wp);
    }

    // Luzes vermelhas, faixa do topo e brasas (por cima do preto).
    private void DrawGlows(Graphics g, float h)
    {
        float pulse = .5f + .5f * (float)Math.Sin(time * 1.6f);
        Theme.SoftGlow(g, new RectangleF(338 - 270, -150, 540, 380), Accent, 34 + (int)(16 * pulse), 5);
        Theme.SoftGlow(g, new RectangleF(-130, h - 230, 430, 370), Accent, 20, 4);
        Theme.SoftGlow(g, new RectangleF(FW - 300, h - 270, 430, 370), Accent, 20, 4);

        // faixa de luz no topo
        var strip = new RectangleF(0, 0, FW, 3);
        using (var sb = new LinearGradientBrush(strip, Color.Black, Color.Black, 0f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = new[] { 0f, .5f, 1f },
                Colors = new[] { Theme.Alpha(Accent, 0), Theme.Alpha(AccentLight, 255), Theme.Alpha(Accent, 0) }
            }
        }) g.FillRectangle(sb, strip);

        // brasas discretas
        foreach (var p in embers)
        {
            float f = .5f + .5f * (float)Math.Sin(time * 3f + p.Phase * 4f);
            Color c = Theme.Mix(Accent, Color.FromArgb(255, 90, 90), p.Phase % 1f);
            using (var halo = new SolidBrush(Theme.Alpha(c, 12 + (int)(22 * f)))) g.FillEllipse(halo, p.X - p.Size, p.Y - p.Size, p.Size * 3.2f, p.Size * 3.2f);
            using (var core = new SolidBrush(Theme.Alpha(c, 80 + (int)(130 * f)))) g.FillEllipse(core, p.X, p.Y, p.Size, p.Size);
        }
    }

    private void DrawForm(Graphics g, float h)
    {
        // topo: idioma, logo, sair
        string lang = english ? "EN" : "PT";
        DrawCorner(g, LangRect, "lang", () => Put(g, lang, F(12, true), AccentLight, LangRect.X + (36 - Measure(g, lang, F(12, true))) / 2f, LangRect));
        DrawCorner(g, ExitRect, "exit", () => Icons.Exit(g, ExitRect.X + 18, ExitRect.Y + 18, 17, AccentLight));
        Brand.Draw(g, new RectangleF(228, 4, 220, 124), Accent, time, S);

        // campos (o da KEY entra deslizando e aparecendo)
        DrawField(g, UserRect, 0, false, "", "f_user", 1f);
        DrawField(g, PassRect, 1, true, "eye", "f_pass", 1f);
        DrawField(g, KeyRect, 2, false, "", "f_key", KeyAlpha);

        // Salvar login + Esqueceu a senha? (somem ao ir para o cadastro)
        float ca = CheckAlpha;
        if (ca > .01f)
        {
            var cr = CheckRect;
            using (var path = Theme.Rounded(cr, 5))
            {
                if (remember)
                {
                    using var fill = new LinearGradientBrush(cr, Ak(AccentLight, ca), Ak(Theme.Mix(Accent, Color.Black, .35f), ca), 90f);
                    g.FillPath(fill, path);
                }
                using var border = new Pen(Ak(Theme.Alpha(Accent, remember ? 255 : 130 + (int)(100 * Hv("check"))), ca), 1.3f);
                g.DrawPath(border, path);
            }
            if (remember) Icons.Check(g, cr.X + 9.5f, cr.Y + 9.5f, 14, Ak(Color.White, ca));
            var band = new RectangleF(0, cr.Y - 2, 10, 23);
            Put(g, Tr("Salvar login", "Remember me"), F(13, true), Ak(Theme.Alpha(Theme.Text, 235), ca), 89, band);

            string fg = Tr("Esqueceu a senha?", "Forgot password?");
            float fw = Measure(g, fg, F(13, true));
            float fx = FieldX + FieldW - fw;
            Put(g, fg, F(13, true), Ak(Theme.Mix(AccentLight, Color.White, Hv("forgot") * .35f), ca), fx, band);
            if (Hv("forgot") > .1f)
                using (var u = new Pen(Ak(Theme.Alpha(AccentLight, (int)(200 * Hv("forgot"))), ca))) g.DrawLine(u, fx, cr.Y + 19, fx + fw, cr.Y + 19);
        }

        DrawSubmit(g);

        // divisor "ou"
        float dy = 386 + Dy;
        string ou = Tr("ou", "or");
        float ow = Measure(g, ou, F(11));
        using (var line = new Pen(Theme.Alpha(Accent, 90)))
        {
            g.DrawLine(line, FieldX, dy, 338 - ow / 2f - 24, dy);
            g.DrawLine(line, 338 + ow / 2f + 24, dy, FieldX + FieldW, dy);
        }
        Put(g, ou, F(11), Theme.Alpha(Theme.Muted, 220), 338 - ow / 2f, new RectangleF(0, dy - 10, 10, 20));

        DrawAlt(g);

        // mensagem
        if (message.Length > 0)
        {
            Font mf = F(12.5f, true);
            string shown = message.Length > 90 ? message.Substring(0, 90) + "..." : message;
            float mw = Measure(g, shown, mf);
            Put(g, shown, mf, messageOk ? Theme.Green : Color.FromArgb(255, 96, 110), 338 - mw / 2f, new RectangleF(0, AltRect.Bottom + 8, 10, 28));
        }

        // rodapé
        float fy = 490 + Extra;
        Icons.Shield(g, 45, fy, 15, Theme.Alpha(Theme.Muted, 220));
        Put(g, Tr("Conexão segura e criptografada", "Secure, encrypted connection"), F(10.5f, true), Theme.Alpha(Theme.Muted, 200), 64, new RectangleF(0, fy - 10, 10, 20));
        string brand = "ART OTIMIZER © 2026";
        Put(g, brand, F(10.5f, true), Theme.Alpha(Theme.Muted, 200), 637 - Measure(g, brand, F(10.5f, true)), new RectangleF(0, fy - 10, 10, 20));
    }

    private void DrawCorner(Graphics g, RectangleF r, string id, Action content)
    {
        float hv = Hv(id);
        using var path = Theme.Rounded(r, 9);
        using (var fill = new SolidBrush(Theme.Alpha(Accent, 22 + (int)(60 * hv)))) g.FillPath(fill, path);
        using (var border = new Pen(Theme.Alpha(Accent, 120 + (int)(120 * hv)))) g.DrawPath(border, path);
        content();
    }

    private void DrawSubmit(Graphics g)
    {
        var r = SubmitRect;
        float hv = Hv("submit"), pulse = .5f + .5f * (float)Math.Sin(time * 2f);
        using var path = Theme.Rounded(r, 12);
        for (int i = 4; i >= 1; i--)
            using (var halo = new Pen(Theme.Alpha(Accent, (int)(14 + 10 * pulse + 30 * hv)), i * 2.6f)) g.DrawPath(halo, path);
        using (var fill = new LinearGradientBrush(r, Theme.Mix(Accent, Color.White, .12f + .08f * hv), Theme.Mix(Accent, Color.Black, .5f), 90f)) g.FillPath(fill, path);
        var top = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height * .5f);
        using (var tp = Theme.Rounded(top, 11))
        using (var gloss = new LinearGradientBrush(top, Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) g.FillPath(gloss, tp);

        // brilho que passa de tempos em tempos (e sempre ao passar o mouse)
        float prog = hv > .05f ? (time * 1.1f) % 1f : (time * .3f) % 3f;
        if (prog < 1f)
        {
            GraphicsState st = g.Save();
            g.SetClip(path);
            float sx = r.X - 80 + (r.Width + 160) * prog;
            using var band = new SolidBrush(Color.FromArgb(hv > .05f ? 52 : 36, 255, 255, 255));
            g.FillPolygon(band, new[] { new PointF(sx, r.Bottom), new PointF(sx + 40, r.Bottom), new PointF(sx + 74, r.Y), new PointF(sx + 34, r.Y) });
            g.Restore(st);
        }
        using (var border = new Pen(Theme.Alpha(Theme.Mix(Accent, Color.White, .35f), 170 + (int)(85 * hv)))) g.DrawPath(border, path);

        // o texto troca com fade entre "Entrar" e "Criar conta"
        if (busy) SubmitLabel(g, r, Tr("Aguarde...", "Please wait..."), 1f);
        else
        {
            SubmitLabel(g, r, Tr("Entrar", "Sign in"), 1f - E);
            SubmitLabel(g, r, Tr("Criar conta", "Create account"), E);
        }
    }

    private void SubmitLabel(Graphics g, RectangleF r, string label, float a)
    {
        if (a <= .02f) return;
        Font f = F(18, true);
        float tw = Measure(g, label, f);
        float total = 22 + 12 + tw, x0 = r.X + (r.Width - total) / 2f;
        Icons.Login(g, x0 + 11, r.Y + r.Height / 2f, 20, Ak(Color.White, a));
        Put(g, label, f, Ak(Color.White, a), x0 + 34, r);
    }

    private void DrawAlt(Graphics g)
    {
        var r = AltRect;
        float hv = Hv("alt");
        using var path = Theme.Rounded(r, 12);
        using (var bg = new SolidBrush(Color.FromArgb(235, 6, 6, 6))) g.FillPath(bg, path);
        using (var fill = new SolidBrush(Theme.Alpha(Accent, 10 + (int)(40 * hv)))) g.FillPath(fill, path);
        using (var border = new Pen(Theme.Alpha(Accent, 110 + (int)(130 * hv)))) g.DrawPath(border, path);

        AltText(g, r, hv, false, 1f - E);
        AltText(g, r, hv, true, E);
    }

    private void AltText(Graphics g, RectangleF r, float hv, bool regMode, float a)
    {
        if (a <= .02f) return;
        string t1 = regMode ? Tr("Já tem uma conta?", "Already have an account?") : Tr("Ainda não tem uma conta?", "Don't have an account?");
        string t2 = regMode ? Tr("Entrar", "Sign in") : Tr("Cadastre-se", "Sign up");
        Font f = F(13, true);
        float wa = Measure(g, t1, f), wb = Measure(g, t2, f);
        float total = wa + 8 + wb + 14 + 11, x = r.X + (r.Width - total) / 2f;
        Put(g, t1, f, Ak(Theme.Text, a), x, r);
        Put(g, t2, f, Ak(Theme.Mix(AccentLight, Color.White, hv * .3f), a), x + wa + 8, r);
        Icons.Arrow(g, x + wa + 8 + wb + 19 + hv * 3f, r.Y + r.Height / 2f, 11, Ak(AccentLight, a));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            foreach (var f in fonts.Values) f.Dispose();
        }
        base.Dispose(disposing);
    }
}
