using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class ProblemMappingTests
{
    [Fact]
    public void Ok_is_200_with_the_value()
    {
        var result = Assert.IsType<Ok<string>>(ApiResults.Ok(OperationResult<string>.Ok("Harbor HR")));

        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal("Harbor HR", result.Value);
    }

    [Fact]
    public void Ok_can_map_the_value_to_a_response()
    {
        var result = Assert.IsType<Ok<int>>(ApiResults.Ok(OperationResult<string>.Ok("Harbor HR"), name => name.Length));

        Assert.Equal(9, result.Value);
    }

    [Fact]
    public void Created_is_201_with_the_location()
    {
        var id = Guid.CreateVersion7();

        var result = Assert.IsType<Created<Guid>>(ApiResults.Created(OperationResult<Guid>.Ok(id), value => $"/api/v1/systems/{value}"));

        Assert.Equal(StatusCodes.Status201Created, result.StatusCode);
        Assert.Equal($"/api/v1/systems/{id}", result.Location);
        Assert.Equal(id, result.Value);
    }

    [Fact]
    public void Created_can_map_the_value_and_build_the_location_from_the_response()
    {
        var result = Assert.IsType<Created<int>>(ApiResults.Created(OperationResult<string>.Ok("Harbor HR"), name => name.Length, length => $"/api/v1/lengths/{length}"));

        Assert.Equal(StatusCodes.Status201Created, result.StatusCode);
        Assert.Equal("/api/v1/lengths/9", result.Location);
        Assert.Equal(9, result.Value);
    }

    [Fact]
    public void Created_with_a_map_turns_a_problem_into_its_response()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Created(OperationResult<string>.NotFound("This system does not exist."), name => name.Length, length => $"/{length}"));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    [Fact]
    public void Errors_found_by_the_endpoint_are_a_validation_problem_keyed_by_path()
    {
        var result = Assert.IsType<ValidationProblem>(ApiResults.ValidationProblem([new FieldError("values", "Send the record's values.")]));

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
        Assert.Equal(["Send the record's values."], result.ProblemDetails.Errors["values"]);
    }

    [Fact]
    public void No_content_is_204()
    {
        Assert.IsType<NoContent>(ApiResults.NoContent(OperationResult<Guid>.Ok(Guid.CreateVersion7())));
    }

    [Fact]
    public void Invalid_is_a_400_validation_problem_keyed_by_path()
    {
        var invalid = OperationResult<string>.Invalid(
        [
            new FieldError("values.environments[3f1c].ips[1]", "Enter a valid IP address."),
            new FieldError("name", "Enter a name."),
            new FieldError("values.environments[3f1c].ips[1]", "Duplicate address."),
        ]);

        var result = Assert.IsType<ValidationProblem>(ApiResults.Ok(invalid));

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
        Assert.Equal("One or more validation errors occurred.", result.ProblemDetails.Title);
        Assert.Equal(["values.environments[3f1c].ips[1]", "name"], result.ProblemDetails.Errors.Keys);
        Assert.Equal(["Enter a valid IP address.", "Duplicate address."], result.ProblemDetails.Errors["values.environments[3f1c].ips[1]"]);
    }

    [Fact]
    public void An_invalid_result_with_a_message_uses_it_as_the_title()
    {
        var result = Assert.IsType<ValidationProblem>(ApiResults.Ok(OperationResult<string>.Invalid([new FieldError("templateId", "Choose a template.")], "The record cannot be saved.")));

        Assert.Equal("The record cannot be saved.", result.ProblemDetails.Title);
    }

    [Fact]
    public void Not_found_is_a_404_problem_titled_with_the_message()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.NotFound("This system does not exist.")));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.Equal("This system does not exist.", result.ProblemDetails.Title);
    }

    [Fact]
    public void A_conflict_is_a_409_problem_titled_with_the_message()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.Conflict("A system named Harbor HR already exists.")));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("A system named Harbor HR already exists.", result.ProblemDetails.Title);
        Assert.False(result.ProblemDetails.Extensions.ContainsKey(ApiResults.CurrentStampExtension));
    }

    [Fact]
    public void A_stale_stamp_conflict_carries_the_current_stamp()
    {
        var stamp = Guid.NewGuid();

        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.Conflict("Someone else changed this knowledge entry. Reload it and make your changes again.", stamp)));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("Someone else changed this knowledge entry. Reload it and make your changes again.", result.ProblemDetails.Title);
        Assert.Equal(stamp, result.ProblemDetails.Extensions["currentConcurrencyStamp"]);
    }

    [Fact]
    public void A_stale_version_conflict_carries_the_current_version()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.Conflict("Someone else changed these values. Reload them and try again.", currentVersion: 4)));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal(4L, result.ProblemDetails.Extensions[ApiResults.CurrentVersionExtension]);
        Assert.False(result.ProblemDetails.Extensions.ContainsKey(ApiResults.CurrentStampExtension));
    }

    [Fact]
    public void An_ok_result_is_not_a_problem()
    {
        Assert.Throws<ArgumentException>(() => ApiResults.Problem(OperationResult<string>.Ok("Harbor HR")));
    }
}
