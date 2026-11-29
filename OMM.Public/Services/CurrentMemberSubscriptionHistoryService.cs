using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using OMM.Shared.Subscription;

namespace OMM.Public.Services;

public interface ICurrentMemberSubscriptionHistoryService
{
    Task<IReadOnlyList<MemberSubscriptionHistoryItem>> GetCurrentMemberHistoryAsync(
        CancellationToken cancellationToken = default);
}

public sealed class CurrentMemberSubscriptionHistoryService(
    AuthenticationStateProvider authenticationStateProvider,
    ISubscriptionAdminService subscriptionAdminService) : ICurrentMemberSubscriptionHistoryService
{
    public async Task<IReadOnlyList<MemberSubscriptionHistoryItem>> GetCurrentMemberHistoryAsync(
        CancellationToken cancellationToken = default)
    {
        var authenticationState = await authenticationStateProvider.GetAuthenticationStateAsync();
        if (authenticationState.User.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException("An authenticated Public member is required to view subscription history.");
        }

        var userId = authenticationState.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? authenticationState.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("The signed-in Public member ID could not be determined.");
        }

        return await subscriptionAdminService.GetMemberSubscriptionHistoryAsync(userId, cancellationToken);
    }
}
