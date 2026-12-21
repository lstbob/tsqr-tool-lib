using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationReminderTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lead = TimeSpan.FromDays(1);

    [Theory]
    [InlineData(ReservationStatus.Pending, "2026-12-21T10:00:00Z")]
    [InlineData(ReservationStatus.Confirmed, "2026-12-20T10:00:01Z")]
    [InlineData(ReservationStatus.Pending, "2026-12-21T09:00:00Z")]
    public void An_open_reservation_inside_the_reminder_window_gets_a_pickup_reminder(
        ReservationStatus status, string expiry)
    {
        var expiryDate = Utc(expiry);
        var reservation = Make(status, expiryDate);

        var result = reservation.RemindPickup(Now, Lead);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, reservation.PickupReminderSentAt);
        var raised = Assert.IsType<PickupDueReminderEvent>(Assert.Single(reservation.DomainEvents));
        Assert.Equal(reservation.Id, raised.ReservationId);
        Assert.Equal(reservation.ItemId, raised.ItemId);
        Assert.Equal(reservation.MemberId, raised.MemberId);
        Assert.Equal(expiryDate, raised.ExpiryDate);
        Assert.Equal(reservation.CommunityId, raised.CommunityId);
        Assert.DoesNotContain(reservation.DomainEvents, e => e is PickupReminderEvent);
        Assert.Equal(status, reservation.Status);
    }

    [Fact]
    public void A_pickup_reminder_is_not_sent_twice()
    {
        var reservation = Make(ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        Assert.True(reservation.RemindPickup(Now, Lead).IsSuccess);
        reservation.ClearDomainEvents();

        var result = reservation.RemindPickup(Now.AddMinutes(1), Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("PickupReminderSentAt", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(reservation.DomainEvents);
        Assert.Equal(Now, reservation.PickupReminderSentAt);
    }

    [Fact]
    public void A_rehydrated_reservation_with_a_sent_reminder_is_not_reminded_again()
    {
        var reservation = Make(
            ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"), pickupReminderSentAt: Now.AddHours(-1));

        var result = reservation.RemindPickup(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("PickupReminderSentAt", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(reservation.DomainEvents);
        Assert.Equal(Now.AddHours(-1), reservation.PickupReminderSentAt);
    }

    [Theory]
    [InlineData("2026-12-21T10:00:01Z")]
    [InlineData("2026-12-20T10:00:00Z")]
    [InlineData("2026-12-19T10:00:00Z")]
    public void A_pickup_reminder_outside_the_window_is_refused(string expiry)
    {
        var reservation = Make(ReservationStatus.Pending, Utc(expiry));

        var result = reservation.RemindPickup(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("ExpiryDate", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(reservation.DomainEvents);
        Assert.Null(reservation.PickupReminderSentAt);
    }

    [Theory]
    [InlineData(ReservationStatus.Active)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Completed)]
    public void A_reservation_that_is_not_waiting_for_pickup_gets_no_pickup_reminder(ReservationStatus status)
    {
        var reservation = Make(status, Utc("2026-12-21T09:00:00Z"));

        var result = reservation.RemindPickup(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("Status", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(reservation.DomainEvents);
        Assert.Null(reservation.PickupReminderSentAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_zero_or_negative_lead_time_is_a_validation_error(int days)
    {
        var reservation = Make(ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));

        var result = reservation.RemindPickup(Now, TimeSpan.FromDays(days));

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
        Assert.Empty(reservation.DomainEvents);
        Assert.Null(reservation.PickupReminderSentAt);
    }

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, null, System.Globalization.DateTimeStyles.AdjustToUniversal);

    private static Reservation Make(ReservationStatus status, DateTime expiry, DateTime? pickupReminderSentAt = null) =>
        Reservation.Create(
            new ReservationId(1), new InventoryItemId(2), new MemberId(3),
            Now.AddDays(-14), expiry, status, status != ReservationStatus.Pending, 1,
            communityId: 1, pickupReminderSentAt: pickupReminderSentAt);
}
