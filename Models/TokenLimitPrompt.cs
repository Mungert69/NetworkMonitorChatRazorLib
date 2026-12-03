using System.Text.Json.Serialization;

namespace NetworkMonitorChat;

public class TokenLimitPrompt
{
    public bool Open { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool SignedIn { get; set; }
    public bool ByokEnabled { get; set; } = true;
}

public class TokenLimitControlPayload
{
    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("signedIn")]
    public bool SignedIn { get; set; }

    [JsonPropertyName("byokEnabled")]
    public bool ByokEnabled { get; set; } = true;
}
