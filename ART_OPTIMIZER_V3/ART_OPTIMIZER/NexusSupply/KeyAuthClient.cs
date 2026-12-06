#nullable enable
using System.Security.Principal;
using System.Text.Json;

namespace NexusSupply;

/// <summary>
/// Cliente KeyAuth API 1.3.
/// Inicializa a aplicação uma única vez e reutiliza a sessão.
/// </summary>
internal static class KeyAuthClient
{
    private const string ApiBaseUrl = "https://keyauth.win/api/1.3/";

    // ═══════════════════════════════════════════════════════════════
    //  PREENCHA AQUI com os dados do seu aplicativo no painel do KeyAuth
    //  (https://keyauth.cc/app/ → seu app → "Application Settings"):
    //    ApplicationName    = nome do aplicativo (campo "Name")
    //    OwnerId            = "Owner ID" (10 caracteres)
    //    ApplicationVersion = versão cadastrada no KeyAuth (ex.: "1.0")
    //  Enquanto estiverem em branco, o login mostra "KeyAuth não configurado".
    // ═══════════════════════════════════════════════════════════════
    private static readonly string ApplicationName = "BAIANO021's Application";
    private static readonly string OwnerId = "TvQqoF09SD";
    private static readonly string ApplicationVersion = "1.0";

    internal static bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApplicationName) &&
        !string.IsNullOrWhiteSpace(OwnerId) &&
        !string.IsNullOrWhiteSpace(ApplicationVersion);

    private static readonly HttpClient Http = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    private static readonly SemaphoreSlim InitLock = new SemaphoreSlim(1, 1);

    private static string? _sessionId;

    internal sealed class Result
    {
        public bool Success { get; init; }

        public string Message { get; init; } = string.Empty;

        public string Username { get; init; } = string.Empty;

        public string Plan { get; init; } = string.Empty;

        public DateTimeOffset? Expiry { get; init; }

        public DateTimeOffset? Created { get; init; }

        public string LicenseKey { get; init; } = string.Empty;
    }

    // Lê info.username e a assinatura com a maior validade
    // (info.subscriptions[].expiry = Unix time em segundos).
    internal static (string Username, string Plan, DateTimeOffset? Expiry) ReadUserInfo(
        JsonElement root)
    {
        string username = string.Empty;
        string plan = string.Empty;
        DateTimeOffset? expiry = null;

        if (!root.TryGetProperty("info", out var info) ||
            info.ValueKind != JsonValueKind.Object)
            return (username, plan, expiry);

        username = ReadString(info, "username") ?? string.Empty;

        if (!info.TryGetProperty("subscriptions", out var subs) ||
            subs.ValueKind != JsonValueKind.Array)
            return (username, plan, expiry);

        foreach (var item in subs.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("expiry", out var value))
                continue;

            long seconds;
            bool ok = value.ValueKind == JsonValueKind.Number
                ? value.TryGetInt64(out seconds)
                : long.TryParse(ReadString(item, "expiry"), out seconds);

            if (!ok || seconds <= 0 || seconds > 253402300799L)
                continue;

            var date = DateTimeOffset.FromUnixTimeSeconds(seconds);

            if (expiry == null || date > expiry)
            {
                expiry = date;
                plan = ReadString(item, "subscription") ?? string.Empty;
            }
        }

        return (username, plan, expiry);
    }

    internal static DateTimeOffset? ReadCreated(JsonElement root) =>
        root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object &&
        long.TryParse(ReadString(info, "createdate"), out long seconds) &&
        seconds > 0 && seconds <= 253402300799L
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : (DateTimeOffset?)null;

    internal static string ReadLicenseKey(JsonElement root)
    {
        if (root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object &&
            info.TryGetProperty("subscriptions", out var subs) && subs.ValueKind == JsonValueKind.Array)
            foreach (var item in subs.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && ReadString(item, "key") is { Length: > 0 } key)
                    return key;
        return string.Empty;
    }

    // Mesmo identificador enviado ao KeyAuth no login.
    internal static string DeviceId => GetHwid();

    // =========================
    // LOGIN
    // =========================

    public static async Task<Result> LoginAsync(
        string username,
        string password)
    {
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password))
        {
            return new Result
            {
                Message = "Preencha o usuário e a senha."
            };
        }

        var init = await EnsureInitializedAsync();

        if (!init.Success)
            return init;

        var parameters = new Dictionary<string, string>
        {
            ["type"] = "login",
            ["username"] = username,
            ["pass"] = password,
            ["sessionid"] = _sessionId!,
            ["name"] = ApplicationName,
            ["ownerid"] = OwnerId,
            ["hwid"] = GetHwid()
        };

        return await SendAsync(parameters);
    }

    // =========================
    // CADASTRO
    // =========================

    public static async Task<Result> RegisterAsync(
        string username,
        string password,
        string license)
    {
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(license))
        {
            return new Result
            {
                Message = "Preencha usuário, senha e KEY."
            };
        }

        var init = await EnsureInitializedAsync();

        if (!init.Success)
            return init;

        var parameters = new Dictionary<string, string>
        {
            ["type"] = "register",
            ["username"] = username,
            ["pass"] = password,
            ["key"] = license,
            ["sessionid"] = _sessionId!,
            ["name"] = ApplicationName,
            ["ownerid"] = OwnerId
        };

        return await SendAsync(parameters);
    }

    // =========================
    // INICIALIZAÇÃO DO KEYAUTH
    // =========================

    private static async Task<Result> EnsureInitializedAsync()
    {
        if (!IsConfigured)
        {
            return new Result
            {
                Message = "KeyAuth não configurado: preencha ApplicationName, OwnerId e ApplicationVersion em KeyAuthClient.cs."
            };
        }

        if (!string.IsNullOrWhiteSpace(_sessionId))
        {
            return new Result
            {
                Success = true,
                Message = "KeyAuth inicializado."
            };
        }

        await InitLock.WaitAsync();

        string? rawResponse = null;

        try
        {
            if (!string.IsNullOrWhiteSpace(_sessionId))
            {
                return new Result
                {
                    Success = true,
                    Message = "KeyAuth inicializado."
                };
            }

            // Os mesmos parâmetros do teste que retornou
            // success: true e message: Initialized.
            var parameters = new Dictionary<string, string>
            {
                ["type"] = "init",
                ["ver"] = ApplicationVersion,
                ["name"] = ApplicationName,
                ["ownerid"] = OwnerId,
                ["hash"] = "undefined",
                ["token"] = "undefined",
                ["thash"] = "undefined"
            };

            rawResponse = await SendRawAsync(parameters);

            using var document = JsonDocument.Parse(rawResponse);

            var root = document.RootElement;

            bool success =
                root.TryGetProperty("success", out var successValue) &&
                successValue.ValueKind == JsonValueKind.True;

            string message =
                ReadString(root, "message") ??
                "Falha ao inicializar o KeyAuth.";

            if (!success)
            {
                return new Result
                {
                    Message = message
                };
            }

            string responseOwner =
                ReadString(root, "ownerid") ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(responseOwner) &&
                !string.Equals(
                    responseOwner,
                    OwnerId,
                    StringComparison.Ordinal))
            {
                return new Result
                {
                    Message = "O KeyAuth retornou um Owner ID diferente."
                };
            }

            string session =
                ReadString(root, "sessionid") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(session))
            {
                return new Result
                {
                    Message = "O KeyAuth não retornou um session ID válido."
                };
            }

            _sessionId = session;

            return new Result
            {
                Success = true,
                Message = message
            };
        }
        catch (JsonException)
        {
            return new Result
            {
                Message = GetResponseError(
                    rawResponse,
                    "O KeyAuth retornou uma resposta inválida."
                )
            };
        }
        catch (TaskCanceledException)
        {
            return new Result
            {
                Message = "O KeyAuth demorou para responder. Tente novamente."
            };
        }
        catch (HttpRequestException ex)
        {
            return new Result
            {
                Message = "Erro de conexão com o KeyAuth: " + ex.Message
            };
        }
        catch (Exception ex)
        {
            return new Result
            {
                Message = "Falha ao inicializar o KeyAuth: " + ex.Message
            };
        }
        finally
        {
            InitLock.Release();
        }
    }

    // =========================
    // ENVIO DE LOGIN E CADASTRO
    // =========================

    private static async Task<Result> SendAsync(
        Dictionary<string, string> parameters)
    {
        string? rawResponse = null;

        try
        {
            rawResponse = await SendRawAsync(parameters);

            using var document = JsonDocument.Parse(rawResponse);

            var root = document.RootElement;

            bool success =
                root.TryGetProperty("success", out var successValue) &&
                successValue.ValueKind == JsonValueKind.True;

            string message =
                ReadString(root, "message") ??
                (success
                    ? "Operação concluída com sucesso."
                    : "O KeyAuth recusou a solicitação.");

            string? responseOwner = ReadString(root, "ownerid");

            if (!string.IsNullOrWhiteSpace(responseOwner) &&
                !string.Equals(
                    responseOwner,
                    OwnerId,
                    StringComparison.Ordinal))
            {
                return new Result
                {
                    Message = "Resposta recebida com Owner ID diferente do configurado."
                };
            }

            var user = ReadUserInfo(root);

            return new Result
            {
                Success = success,
                Message = message,
                Username = user.Username,
                Plan = user.Plan,
                Expiry = user.Expiry,
                Created = ReadCreated(root),
                LicenseKey = ReadLicenseKey(root)
            };
        }
        catch (JsonException)
        {
            return new Result
            {
                Message = GetResponseError(
                    rawResponse,
                    "O KeyAuth retornou uma resposta inválida."
                )
            };
        }
        catch (TaskCanceledException)
        {
            return new Result
            {
                Message = "Tempo limite de conexão com o KeyAuth. Tente novamente."
            };
        }
        catch (HttpRequestException ex)
        {
            return new Result
            {
                Message = "Erro de conexão com o KeyAuth: " + ex.Message
            };
        }
        catch (Exception ex)
        {
            return new Result
            {
                Message = "Erro ao autenticar: " + ex.Message
            };
        }
    }

    // =========================
    // REQUISIÇÃO HTTP
    // =========================

    private static async Task<string> SendRawAsync(
        Dictionary<string, string> parameters)
    {
        var query = new List<string>(parameters.Count);

        foreach (var pair in parameters)
        {
            query.Add(
                Uri.EscapeDataString(pair.Key) +
                "=" +
                Uri.EscapeDataString(pair.Value)
            );
        }

        string url =
            ApiBaseUrl + "?" + string.Join("&", query);

        using var response = await Http.GetAsync(url);

        string content =
            await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"HTTP {(int)response.StatusCode} " +
                $"{response.ReasonPhrase}: {content}"
            );
        }

        return content;
    }

    // =========================
    // LEITURA DO JSON
    // =========================

    private static string? ReadString(
        JsonElement element,
        string property)
    {
        return element.TryGetProperty(property, out var value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    // Mostra a resposta original quando o servidor
    // devolve texto puro em vez de JSON.

    private static string GetResponseError(
        string? response,
        string fallback)
    {
        if (string.IsNullOrWhiteSpace(response))
            return fallback;

        string message = response.Trim();

        if (message.Length > 500)
            message = message.Substring(0, 500);

        return message;
    }

    // =========================
    // HWID
    // =========================

    private static string GetHwid()
    {
        try
        {
            return WindowsIdentity.GetCurrent().User?.Value
                ?? Environment.MachineName;
        }
        catch
        {
            return Environment.MachineName;
        }
    }
}
