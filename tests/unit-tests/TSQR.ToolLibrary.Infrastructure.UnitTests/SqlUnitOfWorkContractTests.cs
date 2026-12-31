using System.Reflection;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public class SqlUnitOfWorkContractTests
{
    [Fact]
    public void Each_unit_of_work_defines_the_rollback()
    {
        var method = typeof(ISqlUnitOfWork).GetMethod(nameof(ISqlUnitOfWork.RollbackAsync))!;

        Assert.True(method.IsAbstract);
    }
}
