using NetworkMonitor.Connection;
using NetworkMonitor.Objects.Byok;
using System.Threading;
using System.Threading.Tasks;

namespace NetworkMonitorChat
{

    public interface ILLMService
    {
        bool IsByokAvailable { get; }
        List<string> GetLLMTypes();
        string GetLLMServerUrl(string siteId);
        string GetLLMServerAuthUrl(string siteId);
        Task<bool?> RefreshByokAsync(CancellationToken cancellationToken = default);
    }
    public class LLMService : ILLMService
    {
        private readonly NetConnectConfig _netConfig;
        private readonly ByokConfigService _byokConfigService;
        public LLMService(NetConnectConfig netConfig)
        {
            _netConfig = netConfig;
            _byokConfigService = new ByokConfigService(netConfig);
        }

        public bool IsByokAvailable => _byokConfigService.IsAvailable;

        public Task<bool?> RefreshByokAsync(CancellationToken cancellationToken = default) =>
            _byokConfigService.RefreshAsync(cancellationToken);

        public string GetLLMServerUrl(string siteId)
        {
            // Implement your logic to get the LLM server URL
            return $"wss://{_netConfig.ChatServer}/LLM/llm-stream";
        }

        public string GetLLMServerAuthUrl(string siteId)
        {
            // Implement your logic to get the LLM server URL
            return $"wss://{_netConfig.ChatServer}/LLM/llm-stream-auth";
        }

        public List<string> GetLLMTypes()
        {
            var types = new List<string> { "TurboLLM", "HugLLM", "TestLLM" };
            if (IsByokAvailable && !types.Contains(ByokProviderCatalog.ByokRunnerType))
            {
                types.Insert(0, ByokProviderCatalog.ByokRunnerType);
            }

            return types;
        }
    }
}
