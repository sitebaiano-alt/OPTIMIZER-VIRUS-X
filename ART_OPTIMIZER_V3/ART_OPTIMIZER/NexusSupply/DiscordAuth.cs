namespace NexusSupply;

// ───────── SESSÃO DO DISCORD ─────────
// Pega nome e foto de quem está logado no Discord DESTE PC, pela conexão local (RPC) do
// aplicativo do Discord. Não abre navegador, não pede login e não usa token nem senha.
// A leitura em si está em DiscordProfile.cs. Requer o Discord aberto no computador.

internal enum DiscordState { Idle, NotConfigured, Connecting, Connected, Error }

internal static class DiscordSession
{
    private static int generation;

    public static DiscordState State { get; private set; } = DiscordState.Idle;
    public static string Message { get; private set; } = "";
    public static string UserId { get; private set; } = "";
    public static string DisplayName { get; private set; } = "";
    public static string Handle { get; private set; } = "";
    public static Image Avatar { get; private set; }

    public static bool Connected => State == DiscordState.Connected;

    /// <summary>Disparado (na thread da interface) quando o estado muda.</summary>
    public static event Action Changed;

    private static void Set(DiscordState state, string message)
    {
        State = state;
        Message = message;
        Changed?.Invoke();
    }

    /// <summary>Ignora qualquer leitura que ainda esteja em andamento.</summary>
    public static void Cancel()
    {
        generation++;
        if (State == DiscordState.Connecting) State = DiscordState.Idle;
    }

    /// <summary>Esquece nome/foto da sessão anterior (usado ao voltar para a tela de login).</summary>
    public static void Reset()
    {
        generation++;
        State = DiscordState.Idle;
        Message = "";
        UserId = DisplayName = Handle = "";
        Avatar?.Dispose();
        Avatar = null;
    }

    /// <summary>Lê o perfil do Discord aberto neste PC. Nunca lança exceção.</summary>
    public static async Task ConnectAsync()
    {
        if (State == DiscordState.Connecting) return;
        int mine = ++generation;

        if (!DiscordProfile.IsConfigured(DiscordProfile.ApplicationId))
        {
            Set(DiscordState.NotConfigured, "Preencha o ApplicationId em DiscordProfile.cs.");
            return;
        }

        Set(DiscordState.Connecting, "Procurando o Discord aberto neste PC...");
        DiscordProfile profile = null;
        try { profile = await DiscordProfile.ReadAsync(DiscordProfile.ApplicationId); }
        catch (Exception) { profile = null; }

        if (mine != generation) return;   // cancelado ou refeito enquanto lia

        if (profile == null)
        {
            Set(DiscordState.Error, "Não encontrei o Discord aberto e logado neste computador. Abra o Discord e tente de novo.");
            return;
        }

        Image photo = null;
        if (profile.Avatar != null)
        {
            try
            {
                using var stream = new MemoryStream(profile.Avatar);
                using var raw = Image.FromStream(stream);
                photo = new Bitmap(raw);   // cópia: não depende do stream
            }
            catch (Exception) { photo = null; }
        }

        Avatar?.Dispose();
        Avatar = photo;
        UserId = profile.Id;
        DisplayName = profile.Name;
        Handle = profile.Username;
        Set(DiscordState.Connected, "");
    }
}
