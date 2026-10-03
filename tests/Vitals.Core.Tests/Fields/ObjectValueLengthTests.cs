using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields;

public class ObjectValueLengthTests
{
    public static TheoryData<string, string, int> Limits()
    {
        var data = new TheoryData<string, string, int>();
        void Add(string type, int max, params string[] properties)
        {
            foreach (var property in properties)
            {
                data.Add(type, property, max);
            }
        }

        Add("contact", ObjectValue.ShortTextMax, "name", "role", "phone", "email", "directoryUrl");
        Add("server", ObjectValue.ShortTextMax, "host", "role", "environment", "url");
        Add("server", ObjectValue.LongTextMax, "notes");
        Add("secret", ObjectValue.ShortTextMax, "name", "usedBy", "location", "owner", "expiresOn");
        Add("certificate", ObjectValue.ShortTextMax, "subject", "issuer", "thumbprint", "expiresOn", "installedOn");
        Add("certificate", ObjectValue.LongTextMax, "renewalNotes");
        Add("url", ObjectValue.ShortTextMax, "url", "label");
        Add("externalReference", ObjectValue.ShortTextMax, "source", "externalId", "name", "url");
        Add("recordLink", ObjectValue.ShortTextMax, "recordId", "linkType");
        return data;
    }

    [Fact]
    public void Limits_are_500_for_short_text_and_4000_for_notes()
    {
        Assert.Equal(500, ObjectValue.ShortTextMax);
        Assert.Equal(4000, ObjectValue.LongTextMax);
    }

    [Theory]
    [MemberData(nameof(Limits))]
    public void Text_one_over_the_limit_is_reported_at_its_property(string typeKey, string property, int max)
    {
        var errors = Errors(typeKey, property, max + 1);
        Assert.Contains(errors, e => e.Path == $"values.f.{property}" && e.Message == $"Must be {max} characters or fewer.");
    }

    [Theory]
    [MemberData(nameof(Limits))]
    public void Text_exactly_at_the_limit_is_not_reported_as_too_long(string typeKey, string property, int max)
    {
        var errors = Errors(typeKey, property, max);
        Assert.DoesNotContain(errors, e => e.Message.EndsWith("characters or fewer.", StringComparison.Ordinal));
    }

    [Fact]
    public void A_501_character_contact_name_errors_at_the_name()
    {
        var type = F.Registry.Get("contact");
        var value = type.Normalize(F.J($$"""{"name":"{{new string('n', 501)}}"}"""), F.Def("contact"));
        var error = Assert.Single(type.Validate(value, F.Def("contact"), F.P, FakeContext.Default));
        Assert.Equal("values.f.name", error.Path);
        Assert.Equal("Must be 500 characters or fewer.", error.Message);
    }

    [Fact]
    public void Server_notes_allow_4000_but_not_4001_characters()
    {
        var type = F.Registry.Get("server");
        Assert.Empty(type.Validate(F.J($$"""{"host":"hrapp-p01","notes":"{{new string('x', 4000)}}"}"""), F.Def("server"), F.P, FakeContext.Default));
        var error = Assert.Single(type.Validate(F.J($$"""{"host":"hrapp-p01","notes":"{{new string('x', 4001)}}"}"""), F.Def("server"), F.P, FakeContext.Default));
        Assert.Equal("values.f.notes", error.Path);
        Assert.Equal("Must be 4000 characters or fewer.", error.Message);
    }

    private static List<FieldError> Errors(string typeKey, string property, int length)
    {
        var value = new JsonObject { [property] = new string('x', length) };
        var type = F.Registry.Get(typeKey);
        return type.Validate(value, F.Def(typeKey), F.P, FakeContext.Default).ToList();
    }
}
