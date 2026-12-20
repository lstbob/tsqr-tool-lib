using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationExpiredEventHandlerTests
{
    private static readonly InventoryItemId ItemId = new(1);
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Expired_first_in_line_moves_queue_up_and_notifies_new_first()
    {
        var a = Make(1, 1, ReservationStatus.Pending, Now.AddDays(-1));
        var b = Make(2, 2, ReservationStatus.Pending, Now.AddDays(10));
        var c = Make(3, 3, ReservationStatus.Pending, Now.AddDays(11));
        var reservations = new Reservations(a, b, c);
        var item = Item(ItemStatus.Reserved);
        var items = new Items(item);

        await ExpireAndHandle(a, reservations, items);

        Assert.Equal(1, b.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        var notice = Assert.IsType<NextInLineNotificationEvent>(Assert.Single(b.DomainEvents));
        Assert.Equal(b.MemberId, notice.NextMemberId);
        Assert.Empty(c.DomainEvents);
        Assert.Equal(ItemStatus.Reserved, item.Status);
        Assert.Equal(0, items.UpdateCount);
    }

    [Fact]
    public async Task Expired_first_in_line_with_no_one_waiting_releases_item_hold()
    {
        var a = Make(1, 1, ReservationStatus.Confirmed, Now.AddDays(-1));
        var item = Item(ItemStatus.Reserved);
        var items = new Items(item);

        await ExpireAndHandle(a, new Reservations(a), items);

        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Equal(1, items.UpdateCount);
    }

    [Fact]
    public async Task Expired_reservation_behind_another_only_moves_queue_and_sends_no_notice()
    {
        var a = Make(1, 1, ReservationStatus.Pending, Now.AddDays(10));
        var b = Make(2, 2, ReservationStatus.Pending, Now.AddDays(-1));
        var c = Make(3, 3, ReservationStatus.Pending, Now.AddDays(11));
        var item = Item(ItemStatus.Reserved);
        var items = new Items(item);

        await ExpireAndHandle(b, new Reservations(a, b, c), items);

        Assert.Equal(1, a.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        Assert.Empty(a.DomainEvents);
        Assert.Empty(c.DomainEvents);
        Assert.Equal(ItemStatus.Reserved, item.Status);
        Assert.Equal(0, items.UpdateCount);
    }

    private static async Task ExpireAndHandle(Reservation expiring, Reservations reservations, Items items)
    {
        Assert.True(expiring.Expire(Now).IsSuccess);
        var expired = Assert.IsType<ReservationExpiredEvent>(Assert.Single(expiring.DomainEvents));
        expiring.ClearDomainEvents();

        await new ReservationExpiredEventHandler(reservations, items).HandleAsync(expired, CancellationToken.None);
    }

    private static Reservation Make(int id, int position, ReservationStatus status, DateTime expiry) =>
        Reservation.Create(
            new ReservationId(id), ItemId, new MemberId(id), Now.AddDays(-14), expiry,
            status, status != ReservationStatus.Pending, position);

    private static InventoryItem Item(ItemStatus status) =>
        InventoryItem.Create(ItemId, new ToolId(1), new MemberId(1), Now.AddDays(-100), "SN-1", status,
            Condition.Good, currentHolderId: null, lastBorrowedDate: null, communityId: 1);

    private sealed class Reservations(params Reservation[] stored) : IReservationRepository
    {
        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(stored.FirstOrDefault(r => r.Id.Equals(id)));

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity) { }

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(stored.Where(r => r.ItemId == itemId).ToList());
    }

    private sealed class Items(InventoryItem item) : IRepository<InventoryItem, InventoryItemId>
    {
        public int UpdateCount { get; private set; }

        public Task<InventoryItem?> GetByIdAsync(InventoryItemId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<InventoryItem?>(item.Id.Equals(id) ? item : null);

        public Task AddAsync(InventoryItem entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(InventoryItem entity) => UpdateCount++;

        public void Delete(InventoryItem entity) { }
    }
}
