using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.DomainKernel;
using TSQR.Common.WebApi.Tenancy;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class CurrentCommunityRegistrationTests
{
    [Fact]
    public void Background_scope_with_entered_community_resolves_that_community_without_tenant_context()
    {
        using var provider = Build(new TenantContext(null));
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<BackgroundCommunityScope>()
            .Enter(CommunityId.Create(7).Value);

        var community = scope.ServiceProvider.GetRequiredService<ICurrentCommunity>();

        Assert.Equal(7, community.CommunityId.Value);
    }

    [Fact]
    public void Scope_without_background_community_resolves_tenant_context_community()
    {
        using var provider = Build(new TenantContext(3));
        using var scope = provider.CreateScope();

        var community = scope.ServiceProvider.GetRequiredService<ICurrentCommunity>();

        Assert.Equal(3, community.CommunityId.Value);
    }

    [Fact]
    public void Scope_without_background_community_and_without_tenant_claim_throws_TenantClaimException()
    {
        using var provider = Build(new TenantContext(null));
        using var scope = provider.CreateScope();

        var community = scope.ServiceProvider.GetRequiredService<ICurrentCommunity>();

        Assert.Throws<TenantClaimException>(() => community.CommunityId);
    }

    private static ServiceProvider Build(ITenantContext tenantContext)
    {
        var services = new ServiceCollection();
        services.AddSingleton(tenantContext);
        services.AddScoped<BackgroundCommunityScope>();
        services.AddCurrentCommunity();
        return services.BuildServiceProvider();
    }

    private sealed class TenantContext(int? communityId) : ITenantContext
    {
        public CommunityId CommunityId =>
            communityId is { } id ? CommunityId.Create(id).Value : throw new TenantClaimException(TenantClaimFailure.Missing);

        public bool TryGetCommunityId(out CommunityId id)
        {
            if (communityId is { } value)
            {
                id = CommunityId.Create(value).Value;
                return true;
            }

            id = default!;
            return false;
        }
    }
}
