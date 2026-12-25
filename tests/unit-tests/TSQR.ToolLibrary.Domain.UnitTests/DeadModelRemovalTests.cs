using System.Reflection;
using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DeadModelRemovalTests
{
    private static readonly Assembly DomainAssembly = typeof(Loan).Assembly;

    private static Loan MakeLoan(decimal fee, int daysOverdueAtReturn, out DateTime returnDate)
    {
        var due = DateTime.UtcNow.AddDays(1);
        var result = Loan.Create(
            new LoanId(1), new MemberId(1), DateTime.UtcNow.AddDays(-1), due,
            new InventoryItemId(1), LoanStatus.Active, fee);
        Assert.True(result.IsSuccess);
        returnDate = due.AddDays(daysOverdueAtReturn);
        return result.Value;
    }

    [Fact]
    public void DomainAssembly_HasNoLocationCountryOrAddressTypes()
    {
        foreach (var name in new[] { "Location", "Country", "CountryId", "Address" })
            Assert.Null(DomainAssembly.GetType($"TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate.{name}"));
    }

    [Fact]
    public void DomainAssembly_KeepsLocationIdValueObject()
    {
        Assert.NotNull(DomainAssembly.GetType("TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate.LocationId"));
        Assert.Equal(new LocationId(3), new LocationId(3));
    }

    [Fact]
    public void DomainAssembly_HasNoMemberVerificationService() =>
        Assert.DoesNotContain(DomainAssembly.GetTypes(), t => t.Name == "MemberVerificationService");

    [Fact]
    public void DomainAssembly_HasNoNoSqlOrDocumentRepositoryContracts() =>
        Assert.DoesNotContain(DomainAssembly.GetTypes(),
            t => t.Name == "INoSqlRepository`1" || t.Name == "IDocumentRepository`1");

    [Fact]
    public void FineService_ExposesOnlyTheFeeTakingCalculateFine()
    {
        var methods = typeof(FineService).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == "CalculateFine").ToList();
        var method = Assert.Single(methods);
        Assert.Equal([typeof(Loan), typeof(DateTime), typeof(decimal)],
            method.GetParameters().Select(p => p.ParameterType).ToArray());
    }

    [Fact]
    public void FineService_CalculateFine_MultipliesDaysOverdueBySuppliedFee()
    {
        var loan = MakeLoan(1m, 3, out var returned);
        var result = new FineService().CalculateFine(loan, returned, 2.50m);
        Assert.True(result.IsSuccess);
        Assert.Equal(7.50m, result.Value);
    }

    [Fact]
    public void FineService_CalculateFine_RejectsNegativeFee()
    {
        var loan = MakeLoan(1m, 3, out var returned);
        var result = new FineService().CalculateFine(loan, returned, -1.00m);
        Assert.True(result.IsFailure);
        var error = Assert.IsType<ValidationError>(result.Error);
        Assert.Equal("lateFeePerDay", error.Code);
    }

    [Fact]
    public void FineService_CalculateFine_ReturnsZeroWhenReturnedOnTime()
    {
        var loan = MakeLoan(1m, -1, out var returned);
        var result = new FineService().CalculateFine(loan, returned, 2.50m);
        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value);
    }

    [Fact]
    public void Loan_HasNoDefaultLateFeePerDayConstant() =>
        Assert.Null(typeof(Loan).GetField("DefaultLateFeePerDay"));

    [Fact]
    public void Loan_CreateFactories_RequireExplicitLateFee()
    {
        var creates = typeof(Loan).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == "Create").ToList();
        Assert.NotEmpty(creates);
        foreach (var create in creates)
        {
            var fee = create.GetParameters().SingleOrDefault(p => p.Name == "lateFeePerDay");
            Assert.NotNull(fee);
            Assert.False(fee!.HasDefaultValue);
        }
    }

    [Fact]
    public void Loan_EndLoan_AccruesFineFromPolicySnapshottedFee()
    {
        var policy = Policy.Create(
            new PolicyId(1), ToolType.PowerTool, locationId: null, "Power tools", "Policy",
            lateFeePerDay: 0.75m, maxLoanDurationDays: 7, maxRenewalCount: 2, maxLoanReservationDays: 14).Value;
        var due = DateTime.UtcNow.AddDays(1);
        var loan = Loan.Create(
            new LoanId(1), new MemberId(1), DateTime.UtcNow.AddDays(-1), due,
            new InventoryItemId(1), LoanStatus.Active, policy.LateFeePerDay).Value;

        var ended = loan.EndLoan(due.AddDays(4));

        Assert.True(ended.IsSuccess);
        Assert.Equal(3.00m, loan.FineAccrued);
    }

    [Fact]
    public void Tool_SetScarcityLevel_StillKeysByLocationId()
    {
        var tool = Tool.Create(
            new ToolId(1), "Cordless Drill", "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", communityId: 1), ToolType.PowerTool, AmortizationRate.Low);

        var result = tool.SetScarcityLevel(new LocationId(3), ScarcityLevel.High);

        Assert.True(result.IsSuccess);
        Assert.Equal(ScarcityLevel.High, tool.ScarcityByLocation[new LocationId(3)]);
    }
}
