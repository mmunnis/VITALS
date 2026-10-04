using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Data.Reviews;

namespace Vitals.Data.Tests.Support;

/// <summary>Services that other services depend on, built the way tests that are not about them need them.</summary>
internal static class TestServices
{
    public static ReviewScheduleService ReviewSchedule(VitalsDbContext db) => new(db, NullLogger<ReviewScheduleService>.Instance);
}
