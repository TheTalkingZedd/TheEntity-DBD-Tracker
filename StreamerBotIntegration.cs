using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheEntity;

public sealed class StreamerBotClient : IDisposable
{
    private readonly ClientWebSocket socket = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private int requestNumber;

    public bool IsConnected => socket.State == WebSocketState.Open;

    public async Task ConnectAsync(string host, int port, string password)
    {
        await socket.ConnectAsync(new Uri($"ws://{host}:{port}/"), CancellationToken.None);
        using var hello = await ReceiveJsonAsync();
        if (!hello.RootElement.TryGetProperty("request", out var request) ||
            request.GetString() != "Hello")
            throw new InvalidOperationException("Streamer.bot did not send its WebSocket Hello message.");

        if (hello.RootElement.TryGetProperty("authentication", out var auth))
        {
            if (string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Streamer.bot WebSocket authentication is enabled. Enter its password.");

            var salt = auth.GetProperty("salt").GetString()!;
            var challenge = auth.GetProperty("challenge").GetString()!;
            var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
            var authentication = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
            var authId = NextId();
            await SendJsonAsync(new { request = "Authenticate", id = authId, authentication });
            using var response = await ReceiveJsonAsync();
            EnsureOk(response.RootElement, authId, "Streamer.bot authentication failed");
        }
    }

    public async Task SendTwitchMessageAsync(string message)
    {
        var response = await RequestAsync(new
        {
            request = "DoAction",
            action = new { name = "The Entity - Match Result" },
            args = new { message }
        });
        EnsureOk(response, response.GetProperty("id").GetString() ?? "", "Streamer.bot could not run the The Entity - Match Result action");
    }

    private async Task<JsonElement> RequestAsync(object request)
    {
        await gate.WaitAsync();
        try
        {
            var id = NextId();
            var payload = JsonSerializer.SerializeToElement(request);
            var map = new Dictionary<string, object?>();
            foreach (var property in payload.EnumerateObject())
                map[property.Name] = property.Value.Clone();
            map["id"] = id;
            await SendJsonAsync(map);

            while (true)
            {
                using var response = await ReceiveJsonAsync();
                var root = response.RootElement;
                if (root.TryGetProperty("id", out var responseId) && responseId.GetString() == id)
                    return root.Clone();
            }
        }
        finally { gate.Release(); }
    }

    private string NextId() => Interlocked.Increment(ref requestNumber).ToString();

    private async Task SendJsonAsync(object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private async Task<JsonDocument> ReceiveJsonAsync()
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(chunk.AsMemory(), CancellationToken.None);
            if (result.MessageType == WebSocketMessageType.Close)
                throw new InvalidOperationException("Streamer.bot closed the WebSocket connection.");
            buffer.Write(chunk, 0, result.Count);
        } while (!result.EndOfMessage);
        return JsonDocument.Parse(buffer.ToArray());
    }

    private static void EnsureOk(JsonElement response, string id, string message)
    {
        if (!response.TryGetProperty("status", out var status) || status.GetString() != "ok")
        {
            var error = response.TryGetProperty("error", out var e) ? e.GetString() : null;
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? message : $"{message}: {error}");
        }
    }

    public void Dispose()
    {
        socket.Dispose();
        gate.Dispose();
    }
}

public sealed record BloodpointMatch(DateTimeOffset RecordedAt, int Bloodpoints, long StreamTotal);

public sealed class BloodpointSession
{
    private readonly string filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TheEntity", "stream-bloodpoints.json");

    private readonly List<BloodpointMatch> history = new();
    private bool awaitingResultClear;
    private int? lastRecordedBloodpoints;

    public long Total { get; private set; }
    public IReadOnlyList<BloodpointMatch> History => history;
    public bool IsAwaitingResultClear => awaitingResultClear;

    public BloodpointSession()
    {
        try
        {
            if (!File.Exists(filePath)) return;
            var saved = JsonSerializer.Deserialize<SessionData>(File.ReadAllText(filePath));
            if (saved is null) return;

            Total = Math.Max(0, saved.Total);
            if (saved.History is not null)
                history.AddRange(saved.History.OrderByDescending(x => x.RecordedAt).Take(100));

            awaitingResultClear = saved.AwaitingResultClear;
            lastRecordedBloodpoints = saved.LastRecordedBloodpoints;
        }
        catch
        {
            Total = 0;
            history.Clear();
            awaitingResultClear = false;
            lastRecordedBloodpoints = null;
        }
    }

    public bool TryRecordMatch(int bloodpoints, out long newTotal)
    {
        newTotal = Total;
        // A results-screen event can be recorded only once, regardless of its score.
        // The lock is released only after the analyzer confirms the scoreboard disappeared.
        if (bloodpoints <= 0 || awaitingResultClear)
            return false;

        Total += bloodpoints;
        history.Insert(0, new BloodpointMatch(DateTimeOffset.Now, bloodpoints, Total));
        if (history.Count > 100)
            history.RemoveRange(100, history.Count - 100);

        awaitingResultClear = true;
        lastRecordedBloodpoints = bloodpoints;
        Save();
        newTotal = Total;
        return true;
    }

    public bool TryApplyAdjustment(int adjustment, out long newTotal)
    {
        newTotal = Total;
        if (adjustment == 0 || (adjustment < 0 && Total < -(long)adjustment))
            return false;
        if (adjustment > 0 && Total > long.MaxValue - adjustment)
            return false;

        Total += adjustment;
        history.Insert(0, new BloodpointMatch(DateTimeOffset.Now, adjustment, Total));
        if (history.Count > 100)
            history.RemoveRange(100, history.Count - 100);

        Save();
        newTotal = Total;
        return true;
    }

    public void MarkResultScreenCleared()
    {
        if (!awaitingResultClear) return;
        awaitingResultClear = false;
        lastRecordedBloodpoints = null;
        Save();
    }

    public void Reset()
    {
        Total = 0;
        history.Clear();
        awaitingResultClear = false;
        lastRecordedBloodpoints = null;
        Save();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        var data = new SessionData
        {
            Total = Total,
            History = history.ToArray(),
            AwaitingResultClear = awaitingResultClear,
            LastRecordedBloodpoints = lastRecordedBloodpoints
        };

        var temporaryPath = filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(data));
        File.Move(temporaryPath, filePath, true);
    }

    private sealed class SessionData
    {
        public long Total { get; set; }
        public string[]? RecordedKeys { get; set; }
        public BloodpointMatch[]? History { get; set; }
        public bool AwaitingResultClear { get; set; }
        public int? LastRecordedBloodpoints { get; set; }
    }
}
