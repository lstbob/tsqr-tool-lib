using TSQR.Common.WebApi.Tenancy;

namespace TSQR.ToolLibrary.WebApi.Security;

public sealed class TenantContextCurrentCommunity(ITenantContext tenantContext) : ICurrentCommunity
{
    public CommunityId CommunityId => tenantContext.CommunityId;
}
