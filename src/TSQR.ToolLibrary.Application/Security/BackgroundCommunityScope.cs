namespace TSQR.ToolLibrary.Application.Security;

public sealed class BackgroundCommunityScope
{
    public CommunityId? CommunityId { get; private set; }

    public void Enter(CommunityId communityId) => CommunityId = communityId;
}
