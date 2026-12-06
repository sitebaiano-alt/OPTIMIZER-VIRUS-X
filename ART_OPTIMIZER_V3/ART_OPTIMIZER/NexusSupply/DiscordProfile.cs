#nullable enable
using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace NexusSupply;

/// <summary>
/// Lê o perfil público (nome e foto) de quem está logado no Discord deste PC,
/// pela conexão local do Discord (RPC). Não usa token, senha nem abre site.
/// </summary>
internal sealed class DiscordProfile
{
    // "Application ID" do seu app em https://discord.com/developers/applications
    // Vazio = recurso desligado.
    public const string ApplicationId = "1575278168309239908";

    public string Id { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Username { get; private set; } = "";
    public byte[]? Avatar { get; private set; }

    public static bool IsConfigured(string id) =>
        id.Length >= 17 && ulong.TryParse(id, out _);

    /// <summary>Retorna null se o Discord estiver fechado ou não responder.</summary>
    public static async Task<DiscordProfile?> ReadAsync(string applicationId)
    {
        if (!IsConfigured(applicationId)) return null;

        // O Discord usa discord-ipc-0 até discord-ipc-9.
        for (int i = 0; i < 10; i++)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                using var pipe = new NamedPipeClientStream(".", "discord-ipc-" + i,
                    PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(200, timeout.Token);

                byte[] body = Encoding.UTF8.GetBytes(
                    "{\"v\":1,\"client_id\":\"" + applicationId + "\"}");
                var message = new byte[8 + body.Length];
                BinaryPrimitives.WriteInt32LittleEndian(message, 0); // handshake
                BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(4), body.Length);
                body.CopyTo(message, 8);
                await pipe.WriteAsync(message, 0, message.Length, timeout.Token);

                var header = new byte[8];
                await FillAsync(pipe, header, timeout.Token);
                int opcode = BinaryPrimitives.ReadInt32LittleEndian(header);
                int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
                if (opcode != 1 || length <= 0 || length > 65536) continue;

                var payload = new byte[length];
                await FillAsync(pipe, payload, timeout.Token);

                DiscordProfile? profile = Parse(payload, out string avatarUrl);
                if (profile == null) continue;
                profile.Avatar = await DownloadAsync(avatarUrl);
                return profile;
            }
            catch (Exception ex) when (ex is IOException || ex is TimeoutException ||
                                       ex is OperationCanceledException || ex is JsonException ||
                                       ex is UnauthorizedAccessException)
            {
                // tenta o próximo canal
            }
        }
        return null;
    }

    internal static DiscordProfile? Parse(byte[] payload, out string avatarUrl)
    {
        avatarUrl = "";
        using var json = JsonDocument.Parse(payload);
        if (Text(json.RootElement, "evt") != "READY" ||
            !json.RootElement.TryGetProperty("data", out var data) ||
            data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("user", out var user) ||
            user.ValueKind != JsonValueKind.Object)
            return null;

        string id = Text(user, "id");
        string username = Text(user, "username");
        if (!ulong.TryParse(id, out ulong number) || username.Length == 0) return null;

        string name = Text(user, "global_name");
        string hash = Text(user, "avatar");
        bool validHash = hash.Length > 0 &&
                         System.Text.RegularExpressions.Regex.IsMatch(hash, "^(a_)?[0-9a-f]+$");

        avatarUrl = validHash
            ? $"https://cdn.discordapp.com/avatars/{number}/{hash}.png?size=128"
            : $"https://cdn.discordapp.com/embed/avatars/{(number >> 22) % 6}.png";

        return new DiscordProfile
        {
            Id = id,
            Name = name.Length > 0 ? name : username,
            Username = username
        };
    }

    private static string Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static async Task FillAsync(Stream stream, byte[] buffer, CancellationToken token)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer, total, buffer.Length - total, token);
            if (read == 0) throw new IOException("Discord fechou a conexão.");
            total += read;
        }
    }

    private static async Task<byte[]?> DownloadAsync(string url)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 2_000_000 };
            return await http.GetByteArrayAsync(url);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException)
        {
            return null; // sem foto: o painel mostra a inicial do nome
        }
    }
}
