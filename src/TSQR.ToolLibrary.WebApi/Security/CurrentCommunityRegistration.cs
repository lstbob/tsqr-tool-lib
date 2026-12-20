using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.WebApi.Tenancy;

namespace TSQR.ToolLibrary.WebApi.Security;

public static class CurrentCommunityRegistration
{
    public static IServiceCollection AddCurrentCommunity(this IServiceCollection services)
    {
        services.AddScoped<ICurrentCommunity>(sp =>
            sp.GetRequiredService<BackgroundCommunityScope>().CommunityId is { } communityId
                ? new FixedCurrentCommunity(communityId)
                : new TenantContextCurrentCommunity(sp.GetRequiredService<ITenantContext>()));
        return services;
    }

    private sealed class FixedCurrentCommunity(CommunityId communityId) : ICurrentCommunity
    {
        public CommunityId CommunityId { get; } = communityId;
    }
}
