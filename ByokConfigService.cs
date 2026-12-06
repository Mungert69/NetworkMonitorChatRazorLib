using NetworkMonitor.Connection;
using NetworkMonitor.Objects.Byok;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NetworkMonitorChat
{
    /// <summary>
    /// Reads the signed-in user's BYOK configuration with the agent's FusionAuth
    /// access token. The web dashboard uses the browser session for the same
    /// check; the standalone Assistant has no browser session, so it uses the
    /// token that already authenticates its LLM websocket.
    /// </summary>
    public sealed class ByokConfigService
    {
        private const string ByokPath = "/UserConfig/Byok";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
        private readonly NetConnectConfig _netConfig;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private string? _workingHost;

        public ByokConfigService(NetConnectConfig netConfig)
        {
            _netConfig = netConfig;
        }

        /// <summary>True when the last successful check found a usable config.</summary>
        public bool IsAvailable { get; private set; }

        /// <summary>True once a check has completed successfully.</summary>
        public bool HasChecked { get; private set; }

        /// <summary>
        /// Refreshes the BYOK state.
        /// Returns true for a usable config, false when the check completed and
        /// no usable config exists, and null when the check could not complete.
        /// </summary>
        public async Task<bool?> RefreshAsync(CancellationToken cancellationToken = default)
        {
            var token = _netConfig.LocalSystemUrl?.RabbitPassword;
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                foreach (var host in GetHostCandidates())
                {
                    bool? result;
                    try
                    {
                        result = await TryGetAsync(host, token, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        // Per-request timeout; try the next host.
                        continue;
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"BYOK config check failed for {host}: {ex.Message}");
                        continue;
                    }

                    if (result == null)
                    {
                        continue;
                    }

                    _workingHost = host;
                    IsAvailable = result.Value;
                    HasChecked = true;
                    return result;
                }

                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"BYOK config check failed: {ex.Message}");
                return null;
            }
            finally
            {
                _gate.Release();
            }
        }

        private IEnumerable<string> GetHostCandidates()
        {
            var hosts = new List<string>();
            if (!string.IsNullOrWhiteSpace(_workingHost)) hosts.Add(_workingHost);
            if (!string.IsNullOrWhiteSpace(_netConfig.ChatServer)) hosts.Add(_netConfig.ChatServer);
            if (!string.IsNullOrWhiteSpace(_netConfig.ServiceServer)) hosts.Add(_netConfig.ServiceServer);
            return hosts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static async Task<bool?> TryGetAsync(string host, string token, CancellationToken cancellationToken)
        {
            var baseUrl = host.Contains("://", StringComparison.Ordinal)
                ? host.TrimEnd('/')
                : $"https://{host.TrimEnd('/')}";

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}{ByokPath}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseUsable(json);
        }

        internal static bool? ParseUsable(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;

                if (!TryGetProperty(root, "success", out var success) || success.ValueKind != JsonValueKind.True)
                {
                    return false;
                }

                if (!TryGetProperty(root, "data", out var data) || data.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                if (TryGetProperty(data, "isUsable", out var usable) &&
                    usable.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    return usable.GetBoolean();
                }

                if (TryGetProperty(data, "isEnabled", out var enabled) && enabled.ValueKind == JsonValueKind.False)
                {
                    return false;
                }

                if (TryGetProperty(data, "lastValidationError", out var validationError) &&
                    validationError.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(validationError.GetString()))
                {
                    return false;
                }

                return true;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
        {
            if (element.TryGetProperty(name, out value))
            {
                return true;
            }

            var pascalName = char.ToUpperInvariant(name[0]) + name.Substring(1);
            return element.TryGetProperty(pascalName, out value);
        }
    }
}
