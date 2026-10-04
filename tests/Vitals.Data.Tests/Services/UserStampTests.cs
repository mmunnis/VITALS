using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Services;

public class UserStampTests
{
    [Fact]
    public void Names_are_trimmed()
    {
        Assert.Equal("Michael Munnis", UserStamp.Name(new TestUser("  Michael Munnis  ")));
    }

    [Fact]
    public void Long_names_are_cut_to_the_column_length()
    {
        var name = UserStamp.Name(new TestUser(new string('n', 300)));

        Assert.Equal(ColumnLengths.UserName, name.Length);
    }

    [Fact]
    public void A_blank_name_becomes_unknown_user()
    {
        Assert.Equal("Unknown user", UserStamp.Name(new TestUser("   ")));
    }

    [Fact]
    public void A_cut_never_splits_a_surrogate_pair()
    {
        var name = UserStamp.Name(new TestUser(new string('n', ColumnLengths.UserName - 1) + "\U0001F600" + "tail"));

        Assert.Equal(new string('n', ColumnLengths.UserName - 1), name);
    }
}
