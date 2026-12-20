namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public sealed record ReminderSchedule
{
    public ReminderSchedule(TimeSpan leadTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leadTime, TimeSpan.Zero);
        LeadTime = leadTime;
    }

    public TimeSpan LeadTime { get; }
}
