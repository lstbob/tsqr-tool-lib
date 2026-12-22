namespace TSQR.ToolLibrary.E2E.Support;

public sealed class ToolLibraryState
{
    public int ToolId { get; set; }

    public int ItemId { get; set; }

    public int LoanId { get; set; }

    public string LoanLocation { get; set; } = string.Empty;

    public string LoanDueDate { get; set; } = string.Empty;

    public int ReservationId { get; set; }

    public Dictionary<int, int> ReservationIdsByMember { get; } = [];

    public string Model { get; set; } = string.Empty;

    public string SerialNumber { get; set; } = string.Empty;
}
