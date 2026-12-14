using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TSQR.Common.DomainKernel;
using TSQR.Common.WebApi.Tenancy;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public sealed class TenantContextCurrentCommunityTests
{
    [Fact]
    public void A_valid_claim_returns_the_community()
    {
        var adapter = new TenantContextCurrentCommunity(new FakeTenantContext(3, failure: null));

        Assert.Equal(3, adapter.CommunityId.Value);
    }

    [Fact]
    public void A_missing_claim_throws_TenantClaimException()
    {
        var adapter = new TenantContextCurrentCommunity(new FakeTenantContext(0, TenantClaimFailure.Missing));

        var exception = Assert.Throws<TenantClaimException>(() => adapter.CommunityId);

        Assert.Equal(TenantClaimFailure.Missing, exception.Failure);
    }

    [Fact]
    public void An_invalid_claim_throws_TenantClaimException()
    {
        var adapter = new TenantContextCurrentCommunity(new FakeTenantContext(0, TenantClaimFailure.Invalid));

        Assert.Throws<TenantClaimException>(() => adapter.CommunityId);
    }

    [Fact]
    public void The_community_claim_of_the_request_token_is_the_community_of_the_caller()
    {
        var adapter = new TenantContextCurrentCommunity(RequestContextWith(new Claim("community_id", "2")));

        Assert.Equal(2, adapter.CommunityId.Value);
    }

    [Fact]
    public void A_request_token_without_the_community_claim_throws_TenantClaimException()
    {
        var adapter = new TenantContextCurrentCommunity(RequestContextWith(new Claim("sub", Guid.NewGuid().ToString())));

        Assert.Throws<TenantClaimException>(() => adapter.CommunityId);
    }

    private static HttpTenantContext RequestContextWith(params Claim[] claims)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")),
        };

        return new HttpTenantContext(new HttpContextAccessor { HttpContext = context });
    }

    private sealed class FakeTenantContext(int communityId, TenantClaimFailure? failure) : ITenantContext
    {
        public CommunityId CommunityId =>
            failure is { } f ? throw new TenantClaimException(f) : CommunityId.Create(communityId).Value;

        public bool TryGetCommunityId(out CommunityId id)
        {
            if (failure is null)
            {
                id = CommunityId.Create(communityId).Value;
                return true;
            }

            id = default!;
            return false;
        }
    }
}
