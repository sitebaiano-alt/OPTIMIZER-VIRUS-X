namespace NexusSupply;

// Dados do usuário logado (vêm do KeyAuth no momento do login).
internal static class UserSession
{
    // Plano com validade acima disso é mostrado como "Vitalícia".
    private const int LifetimeYears = 5;

    public static string Username { get; private set; } = "Usuário";
    public static DateTime Created { get; private set; } = DateTime.Now;
    public static string Plan { get; private set; } = "";
    public static DateTime? Expiry { get; private set; }
    public static string LicenseKey { get; private set; } = "";

    public static void Start(KeyAuthClient.Result r, string typedUser)
    {
        Username = r.Username.Length > 0 ? r.Username : typedUser;
        Created = r.Created?.LocalDateTime ?? DateTime.Now;
        Plan = r.Plan;
        Expiry = r.Expiry?.LocalDateTime;
        LicenseKey = r.LicenseKey;
    }

    public static bool IsLifetime => Expiry != null && Expiry.Value > DateTime.Now.AddYears(LifetimeYears);

    /// <summary>Texto grande do cartão "TEMPO DA KEY".</summary>
    public static string KeyTitle
    {
        get
        {
            if (Expiry == null) return "—";
            if (IsLifetime) return "Vitalícia";
            TimeSpan left = Expiry.Value - DateTime.Now;
            if (left <= TimeSpan.Zero) return "Expirada";
            if (left.TotalDays >= 1) return (int)left.TotalDays + (left.TotalDays < 2 ? " dia" : " dias");
            return (int)left.TotalHours + " h";
        }
    }

    public static string KeySubtitle => Expiry == null ? "Sem validade informada" : "Válida até " + Expiry.Value.ToString("dd/MM/yyyy HH:mm");

    /// <summary>0..1 para a barra: quanto ainda resta da validade desde a criação da conta.</summary>
    public static float KeyFraction
    {
        get
        {
            if (Expiry == null) return 0f;
            if (IsLifetime) return 1f;
            double total = (Expiry.Value - Created).TotalSeconds, left = (Expiry.Value - DateTime.Now).TotalSeconds;
            if (total <= 0) return left > 0 ? 1f : 0f;
            return (float)Math.Clamp(left / total, 0d, 1d);
        }
    }
}
