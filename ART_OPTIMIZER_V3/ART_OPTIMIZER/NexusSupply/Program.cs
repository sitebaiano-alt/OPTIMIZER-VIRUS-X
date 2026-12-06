namespace NexusSupply;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        while (true)
        {
            using (var auth = new AuthForm())
                if (auth.ShowDialog() != DialogResult.OK) return;

            // Tela de carregamento premium: mostra o progresso REAL da inicialização
            // (config, identidade visual, hardware, Discord, monitoramento) e só
            // fecha quando tudo terminou.
            using (var boot = new BootScreen())
                boot.ShowDialog();

            var main = new MainForm();
            main.Opacity = 0;
            main.Shown += (_, _) => FadeIn(main);
            Application.Run(main);
            if (!main.WantsLogout) return; // fechou o painel; "Sair" volta ao login
        }
    }

    // Transição suave do boot para o painel principal.
    private static void FadeIn(Form form)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 16 };
        double t = 0;
        timer.Tick += (_, _) =>
        {
            t = Math.Min(1, t + 16 / 340.0);
            double k = 1 - Math.Pow(1 - t, 3);
            form.Opacity = k;
            if (t >= 1) { timer.Stop(); timer.Dispose(); }
        };
        form.FormClosed += (_, _) => { if (timer.Enabled) { timer.Stop(); } timer.Dispose(); };
        timer.Start();
    }
}
