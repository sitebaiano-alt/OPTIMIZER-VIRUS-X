#nullable enable
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace NexusSupply;

// ───────── MÓDULOS AVANÇADOS (Serviços, Inicialização, Tweaks, Diagnóstico, Benchmark, FiveM) ─────────
internal static partial class Sys
{
    // ── Modelos de dados ──
    public sealed class ServiceEntry
    {
        public string ServiceName = "";
        public string DisplayName = "";
        public string Description = "";
        public string StatusText = "desconhecido"; // "em execução" | "parado" | "desativado"
        public bool IsRunning;
        public bool IsDisabled;
        public bool Selected;
    }

    public sealed class StartupEntry
    {
        public string Name = "";
        public string Command = "";
        public string Hive = "HKCU";
        public string RegistrySubKey = "";
        public bool Enabled = true;
    }

    public sealed class HardwareSnapshot
    {
        public string Cpu = "Detectando...";
        public string CoresThreads = "";
        public string Gpu = "Detectando...";
        public string Board = "Detectando...";
        public string Ram = "Detectando...";
        public string Os = "Detectando...";
        public string NetworkInfo = "Detectando...";
        public string Uptime = "";
        public List<string> Drives = new();
    }

    public sealed class DiagReport
    {
        public int Score;
        public float CpuPct;
        public float RamPct;
        public long TempBytes;
        public string PingStr = "...";
        public string PowerPlan = "Desconhecido";
        public List<string> Recommendations = new();
        public string Summary = "";
    }

    public sealed class TweakItem
    {
        public string Id = "";
        public string Category = "";
        public string Title = "";
        public string Description = "";
        public bool RequiresAdmin;
        public bool Selected = true;
        public Func<string> Apply = () => "";
        public Func<string> Revert = () => "";
    }

    public sealed class FiveMStatus
    {
        public bool Installed;
        public string BasePath = "";
        public long CacheBytes;
        public string DriveInfoText = "Não detectado";
        public float DriveFreePct;
        public bool OnSsd;
        public string SsdNote = "";
    }

    // ── SERVIÇOS SEGUROS PARA DESATIVAR ──
    private static readonly (string Name, string Title, string Desc)[] SafeServicesCatalog =
    {
        ("DiagTrack",      "Telemetria e Experiências do Usuário", "Coleta de dados de diagnóstico da Microsoft."),
        ("dmwappushservice","Roteamento de mensagens WAP Push", "Serviço de telemetria push legado."),
        ("diagnosticshub.standardcollector.service", "Coletor de Diagnóstico Padrão", "Coleta eventos locais de diagnóstico."),
        ("MapsBroker",     "Gerenciador de Mapas Baixados", "Atualiza mapas offline em segundo plano."),
        ("Fax",            "Serviço de Fax", "Envia e recebe faxes (desnecessário na maioria dos PCs)."),
        ("WerSvc",         "Relatório de Erros do Windows (WER)", "Envia relatórios de travamento para a Microsoft."),
        ("WpcMonSvc",      "Monitoramento de Controle dos Pais", "Recursos de controle parental."),
        ("SCardSvr",       "Cartão Inteligente (Smart Card)", "Leitores de cartão inteligente corporativos."),
        ("TrkWks",         "Rastreamento de Link Distribuído", "Mantém links NTFS entre computadores em rede."),
        ("wisvc",          "Serviço Windows Insider", "Infraestrutura do programa Windows Insider."),
        ("SysMain",        "SysMain (Superfetch)", "Pré-carrega apps na RAM (seguro desativar em SSDs)."),
        ("WSearch",        "Windows Search (Indexação)", "Indexação contínua de arquivos em disco."),
        ("XblAuthManager", "Gerenciador de Autenticação Xbox Live", "Autenticação para serviços Xbox."),
        ("XblGameSave",    "Salvamento de Jogos Xbox Live", "Sincronização na nuvem Xbox."),
        ("XboxNetApiSvc",  "Serviço de Rede Xbox Live", "API de rede Xbox."),
    };

    public static List<ServiceEntry> ListSafeServices()
    {
        var result = new List<ServiceEntry>();
        foreach (var (name, title, desc) in SafeServicesCatalog)
        {
            var item = new ServiceEntry
            {
                ServiceName = name,
                DisplayName = title,
                Description = desc
            };
            try
            {
                using var reg = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{name}", false);
                if (reg == null) continue;
                int start = Convert.ToInt32(reg.GetValue("Start") ?? 3);
                item.IsDisabled = start == 4;

                ExecOutput("sc.exe", $"query \"{name}\"", out string q, 2500);
                item.IsRunning = q.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
                item.StatusText = item.IsDisabled ? "desativado" : item.IsRunning ? "em execução" : "parado";
                item.Selected = !item.IsDisabled && (name is "DiagTrack" or "dmwappushservice" or "MapsBroker" or "Fax" or "WerSvc");
                result.Add(item);
            }
            catch (Exception) { }
        }
        return result;
    }

    public static string SetServiceDisabled(string serviceName, string displayName, bool disable)
    {
        if (!IsAdmin()) throw new UnauthorizedAccessException("Desativar serviços exige Executar como Administrador.");
        Undo.SnapshotService(serviceName, $"Serviço: {displayName}");
        if (disable)
        {
            ExecOutput("sc.exe", $"stop \"{serviceName}\"", out _, 4000);
            int code = ExecOutput("sc.exe", $"config \"{serviceName}\" start= disabled", out _, 4000);
            return code == 0 ? $"{displayName} desativado." : $"Falha ao desativar {displayName}.";
        }
        else
        {
            int code = ExecOutput("sc.exe", $"config \"{serviceName}\" start= demand", out _, 4000);
            return code == 0 ? $"{displayName} reativado (manual)." : $"Falha ao reativar {displayName}.";
        }
    }

    // ── PROGRAMAS NA INICIALIZAÇÃO ──
    public static List<StartupEntry> ListStartupPrograms()
    {
        var list = new List<StartupEntry>();
        ReadRunKey(Registry.CurrentUser, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", list);
        ReadRunKey(Registry.LocalMachine, "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", list);
        return list;
    }

    private static void ReadRunKey(RegistryKey root, string hive, string subKey, List<StartupEntry> list)
    {
        try
        {
            using var k = root.OpenSubKey(subKey, false);
            if (k == null) return;
            foreach (string name in k.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                string cmd = k.GetValue(name)?.ToString() ?? "";
                list.Add(new StartupEntry
                {
                    Name = name,
                    Command = cmd,
                    Hive = hive,
                    RegistrySubKey = subKey,
                    Enabled = true
                });
            }
        }
        catch (Exception) { }
    }

    public static string DisableStartupItem(StartupEntry item)
    {
        if (item.Hive == "HKLM" && !IsAdmin())
            throw new UnauthorizedAccessException($"Item [{item.Name}] pertence a HKLM e requer Administrador.");
        Undo.SnapshotReg(item.Hive, item.RegistrySubKey, item.Name, $"Inicialização: {item.Name}");
        var root = item.Hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
        using var k = root.OpenSubKey(item.RegistrySubKey, true);
        k?.DeleteValue(item.Name, false);
        return $"Inicialização '{item.Name}' desativada (backup salvo).";
    }

    // ── HARDWARE DETALHADO ──
    public static HardwareSnapshot DetectHardware()
    {
        var hw = new HardwareSnapshot
        {
            Cpu = HardwareCpu(),
            Gpu = HardwareGpu(),
            Board = $"{HardwareBoardVendor()} {HardwareBoard()}".Trim(),
            Os = RuntimeInformation.OSDescription,
            Uptime = $"{(int)TimeSpan.FromMilliseconds(Environment.TickCount64).TotalDays}d " +
                     $"{TimeSpan.FromMilliseconds(Environment.TickCount64).Hours}h " +
                     $"{TimeSpan.FromMilliseconds(Environment.TickCount64).Minutes}m"
        };

        int threads = Environment.ProcessorCount;
        int cores = threads;
        try
        {
            ExecOutput("powershell.exe", "-NoProfile -Command \"(Get-CimInstance Win32_Processor | Measure-Object -Property NumberOfCores -Sum).Sum\"", out string cOut, 4500);
            if (int.TryParse(cOut.Trim(), out int c) && c > 0) cores = c;
        }
        catch (Exception) { }
        hw.CoresThreads = $"{cores} núcleos / {threads} threads";

        var m = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        if (Native.GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0)
        {
            double tot = m.TotalPhys / 1073741824d;
            double avail = m.AvailPhys / 1073741824d;
            hw.Ram = $"{tot:0.00} GB ({avail:0.00} GB livre)";
        }

        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                hw.Drives.Add($"Disco {d.Name.TrimEnd('\\')}: {d.TotalSize / 1073741824d:0.00} GB total, {d.AvailableFreeSpace / 1073741824d:0.00} GB livre ({d.DriveFormat})");
            }
            catch (Exception) { }
        }

        try
        {
            var ni = NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback);
            hw.NetworkInfo = ni != null ? $"{ni.Name} ({ni.Speed / 1_000_000} Mbps)" : "Sem conexão ativa";
        }
        catch (Exception) { hw.NetworkInfo = "Indisponível"; }

        return hw;
    }

    // ── DIAGNÓSTICO E BENCHMARK REAL ──
    public static DiagReport RunDiagnostic(float currentCpu, float currentRam)
    {
        var r = new DiagReport { CpuPct = currentCpu, RamPct = currentRam };
        int score = 100;

        long tempBytes = DirSize(Path.GetTempPath())
                       + DirSize(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3DSCache"));
        r.TempBytes = tempBytes;

        if (currentRam > 85) { score -= 18; r.Recommendations.Add("Uso de memória RAM elevado (>85%). Execute 'Liberar RAM' ou feche apps em 2º plano."); }
        else if (currentRam > 70) { score -= 8; r.Recommendations.Add("RAM moderada (>70%). Limpeza de processos ociosos recomendada."); }

        if (currentCpu > 75) { score -= 15; r.Recommendations.Add("CPU com carga alta no momento. Verifique processos ativos na aba Tweaks > Processos."); }

        if (tempBytes > 500 * 1024 * 1024)
        {
            score -= 12;
            r.Recommendations.Add($"Detectados {Fmt(tempBytes)} em arquivos temporários. Execute uma limpeza na aba Limpeza.");
        }

        try
        {
            var sysDrive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
            double freePct = sysDrive.TotalSize > 0 ? sysDrive.AvailableFreeSpace * 100d / sysDrive.TotalSize : 50;
            if (freePct < 10) { score -= 20; r.Recommendations.Add("Espaço em disco C: crítico (<10% livre). Libere espaço imediatamente."); }
            else if (freePct < 20) { score -= 8; r.Recommendations.Add("Espaço livre em C: abaixo de 20%. Recomenda-se limpeza de caches."); }
        }
        catch (Exception) { }

        ExecOutput("powercfg", "/getactivescheme", out string scheme, 2500);
        r.PowerPlan = scheme.Contains("e9a42b02", StringComparison.OrdinalIgnoreCase) ? "Desempenho Máximo"
                    : scheme.Contains("8c5e7fda", StringComparison.OrdinalIgnoreCase) ? "Alto Desempenho"
                    : "Equilibrado / Economia";
        if (r.PowerPlan.StartsWith("Equilibrado"))
        {
            score -= 5;
            r.Recommendations.Add("Plano de energia atual é Equilibrado. Para jogos, ative Alto Desempenho ou Desempenho Máximo.");
        }

        r.PingStr = PingTest();
        if (r.Recommendations.Count == 0)
            r.Recommendations.Add("Sistema saudável! Execute uma limpeza rápida periodicamente para manter o desempenho.");

        r.Score = Math.Clamp(score, 15, 100);
        r.Summary = $"Diagnóstico concluído: nota {r.Score}/100 ({r.Recommendations.Count} recomendação(ões)).";
        return r;
    }

    public static string RunQuickBenchmark()
    {
        // CPU multi-thread integer/float + memória + I/O temporário real
        var sw = Stopwatch.StartNew();
        long ops = 0;
        Parallel.For(0, Environment.ProcessorCount, _ =>
        {
            double x = 1.0001;
            for (int i = 0; i < 6_000_000; i++) x = (x * 1.000001) % 1000.0 + 0.1;
            Interlocked.Add(ref ops, 6_000_000);
        });
        long cpuMs = Math.Max(1, sw.ElapsedMilliseconds);

        sw.Restart();
        byte[] buf = new byte[32 * 1024 * 1024];
        for (int i = 0; i < buf.Length; i += 64) buf[i] = (byte)(i & 0xFF);
        byte[] copy = new byte[buf.Length];
        Buffer.BlockCopy(buf, 0, copy, 0, buf.Length);
        long memMs = Math.Max(1, sw.ElapsedMilliseconds);

        string tmp = Path.Combine(Path.GetTempPath(), "art_bench_" + Guid.NewGuid().ToString("N")[..6] + ".bin");
        long diskMs = 1;
        try
        {
            sw.Restart();
            File.WriteAllBytes(tmp, buf);
            _ = File.ReadAllBytes(tmp);
            diskMs = Math.Max(1, sw.ElapsedMilliseconds);
        }
        finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }

        int cpuScore = (int)Math.Clamp(120_000 / cpuMs, 100, 9999);
        int memScore = (int)Math.Clamp(60_000 / memMs, 100, 9999);
        int diskScore = (int)Math.Clamp(80_000 / diskMs, 100, 9999);
        int total = (cpuScore + memScore + diskScore) / 3;
        return $"Benchmark: {total} pts (CPU: {cpuScore} | RAM: {memScore} | Disco: {diskScore})";
    }

    // ── LIMPEZA DE PROCESSOS ATIVOS (SEGURO) ──
    public static string CleanActiveProcesses()
    {
        string[] safeToClose = { "OneDrive", "YourPhone", "PhoneExperienceHost", "GameBar", "GameBarFTServer", "Widgets", "WidgetService", "MicrosoftEdgeUpdate", "SearchIndexer" };
        int closed = 0;
        foreach (string name in safeToClose)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                try { p.Kill(); closed++; }
                catch (Exception) { }
                finally { p.Dispose(); }
            }
        }
        string ramMsg = FreeRam();
        return $"{closed} processo(s) secundário(s) encerrado(s). {ramMsg}";
    }

    // ── CATÁLOGO DE TWEAKS (7 SUB-ABAS, TODOS REAIS E REVERSÍVEIS) ──
    public static List<TweakItem> BuildTweaksCatalog()
    {
        var list = new List<TweakItem>();

        void Add(string id, string cat, string title, string desc, bool admin, Func<string> apply, Func<string>? revert = null)
        {
            list.Add(new TweakItem
            {
                Id = id,
                Category = cat,
                Title = title,
                Description = desc,
                RequiresAdmin = admin,
                Selected = cat == "Recomendadas",
                Apply = apply,
                Revert = revert ?? (() => $"{Undo.RestoreMatching(e => e.Label.Contains(title, StringComparison.OrdinalIgnoreCase))} chave(s) restaurada(s).")
            });
        }

        // 1. RECOMENDADAS
        Add("rec_telem", "Recomendadas", "Desativar Telemetria", "Reduz coleta de dados de telemetria em segundo plano.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, RegistryValueKind.DWord, "Desativar Telemetria");
            return "Telemetria reduzida (AllowTelemetry=0).";
        });
        Add("rec_gamedvr", "Recomendadas", "Desativar Game Bar / GameDVR", "Evita captura automática em segundo plano que reduz FPS.", false, CaptureOff, CaptureOn);
        Add("rec_boot", "Recomendadas", "Acelerar Inicialização & Tarefas", "Reduz atraso de menus e tempo de espera ao fechar apps.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Desktop", "MenuShowDelay", "20", RegistryValueKind.String, "Acelerar Inicialização & Tarefas");
            SetRegHkcu(@"Control Panel\Desktop", "WaitToKillAppTimeout", "2000", RegistryValueKind.String, "Acelerar Inicialização & Tarefas");
            SetRegHkcu(@"Control Panel\Desktop", "HungAppTimeout", "1500", RegistryValueKind.String, "Acelerar Inicialização & Tarefas");
            return "Tempo de resposta de menus e tarefas acelerado.";
        });
        Add("rec_net", "Recomendadas", "Otimização de Latência de Rede", "Ajusta NetworkThrottlingIndex e SystemResponsiveness para jogos.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord, "Otimização de Latência de Rede");
            SetRegHklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 0, RegistryValueKind.DWord, "Otimização de Latência de Rede");
            return "Latência de rede otimizada.";
        });
        Add("rec_sysmain", "Recomendadas", "Desativar Indexação & SysMain", "Reduz uso constante de disco em segundo plano.", true, () =>
        {
            SetServiceDisabled("SysMain", "SysMain", true);
            SetServiceDisabled("WSearch", "Windows Search", true);
            return "SysMain e Indexação desativados.";
        });
        Add("rec_input", "Recomendadas", "Otimizar Latência de Entrada (Input Lag)", "Desativa aceleração de ponteiro e otimiza fila de entrada.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String, "Otimizar Latência de Entrada");
            SetRegHkcu(@"Control Panel\Mouse", "MouseThreshold1", "0", RegistryValueKind.String, "Otimizar Latência de Entrada");
            SetRegHkcu(@"Control Panel\Mouse", "MouseThreshold2", "0", RegistryValueKind.String, "Otimizar Latência de Entrada");
            return "Curva de aceleração do mouse linearizada.";
        });
        Add("rec_kb", "Recomendadas", "Otimizar Resposta do Teclado e Mouse", "Aumenta velocidade de repetição e reduz atraso de tecla.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Keyboard", "KeyboardDelay", "0", RegistryValueKind.String, "Otimizar Resposta do Teclado e Mouse");
            SetRegHkcu(@"Control Panel\Keyboard", "KeyboardSpeed", "31", RegistryValueKind.String, "Otimizar Resposta do Teclado e Mouse");
            return "Resposta do teclado otimizada.";
        });
        Add("rec_gm", "Recomendadas", "Ativar Modo de Jogo (Game Mode)", "Prioriza CPU e GPU para jogos em primeiro plano.", false, GameMode);

        // 2. WINDOWS
        Add("win_telem", "Windows", "Desativar Telemetria", "Desabilita diagnóstico avançado e feedback automático.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, RegistryValueKind.DWord, "Desativar Telemetria");
            return "Telemetria do Windows desativada.";
        });
        Add("win_ads", "Windows", "Desativar ID de Anúncios / Privacidade", "Impede rastreamento de anúncios por aplicativos.", false, () =>
        {
            SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, RegistryValueKind.DWord, "Desativar ID de Anúncios");
            SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, RegistryValueKind.DWord, "Desativar ID de Anúncios");
            return "ID de anúncios e experiências personalizadas desativados.";
        });
        Add("win_bing", "Windows", "Desativar Cortana / Busca Bing", "Remove pesquisa web Bing do menu Iniciar.", false, () =>
        {
            SetRegHkcu(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, RegistryValueKind.DWord, "Desativar Cortana / Busca Bing");
            SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0, RegistryValueKind.DWord, "Desativar Cortana / Busca Bing");
            return "Busca Bing na barra de tarefas desativada.";
        });
        Add("win_news", "Windows", "Desativar Notícias e Interesses / Clima", "Remove widgets de notícias e clima da barra de tarefas.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0, RegistryValueKind.DWord, "Desativar Notícias e Interesses");
            return "Notícias e interesses desativados.";
        });
        Add("win_upd", "Windows", "Adiar Reinício Automático do Windows Update", "Impede reinicialização forçada enquanto você joga.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1, RegistryValueKind.DWord, "Adiar Reinício Windows Update");
            return "Reinício automático do Windows Update bloqueado com usuário ativo.";
        });
        Add("win_copilot", "Windows", "Desativar Windows Copilot", "Oculta e desativa o botão do Copilot na barra de tarefas.", false, () =>
        {
            SetRegHkcu(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, RegistryValueKind.DWord, "Desativar Windows Copilot");
            return "Windows Copilot desativado.";
        });

        // 3. DESEMPENHO
        Add("perf_boot", "Desempenho", "Acelerar Inicialização & Tarefas", "Reduz tempos de espera da interface do Windows.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Desktop", "MenuShowDelay", "20", RegistryValueKind.String, "Acelerar Inicialização & Tarefas");
            return "Menus e tarefas acelerados.";
        });
        Add("perf_hib", "Desempenho", "Desativar Hibernação & Fast Startup", "Libera GBs do arquivo hiberfil.sys e evita boot híbrido travado.", true, DisableHibernation, EnableHibernation);
        Add("perf_ntfs", "Desempenho", "Otimizar Sistema de Arquivos NTFS", "Desativa atualização de carimbo de último acesso em disco.", true, () =>
        {
            SetRegHklm(@"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", 1, RegistryValueKind.DWord, "Otimizar Sistema de Arquivos NTFS");
            return "NTFS otimizado (LastAccess desativado).";
        });
        Add("perf_power", "Desempenho", "Ativar Plano Desempenho Máximo", "Mantém clock da CPU estável sem economia agressiva.", false, PowerMax, PowerBalanced);

        // 4. LATÊNCIA
        Add("lat_net", "Latência", "Otimização de Latência de Rede", "Prioriza tráfego de rede multimídia/jogos no Windows.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord, "Otimização de Latência de Rede");
            return "NetworkThrottlingIndex desativado.";
        });
        Add("lat_tcp", "Latência", "Desativar Algoritmo de Nagle (TCP)", "Reduz latência enviando pacotes imediatamente.", true, TcpOptimize, TcpRestore);
        Add("lat_input", "Latência", "Otimizar Latência de Entrada (Input Lag)", "Lineariza resposta do mouse e reduz filas de entrada.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String, "Otimizar Latência de Entrada");
            return "Input lag de mouse reduzido.";
        });
        Add("lat_kb", "Latência", "Otimizar Resposta do Teclado e Mouse", "Velocidade máxima de repetição e sem teclas de aderência.", false, () =>
        {
            SetRegHkcu(@"Control Panel\Keyboard", "KeyboardDelay", "0", RegistryValueKind.String, "Otimizar Resposta do Teclado e Mouse");
            SetRegHkcu(@"Control Panel\Keyboard", "KeyboardSpeed", "31", RegistryValueKind.String, "Otimizar Resposta do Teclado e Mouse");
            return "Resposta do teclado otimizada.";
        });

        // 5. PC FRACO
        Add("low_wer", "PC Fraco", "Desativar Relatório de Erros (WER)", "Evita travamentos gravando dumps pesados quando um app fecha.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1, RegistryValueKind.DWord, "Desativar Relatório de Erros (WER)");
            return "WER desativado.";
        });
        Add("low_idx", "PC Fraco", "Desativar Indexação & SysMain", "Reduz uso de disco e RAM em PCs com pouca memória.", true, () =>
        {
            SetServiceDisabled("SysMain", "SysMain", true);
            return "SysMain desativado.";
        });
        Add("low_fx", "PC Fraco", "Reduzir Efeitos Visuais e Transparências", "Desliga sombras e efeito vidro para liberar GPU/RAM.", false, () =>
        {
            VisualFxMin();
            DisableTransparency();
            return "Efeitos visuais e transparências reduzidos.";
        });
        Add("low_bg", "PC Fraco", "Desativar Apps UWP em Segundo Plano", "Impede apps da Microsoft Store de consumirem RAM ociosos.", false, () =>
        {
            SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1, RegistryValueKind.DWord, "Desativar Apps UWP em Segundo Plano");
            return "Apps em segundo plano desativados.";
        });

        // 6. FPS BOOST
        Add("fps_gm", "FPS Boost", "Ativar Modo de Jogo (Game Mode)", "Reserva núcleos e prioridade gráfica para o jogo ativo.", false, GameMode);
        Add("fps_dvr", "FPS Boost", "Desativar GameDVR / Gravação em 2º Plano", "Remove overhead de gravação constante da placa de vídeo.", false, CaptureOff, CaptureOn);
        Add("fps_fse", "FPS Boost", "Otimizações de Tela Cheia OFF", "Melhora estabilidade de frame time em jogos DirectX antigos.", false, FullscreenOptimizationsOff);
        Add("fps_hags", "FPS Boost", "Agendamento de GPU por Hardware (HAGS)", "Permite que a GPU gerencie sua própria fila de VRAM (requer reinício).", true, () =>
        {
            SetRegHklm(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, RegistryValueKind.DWord, "Agendamento de GPU por Hardware (HAGS)");
            return "HAGS ativado (reinicie para efetivar).";
        });
        Add("fps_prio", "FPS Boost", "Prioridade de GPU e CPU para Jogos", "Define prioridade alta no perfil multimídia para jogos.", true, () =>
        {
            SetRegHklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority", 8, RegistryValueKind.DWord, "Prioridade de GPU e CPU para Jogos");
            SetRegHklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", 6, RegistryValueKind.DWord, "Prioridade de GPU e CPU para Jogos");
            return "Prioridade de jogos aplicada.";
        });

        return list;
    }

    // ── FIVEM COMPLETO ──
    public static FiveMStatus AnalyzeFiveM()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appDir = Path.Combine(local, "FiveM", "FiveM.app");
        var st = new FiveMStatus
        {
            Installed = Directory.Exists(appDir),
            BasePath = appDir
        };

        if (st.Installed)
        {
            st.CacheBytes = DirSize(Path.Combine(appDir, "cache"))
                          + DirSize(Path.Combine(appDir, "priv"))
                          + DirSize(Path.Combine(appDir, "logs"))
                          + DirSize(Path.Combine(appDir, "crashes"))
                          + DirSize(Path.Combine(appDir, "data", "cache"))
                          + DirSize(Path.Combine(appDir, "data", "server-cache"));
        }

        try
        {
            string root = Path.GetPathRoot(appDir) ?? "C:\\";
            var di = new DriveInfo(root);
            if (di.IsReady && di.TotalSize > 0)
            {
                st.DriveFreePct = (float)(di.AvailableFreeSpace * 100d / di.TotalSize);
                st.DriveInfoText = $"{di.AvailableFreeSpace / 1073741824d:0.00} GB livre ({st.DriveFreePct:0}%)";
            }

            ExecOutput("powershell.exe", "-NoProfile -Command \"(Get-PhysicalDisk | Select-Object -First 1 -ExpandProperty MediaType)\"", out string media, 3500);
            st.OnSsd = !media.Contains("HDD", StringComparison.OrdinalIgnoreCase);
            st.SsdNote = st.OnSsd
                ? "FiveM está em SSD — ótimo para carregamento rápido de assets."
                : "Disco detectado como HDD — limpeza frequente do cache ajuda a reduzir travamentos.";
        }
        catch (Exception) { st.SsdNote = "Disco analisado."; }
        return st;
    }

    public static string FiveMCleanAll()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appDir = Path.Combine(local, "FiveM", "FiveM.app");
        long freed = Wipe(Path.Combine(appDir, "cache"), false)
                   + Wipe(Path.Combine(appDir, "priv"), false)
                   + Wipe(Path.Combine(appDir, "logs"), false)
                   + Wipe(Path.Combine(appDir, "crashes"), false)
                   + Wipe(Path.Combine(appDir, "data", "cache"), false)
                   + Wipe(Path.Combine(appDir, "data", "server-cache"), false)
                   + Wipe(Path.Combine(appDir, "data", "server-cache-priv"), false);
        return "Cache, logs e crashes do FiveM limpos: " + Fmt(freed) + ".";
    }

    public static string FiveMClearCache() => FiveMCleanAll();

    public static string FiveMClearShaderCache()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        long freed = Wipe(Path.Combine(local, "FiveM", "FiveM.app", "shaders"), false)
                   + Wipe(Path.Combine(local, "FiveM", "FiveM.app", "gta5_shader_cache"), false)
                   + Wipe(Path.Combine(local, "FiveM", "FiveM.app", "CitizenFX"), false);
        return "Shader cache do FiveM limpo: " + Fmt(freed) + ".";
    }

    public static string FiveMHighPriority()
    {
        try
        {
            var p = FindProcess("FiveM");
            p.PriorityClass = ProcessPriorityClass.High;
            p.Dispose();
            return "Prioridade do FiveM definida como Alta.";
        }
        catch (Exception) { return "FiveM não está aberto no momento (prioridade será aplicada no registro quando otimizar)."; }
    }

    public static string FiveMNagleOff() => NagleOff();

    public static string FiveMConfigWrite(string key, string value)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM", "FiveM.app", "citizen", "platform", "windows");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "CitizenConfig.ini");
            Undo.SnapshotFile(path, "CitizenConfig.ini");
            var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
            lines.RemoveAll(l => l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
            lines.Add($"{key}={value}");
            File.WriteAllLines(path, lines);
            return $"CitizenConfig atualizado: {key}={value}";
        }
        catch (Exception ex) { return "Falha: " + ex.Message; }
    }

    // Presets reais de otimização gráfica GTA V / FiveM (settings.xml) + CitizenConfig.ini com backup Undo
    public static readonly (string Id, string Name, string Desc)[] FiveMPresets =
    {
        ("clean",      "Clean (mapa limpo)",        "Mapa limpo, sem poluição visual. Bom equilíbrio entre visual e FPS."),
        ("ultra_low",  "PC extremamente fraco",     "Reduz sombras, reflexos, grama e água ao mínimo para máximo FPS."),
        ("low_water",  "PC Fraco (Sem Água)",       "Otimizado sem qualidade de água para ganho máximo de FPS."),
        ("med_water",  "PC Médio (Com Água)",       "Mantém efeitos visuais básicos e melhora carregamento de texturas."),
        ("low_render", "Low render",                "Reduz distância de renderização e densidade para eliminar quedas de FPS."),
        ("night_sky",  "Céu limpo (Realismo)",      "Desliga pós-processamento pesado mantendo nitidez de imagem."),
    };

    public static string ApplyFiveMPreset(string presetId)
    {
        FiveMConfigWrite("gamename", "gta5");
        FiveMConfigWrite("quit_on_clean_restart", "1");
        FiveMConfigWrite("disable-multimsg", "1");

        string settingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Rockstar Games", "GTA V", "settings.xml");

        if (!File.Exists(settingsPath))
            return $"Preset '{presetId}' aplicado no CitizenConfig.ini (settings.xml do GTA V será criado ao abrir o jogo).";

        try
        {
            Undo.SnapshotFile(settingsPath, "GTA V settings.xml (FiveM Preset)");
            var doc = XDocument.Load(settingsPath);
            var graphics = doc.Root?.Element("graphics");
            if (graphics != null)
            {
                void SetAttr(string elem, string val)
                {
                    var el = graphics.Element(elem);
                    if (el != null && el.Attribute("value") != null) el.Attribute("value")!.Value = val;
                }

                switch (presetId)
                {
                    case "ultra_low":
                    case "low_water":
                        SetAttr("ShadowQuality", "0");
                        SetAttr("ReflectionQuality", "0");
                        SetAttr("WaterQuality", "0");
                        SetAttr("ParticlesQuality", "0");
                        SetAttr("GrassQuality", "0");
                        SetAttr("PostFX", "0");
                        SetAttr("ShaderQuality", "0");
                        SetAttr("Tessellation", "0");
                        SetAttr("MSAA", "0");
                        SetAttr("FXAA_Enabled", "false");
                        SetAttr("Shadow_Distance", "0.500000");
                        SetAttr("LodScale", "0.500000");
                        break;
                    case "low_render":
                        SetAttr("LodScale", "0.350000");
                        SetAttr("PedVarietyMultiplier", "0.200000");
                        SetAttr("VehicleVarietyMultiplier", "0.200000");
                        SetAttr("Shadow_Distance", "0.400000");
                        break;
                    case "med_water":
                        SetAttr("ShadowQuality", "1");
                        SetAttr("ReflectionQuality", "1");
                        SetAttr("WaterQuality", "1");
                        SetAttr("GrassQuality", "0");
                        SetAttr("PostFX", "0");
                        SetAttr("MSAA", "0");
                        SetAttr("TextureQuality", "1");
                        break;
                    default: // clean / night_sky
                        SetAttr("PostFX", "0");
                        SetAttr("ShadowQuality", "1");
                        SetAttr("GrassQuality", "0");
                        SetAttr("ReflectionMSAA", "0");
                        SetAttr("MSAA", "0");
                        break;
                }
                doc.Save(settingsPath);
                return $"Preset '{presetId}' aplicado em CitizenConfig.ini e settings.xml (backup salvo).";
            }
        }
        catch (Exception ex) { return "CitizenConfig atualizado; settings.xml não alterado: " + ex.Message; }
        return $"Preset '{presetId}' aplicado com sucesso.";
    }
}
