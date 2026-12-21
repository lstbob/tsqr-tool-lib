using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents;

[IntegrationEventName("tool-library.return-reminder")]
public sealed record ReturnReminderIntegrationEvent(int LoanId, int ItemId, int BorrowerId, DateTime DueDate)
    : IntegrationEvent;
