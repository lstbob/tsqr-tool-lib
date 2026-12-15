using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Inventory.Commands;

public record MarkToolAsLostCommand(InventoryItemId ItemId, MemberId ReporterId);

public class MarkToolAsLostCommandHandler(
    IRepository<InventoryItem, InventoryItemId> inventoryRepository,
    IRepository<MemberAgg, MemberId> memberRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<MarkToolAsLostCommand, Result>
{
    public async Task<Result> ExecuteAsync(MarkToolAsLostCommand command, CancellationToken cancellationToken)
    {
        var item = await inventoryRepository.GetByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
            return new NotFoundError(nameof(command.ItemId), "Inventory item not found.");

        var memberResult = await memberRepository.EnsureInCommunityAsync(
            command.ReporterId, nameof(command.ReporterId), cancellationToken);
        if (memberResult.IsFailure)
            return memberResult.Error;

        var lostResult = item.MarkAsLost(command.ReporterId);
        if (lostResult.IsFailure)
            return lostResult.Error;

        inventoryRepository.Update(item);
        await orchestrator.SaveEntitiesAsync(item, cancellationToken);

        return Result.Success();
    }
}
