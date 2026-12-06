#nullable enable
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

namespace NexusSupply;

// ───────── SNAPSHOT / UNDO AVANÇADO ─────────
// Grava o estado original antes de qualquer modificação (Registro HKCU/HKLM, Arquivos,
// Serviços do Windows, Plano de Energia) em %AppData%\NexusSupply\undo.json.
// Mantém sempre o primeiro snapshot original enquanto não restaurado.
internal static class Undo
{
    public sealed class Entry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Kind { get; set; } = "";        // "reg" | "file" | "service" | "power"
        public string Hive { get; set; } = "HKCU";    // "HKCU" | "HKLM"
        public string Key { get; set; } = "";
        public string Name { get; set; } = "";
        public string ValueKind { get; set; } = "String";
        public string Label { get; set; } = "";
        public string CreatedAt { get; set; } = DateTime.Now.ToString("dd/MM HH:mm:ss");
        public bool Existed { get; set; }
        public object? Value { get; set; }
    }

    private static readonly object Lock = new();
    private static string StorePath => Path.Combine(AppSettings.DataDir, "undo.json");

    private static List<Entry> Load()
    {
        try
        {
            if (File.Exists(StorePath))
                return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(StorePath)) ?? new();
        }
        catch (Exception) { }
        return new List<Entry>();
    }

    private static void Save(List<Entry> list)
    {
        try { File.WriteAllText(StorePath, JsonSerializer.Serialize(list)); }
        catch (Exception) { }
    }

    private static RegistryKey RootFor(string hive) =>
        hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase) ? Registry.LocalMachine : Registry.CurrentUser;

    // Compatibilidade com chamadas antigas (default HKCU)
    public static void SnapshotReg(string key, string name, string label = "") =>
        SnapshotReg("HKCU", key, name, label);

    public static void SnapshotReg(string hive, string key, string name, string label = "")
    {
        lock (Lock)
        {
            var list = Load();
            if (list.Any(e => e.Kind == "reg" && e.Hive == hive &&
                              e.Key.Equals(key, StringComparison.OrdinalIgnoreCase) &&
                              e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return; // preserva o valor original antes da primeira alteração

            try
            {
                using var k = RootFor(hive).OpenSubKey(key, false);
                if (k != null)
                {
                    object? v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v != null)
                    {
                        var kind = k.GetValueKind(name);
                        list.Add(new Entry
                        {
                            Kind = "reg",
                            Hive = hive,
                            Key = key,
                            Name = name,
                            ValueKind = kind.ToString(),
                            Label = string.IsNullOrEmpty(label) ? $"{hive}\\{key} [{name}]" : label,
                            Existed = true,
                            Value = v is byte[] bytes ? Convert.ToBase64String(bytes) : v
                        });
                    }
                    else
                    {
                        list.Add(new Entry
                        {
                            Kind = "reg",
                            Hive = hive,
                            Key = key,
                            Name = name,
                            Label = string.IsNullOrEmpty(label) ? $"{hive}\\{key} [{name}]" : label,
                            Existed = false
                        });
                    }
                }
                else
                {
                    list.Add(new Entry
                    {
                        Kind = "reg",
                        Hive = hive,
                        Key = key,
                        Name = name,
                        Label = string.IsNullOrEmpty(label) ? $"{hive}\\{key} [{name}]" : label,
                        Existed = false
                    });
                }
            }
            catch (Exception) { }
            Save(list);
        }
    }

    public static void SnapshotFile(string path, string label = "")
    {
        lock (Lock)
        {
            var list = Load();
            if (list.Any(e => e.Kind == "file" && e.Key.Equals(path, StringComparison.OrdinalIgnoreCase)))
                return;
            bool exists = File.Exists(path);
            list.Add(new Entry
            {
                Kind = "file",
                Key = path,
                Name = Path.GetFileName(path),
                Label = string.IsNullOrEmpty(label) ? Path.GetFileName(path) : label,
                Existed = exists,
                Value = exists ? File.ReadAllText(path) : null
            });
            Save(list);
        }
    }

    public static void SnapshotService(string serviceName, string label = "")
    {
        lock (Lock)
        {
            var list = Load();
            if (list.Any(e => e.Kind == "service" && e.Key.Equals(serviceName, StringComparison.OrdinalIgnoreCase)))
                return;
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false);
                object? startVal = k?.GetValue("Start");
                if (startVal != null)
                {
                    list.Add(new Entry
                    {
                        Kind = "service",
                        Hive = "HKLM",
                        Key = serviceName,
                        Name = "Start",
                        ValueKind = "DWord",
                        Label = string.IsNullOrEmpty(label) ? $"Serviço: {serviceName}" : label,
                        Existed = true,
                        Value = Convert.ToInt32(startVal)
                    });
                    Save(list);
                }
            }
            catch (Exception) { }
        }
    }

    public static void SnapshotPower(string currentGuid, string label = "Plano de Energia")
    {
        lock (Lock)
        {
            var list = Load();
            if (list.Any(e => e.Kind == "power") || string.IsNullOrWhiteSpace(currentGuid)) return;
            list.Add(new Entry
            {
                Kind = "power",
                Key = currentGuid,
                Label = label,
                Existed = true,
                Value = currentGuid
            });
            Save(list);
        }
    }

    public static List<Entry> GetEntries()
    {
        lock (Lock) return Load();
    }

    public static bool RestoreEntry(string id)
    {
        lock (Lock)
        {
            var list = Load();
            var entry = list.FirstOrDefault(e => e.Id == id);
            if (entry == null) return false;
            bool ok = ApplyRestore(entry);
            if (ok)
            {
                list.Remove(entry);
                Save(list);
            }
            return ok;
        }
    }

    public static int RestoreMatching(Func<Entry, bool> predicate)
    {
        lock (Lock)
        {
            var list = Load();
            int n = 0;
            var remaining = new List<Entry>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (predicate(e))
                {
                    if (ApplyRestore(e)) n++;
                    else remaining.Add(e);
                }
                else remaining.Add(e);
            }
            remaining.Reverse();
            Save(remaining);
            return n;
        }
    }

    public static int RestoreAll()
    {
        lock (Lock)
        {
            var list = Load();
            int n = 0;
            var failed = new List<Entry>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (ApplyRestore(list[i])) n++;
                else failed.Add(list[i]);
            }
            failed.Reverse();
            Save(failed);
            return n;
        }
    }

    private static bool ApplyRestore(Entry e)
    {
        try
        {
            switch (e.Kind)
            {
                case "reg":
                {
                    var root = RootFor(e.Hive);
                    if (!e.Existed)
                    {
                        using var k = root.OpenSubKey(e.Key, true);
                        k?.DeleteValue(e.Name, false);
                        return true;
                    }
                    using var wk = root.CreateSubKey(e.Key, true);
                    if (wk == null) return false;
                    var (val, kind) = DecodeRegValue(e.Value, e.ValueKind);
                    if (val == null) return false;
                    wk.SetValue(e.Name, val, kind);
                    return true;
                }
                case "file":
                {
                    if (!e.Existed)
                    {
                        if (File.Exists(e.Key)) File.Delete(e.Key);
                        return true;
                    }
                    string? dir = Path.GetDirectoryName(e.Key);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    string content = DecodeString(e.Value) ?? "";
                    File.WriteAllText(e.Key, content);
                    return true;
                }
                case "service":
                {
                    int start = DecodeInt(e.Value, 3);
                    string mode = start switch
                    {
                        2 => "auto",
                        3 => "demand",
                        4 => "disabled",
                        _ => "demand"
                    };
                    var psi = new ProcessStartInfo("sc.exe", $"config \"{e.Key}\" start= {mode}")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    p?.WaitForExit(4000);
                    return p != null && p.ExitCode == 0;
                }
                case "power":
                {
                    string? guid = DecodeString(e.Value);
                    if (string.IsNullOrWhiteSpace(guid)) return false;
                    var psi = new ProcessStartInfo("powercfg", $"/setactive {guid}")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    p?.WaitForExit(3000);
                    return p != null && p.ExitCode == 0;
                }
            }
        }
        catch (Exception) { return false; }
        return false;
    }

    private static (object? Value, RegistryValueKind Kind) DecodeRegValue(object? raw, string kindStr)
    {
        if (!Enum.TryParse<RegistryValueKind>(kindStr, out var kind)) kind = RegistryValueKind.String;
        if (raw is JsonElement je)
        {
            return kind switch
            {
                RegistryValueKind.DWord => (je.ValueKind == JsonValueKind.Number ? je.GetInt32() : int.TryParse(je.GetString(), out int d) ? d : 0, RegistryValueKind.DWord),
                RegistryValueKind.QWord => (je.ValueKind == JsonValueKind.Number ? je.GetInt64() : long.TryParse(je.GetString(), out long q) ? q : 0L, RegistryValueKind.QWord),
                RegistryValueKind.Binary => (Convert.FromBase64String(je.GetString() ?? ""), RegistryValueKind.Binary),
                _ => (je.ToString(), kind)
            };
        }
        if (kind == RegistryValueKind.Binary && raw is string b64)
            return (Convert.FromBase64String(b64), RegistryValueKind.Binary);
        return (raw, kind);
    }

    private static string? DecodeString(object? raw) => raw switch
    {
        JsonElement je => je.ValueKind == JsonValueKind.String ? je.GetString() : je.ToString(),
        string s => s,
        _ => raw?.ToString()
    };

    private static int DecodeInt(object? raw, int fallback)
    {
        if (raw is JsonElement je)
            return je.ValueKind == JsonValueKind.Number ? je.GetInt32() : int.TryParse(je.GetString(), out int v) ? v : fallback;
        return raw != null && int.TryParse(raw.ToString(), out int r) ? r : fallback;
    }

    public static int Count
    {
        get { lock (Lock) return Load().Count; }
    }

    public static void Clear()
    {
        lock (Lock) Save(new List<Entry>());
    }
}
