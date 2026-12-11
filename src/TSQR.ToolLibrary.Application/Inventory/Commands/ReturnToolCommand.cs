namespace TSQR.ToolLibrary.Application.Inventory.Commands;

public record ReturnToolCommand(
    InventoryItemId ItemId,
    Condition ReturnedCondition,
    MemberId? ActorMemberId = null,
    bool CanManageAny = false);

public class ReturnToolCommandHandler(
    IRepository<InventoryItem, InventoryItemId> inventoryRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<ReturnToolCommand, Result>
{
    public async Task<Result> ExecuteAsync(ReturnToolCommand command, CancellationToken cancellationToken)
    {
        var item = await inventoryRepository.GetByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
            return new NotFoundError(nameof(command.ItemId), "Inventory item not found.");

        if (item.CurrentHolderId is { } holderId)
        {
            var accessResult = AccessGuard.EnsureOwns(
                holderId,
                command.ActorMemberId,
                command.CanManageAny,
                "loan");
            if (accessResult.IsFailure)
                return accessResult.Error;
        }

        var returnResult = item.Return(command.ReturnedCondition);
        if (returnResult.IsFailure)
            return returnResult.Error;

        inventoryRepository.Update(item);
        await orchestrator.SaveEntitiesAsync(item, cancellationToken);

        return Result.Success();
    }
}
