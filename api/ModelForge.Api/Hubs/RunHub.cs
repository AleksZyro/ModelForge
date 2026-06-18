using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ModelForge.Api.Hubs;

[Authorize]
public sealed class RunHub : Hub
{
    public Task SubscribeRun(Guid runId)
    {
        return Groups.AddToGroupAsync(Context.ConnectionId, $"run:{runId}");
    }

    public Task UnsubscribeRun(Guid runId)
    {
        return Groups.RemoveFromGroupAsync(Context.ConnectionId, $"run:{runId}");
    }
}
