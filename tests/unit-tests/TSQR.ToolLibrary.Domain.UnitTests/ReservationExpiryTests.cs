using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationExpiryTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(ReservationStatus.Pending, "2026-12-20T10:00:00Z")]
    [InlineData(ReservationStatus.Pending, "2026-12-19T09:00:00Z")]
    [InlineData(ReservationStatus.Confirmed, "2026-12-19T09:00:00Z")]
    public void Expire_pending_reservation_at_or_after_expiry_date_cancels_it_and_raises_ReservationExpiredEvent(
        ReservationStatus status, string expiry)
    {
        var expiryDate = DateTime.Parse(expiry, null, System.Globalization.DateTimeStyles.AdjustToUniversal);
        var reservation = Make(status, expiryDate);

        var result = reservation.Expire(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        var expired = Assert.IsType<ReservationExpiredEvent>(Assert.Single(reservation.DomainEvents));
        Assert.Equal(reservation.Id, expired.ReservationId);
        Assert.Equal(reservation.ItemId, expired.ItemId);
        Assert.Equal(reservation.MemberId, expired.MemberId);
        Assert.Equal(expiryDate, expired.ExpiryDate);
    }

    [Fact]
    public void Expire_before_expiry_date_returns_domain_error_and_changes_nothing()
    {
        var reservation = Make(ReservationStatus.Pending, Now.AddDays(1));

        var result = reservation.Expire(Now);

        Assert.True(result.IsFailure);
        Assert.Equal("ExpiryDate", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(ReservationStatus.Pending, reservation.Status);
        Assert.Empty(reservation.DomainEvents);
    }

    [Theory]
    [InlineData(ReservationStatus.Active)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Completed)]
    public void Expire_active_cancelled_or_completed_reservation_returns_domain_error_and_raises_no_event(
        ReservationStatus status)
    {
        var reservation = Make(status, Now.AddDays(-1));

        var result = reservation.Expire(Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Status", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(status, reservation.Status);
        Assert.Empty(reservation.DomainEvents);
    }

    private static Reservation Make(ReservationStatus status, DateTime expiry) =>
        Reservation.Create(
            new ReservationId(1), new InventoryItemId(1), new MemberId(1),
            Now.AddDays(-14), expiry, status, status != ReservationStatus.Pending, 1);
}
