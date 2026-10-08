using System.Runtime.CompilerServices;

namespace Vitals.Email.Tests;

/// <summary>
/// The digest and the test email. Marcus Lee's digest is the approved sample's (<c>docs/design-samples/sub-project-5/
/// reminder-email.html</c>): <c>Golden/marcus-digest.txt</c> and <c>.html</c> are what the sample's own renderer writes.
/// </summary>
public sealed class DigestRendererTests
{
    private const string Base = "https://vitals.riverton.example";

    private static readonly DateOnly Thursday = new(2026, 10, 1);
    private static readonly Guid Feed = Guid.Parse("0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2");
    private static readonly Guid Permit = Guid.Parse("0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77");

    private static DigestItem SftpSecret(int daysLeft = 30, int window = 30, int? next = 7) => new(
        Guid.Parse("0192f6c9-0e44-7a18-b3f1-9c2d57e4a610"),
        Feed,
        "Payroll export feed",
        IsComponent: true,
        Expiry: new DigestExpiry(DigestExpiryKind.Secret, "svc_harbor_sftp", Thursday.AddDays(daysLeft), daysLeft, window, next, next is { } n ? Thursday.AddDays(daysLeft - n) : null));

    private static DigestItem PermitReview(DateOnly? lastReviewed = null, bool byClass = true) => new(
        Guid.Parse("0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25"),
        Permit,
        "Permit Portal",
        IsComponent: false,
        Review: new DigestReview(new DateOnly(2026, 6, 3), 120, lastReviewed, lastReviewed is null ? null : "Jordan Castillo", new DateOnly(2025, 1, 14), "A", byClass ? 90 : 365, byClass, 7));

    private static Digest Marcus(params DigestSystem[] systems) => new(
        Thursday,
        "Marcus",
        "Riverton County IT",
        Base,
        systems.Length > 0 ? systems : [new DigestSystem("Harbor HR", "A", [SftpSecret()]), new DigestSystem("Permit Portal", "A", [PermitReview(new DateOnly(2026, 3, 5))])],
        [],
        ["Harbor HR", "Permit Portal"]);

    /// <summary>The text part with each item's lines joined by spaces, so a test needn't know where the words wrap.</summary>
    private static string Flat(string text) => text.Replace("\n  ", " ", StringComparison.Ordinal);

    private static string Golden(string name, [CallerFilePath] string here = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "Golden", name)).ReplaceLineEndings("\n").TrimEnd('\n');

    [Fact]
    public void Marcus_s_digest_is_the_approved_sample_in_text_and_html()
    {
        var email = DigestRenderer.Render(Marcus());

        Assert.Equal("VITALS: 2 things need attention on Harbor HR and Permit Portal", email.Subject);
        Assert.Equal(Golden("marcus-digest.txt"), email.Text);
        Assert.Equal(Golden("marcus-digest.html"), email.Html);
    }

    [Fact]
    public void The_subject_counts_things_and_names_up_to_three_systems()
    {
        DigestSystem System(string name) => new(name, "B", [SftpSecret()]);

        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", DigestRenderer.Render(Marcus(System("Harbor HR"))).Subject);
        Assert.Equal("VITALS: 3 things need attention on Harbor HR, Permit Portal and Grants Tracker", DigestRenderer.Render(Marcus(System("Harbor HR"), System("Permit Portal"), System("Grants Tracker"))).Subject);
        Assert.Equal("VITALS: 4 things need attention on Harbor HR, Permit Portal and 2 other systems", DigestRenderer.Render(Marcus(System("Harbor HR"), System("Permit Portal"), System("Grants Tracker"), System("311 Request Hub"))).Subject);
        Assert.Contains("1 thing in VITALS needs attention today. It links to its record.", DigestRenderer.Render(Marcus(System("Harbor HR"))).Text, StringComparison.Ordinal);
        var long3 = DigestRenderer.Render(Marcus(System(new string('a', 200)), System(new string('b', 200)), System(new string('c', 200)))).Subject;
        Assert.Equal($"VITALS: 3 things need attention on {new string('a', 59)}…, {new string('b', 59)}… and {new string('c', 59)}…", long3);
    }

    [Fact]
    public void What_a_record_holds_is_escaped_and_made_one_line()
    {
        var item = SftpSecret() with { RecordName = "Feed <b>&</b>\r\nBcc: evil@attacker.example", Expiry = SftpSecret().Expiry! with { Name = "<script>alert('x')</script>" } };

        var email = DigestRenderer.Render(Marcus(new DigestSystem("Harbor \"HR\"", "A", [item])));

        Assert.DoesNotContain("<script", email.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", email.Html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;", email.Html, StringComparison.Ordinal);
        Assert.Contains("Harbor &quot;HR&quot;", email.Html, StringComparison.Ordinal);
        Assert.Contains("* Secret: <script>alert('x')</script> (Feed <b>&</b> Bcc: evil@attacker.example)", email.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", email.Text, StringComparison.Ordinal);
        Assert.Equal("VITALS: 1 thing needs attention on Harbor \"HR\"", email.Subject);
    }

    [Fact]
    public void Links_start_with_the_public_address_and_carry_only_the_record_and_the_reminder()
    {
        var email = DigestRenderer.Render(Marcus() with { PublicBaseUrl = "https://vitals.riverton.example/" });

        var links = email.Text.Split('\n').Where(l => l.Contains("https://", StringComparison.Ordinal)).Select(l => l[l.IndexOf("https://", StringComparison.Ordinal)..]).ToList();
        Assert.Equal(
            [
                $"{Base}/components/{Feed}?acknowledge=0192f6c9-0e44-7a18-b3f1-9c2d57e4a610",
                $"{Base}/components/{Feed}",
                $"{Base}/systems/{Permit}?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25",
                $"{Base}/systems/{Permit}",
                "https://vitals.riverton.example/",
            ],
            links);
        Assert.Contains($"href=\"{Base}/systems/{Permit}?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25\"", email.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(12, 30, 7, "12 days left", "Expires Tuesday, October 13, 2026.", "This is its 30-day reminder. The next is at 7 days, on October 6.")]
    [InlineData(5, 7, 0, "5 days left", "Expires Tuesday, October 6, 2026.", "This is its 7-day reminder. The next is on the day it expires, October 6.")]
    [InlineData(1, 7, 0, "1 day left", "Expires Friday, October 2, 2026.", "This is its 7-day reminder. The next is on the day it expires, October 2.")]
    [InlineData(0, 0, null, "Expires today", "Expires today, Thursday, October 1, 2026.", "This is its last reminder. Changing its expiry date in VITALS closes it.")]
    [InlineData(-3, 0, null, "Expired 3 days ago", "Expired Monday, September 28, 2026.", "This is its last reminder. Changing its expiry date in VITALS closes it.")]
    [InlineData(95, 90, 30, "95 days left", "Expires Monday, January 4, 2027.", "This is its 90-day reminder. The next is at 30 days, on December 5.")]
    public void An_expiry_says_how_far_off_it_is_and_when_the_next_reminder_goes(int daysLeft, int window, int? next, string count, string line, string more)
    {
        var text = DigestRenderer.Render(Marcus(new DigestSystem("Harbor HR", "A", [SftpSecret(daysLeft, window, next)]))).Text;

        Assert.Contains($" {count} {line} {more} Acknowledge: ", Flat(text), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_expiry_has_its_colour_and_a_watched_date_its_label()
    {
        var date = SftpSecret(48, 90, 30) with { RecordId = Permit, IsComponent = false, RecordName = "Permit Portal", Expiry = SftpSecret(48, 90, 30).Expiry! with { Kind = DigestExpiryKind.Date, Name = "Contract renewal" } };

        var email = DigestRenderer.Render(Marcus(new DigestSystem("Permit Portal", "A", [date, SftpSecret(6, 7, 0), SftpSecret(-2, 0, null)])));

        Assert.Contains("* Watched date: Contract renewal\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:16px;line-height:22px;font-weight:700;color:#111B27;padding:2px 0 6px;word-break:break-word;\">Contract renewal</div>", email.Html, StringComparison.Ordinal);
        Assert.Contains("bgcolor=\"#FFFFFF\" style=\"background:#FFFFFF;border:1px solid #5A6675;", email.Html, StringComparison.Ordinal);
        Assert.Equal(2, email.Html.Split("bgcolor=\"#C62D1F\" style=\"background:#C62D1F;border:1px solid #C62D1F;").Length - 1);
        Assert.Contains(">expired</div><div style=\"font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:28px;line-height:30px;font-weight:700;color:#FFFFFF;\">2d</div>", email.Html, StringComparison.Ordinal);
        Assert.Contains("Contract renewal expires in 48 days · svc_harbor_sftp expires in 6 days · svc_harbor_sftp expired 2 days ago", email.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_review_says_when_it_was_last_reviewed_and_on_which_cycle()
    {
        var never = PermitReview(byClass: false);
        var component = PermitReview(new DateOnly(2025, 3, 5)) with { IsComponent = true, RecordName = "Permit intake API", Review = PermitReview().Review! with { DueOn = new DateOnly(2025, 12, 2), LastReviewedOn = new DateOnly(2025, 3, 5), LastReviewedBy = "Jordan Castillo" } };

        var text = DigestRenderer.Render(Marcus(new DigestSystem("Permit Portal", "A", [never, component]))).Text;

        Assert.Contains("* Review overdue: Permit Portal needs its review 120 days overdue Added January 14, 2025 and not reviewed since. Systems are reviewed every 365 days unless their class says otherwise, so it was due June 3. This repeats every 7 days until someone marks Permit Portal as reviewed.", Flat(text), StringComparison.Ordinal);
        Assert.Contains("* Review overdue: Permit intake API needs its review 120 days overdue Last reviewed March 5, 2025, by Jordan Castillo. Components of class A systems are reviewed every 90 days, so it was due December 2, 2025.", Flat(text), StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_why_the_person_got_it_and_names_the_organization_when_there_is_one()
    {
        var owner = DigestRenderer.Render(Marcus() with { OwnerOf = ["Harbor HR"], ContactOn = [], Organization = null, FirstName = null });
        var both = DigestRenderer.Render(Marcus() with { OwnerOf = ["Harbor HR"], ContactOn = ["Permit Portal", "Grants Tracker", "311 Request Hub"] });

        Assert.StartsWith("VITALS reminders · Thursday, October 1, 2026\n\nHello,\n", owner.Text, StringComparison.Ordinal);
        Assert.Contains("<strong style=\"color:#111B27;\">Why you got this:</strong> you’re the owner of Harbor HR. VITALS emails only system owners", owner.Html, StringComparison.Ordinal);
        Assert.EndsWith("\n\nVITALS · https://vitals.riverton.example", owner.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Riverton County IT", owner.Html, StringComparison.Ordinal);
        Assert.Contains("you’re the owner of Harbor HR and an internal support contact on Permit Portal, Grants Tracker and 311 Request Hub.", both.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_test_email_says_who_sent_it_and_that_the_relay_took_it()
    {
        var email = DigestRenderer.RenderTest(Thursday, "Marcus Lee", "smtp-relay.corp.riverton.example", 587, "Riverton County IT", Base);

        Assert.Equal("VITALS test email", email.Subject);
        Assert.Equal(
            """
            VITALS test email · Thursday, October 1, 2026

            This is a test email from VITALS, sent by Marcus Lee from the Reminder
            settings page.

            smtp-relay.corp.riverton.example accepted it on port 587, so reminder
            emails can go out from this server.

            --
            VITALS · Riverton County IT · https://vitals.riverton.example
            """.ReplaceLineEndings("\n"),
            email.Text);
        Assert.Contains("VITALS · Test email<span style=\"float:right;\">Thursday, October 1, 2026</span>", email.Html, StringComparison.Ordinal);
        Assert.Contains("sent by Marcus Lee from the Reminder settings page.</p>", email.Html, StringComparison.Ordinal);
    }
}
