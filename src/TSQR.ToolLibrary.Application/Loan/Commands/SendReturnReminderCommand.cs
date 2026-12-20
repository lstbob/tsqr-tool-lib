namespace TSQR.ToolLibrary.Application.Loan.Commands;

public record SendReturnReminderCommand(LoanId LoanId, DateTime Now, TimeSpan LeadTime);

public class SendReturnReminderCommandHandler(
    ILoanRepository loanRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<SendReturnReminderCommand, Result>
{
    public async Task<Result> ExecuteAsync(SendReturnReminderCommand command, CancellationToken cancellationToken)
    {
        var loan = await loanRepository.GetByIdAsync(command.LoanId, cancellationToken);
        if (loan is null)
            return new NotFoundError(nameof(command.LoanId), "Loan not found.");

        var result = loan.RemindReturn(command.Now, command.LeadTime);
        if (result.IsFailure)
            return result.Error;

        loanRepository.Update(loan);
        await orchestrator.SaveEntitiesAsync(loan, cancellationToken);

        return Result.Success();
    }
}
