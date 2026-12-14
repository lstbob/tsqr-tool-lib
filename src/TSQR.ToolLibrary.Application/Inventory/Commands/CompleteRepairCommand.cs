using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Inventory.Commands;

public record CompleteRepairCommand(InventoryItemId ItemId, MemberId CompletedById, Condition NewCondition);

public class CompleteRepairCommandHandler(
    IRepository<InventoryItem, InventoryItemId> inventoryRepository,
    IRepository<MemberAgg, MemberId> memberRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<CompleteRepairCommand, Result>
{
    public async Task<Result> ExecuteAsync(CompleteRepairCommand command, CancellationToken cancellationToken)
    {
        var item = await inventoryRepository.GetByIdAsync(command.ItemId, cancellationToken);

        if (item is null)
            return new NotFoundError(nameof(command.ItemId), "Inventory item not found.");

        var memberResult = await memberRepository.EnsureInCommunityAsync(
            command.CompletedById, nameof(command.CompletedById), cancellationToken);
        if (memberResult.IsFailure)
            return memberResult.Error;

        var repairResult = item.CompleteRepair(command.CompletedById, command.NewCondition);

        if (repairResult.IsFailure)
            return repairResult.Error;

        inventoryRepository.Update(item);

        await orchestrator.SaveEntitiesAsync([item], cancellationToken);

        return Result.Success();
    }
}
