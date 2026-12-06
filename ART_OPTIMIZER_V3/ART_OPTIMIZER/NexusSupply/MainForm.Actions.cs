#nullable enable
using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace NexusSupply;

// ───────── MONITORAMENTO, ESTADO DOS MÓDULOS, BUSCA GLOBAL E EXECUÇÃO ASSÍNCRONA ─────────
public partial class MainForm
{
    public const int HistorySize = 60;

    public sealed class LogEntry
    {
        public string Time = "";
        public string Message = "";
        public Color Color = Theme.Muted;
    }

    public sealed class SearchResult
    {
        public string Title = "";
        public string Subtitle = "";
        public string Badge = "";
        public Action Activate = () => { };
    }

    public sealed class CleanOption
    {
        public string Id = "";
        public string Label = "";
        public bool RequiresAdmin;
        public bool Checked = true;
        public Func<string> Execute = () => "";
    }

    public sealed class DriveBar
    {
        public string Label = "";
        public float UsedPct;
        public string Detail = "";
    }

    public sealed class ProcBar
    {
        public string Name = "";
        public double Mb;
    }

    // Telemetria em tempo real
    public readonly List<float> cpuHistory = new();
    public readonly List<string> activity = new();
    public readonly List<LogEntry> logs = new();
    public readonly List<DriveBar> driveBars = new();
    public List<ProcBar> topProcs = new();
    public float cpu, ram, disk, shownCpu, shownRam, shownDisk;
    public bool cpuAvailable, ramAvailable, diskAvailable;
    public string ramText = "Lendo...", diskText = "Lendo...", pingText = "...";
    public string busy = "";

    private DateTime nextSample, nextPing, nextProcSample;
    private ulong lastIdle, lastTotal;
    private bool pinging, samplingProcs;

    // Estado da aba Limpeza
    private readonly List<CleanOption> cleanOptions = new()
    {
        new() { Id = "c_utemp", Label = "Temporários do usuário (%TEMP%)",             Checked = true,  Execute = Sys.CleanUserTemp },
        new() { Id = "c_wtemp", Label = "Temporários do Windows (C:\\Windows\\Temp)", Checked = true,  Execute = Sys.CleanWindowsTemp },
        new() { Id = "c_thumb", Label = "Cache de miniaturas (Thumbnails)",           Checked = true,  Execute = Sys.CleanThumbnails },
        new() { Id = "c_brows", Label = "Cache de navegadores e Discord",             Checked = true,  Execute = Sys.CleanBrowserCaches },
        new() { Id = "c_wupd",  Label = "Cache do Windows Update", RequiresAdmin = true, Checked = false, Execute = Sys.CleanWinUpdate },
        new() { Id = "c_logs",  Label = "Logs antigos do Windows (CBS / Panther)", RequiresAdmin = true, Checked = false, Execute = Sys.CleanOldLogs },
        new() { Id = "c_junk",  Label = "Lixo do sistema (WER, CrashDumps, D3DSCache)", Checked = true, Execute = Sys.CleanSystemJunk },
        new() { Id = "c_bin",   Label = "Esvaziar Lixeira",                           Checked = false, Execute = Sys.EmptyBin },
    };

    // Estado da aba FiveM
    private Sys.FiveMStatus fivemStatus = new() { SsdNote = "Clique em 'Analisar Sistema' para inspecionar o FiveM." };
    private int fivemPresetIdx = 0;
    private bool fivemLoading;

    // Estado da aba Otimização (Serviços + Inicialização)
    private List<Sys.ServiceEntry> servicesList = new();
    private List<Sys.StartupEntry> startupList = new();
    private bool servicesLoaded, startupLoaded, loadingServices;

    // Estado da aba Tweaks (7 sub-abas)
    private static readonly (string Key, string Category)[] TweakTabs =
    {
        ("tw.rec",  "Recomendadas"),
        ("tw.win",  "Windows"),
        ("tw.perf", "Desempenho"),
        ("tw.lat",  "Latência"),
        ("tw.low",  "PC Fraco"),
        ("tw.fps",  "FPS Boost"),
        ("tw.proc", "Processos"),
    };
    private int activeTweakTab = 0;
    private List<Sys.TweakItem> tweaksCatalog = new();

    // Estado da aba Diagnóstico & Hardware
    private Sys.DiagReport? lastDiag;
    private string lastBenchResult = "";
    private Sys.HardwareSnapshot hardwareInfo = new();
    private bool hardwareLoaded;

    // ───────── Inicialização e Monitoramento ─────────
    public void StartMonitoring()
    {
        nextSample = nextPing = nextProcSample = DateTime.UtcNow;
        tweaksCatalog = Sys.BuildTweaksCatalog();
        RefreshHardwareAsync();
        RefreshFiveMAsync();
    }

    private void OnPageEntered(Page p)
    {
        if (p == Page.Opt)
        {
            if (!servicesLoaded) RefreshServicesAsync();
            if (!startupLoaded) RefreshStartupAsync();
        }
        else if (p == Page.FiveM && !fivemStatus.Installed && string.IsNullOrEmpty(fivemStatus.BasePath))
        {
            RefreshFiveMAsync();
        }
        else if (p == Page.Hardware && !hardwareLoaded)
        {
            RefreshHardwareAsync();
        }
    }

    public void TickMonitoring()
    {
        shownCpu += (cpu - shownCpu) * .18f;
        shownRam += (ram - shownRam) * .18f;
        shownDisk += (disk - shownDisk) * .18f;

        DateTime now = DateTime.UtcNow;
        if (now >= nextSample)
        {
            nextSample = now.AddSeconds(1);
            SampleCpu();
            SampleMemory();
            SampleDisks();
        }
        if (now >= nextPing && !pinging)
        {
            nextPing = now.AddSeconds(5);
            _ = SamplePingAsync();
        }
        if (page == Page.Monitor && now >= nextProcSample && !samplingProcs)
        {
            nextProcSample = now.AddSeconds(3);
            _ = SampleTopProcessesAsync();
        }
    }

    private void SampleCpu()
    {
        if (!Native.GetSystemTimes(out ulong idle, out ulong kernel, out ulong user)) return;
        ulong total = kernel + user;
        if (lastTotal != 0 && total > lastTotal)
        {
            cpu = Math.Clamp(100f * (1f - (idle - lastIdle) / (float)(total - lastTotal)), 0f, 100f);
            cpuAvailable = true;
            cpuHistory.Add(cpu);
            if (cpuHistory.Count > HistorySize) cpuHistory.RemoveAt(0);
        }
        lastIdle = idle;
        lastTotal = total;
    }

    private void SampleMemory()
    {
        var m = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        ramAvailable = Native.GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0;
        if (!ramAvailable) { ramText = "Indisponível"; return; }
        double used = m.TotalPhys - m.AvailPhys;
        ram = (float)(used * 100d / m.TotalPhys);
        ramText = $"{used / 1073741824d:0.00} / {m.TotalPhys / 1073741824d:0.00} GB";
    }

    private void SampleDisks()
    {
        try
        {
            driveBars.Clear();
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady || d.TotalSize <= 0) continue;
                float used = (float)(100d - d.AvailableFreeSpace * 100d / d.TotalSize);
                string det = $"{d.AvailableFreeSpace / 1073741824d:0.0} GB livres / {d.TotalSize / 1073741824d:0.0} GB";
                driveBars.Add(new DriveBar { Label = $"Disco ({d.Name.TrimEnd('\\')})", UsedPct = used, Detail = det });
                if (d.Name.Equals(sysRoot, StringComparison.OrdinalIgnoreCase))
                {
                    diskAvailable = true;
                    disk = used;
                    diskText = $"{d.AvailableFreeSpace / 1073741824d:0.0} GB livres";
                }
            }
        }
        catch (Exception)
        {
            diskAvailable = false;
            diskText = "Indisponível";
        }
    }

    private async Task SamplePingAsync()
    {
        pinging = true;
        try
        {
            using var ping = new Ping();
            PingReply reply = await ping.SendPingAsync("1.1.1.1", 2500);
            pingText = reply.Status == IPStatus.Success ? reply.RoundtripTime + " ms" : "Sem resposta";
        }
        catch (Exception) { pingText = "Sem conexão"; }
        finally { pinging = false; }
    }

    private async Task SampleTopProcessesAsync()
    {
        samplingProcs = true;
        try
        {
            var list = await Task.Run(() =>
            {
                var res = new List<ProcBar>();
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id <= 4) continue;
                        double mb = p.WorkingSet64 / 1048576d;
                        if (mb > 25) res.Add(new ProcBar { Name = p.ProcessName, Mb = mb });
                    }
                    catch (Exception) { }
                    finally { p.Dispose(); }
                }
                return res.OrderByDescending(x => x.Mb).Take(5).ToList();
            });
            topProcs = list;
            dirty = true;
        }
        catch (Exception) { }
        finally { samplingProcs = false; }
    }

    public string UptimeText()
    {
        TimeSpan up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return $"{(int)up.TotalDays}d {up.Hours:00}h {up.Minutes:00}m";
    }

    // ───────── Logs & Confirmação ─────────
    public void Log(string message, Color? color = null)
    {
        string ts = DateTime.Now.ToString("HH:mm:ss");
        activity.Insert(0, DateTime.Now.ToString("HH:mm") + "  " + message);
        if (activity.Count > 25) activity.RemoveAt(activity.Count - 1);

        logs.Add(new LogEntry { Time = ts, Message = message, Color = color ?? Theme.Muted });
        if (logs.Count > 250) logs.RemoveAt(0);
    }

    public bool Ask(string question) =>
        MessageBox.Show(this, question, "ART OTIMIZER — Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    // ───────── Runners Assíncronos (Com Toast Superior + Modal CARREGANDO -> CONCLUÍDO) ─────────
    public async void RunQuickAction(string title, Func<string> action, bool confirm = false, string confirmMsg = "")
    {
        if (busy.Length > 0) { PushToast(ToastHost.Kind.Info, I18n.T("wait"), busy + " em execução."); return; }
        if (confirm && !Ask(string.IsNullOrEmpty(confirmMsg) ? $"Deseja executar '{title}'?" : confirmMsg)) return;

        busy = title;
        var lt = PushToast(ToastHost.Kind.Loading, I18n.T("toast.loading"), title + "...", 0.25f);
        SoundFx.Start();
        try
        {
            await Task.Delay(180);
            UpdateToast(lt, 0.65f, "Processando " + title + "...");
            string result = await Task.Run(action);
            if (IsDisposed) return;
            CloseToast(lt);
            Log($"{title}: {result}", Theme.Green);
            PushToast(ToastHost.Kind.Success, I18n.T("toast.success"), result);
            SoundFx.Done();
        }
        catch (UnauthorizedAccessException ex)
        {
            CloseToast(lt);
            Log($"{title}: {ex.Message}", Theme.Gold);
            PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), ex.Message);
            SoundFx.Warn();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            CloseToast(lt);
            PushToast(ToastHost.Kind.Warning, I18n.T("toast.cancel"), "Elevação UAC negada pelo usuário.");
        }
        catch (Exception ex)
        {
            CloseToast(lt);
            Log($"Falha ({title}): {ex.Message}", Theme.Red);
            PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), ex.Message);
            SoundFx.Warn();
        }
        finally { busy = ""; dirty = true; }
    }

    public async void RunWithOverlay(string title, IEnumerable<(string Step, Func<string> Do)> steps)
    {
        if (busy.Length > 0) { PushToast(ToastHost.Kind.Info, I18n.T("wait"), busy + " em execução."); return; }
        var list = steps.ToList();
        if (list.Count == 0) { PushToast(ToastHost.Kind.Info, I18n.T("toast.info"), "Nenhum item selecionado."); return; }

        BeginOverlay(title);
        bool cancelled = false;
        SetOverlayCancel(() => { cancelled = true; });
        var lt = PushToast(ToastHost.Kind.Processing, I18n.T("toast.processing"), title, 0.05f);
        string lastResult = "";

        try
        {
            await Task.Delay(240);
            for (int i = 0; i < list.Count; i++)
            {
                if (cancelled)
                {
                    PushToast(ToastHost.Kind.Warning, I18n.T("toast.cancel"), title);
                    Log(title + " cancelado pelo usuário.", Theme.Gold);
                    break;
                }
                var step = list[i];
                busy = title + ": " + step.Step;
                float startP = (i + 0.15f) / list.Count;
                SetOverlayStep(step.Step + "...", startP);
                UpdateToast(lt, startP, step.Step);

                string result = await Task.Run(() =>
                {
                    try { return step.Do(); }
                    catch (Exception ex) { return "aviso (" + ex.Message + ")"; }
                });
                lastResult = result;
                Log($"{step.Step}: {result}", result.StartsWith("aviso") ? Theme.Gold : Theme.Green);
                float endP = (i + 1f) / list.Count;
                SetOverlayStep(step.Step + " ✓", endP);
                UpdateToast(lt, endP, step.Step + " ✓");
                await Task.Delay(140);
            }

            CloseToast(lt);
            if (!cancelled && !IsDisposed)
            {
                CompleteOverlay(string.IsNullOrEmpty(lastResult) ? I18n.T("toast.complete") : lastResult);
                await Task.Delay(950);
                if (!IsDisposed)
                    PushToast(ToastHost.Kind.Complete, I18n.T("toast.complete"), $"{title} finalizado com sucesso!");
            }
        }
        finally
        {
            busy = "";
            if (!IsDisposed) EndOverlay();
            CloseToast(lt);
        }
    }

    // ───────── Operações compostas ─────────
    public void RunExtremeOverlay()
    {
        if (!Ask("Executar Modo Extremo? (Limpeza segura, liberar RAM, energia Máxima, Game Mode e efeitos visuais)\nTodas as chaves são salvas no Undo.")) return;
        RunWithOverlay("Modo Extremo", new (string, Func<string>)[]
        {
            ("Temporários do usuário e Windows", Sys.CleanTemp),
            ("Caches de sistema e shader",       Sys.CleanCaches),
            ("Limpando cache DNS",               Sys.FlushDns),
            ("Otimizando memória RAM",           Sys.FreeRam),
            ("Ativando Desempenho Máximo",       Sys.PowerMax),
            ("Ativando Modo de Jogo",            Sys.GameMode),
            ("Ajustando efeitos visuais",        Sys.VisualFxMin),
        });
    }

    public void RestoreAll()
    {
        if (!Ask("Restaurar todos os ajustes registrados no Undo e voltar o plano de energia para Equilibrado?")) return;
        RunWithOverlay("Restaurar Padrões", new (string, Func<string>)[]
        {
            ("Revertendo registro, arquivos e serviços", () => { int n = Undo.RestoreAll(); return n + " alteração(ões) restaurada(s)."; }),
            ("Restaurando plano de energia Equilibrado", Sys.PowerBalanced),
        });
    }

    private void RunSelectedClean(bool all)
    {
        var chosen = all ? cleanOptions : cleanOptions.Where(c => c.Checked).ToList();
        if (chosen.Count == 0) { PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Marque ao menos um item para limpar."); return; }
        if (all && !Ask("Executar Limpeza Completa de todas as categorias (incluindo Windows Update e Lixeira)?")) return;

        var steps = chosen.Select(c => (c.Label, c.Execute)).ToList();
        RunWithOverlay(all ? "Limpeza Completa" : "Limpeza Personalizada", steps);
    }

    private void RunSelectedTweaks(bool revert)
    {
        string cat = TweakTabs[activeTweakTab].Category;
        var chosen = tweaksCatalog.Where(t => t.Category == cat && t.Selected).ToList();
        if (chosen.Count == 0) { PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Selecione ao menos um tweak."); return; }
        if (!revert && chosen.Any(t => t.RequiresAdmin) && !Sys.IsAdmin())
        {
            PushToast(ToastHost.Kind.Warning, I18n.T("toast.warn"), "Tweaks [admin] exigem Executar como Administrador.");
        }
        if (revert && !Ask($"Reverter os {chosen.Count} tweak(s) selecionados usando o Undo?")) return;

        var steps = chosen.Select(t => (t.Title, revert ? t.Revert : t.Apply)).ToList();
        RunWithOverlay(revert ? $"Reverter Tweaks ({cat})" : $"Aplicar Tweaks ({cat})", steps);
    }

    private async void RefreshServicesAsync()
    {
        if (loadingServices) return;
        loadingServices = true;
        try
        {
            var list = await Task.Run(Sys.ListSafeServices);
            if (!IsDisposed) { servicesList = list; servicesLoaded = true; dirty = true; }
        }
        finally { loadingServices = false; }
    }

    private async void RefreshStartupAsync()
    {
        var list = await Task.Run(Sys.ListStartupPrograms);
        if (!IsDisposed) { startupList = list; startupLoaded = true; dirty = true; }
    }

    private async void RefreshHardwareAsync()
    {
        var hw = await Task.Run(Sys.DetectHardware);
        if (!IsDisposed) { hardwareInfo = hw; hardwareLoaded = true; dirty = true; }
    }

    private async void RefreshFiveMAsync()
    {
        if (fivemLoading) return;
        fivemLoading = true;
        try
        {
            var st = await Task.Run(Sys.AnalyzeFiveM);
            if (!IsDisposed) { fivemStatus = st; dirty = true; }
        }
        finally { fivemLoading = false; }
    }

    private async void RunDiagnosticAsync()
    {
        if (busy.Length > 0) return;
        busy = "Diagnóstico";
        BeginOverlay("Diagnóstico do Sistema");
        var lt = PushToast(ToastHost.Kind.Loading, I18n.T("toast.loading"), "Analisando saúde do PC...", 0.2f);
        try
        {
            SetOverlayStep("Verificando CPU, RAM, Disco e Rede...", 0.45f);
            var rep = await Task.Run(() => Sys.RunDiagnostic(cpu, ram));
            if (IsDisposed) return;
            lastDiag = rep;
            SetOverlayStep("Gerando recomendações...", 0.95f);
            await Task.Delay(250);
            CompleteOverlay(rep.Summary);
            Log(rep.Summary, Theme.Cyan);
            await Task.Delay(750);
            PushToast(ToastHost.Kind.Info, I18n.T("toast.info"), $"Diagnóstico: nota {rep.Score}/100");
        }
        finally { busy = ""; CloseToast(lt); EndOverlay(); }
    }

    private async void RunBenchmarkAsync()
    {
        if (busy.Length > 0) return;
        busy = "Benchmark";
        BeginOverlay("Benchmark Rápido");
        var lt = PushToast(ToastHost.Kind.Processing, I18n.T("toast.processing"), "Testando CPU, RAM e Disco...", 0.3f);
        try
        {
            SetOverlayStep("Executando carga multi-core, memória e I/O...", 0.5f);
            string res = await Task.Run(Sys.RunQuickBenchmark);
            if (IsDisposed) return;
            lastBenchResult = res;
            CompleteOverlay(res);
            Log(res, Theme.Cyan);
            await Task.Delay(800);
            PushToast(ToastHost.Kind.Success, I18n.T("toast.complete"), res);
        }
        finally { busy = ""; CloseToast(lt); EndOverlay(); }
    }

    // ───────── Busca Global Funcional ─────────
    private List<SearchResult> SearchGlobal(string q)
    {
        var query = (q ?? "").Trim().ToLowerInvariant();
        var results = new List<SearchResult>();
        if (query.Length == 0) return results;

        foreach (var (pg, key, _, _) in Nav)
        {
            string name = I18n.T(key);
            if (name.ToLowerInvariant().Contains(query))
                results.Add(new SearchResult { Title = name, Subtitle = "Ir para seção", Badge = "PÁGINA", Activate = () => Go(pg) });
        }

        foreach (var tw in tweaksCatalog)
        {
            if (tw.Title.ToLowerInvariant().Contains(query) || tw.Description.ToLowerInvariant().Contains(query))
                results.Add(new SearchResult
                {
                    Title = tw.Title,
                    Subtitle = tw.Description,
                    Badge = $"TWEAK • {tw.Category}",
                    Activate = () =>
                    {
                        int tab = Array.FindIndex(TweakTabs, t => t.Category == tw.Category);
                        if (tab >= 0) activeTweakTab = tab;
                        Go(Page.Tweaks);
                    }
                });
        }

        foreach (var cl in cleanOptions)
        {
            if (cl.Label.ToLowerInvariant().Contains(query))
                results.Add(new SearchResult { Title = cl.Label, Subtitle = "Limpeza segura", Badge = "LIMPEZA", Activate = () => Go(Page.Clean) });
        }

        foreach (var sv in servicesList)
        {
            if (sv.DisplayName.ToLowerInvariant().Contains(query) || sv.ServiceName.ToLowerInvariant().Contains(query))
                results.Add(new SearchResult { Title = sv.DisplayName, Subtitle = $"Serviço {sv.ServiceName} ({sv.StatusText})", Badge = "SERVIÇO", Activate = () => Go(Page.Opt) });
        }

        if ("fivem citizen cache fps".Contains(query) || query.Contains("fivem") || query.Contains("citizen"))
            results.Add(new SearchResult { Title = "FiveM Optimizer & Presets", Subtitle = "Cache, diagnóstico SSD e presets gráficos", Badge = "FIVEM", Activate = () => Go(Page.FiveM) });

        if ("restaurar undo backup ponto".Contains(query) || query.Contains("restaurar") || query.Contains("undo"))
            results.Add(new SearchResult { Title = "Restaurar Configurações (Undo)", Subtitle = "Reverter alterações salvas com segurança", Badge = "BACKUP", Activate = () => Go(Page.Backup) });

        return results;
    }

    private void ActivateTopSearchResult()
    {
        var first = SearchGlobal(searchQuery).FirstOrDefault();
        if (first != null) { searchFocus = false; first.Activate(); }
    }
}
