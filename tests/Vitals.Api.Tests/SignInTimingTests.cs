using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class SignInTimingTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void The_dummy_check_verifies_the_password_against_a_hash_made_by_the_same_hasher()
    {
        var hasher = new RecordingHasher();
        var check = new DummyPasswordCheck(hasher);

        check.Verify(hasher, "whatever-12345");

        Assert.Equal(1, hasher.Hashed);
        Assert.Equal([("hashed:" + hasher.HashedPassword, "whatever-12345")], hasher.Verified);
    }

    [Fact]
    public void The_dummy_hash_is_made_once_not_on_every_check()
    {
        var hasher = new RecordingHasher();
        var check = new DummyPasswordCheck(hasher);

        check.Verify(hasher, "a");
        check.Verify(hasher, "b");

        Assert.Equal(1, hasher.Hashed);
        Assert.Equal(2, hasher.Verified.Count);
    }

    [Fact]
    public async Task Signing_in_with_an_unknown_name_verifies_a_password_hash_like_a_real_name_does()
    {
        var hasher = new RecordingHasher();
        var counting = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IPasswordHasher<VitalsUser>>(_ => new Forwarding(new PasswordHasher<VitalsUser>(), hasher))));
        var session = await ApiSession.StartAsync(counting);
        hasher.Verified.Clear();

        var unknown = await session.LoginAsync("nobody-" + Guid.NewGuid().ToString("N")[..8], "Some-Password-1!");
        var unknownChecks = hasher.Verified.Count;
        hasher.Verified.Clear();
        var wrong = await session.LoginAsync("admin", "Wrong-Password-1!");

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(1, unknownChecks);
        Assert.Single(hasher.Verified);
    }

    /// <summary>Records what it is asked and answers without any real hashing.</summary>
    private sealed class RecordingHasher : IPasswordHasher<VitalsUser>
    {
        public int Hashed { get; private set; }

        public string HashedPassword { get; private set; } = string.Empty;

        public List<(string Hash, string Password)> Verified { get; } = [];

        public string HashPassword(VitalsUser user, string password)
        {
            Hashed++;
            HashedPassword = password;
            return "hashed:" + password;
        }

        public PasswordVerificationResult VerifyHashedPassword(VitalsUser user, string hashedPassword, string providedPassword)
        {
            Verified.Add((hashedPassword, providedPassword));
            return PasswordVerificationResult.Failed;
        }
    }

    /// <summary>Does the real work and tells the recorder about each verification.</summary>
    private sealed class Forwarding(PasswordHasher<VitalsUser> real, RecordingHasher recorder) : IPasswordHasher<VitalsUser>
    {
        public string HashPassword(VitalsUser user, string password) => real.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(VitalsUser user, string hashedPassword, string providedPassword)
        {
            recorder.Verified.Add((hashedPassword, providedPassword));
            return real.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
