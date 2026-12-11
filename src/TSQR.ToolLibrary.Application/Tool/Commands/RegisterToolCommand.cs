using ToolAgg = TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate.Tool;
using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Tool.Commands;

public record RegisterToolCommand(
    string Model,
    string Description,
    Manufacturer Manufacturer,
    ToolType Type,
    AmortizationRate AmortizationRate,
    MemberId OwnerId,
    string SerialNumber,
    Condition InitialCondition,
    string? Metadata = null);

public class RegisterToolCommandHandler(
    IRepository<ToolAgg, ToolId> toolRepository,
    IRepository<MemberAgg, MemberId> memberRepository,
    ICurrentCommunity currentCommunity,
    DomainEventOrchestrator orchestrator)
    : IInteractor<RegisterToolCommand, Result<ToolId>>
{
    public async Task<Result<ToolId>> ExecuteAsync(RegisterToolCommand command, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.OwnerId, cancellationToken);
        if (member is null)
            return new NotFoundError(nameof(command.OwnerId), "Owner member not found.");

        var toolResult = ToolAgg.Register(
            command.OwnerId,
            command.Model,
            command.Description,
            command.Manufacturer,
            command.Type,
            command.AmortizationRate,
            command.Metadata,
            currentCommunity.CommunityId.Value);

        if (toolResult.IsFailure)
            return toolResult.Error;

        var tool = toolResult.Value;
        await toolRepository.AddAsync(tool, cancellationToken);
        tool.AddDomainEvent(new InventoryItemRequiredEvent(
            tool.Id, command.OwnerId, command.SerialNumber, command.InitialCondition, currentCommunity.CommunityId.Value));
        await orchestrator.SaveEntitiesAsync(tool, cancellationToken);

        return tool.Id;
    }
}
