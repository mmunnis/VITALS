using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Data.Tests.Services;

public class OperationResultTests
{
    [Fact]
    public void Ok_carries_the_value_and_no_errors()
    {
        var result = OperationResult<string>.Ok("Harbor HR");

        Assert.True(result.IsOk);
        Assert.Equal(OperationStatus.Ok, result.Status);
        Assert.Equal("Harbor HR", result.Value);
        Assert.Empty(result.Errors);
        Assert.Null(result.Message);
    }

    [Fact]
    public void Invalid_carries_path_keyed_errors()
    {
        var result = OperationResult<string>.Invalid("name", "Enter a name.");

        Assert.False(result.IsOk);
        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Equal(new FieldError("name", "Enter a name."), Assert.Single(result.Errors));
    }

    [Fact]
    public void Invalid_needs_at_least_one_error()
    {
        Assert.Throws<ArgumentException>(() => OperationResult<string>.Invalid([]));
    }

    [Fact]
    public void NotFound_and_Conflict_carry_a_message()
    {
        var notFound = OperationResult<string>.NotFound("This template does not exist.");
        var conflict = OperationResult<string>.Conflict("Someone else changed this template.");

        Assert.Equal(OperationStatus.NotFound, notFound.Status);
        Assert.Equal("This template does not exist.", notFound.Message);
        Assert.Equal(OperationStatus.Conflict, conflict.Status);
        Assert.Equal("Someone else changed this template.", conflict.Message);
        Assert.Empty(conflict.Errors);
    }

    [Fact]
    public void A_stale_version_conflict_carries_the_current_version()
    {
        var stale = OperationResult<string>.Conflict("Someone else changed these values.", currentVersion: 7);

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        Assert.Equal(7, stale.CurrentVersion);
        Assert.Null(stale.CurrentStamp);
        Assert.Null(OperationResult<string>.Conflict("In use.").CurrentVersion);
    }

    [Fact]
    public void A_stale_stamp_conflict_carries_the_current_stamp()
    {
        var current = Guid.NewGuid();

        var stale = OperationResult<string>.Conflict("Someone else changed this record.", current);

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        Assert.Equal("Someone else changed this record.", stale.Message);
        Assert.Equal(current, stale.CurrentStamp);
        Assert.Null(stale.Value);
        Assert.Null(OperationResult<string>.Conflict("A template named Vended System already exists.").CurrentStamp);
        Assert.Null(OperationResult<string>.Ok("Harbor HR").CurrentStamp);
    }

    [Fact]
    public void The_system_user_has_no_user_id()
    {
        Assert.Null(SystemUser.Instance.UserId);
        Assert.Equal("System", SystemUser.Instance.DisplayName);
    }
}
