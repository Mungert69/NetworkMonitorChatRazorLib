
using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.JSInterop;

namespace NetworkMonitorChat
{
    public class ChatStateService
    {
        private const string LLMRunnerTypeStorageKey = "llmRunnerType";

        // Audio and UI state
        public bool IsMuted { get; set; } = true;
        public bool IsExpanded { get; set; } = true;
        public bool IsDrawerOpen { get; set; } = false;
        public bool AutoScrollEnabled { get; set; } = true;
        public string InitRunnerType = "TurboLLM";
        public string SiteId { get; set; } = "";

        // Processing and loading states
        public bool IsReady { get; set; } = true;
        public int LoadCount { get; set; } = 0;
        public string LoadWarning { get; set; } = "";
        public bool IsProcessing { get; set; } = false;
        public bool IsCallingFunction { get; set; } = false;
        public bool IsLLMBusy { get; set; } = false;
        public bool IsToggleDisabled { get; set; } = false;

        // Message and feedback states
        public string ThinkingDots { get; set; } = "";
        public string CallingFunctionMessage { get; set; } = "Calling function...";
        public bool ShowHelpMessage { get; set; } = false;
        public string HelpMessage { get; set; } = "";
        public string CurrentMessage { get; set; } = "";
        public bool IsDashboard { get; set; }
        private string _lLMRunnerType = "TurboLLM";
        private string _sessionId = string.Empty;

        public string SessionId
        {
            get => _sessionId;
            set
            {
                _sessionId = value;
                var role = value?.Substring(value.LastIndexOf(':') + 1);
                HalEnabled = role?.ToLowerInvariant() is "hal" or "hal9000" or "halsimple" or "hal9000simple";
                _ = NotifyStateChanged();
            }
        }


        // In ChatStateService.cs
        public string LLMFeedback
        {
            get => _llmFeedback;
            set
            {
                _llmFeedback = value;
                _ = NotifyStateChanged();
            }
        }
        private string _llmFeedback = string.Empty;

        public List<ChatHistory> Histories
        {
            get => _histories;
            set
            {
                _histories = value;
                _ = NotifyStateChanged();
            }
        }
        public string LLMRunnerType
        {
            get => _lLMRunnerType;
            set
            {
                if (_lLMRunnerType == value)
                {
                    return;
                }

                _lLMRunnerType = value;
                _ = TryInvokeVoidAsync("localStorage.setItem", LLMRunnerTypeStorageKey, value);
                _ = NotifyStateChanged();
            }
        }

        private List<ChatHistory> _histories = new();
        public List<HostLink> LinkData { get; set; } = new List<HostLink>();

        public bool IsHoveringMessages { get; set; } = false;
        public bool IsInputFocused { get; set; } = false;

        // Session management
        public string OpenMessage { get; set; } = string.Empty;
        public bool AutoClickedRef { get; set; } = false;

        private readonly IJSRuntime _jsRuntime;
        private bool _jsInteropUnavailable;

        public ChatStateService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }


        public async Task Initialize()
        {
            var storedRunnerType = await TryInvokeAsync<string>("localStorage.getItem", LLMRunnerTypeStorageKey);
            LLMRunnerType = string.IsNullOrWhiteSpace(storedRunnerType) ? InitRunnerType : storedRunnerType;
            await GetSessionId();
        }
        // Restoring a conversation updates this from its ID; new chats retain the setting.
        public bool HalEnabled { get; set; }
        public string HalRoleForRunner => string.Equals(LLMRunnerType, "TestLLM", StringComparison.OrdinalIgnoreCase)
            ? "hal9000simple" : "hal9000";

        public async Task ClearSession()
        {
            await TryInvokeVoidAsync("localStorage.removeItem", "sessionId");
            await GetSessionId();
        }


        public async Task StoreNewSessionID(string newSessionId)
        {
            SessionId = newSessionId;
            await TryInvokeVoidAsync("localStorage.setItem", "sessionId", newSessionId);
        }

        private async Task GetSessionId()
        {
            // Check if we have a session in localStorage (may be unavailable during prerender).
            var storedSessionId = await TryInvokeAsync<string>("localStorage.getItem", "sessionId");

            if (!string.IsNullOrEmpty(storedSessionId))
            {
                SessionId = storedSessionId;
                return;
            }

            // Create new session
            var newSessionId = Guid.NewGuid().ToString() + (HalEnabled ? ":" + HalRoleForRunner : "");
            await StoreNewSessionID(newSessionId);

        }

        public event Func<Task>? OnChange = null; // Changed from Action to Func<Task>


        public async Task NotifyStateChanged()
        {
            if (OnChange != null)
            {
                try
                {
                    await OnChange.Invoke();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in state notification: {ex}");
                }
            }
        }

        private async Task TryInvokeVoidAsync(string identifier, params object[] args)
        {
            if (_jsInteropUnavailable)
            {
                return;
            }

            try
            {
                await _jsRuntime.InvokeVoidAsync(identifier, args);
            }
            catch (InvalidOperationException)
            {
                // JS interop not available during prerender.
                _jsInteropUnavailable = true;
            }
            catch (JSDisconnectedException)
            {
                _jsInteropUnavailable = true;
            }
        }

        private async Task<T?> TryInvokeAsync<T>(string identifier, params object[] args)
        {
            if (_jsInteropUnavailable)
            {
                return default;
            }

            try
            {
                return await _jsRuntime.InvokeAsync<T>(identifier, args);
            }
            catch (InvalidOperationException)
            {
                // JS interop not available during prerender.
                _jsInteropUnavailable = true;
                return default;
            }
            catch (JSDisconnectedException)
            {
                _jsInteropUnavailable = true;
                return default;
            }
        }
        // Add to your ChatStateService class


        public List<Notification> Notifications { get; } = new List<Notification>();

        private TokenLimitPrompt _tokenLimitPrompt = new();
        public TokenLimitPrompt TokenLimitPrompt
        {
            get => _tokenLimitPrompt;
            set
            {
                _tokenLimitPrompt = value;
                _ = NotifyStateChanged();
            }
        }

        private string? _tokenLimitNotice;
        public string? TokenLimitNotice
        {
            get => _tokenLimitNotice;
            set
            {
                _tokenLimitNotice = value;
                _ = NotifyStateChanged();
            }
        }

        private SystemMessage? _message;
        public SystemMessage? Message
        {
            get => _message;
            set
            {
                _message = value;
                if (value != null)
                {
                    AddNotification(value);
                }
                _ = NotifyStateChanged();
            }
        }

        private void AddNotification(SystemMessage message)
        {
            var notification = new Notification
            {
                Message = message.Text,
                Persist = message.Persist,
                Duration = message.Persist ? 60000 : 10000 // Longer duration for persistent messages
            };

            // Determine notification type based on SystemMessage properties
            if (message.Success)
            {
                notification.Type = "success";
            }
            else if (!string.IsNullOrEmpty(message.Warning))
            {
                notification.Type = "warning";
            }
            else if (!string.IsNullOrEmpty(message.Info))
            {
                notification.Type = "info";
            }
            else if (!message.Success) // Error case
            {
                notification.Type = "error";
            }

            Notifications.Add(notification);

            // Auto-remove after duration if not persistent
            if (!notification.Persist)
            {
                _ = RemoveNotificationAfterDelay(notification.Id, notification.Duration);
            }
        }

        private async Task RemoveNotificationAfterDelay(string id, int delay)
        {
            await Task.Delay(delay);
            Notifications.RemoveAll(n => n.Id == id);
            await NotifyStateChanged();
        }

        public async Task DismissNotification(string id)
        {
            Notifications.RemoveAll(n => n.Id == id);
            await NotifyStateChanged();
        }
    }
}
