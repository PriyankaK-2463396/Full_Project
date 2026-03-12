using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace cts_quiz_backend.Hubs
{
    public class ThemeHub : Hub
    {
        private static readonly ConcurrentDictionary<string, string> _sessionConnections = new();

        public async Task JoinSession(string sessionCode)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, sessionCode);
            _sessionConnections[Context.ConnectionId] = sessionCode;
            Console.WriteLine($"[ThemeHub] Client {Context.ConnectionId} joined session {sessionCode}");
        }

        public async Task LeaveSession(string sessionCode)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionCode);
            _sessionConnections.TryRemove(Context.ConnectionId, out _);
            Console.WriteLine($"[ThemeHub] Client {Context.ConnectionId} left session {sessionCode}");
        }

        public async Task ApplyThemeToSession(string sessionCode, object themeData)
        {
            Console.WriteLine($"[ThemeHub] Broadcasting theme to session {sessionCode}");
            await Clients.Group(sessionCode).SendAsync("ThemeApplied", themeData);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (_sessionConnections.TryRemove(Context.ConnectionId, out var sessionCode))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionCode);
                Console.WriteLine($"[ThemeHub] Client {Context.ConnectionId} disconnected from session {sessionCode}");
            }
            await base.OnDisconnectedAsync(exception);
        }
    }
}
