using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents;

public sealed record ReturnReminderIntegrationEvent(int LoanId, int ItemId, int BorrowerId, DateTime DueDate)
    : IntegrationEvent;
