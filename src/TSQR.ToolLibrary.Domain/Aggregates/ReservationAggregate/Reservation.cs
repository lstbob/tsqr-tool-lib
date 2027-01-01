namespace TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;

public class Reservation : Entity<ReservationId>, IAggregateRoot
{
    private Reservation(
        ReservationId id,
        InventoryItemId itemId,
        MemberId memberId,
        DateTime reservationDate,
        DateTime expiryDate,
        ReservationStatus status,
        bool isConfirmed,
        int queuePosition,
        int communityId = 0) : base(id)
    {
        ItemId = itemId;
        MemberId = memberId;
        ReservationDate = reservationDate;
        ExpiryDate = expiryDate;
        Status = status;
        IsConfirmed = isConfirmed;
        QueuePosition = queuePosition;
        CommunityId = communityId;
    }

    public InventoryItemId ItemId { get; }
    public MemberId MemberId { get; }
    public DateTime ReservationDate { get; private set; }
    public DateTime ExpiryDate { get; private set; }
    public ReservationStatus Status { get; private set; }
    public bool IsConfirmed { get; private set; }
    public int QueuePosition { get; private set; }
    public int CommunityId { get; private set; }
    public DateTime? PickupReminderSentAt { get; private set; }

    public bool IsOpen => Status is ReservationStatus.Pending or ReservationStatus.Confirmed or ReservationStatus.Active;

    public static Result<Reservation> Create(
        InventoryItemId itemId,
        MemberId memberId,
        DateTime reservationDate,
        DateTime expiryDate,
        int queuePosition,
        int communityId = 0)
    {
        if (itemId is null)
            return new ValidationError(nameof(itemId), "Item ID is required.");
        if (memberId is null)
            return new ValidationError(nameof(memberId), "Member ID is required.");
        if (reservationDate == default)
            return new ValidationError(nameof(reservationDate), "Reservation date is required.");
        if (expiryDate == default)
            return new ValidationError(nameof(expiryDate), "Expiry date is required.");

        return new Reservation(
            new ReservationId(default),
            itemId,
            memberId,
            reservationDate,
            expiryDate,
            ReservationStatus.Pending,
            false,
            queuePosition,
            communityId);
    }

    public const int DefaultMaxLoanReservationDays = 14;

    /// <summary>
    /// Policy-driven factory. <paramref name="maxLoanReservationDays"/> is
    /// taken from the active <see cref="Aggregates.PolicyAggregate.Policy"/> at
    /// the moment of reservation and used to derive <see cref="ExpiryDate"/>.
    /// </summary>
    public static Result<Reservation> Create(
        InventoryItemId itemId,
        MemberId memberId,
        DateTime reservationDate,
        int maxLoanReservationDays,
        int communityId = 0,
        int queuePosition = 1)
    {
        if (maxLoanReservationDays <= 0)
            return new ValidationError(nameof(maxLoanReservationDays), "Max loan reservation days must be positive.");
        if (queuePosition <= 0)
            return new ValidationError(nameof(queuePosition), "Queue position must be positive.");

        var expiryDate = reservationDate.AddDays(maxLoanReservationDays);
        return Create(itemId, memberId, reservationDate, expiryDate, queuePosition, communityId);
    }

    public Result MarkCreated()
    {
        if (Id.Value == 0)
            return new DomainError(nameof(Id), "Reservation must be saved before it can be announced as created.");

        if (DomainEvents.OfType<ReservationCreatedDomainEvent>().Any())
            return Result.Success();

        AddDomainEvent(new ReservationCreatedDomainEvent(Id, ItemId, MemberId, ReservationDate, QueuePosition));
        return Result.Success();
    }

    /// <summary>
    /// Backward-compatible default factory. Uses the legacy 14-day reservation
    /// expiry. Prefer the Policy-driven overload above in handlers that have
    /// access to the active Policy.
    /// </summary>
    public static Result<Reservation> Create(
        InventoryItemId itemId,
        MemberId memberId,
        DateTime reservationDate,
        int communityId = 0)
        => Create(itemId, memberId, reservationDate, DefaultMaxLoanReservationDays, communityId);

    public static Reservation Create(
        ReservationId id,
        InventoryItemId itemId,
        MemberId memberId,
        DateTime reservationDate,
        DateTime expiryDate,
        ReservationStatus status,
        bool isConfirmed,
        int queuePosition,
        int communityId = 0,
        DateTime? pickupReminderSentAt = null)
    {
        var reservation = new Reservation(
            id,
            itemId,
            memberId,
            reservationDate,
            expiryDate,
            status,
            isConfirmed,
            queuePosition,
            communityId);

        reservation.PickupReminderSentAt = pickupReminderSentAt;
        return reservation;
    }

    public Result RemindPickup(DateTime now, TimeSpan leadTime)
    {
        if (leadTime <= TimeSpan.Zero)
            return new ValidationError(nameof(leadTime), "Reminder lead time must be positive.");
        if (Status is not (ReservationStatus.Pending or ReservationStatus.Confirmed))
            return new DomainError(nameof(Status), "Only pending or confirmed reservations can be reminded.");
        if (PickupReminderSentAt is not null)
            return new DomainError(nameof(PickupReminderSentAt), "Pickup reminder was already sent.");
        if (now >= ExpiryDate || now < ExpiryDate - leadTime)
            return new DomainError(nameof(ExpiryDate), "Reservation is outside the pickup reminder window.");

        PickupReminderSentAt = now;
        AddDomainEvent(new PickupDueReminderEvent(Id, ItemId, MemberId, ExpiryDate, CommunityId));
        return Result.Success();
    }

    public Result ConfirmPickup()
    {
        if (Status != ReservationStatus.Pending)
            return new DomainError(nameof(Status), "Only pending reservations can be confirmed.");

        IsConfirmed = true;
        Status = ReservationStatus.Confirmed;

        AddDomainEvent(new ReservationConfirmedEvent(Id, ItemId, MemberId));
        // The pickup reminder is a domain-level cross-aggregate signal: it tells
        // the InventoryItem to be held (Available -> Reserved) for the confirmed
        // pickup. Using ReservationDate as the planned pickup date - the event
        // payload is consumed by PickupReminderHandler to perform the side effect
        // on the InventoryItem aggregate.
        AddDomainEvent(new PickupReminderEvent(Id, ItemId, MemberId, ReservationDate));
        return Result.Success();
    }

    public Result Activate()
    {
        if (Status != ReservationStatus.Confirmed)
            return new DomainError(nameof(Status), "Only confirmed reservations can be activated.");

        Status = ReservationStatus.Active;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status == ReservationStatus.Cancelled || Status == ReservationStatus.Completed)
            return new DomainError(nameof(Status), "Reservation is already cancelled or completed.");

        Status = ReservationStatus.Cancelled;

        AddDomainEvent(new ReservationCancelledEvent(Id, ItemId, MemberId));
        return Result.Success();
    }

    public Result Expire(DateTime now)
    {
        if (Status is not (ReservationStatus.Pending or ReservationStatus.Confirmed))
            return new DomainError(nameof(Status), "Only pending or confirmed reservations can expire.");
        if (now < ExpiryDate)
            return new DomainError(nameof(ExpiryDate), "Reservation has not reached its expiry date.");

        Status = ReservationStatus.Cancelled;
        AddDomainEvent(new ReservationExpiredEvent(Id, ItemId, MemberId, ExpiryDate));
        return Result.Success();
    }

    public Result Complete()
    {
        if (Status != ReservationStatus.Active)
            return new DomainError(nameof(Status), "Only active reservations can be completed.");

        Status = ReservationStatus.Completed;
        AddDomainEvent(new ReservationCompletedEvent(Id, ItemId, MemberId));
        return Result.Success();
    }

    public Result CompleteOnLoan()
    {
        if (!IsOpen)
            return new DomainError(nameof(Status), "Only open reservations can be completed by a loan.");

        Status = ReservationStatus.Completed;
        AddDomainEvent(new ReservationCompletedEvent(Id, ItemId, MemberId));
        return Result.Success();
    }

    /// <summary>
    /// Moves the reservation one slot closer to the front of the queue. Called
    /// when a reservation ahead of it is cancelled/removed.
    /// </summary>
    public void MoveUpInQueue()
    {
        if (QueuePosition > 1)
            QueuePosition--;
    }

    public void NotifyNextInLine(string reason)
    {
        AddDomainEvent(new NextInLineNotificationEvent(Id, ItemId, MemberId, reason));
    }
}
