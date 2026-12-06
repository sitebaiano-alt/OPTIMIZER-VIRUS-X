using System.Text.Json;

namespace NexusSupply;

// Preferências persistidas em %AppData%\NexusSupply\config.json
internal sealed class AppSettings
{
    // Paleta de cores de destaque (Azul neon futurista como padrão inspirado nas referências + opções ART STORE)
    public static readonly (string Name, Color Color)[] Accents =
    {
        ("Azul Cyber", Color.FromArgb(52, 168, 255)),
        ("Ciano Neon", Color.FromArgb(0, 218, 255)),
        ("Violeta",    Color.FromArgb(148, 92, 255)),
        ("Esmeralda",  Color.FromArgb(42, 218, 140)),
        ("Vermelho",   Color.FromArgb(255, 36, 62)),
        ("Rubi",       Color.FromArgb(255, 58, 104)),
        ("Magenta",    Color.FromArgb(242, 68, 206)),
        ("Dourado",    Color.FromArgb(255, 196, 60)),
        ("Laranja",    Color.FromArgb(255, 122, 52)),
        ("Sangue",     Color.FromArgb(206, 18, 36)),
    };

    public static readonly (string Code, string Label)[] Languages =
    {
        ("pt-BR", "Português (BR)"),
        ("en",    "English"),
        ("es",    "Español"),
    };

    public int Accent { get; set; } = 0;
    public string Lang { get; set; } = "pt-BR";
    public bool Dust { get; set; } = true;
    public bool Anim { get; set; } = true;
    public bool Grid { get; set; } = true;
    public bool SoundFx { get; set; } = true;
    public bool CompactSidebar { get; set; } = false;
    public float Opacity { get; set; } = .78f;
    public float GlowIntensity { get; set; } = 1f; // 0.4 - 1.5
    public float PanelScale { get; set; } = 1f;    // 0.85 - 1.15
    public float FontScale { get; set; } = 1f;     // 0.90 - 1.25

    public bool Remember { get; set; } = false;
    public string LastUser { get; set; } = "";
    public bool English { get; set; } = false;     // legado

    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NexusSupply");
    private static string FilePath => Path.Combine(Dir, "config.json");

    public static string DataDir
    {
        get { Directory.CreateDirectory(Dir); return Dir; }
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (s != null)
                {
                    s.Accent = Math.Clamp(s.Accent, 0, Accents.Length - 1);
                    s.Opacity = Math.Clamp(s.Opacity, .25f, .96f);
                    s.GlowIntensity = Math.Clamp(s.GlowIntensity, .4f, 1.5f);
                    s.PanelScale = Math.Clamp(s.PanelScale, .85f, 1.15f);
                    s.FontScale = Math.Clamp(s.FontScale, .9f, 1.25f);
                    if (string.IsNullOrEmpty(s.Lang)) s.Lang = "pt-BR";
                    return s;
                }
            }
        }
        catch (Exception) { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception) { }
    }
}
