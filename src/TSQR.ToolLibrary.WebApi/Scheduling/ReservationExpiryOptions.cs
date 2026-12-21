namespace TSQR.ToolLibrary.WebApi.Scheduling;

public sealed class ReservationExpiryOptions
{
    public const string SectionName = "ReservationExpiry";

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    public TimeSpan ReminderLeadTime { get; set; } = TimeSpan.FromDays(1);
}
