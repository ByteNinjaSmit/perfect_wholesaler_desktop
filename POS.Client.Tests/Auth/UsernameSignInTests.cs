using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Auth;

public class UsernamePolicyTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("store.cashier_1-a")]
    [InlineData("  Ravi.K  ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234")]
    public void Validate_AcceptsServerPattern(string username)
        => Assert.Null(UsernamePolicy.Validate(username));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstuvwxyz12345")]
    [InlineData("has space")]
    [InlineData("name@company.com")]
    public void Validate_RejectsInvalid(string? username)
        => Assert.NotNull(UsernamePolicy.Validate(username));

    [Fact]
    public void Normalize_TrimsAndLowercases()
        => Assert.Equal("ravi.k", UsernamePolicy.Normalize("  Ravi.K "));
}

public class UsernameContractTests
{
    // The same defaults PostAsJsonAsync / PatchAsJsonAsync use.
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void LoginRequest_SendsUsernameAndPasswordOnly()
        => Assert.Equal("""{"username":"ravi","password":"x"}""",
            JsonSerializer.Serialize(new LoginRequest { Username = "ravi", Password = "x" }, Web));

    [Fact]
    public void UserUpdate_BlankEmailIsSentSoItClears()
    {
        var json = JsonSerializer.Serialize(new UserUpdateRequest { Username = "ravi", Email = "" }, Web);
        Assert.Contains("\"email\":\"\"", json);
        Assert.Contains("\"username\":\"ravi\"", json);
    }

    [Fact]
    public void UserUpdate_UnsetUsernameAndEmailAreOmitted()
    {
        var json = JsonSerializer.Serialize(new UserUpdateRequest { Name = "Ravi" }, Web);
        Assert.DoesNotContain("email", json);
        Assert.DoesNotContain("username", json);
    }

    [Fact]
    public void UserCreate_OmitsUnsetEmail()
        => Assert.DoesNotContain("email",
            JsonSerializer.Serialize(new UserCreateRequest { Username = "ravi" }, Web));

    [Fact]
    public void UserRef_Display_FallsBackToUsername()
    {
        var user = JsonSerializer.Deserialize<UserRef>("""{"_id":"1","name":"","username":"ravi"}""", Web)!;
        Assert.Equal("ravi", user.Display);
    }

    [Fact]
    public void AuditActor_Display_FallsBackToUsername()
        => Assert.Equal("ravi", new AuditActor { Username = "ravi" }.Display);
}
