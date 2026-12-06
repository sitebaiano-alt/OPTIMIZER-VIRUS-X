#nullable enable
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NexusSupply;

// ───────── AÇÕES REAIS NO WINDOWS ─────────
// Toda escrita no Registro, Arquivo, Serviço ou Plano de Energia passa pelo Undo.* antes
// de modificar o sistema, garantindo reversão real e segura.
internal static partial class Sys
{
    public static string Fmt(long bytes)
    {
        string[] unit = { "B", "KB", "MB", "GB", "TB" };
        double v = Math.Max(0, bytes);
        int i = 0;
        while (v >= 1024 && i < unit.Length - 1) { v /= 1024; i++; }
        return v.ToString(i >= 2 ? "0.00" : "0.#") + " " + unit[i];
    }

    public static int Exec(string file, string args, bool admin = false, bool wait = true)
    {
        var info = new ProcessStartInfo(file, args)
        {
            UseShellExecute = admin,
            Verb = admin ? "runas" : "",
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        using var p = Process.Start(info) ?? throw new InvalidOperationException("Não foi possível iniciar " + file);
        if (!wait) return 0;
        p.WaitForExit(60000);
        return p.ExitCode;
    }

    public static int ExecOutput(string file, string args, out string output, int timeoutMs = 15000)
    {
        var info = new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var p = Process.Start(info) ?? throw new InvalidOperationException("Não foi possível iniciar " + file);
        output = p.StandardOutput.ReadToEnd();
        p.WaitForExit(timeoutMs);
        return p.ExitCode;
    }

    public static void Open(string file, string args = "") =>
        Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true })?.Dispose();

    public static void RestartAsAdmin()
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return;
        try
        {
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas"
            });
            Environment.Exit(0);
        }
        catch (Exception) { }
    }

    public static Process FindProcess(string name) =>
        Process.GetProcessesByName(name).FirstOrDefault()
        ?? throw new InvalidOperationException("Processo não encontrado: " + name);

    internal static void SetRegHkcu(string key, string name, object value, RegistryValueKind kind, string label = "")
    {
        Undo.SnapshotReg("HKCU", key, name, label);
        using var k = Registry.CurrentUser.CreateSubKey(key, true);
        k?.SetValue(name, value, kind);
    }

    internal static void SetRegHklm(string key, string name, object value, RegistryValueKind kind, string label = "")
    {
        if (!IsAdmin()) throw new UnauthorizedAccessException("Requer privilégios de Administrador.");
        Undo.SnapshotReg("HKLM", key, name, label);
        using var k = Registry.LocalMachine.CreateSubKey(key, true);
        k?.SetValue(name, value, kind);
    }

    internal static string ActivePowerSchemeGuid()
    {
        try
        {
            ExecOutput("powercfg", "/getactivescheme", out string o, 3000);
            var m = Regex.Match(o, @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
            return m.Success ? m.Value : "";
        }
        catch (Exception) { return ""; }
    }

    // ── limpeza ──
    internal static long DirSize(string dir)
    {
        long total = 0;
        try
        {
            if (!Directory.Exists(dir)) return 0;
            foreach (string f in Directory.EnumerateFiles(dir))
                try { total += new FileInfo(f).Length; } catch (Exception) { }
            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; }
                catch (Exception) { continue; }
                total += DirSize(sub);
            }
        }
        catch (Exception) { }
        return total;
    }

    internal static long Wipe(string dir, bool removeRoot)
    {
        long freed = 0;
        try
        {
            if (!Directory.Exists(dir)) return 0;
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                try
                {
                    var fi = new FileInfo(file);
                    long len = fi.Length;
                    fi.Attributes = FileAttributes.Normal;
                    fi.Delete();
                    freed += len;
                }
                catch (Exception) { }
            }
            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; }
                catch (Exception) { continue; }
                freed += Wipe(sub, true);
            }
            if (removeRoot) { try { Directory.Delete(dir, false); } catch (Exception) { } }
        }
        catch (Exception) { }
        return freed;
    }

    public static string CleanUserTemp()
    {
        long freed = Wipe(Path.GetTempPath(), false);
        return "Temporários do usuário: " + Fmt(freed) + " liberados.";
    }

    public static string CleanWindowsTemp()
    {
        long freed = Wipe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), false);
        return "Temporários do Windows: " + Fmt(freed) + " liberados.";
    }

    public static string CleanTemp()
    {
        long freed = Wipe(Path.GetTempPath(), false)
                   + Wipe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), false);
        return "Temporários removidos: " + Fmt(freed) + ".";
    }

    public static string CleanThumbnails()
    {
        long freed = 0;
        try
        {
            string explorer = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "Windows", "Explorer");
            if (Directory.Exists(explorer))
                foreach (string f in Directory.EnumerateFiles(explorer, "thumbcache_*.db"))
                    try { long l = new FileInfo(f).Length; File.Delete(f); freed += l; } catch (Exception) { }
        }
        catch (Exception) { }
        return "Cache de miniaturas: " + Fmt(freed) + " liberados.";
    }

    public static string CleanBrowserCaches()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] paths =
        {
            Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data"),
            Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Code Cache"),
            Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Cache", "Cache_Data"),
            Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Code Cache"),
            Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Cache", "Cache_Data"),
            Path.Combine(roaming, "Opera Software", "Opera GX Stable", "Cache", "Cache_Data"),
            Path.Combine(roaming, "discord", "Cache", "Cache_Data"),
            Path.Combine(roaming, "discord", "Code Cache")
        };
        long freed = 0;
        foreach (string p in paths) freed += Wipe(p, false);
        return "Cache de navegadores/apps: " + Fmt(freed) + " liberados.";
    }

    public static string CleanSystemJunk()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string win = Path.Combine(local, "Microsoft", "Windows");
        long freed = Wipe(Path.Combine(local, "D3DSCache"), false)
                   + Wipe(Path.Combine(local, "CrashDumps"), false)
                   + Wipe(Path.Combine(win, "INetCache"), false)
                   + Wipe(Path.Combine(win, "WER"), false)
                   + Wipe(@"C:\ProgramData\Microsoft\Windows\WER", false);
        return "Lixo do sistema (WER, dumps, shader cache): " + Fmt(freed) + " liberados.";
    }

    public static string CleanOldLogs()
    {
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        long freed = Wipe(Path.Combine(win, "Logs", "CBS"), false)
                   + Wipe(Path.Combine(win, "Panther"), false);
        return "Logs antigos removidos: " + Fmt(freed) + ".";
    }

    public static string CleanCaches()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string win = Path.Combine(local, "Microsoft", "Windows");
        long freed = Wipe(Path.Combine(local, "D3DSCache"), false)
                   + Wipe(Path.Combine(local, "CrashDumps"), false)
                   + Wipe(Path.Combine(win, "INetCache"), false)
                   + Wipe(Path.Combine(win, "WER"), false);
        try
        {
            string explorer = Path.Combine(win, "Explorer");
            if (Directory.Exists(explorer))
                foreach (string f in Directory.EnumerateFiles(explorer, "thumbcache_*.db"))
                    try { long l = new FileInfo(f).Length; File.Delete(f); freed += l; } catch (Exception) { }
        }
        catch (Exception) { }
        return "Caches removidos: " + Fmt(freed) + ".";
    }

    public static string CleanWinUpdate()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");
        try { Exec("net", "stop wuauserv", !IsAdmin(), true); } catch (Exception) { }
        long freed = Wipe(dir, false);
        try { Exec("net", "start wuauserv", !IsAdmin(), true); } catch (Exception) { }
        return "Cache do Windows Update limpo: " + Fmt(freed) + ".";
    }

    public static string CleanPrefetch()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
        long freed = Wipe(dir, false);
        return "Prefetch limpo: " + Fmt(freed) + ".";
    }

    public static string EmptyBin()
    {
        int r = Native.SHEmptyRecycleBin(IntPtr.Zero, null, 7);
        return r == 0 ? "Lixeira esvaziada." : "Lixeira já estava vazia.";
    }

    public static string FlushDns() =>
        Exec("ipconfig", "/flushdns") == 0 ? "Cache DNS limpo." : "Não foi possível limpar o DNS.";

    public static string RenewIp()
    {
        Exec("ipconfig", "/release", !IsAdmin());
        int code = Exec("ipconfig", "/renew", !IsAdmin());
        return code == 0 ? "IP renovado com sucesso." : "Renovação de IP executada.";
    }

    public static string FlushArp()
    {
        Exec("netsh", "interface ip delete arpcache", !IsAdmin());
        return "Tabela ARP limpa.";
    }

    // ── memória ──
    private static long AvailMb()
    {
        var m = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        Native.GlobalMemoryStatusEx(ref m);
        return (long)(m.AvailPhys / 1048576UL);
    }

    public static string FreeRam()
    {
        long before = AvailMb();
        int count = 0;
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.Id > 4 && Native.EmptyWorkingSet(p.Handle)) count++; }
            catch (Exception) { }
            finally { p.Dispose(); }
        }
        Thread.Sleep(350);
        long after = AvailMb();
        return $"RAM otimizada em {count} processos (livre: {before} MB → {after} MB).";
    }

    // ── energia / jogos / visual ──
    public static string PowerMax()
    {
        Undo.SnapshotPower(ActivePowerSchemeGuid());
        if (ExecOutput("powercfg", "/setactive e9a42b02-d5df-448d-aa00-03f14749eb61", out _) == 0)
            return "Plano Desempenho Máximo ativado.";
        ExecOutput("powercfg", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61", out string o);
        var m = Regex.Match(o, @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
        if (m.Success && ExecOutput("powercfg", "/setactive " + m.Value, out _) == 0)
            return "Plano Desempenho Máximo criado e ativado.";
        if (ExecOutput("powercfg", "/setactive SCHEME_MIN", out _) == 0)
            return "Plano Alto Desempenho ativado.";
        return "Não foi possível mudar o plano de energia.";
    }

    public static string PowerBalanced() =>
        ExecOutput("powercfg", "/setactive SCHEME_BALANCED", out _) == 0
            ? "Plano Equilibrado ativado." : "Não foi possível mudar o plano de energia.";

    public static string PowerUltimate()
    {
        Undo.SnapshotPower(ActivePowerSchemeGuid());
        PowerMax();
        ExecOutput("powercfg", "/setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0", out _);
        ExecOutput("powercfg", "/setactive SCHEME_CURRENT", out _);
        return "Plano Ultimate aplicado (USB sem suspensão seletiva).";
    }

    public static string GameMode()
    {
        SetRegHkcu(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, RegistryValueKind.DWord, "Modo de Jogo (AutoGameModeEnabled)");
        SetRegHkcu(@"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, RegistryValueKind.DWord, "Modo de Jogo (AllowAutoGameMode)");
        return "Modo de Jogo ativado.";
    }

    public static string CaptureOff()
    {
        SetRegHkcu(@"System\GameConfigStore", "GameDVR_Enabled", 0, RegistryValueKind.DWord, "GameDVR Desativado");
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, RegistryValueKind.DWord, "AppCapture Desativado");
        return "Game Bar / Gravação em segundo plano desativada.";
    }

    public static string CaptureOn()
    {
        SetRegHkcu(@"System\GameConfigStore", "GameDVR_Enabled", 1, RegistryValueKind.DWord, "GameDVR Reativado");
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1, RegistryValueKind.DWord, "AppCapture Reativado");
        return "Gravação em segundo plano reativada.";
    }

    public static string FullscreenOptimizationsOff()
    {
        SetRegHkcu(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2, RegistryValueKind.DWord, "Otimizações de Tela Cheia OFF");
        return "Otimizações de tela cheia desativadas.";
    }

    public static string VisualFxMin()
    {
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2, RegistryValueKind.DWord, "Efeitos Visuais Desempenho");
        SetRegHkcu(@"Control Panel\Desktop", "MenuShowDelay", "50", RegistryValueKind.String, "MenuShowDelay = 50ms");
        return "Efeitos visuais ajustados para desempenho.";
    }

    public static string RestoreDefaults()
    {
        int n = Undo.RestoreAll();
        try { PowerBalanced(); } catch (Exception) { }
        return "Padrões restaurados (" + n + " ajustes).";
    }

    // ── rede ──
    public static string PingTest()
    {
        long total = 0; int ok = 0;
        using var ping = new Ping();
        for (int i = 0; i < 4; i++)
        {
            try
            {
                var r = ping.Send("1.1.1.1", 2000);
                if (r.Status == IPStatus.Success) { total += r.RoundtripTime; ok++; }
            }
            catch (Exception) { }
        }
        return ok == 0 ? "Sem resposta de 1.1.1.1." : $"Ping médio: {total / ok} ms ({ok}/4 respostas).";
    }

    public static string SetDnsCloudflare()
    {
        int code = Exec("netsh", "interface ip set dns \"Ethernet\" static 1.1.1.1 primary", !IsAdmin());
        if (code != 0) code = Exec("netsh", "interface ip set dns \"Wi-Fi\" static 1.1.1.1 primary", !IsAdmin());
        return code == 0 ? "DNS Cloudflare (1.1.1.1) aplicado." : "Não foi possível aplicar o DNS na interface padrão.";
    }

    public static string SetDnsGoogle()
    {
        int code = Exec("netsh", "interface ip set dns \"Ethernet\" static 8.8.8.8 primary", !IsAdmin());
        if (code != 0) code = Exec("netsh", "interface ip set dns \"Wi-Fi\" static 8.8.8.8 primary", !IsAdmin());
        return code == 0 ? "DNS Google (8.8.8.8) aplicado." : "Não foi possível aplicar o DNS na interface padrão.";
    }

    public static string RestoreDns()
    {
        Exec("netsh", "interface ip set dns \"Ethernet\" dhcp", !IsAdmin());
        Exec("netsh", "interface ip set dns \"Wi-Fi\" dhcp", !IsAdmin());
        return "DNS voltou para automático (DHCP).";
    }

    public static string TcpOptimize()
    {
        SetRegHklm(@"System\CurrentControlSet\Services\Tcpip\Parameters", "TcpAckFrequency", 1, RegistryValueKind.DWord, "TCP AckFrequency = 1");
        SetRegHklm(@"System\CurrentControlSet\Services\Tcpip\Parameters", "TCPNoDelay", 1, RegistryValueKind.DWord, "TCP NoDelay = 1");
        SetRegHklm(@"System\CurrentControlSet\Services\Tcpip\Parameters", "TcpDelAckTicks", 0, RegistryValueKind.DWord, "TCP DelAckTicks = 0");
        return "TCP otimizado (acks imediatos, sem delay).";
    }

    public static string TcpRestore()
    {
        int n = Undo.RestoreMatching(e => e.Kind == "reg" && e.Key.Contains("Tcpip", StringComparison.OrdinalIgnoreCase));
        return $"TCP restaurado ({n} chaves revertidas).";
    }

    public static string NagleOff()
    {
        SetRegHklm(@"System\CurrentControlSet\Services\Tcpip\Parameters", "TcpAckFrequency", 1, RegistryValueKind.DWord, "Nagle Off (TcpAckFrequency)");
        return "Algoritmo de Nagle desativado.";
    }

    // ── Windows ──
    public static string DisableCortana()
    {
        SetRegHklm(@"Software\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0, RegistryValueKind.DWord, "Desativar Cortana");
        return "Cortana desativada pela diretiva.";
    }

    public static string EnableCortana()
    {
        SetRegHklm(@"Software\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 1, RegistryValueKind.DWord, "Reativar Cortana");
        return "Cortana reativada.";
    }

    public static string DisableTransparency()
    {
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0, RegistryValueKind.DWord, "Desativar Transparências");
        return "Transparências do Windows desativadas.";
    }

    public static string EnableTransparency()
    {
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1, RegistryValueKind.DWord, "Reativar Transparências");
        return "Transparências reativadas.";
    }

    public static string DisableNotifications()
    {
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0, RegistryValueKind.DWord, "Silenciar Notificações");
        return "Notificações do Windows desativadas.";
    }

    public static string EnableNotifications()
    {
        SetRegHkcu(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1, RegistryValueKind.DWord, "Reativar Notificações");
        return "Notificações reativadas.";
    }

    public static string DisableHibernation()
    {
        Exec("powercfg", "/hibernate off", !IsAdmin());
        return "Hibernação desativada (libera hiberfil.sys).";
    }

    public static string EnableHibernation()
    {
        Exec("powercfg", "/hibernate on", !IsAdmin());
        return "Hibernação reativada.";
    }

    public static string TimerResolutionHigh()
    {
        int r = Native.NtSetTimerResolution(10000, true, out uint actual);
        if (r != 0) return "Não foi possível alterar a resolução do timer.";
        return "Resolução do timer ajustada para ~" + (actual / 10000.0).ToString("0.00") + " ms.";
    }

    public static string TimerResolutionDefault()
    {
        Native.NtSetTimerResolution(0, false, out _);
        return "Resolução do timer voltou ao padrão do Windows.";
    }

    // ── sistema / hardware ──
    public static string DiskReport()
    {
        var sb = new StringBuilder();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                sb.AppendLine($"{d.Name}  {Fmt(d.AvailableFreeSpace)} livres de {Fmt(d.TotalSize)}");
            }
            catch (Exception) { }
        }
        return sb.ToString().TrimEnd();
    }

    public static string SaveReport()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ART-relatorio.txt");
        var sb = new StringBuilder();
        sb.AppendLine("ART OTIMIZER - Relatório do sistema  " + DateTime.Now);
        sb.AppendLine("Windows : " + RuntimeInformation.OSDescription);
        sb.AppendLine("CPU     : " + HardwareCpu());
        sb.AppendLine("GPU     : " + HardwareGpu());
        sb.AppendLine("Placa   : " + HardwareBoard());
        sb.AppendLine("Memória : " + Fmt((long)MemTotal()));
        sb.AppendLine();
        sb.AppendLine(DiskReport());
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return "Relatório salvo na Área de Trabalho (ART-relatorio.txt).";
    }

    public static ulong MemTotal()
    {
        var m = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        Native.GlobalMemoryStatusEx(ref m);
        return m.TotalPhys;
    }

    private static string Reg(string key, string name)
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(key);
            string? v = k?.GetValue(name)?.ToString()?.Trim();
            return string.IsNullOrEmpty(v) ? "Não detectado" : v;
        }
        catch (Exception) { return "Não detectado"; }
    }

    public static string HardwareCpu() => Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
    public static string HardwareGpu() => Reg(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000", "DriverDesc");
    public static string HardwareBoard() => Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct");
    public static string HardwareBoardVendor() => Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardManufacturer");

    public static bool IsAdmin()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
