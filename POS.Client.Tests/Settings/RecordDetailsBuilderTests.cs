using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Settings;

public class RecordDetailsBuilderTests
{
    private static readonly string[] SectionTitles = { "Store", "Address" };

    private static Store OwnStore() => new()
    {
        Id = "s1",
        Name = "Sangamner",
        StoreType = "company",
        IsActive = true,
        Contact = new EntityContact { Phone = "9000000001", Email = "shop@example.com" },
        Address = new EntityAddress { FullAddress = "Main Road", City = "Sangamner", State = "MH", Pincode = "422605" },
    };

    private static Store FranchiseStore() => new()
    {
        Id = "f1",
        Name = "Pune Branch",
        StoreType = "franchise",
        Gstin = "27ABCDE1234F1Z5",
        IsActive = true,
        Contact = new EntityContact { Phone = "9000000002", Email = "pune@example.com" },
        Address = new EntityAddress { FullAddress = "FC Road", City = "Pune", State = "MH", Pincode = "411004" },
        Manager = new PopulatedRef { Id = "u9", Name = "Asha" },
    };

    private static IEnumerable<DetailLine> AllLines(RecordDetails details) => details.Sections.SelectMany(s => s.Lines);

    private static DetailLine LineNamed(RecordDetails details, string label) =>
        AllLines(details).Single(l => l.Label == label);

    // ── Cash & Bank account ──────────────────────────────────────────

    [Fact]
    public void Bank_account_shows_its_full_details_and_balances()
    {
        var details = RecordDetailsBuilder.ForAccount(new Account
        {
            Name = "HDFC Saving", Type = "bank", BankName = "HDFC", BranchName = "Sangamner", AccountNumber = "0012345678",
            Ifsc = "HDFC0000001", CurrentBalance = 26570m, OpeningBalance = 100m, OpeningDate = new DateTime(2026, 12, 11),
        });

        Assert.Equal("HDFC Saving", details.Title);
        Assert.Equal("0012345678", LineNamed(details, "Account number").Value);
        Assert.Equal("HDFC0000001", LineNamed(details, "IFSC").Value);
        Assert.Contains("26,570", LineNamed(details, "Current balance").Value);
        Assert.Contains("100", LineNamed(details, "Opening balance").Value);
        Assert.Contains("2026", LineNamed(details, "Opening date").Value);
    }

    [Fact]
    public void Cash_account_has_no_bank_lines_and_marks_missing_opening_figures()
    {
        var details = RecordDetailsBuilder.ForAccount(new Account { Name = "Cash in Hand", Type = "cash" });

        Assert.DoesNotContain(AllLines(details), l => l.Label is "Account number" or "IFSC" or "UPI ID");
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Opening balance").Value);
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Opening date").Value);
    }

    // ── Store ────────────────────────────────────────────────────────

    [Fact]
    public void Own_store_has_no_gstin_line_and_no_credit_section()
    {
        var details = RecordDetailsBuilder.ForStore(OwnStore(), users: null, credit: null);

        Assert.Equal("Sangamner", details.Title);
        Assert.Equal(RecordDetailsBuilder.OwnStore, LineNamed(details, "Type").Value);
        Assert.DoesNotContain(AllLines(details), l => l.Label == "GSTIN");
        Assert.DoesNotContain(details.Sections, s => s.Title == RecordDetailsBuilder.CreditSectionTitle);
        Assert.Equal(SectionTitles, details.Sections.Select(s => s.Title).ToArray());
    }

    [Fact]
    public void Franchise_with_credit_shows_the_credit_figures()
    {
        var credit = new StoreCreditDetails(
            new FranchiseOpeningBalance { Amount = 500m, AsOf = "2026-12-01" },
            new FranchiseBranchTotals { Sales = 1200m, Received = 300m, Outstanding = 900m });

        var details = RecordDetailsBuilder.ForStore(FranchiseStore(), users: null, credit: credit);

        Assert.Equal(RecordDetailsBuilder.Franchise, LineNamed(details, "Type").Value);
        Assert.Equal("27ABCDE1234F1Z5", LineNamed(details, "GSTIN").Value);
        var section = Assert.Single(details.Sections, s => s.Title == RecordDetailsBuilder.CreditSectionTitle);
        Assert.Contains(section.Lines, l => l.Label == "Opening credit" && l.Value.Contains("500"));
        Assert.Contains(section.Lines, l => l.Label == "As of date" && l.Value.Contains("2026"));
        Assert.Contains(section.Lines, l => l.Label == "Sales" && l.Value.Contains("1,200"));
        Assert.Contains(section.Lines, l => l.Label == "Received" && l.Value.Contains("300"));
        Assert.Contains(section.Lines, l => l.Label == "Outstanding" && l.Value.Contains("900"));
    }

    [Fact]
    public void Advance_is_shown_as_advance_not_as_a_negative_credit()
    {
        var credit = new StoreCreditDetails(
            new FranchiseOpeningBalance { Amount = -200m, AsOf = "2026-12-01" },
            new FranchiseBranchTotals());

        var details = RecordDetailsBuilder.ForStore(FranchiseStore(), users: null, credit: credit);

        var value = Assert.Single(details.Sections, s => s.Title == RecordDetailsBuilder.CreditSectionTitle)
            .Lines.Single(l => l.Label == "Opening credit").Value;
        Assert.StartsWith("Advance ", value);
        Assert.Contains("200", value);
    }

    [Fact]
    public void Failed_credit_calls_show_could_not_load_and_the_window_still_builds()
    {
        var credit = new StoreCreditDetails(OpeningBalance: null, Totals: null);

        var details = RecordDetailsBuilder.ForStore(FranchiseStore(), users: null, credit: credit);

        var section = Assert.Single(details.Sections, s => s.Title == RecordDetailsBuilder.CreditSectionTitle);
        Assert.Equal(5, section.Lines.Count);
        Assert.All(section.Lines, l => Assert.Equal(RecordDetailsBuilder.CouldNotLoad, l.Value));
    }

    [Fact]
    public void Users_line_lists_users_with_their_role_names()
    {
        var users = new List<AppUser>
        {
            new() { Name = "Asha", Role = new PopulatedRef { Id = "r2", Name = "Store Manager" } },
            new() { Name = "Ravi" },
        };

        var details = RecordDetailsBuilder.ForStore(OwnStore(), users, credit: null);

        Assert.Equal("Asha (Store Manager)" + Environment.NewLine + "Ravi", LineNamed(details, "Users").Value);
    }

    [Fact]
    public void Users_line_is_left_out_when_the_user_list_could_not_be_loaded()
    {
        var details = RecordDetailsBuilder.ForStore(OwnStore(), users: null, credit: null);

        Assert.DoesNotContain(AllLines(details), l => l.Label == "Users");
    }

    [Fact]
    public void Empty_store_values_show_a_dash()
    {
        var store = new Store { Id = "s2", Name = "Empty Shop", StoreType = "company" };

        var details = RecordDetailsBuilder.ForStore(store, users: null, credit: null);

        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Phone").Value);
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Email").Value);
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Manager").Value);
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Address").Value);
        Assert.Equal(RecordDetailsBuilder.Empty, LineNamed(details, "Pincode").Value);
    }

    [Fact]
    public void Store_without_signature_shows_business_default_and_no_image()
    {
        var details = RecordDetailsBuilder.ForStore(OwnStore(), users: null, credit: null);

        Assert.Equal(RecordDetailsBuilder.BusinessDefaultSignature, LineNamed(details, RecordDetailsBuilder.SignatureLabel).Value);
        Assert.False(details.HasImage);
    }

    [Fact]
    public void Store_with_signature_shows_the_image_and_no_default_line()
    {
        var store = OwnStore();
        store.Signature = "https://cdn.example.com/sig.png";

        var details = RecordDetailsBuilder.ForStore(store, users: null, credit: null);

        Assert.True(details.HasImage);
        Assert.Equal("https://cdn.example.com/sig.png", details.ImageUrl);
        Assert.DoesNotContain(AllLines(details), l => l.Value == RecordDetailsBuilder.BusinessDefaultSignature);
    }

    // ── User ─────────────────────────────────────────────────────────

    [Fact]
    public void User_without_a_store_shows_central_and_never_when_never_logged_in()
    {
        var user = new AppUser { Name = "Head Office", Username = "ho", IsActive = true, Role = new PopulatedRef { Id = "r1", Name = "Owner" } };

        var details = RecordDetailsBuilder.ForUser(user, roleDescription: null);

        Assert.Equal(RecordDetailsBuilder.CentralStore, LineNamed(details, "Store").Value);
        Assert.Equal(RecordDetailsBuilder.NeverLoggedIn, LineNamed(details, "Last login").Value);
        Assert.Equal(RecordDetailsBuilder.Active, details.Subtitle);
    }

    [Fact]
    public void User_with_a_store_shows_the_store_name_and_last_login_date()
    {
        var user = new AppUser
        {
            Name = "Asha",
            Username = "asha",
            IsActive = false,
            Store = new PopulatedRef { Id = "s1", Name = "Sangamner" },
            LastLoginAt = new DateTime(2026, 12, 20, 9, 5, 0),
        };

        var details = RecordDetailsBuilder.ForUser(user, roleDescription: "Runs the counter");

        Assert.Equal("Sangamner", LineNamed(details, "Store").Value);
        Assert.Equal("20/12/2026 09:05 AM", LineNamed(details, "Last login").Value);
        Assert.Equal("Runs the counter", LineNamed(details, "Role description").Value);
        Assert.Equal(RecordDetailsBuilder.Inactive, details.Subtitle);
    }

    [Fact]
    public void User_details_never_mention_a_password()
    {
        var user = new AppUser { Name = "Asha", Username = "asha", Email = "a@example.com", Mobile = "9000000003" };

        var details = RecordDetailsBuilder.ForUser(user, roleDescription: null);

        Assert.DoesNotContain(AllLines(details), l =>
            l.Label.Contains("password", StringComparison.OrdinalIgnoreCase)
            || l.Value.Contains("password", StringComparison.OrdinalIgnoreCase));
    }

    // ── Role ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(true, false, "System role")]
    [InlineData(false, true, "Preset role")]
    [InlineData(false, false, "Custom role")]
    public void Role_subtitle_says_system_preset_or_custom(bool isSystem, bool isPreset, string expected)
    {
        var role = new Role
        {
            Name = "Manager",
            IsSystem = isSystem,
            PresetKey = isPreset ? "store_manager" : null,
        };

        Assert.Equal(expected, RecordDetailsBuilder.ForRole(role).Subtitle);
    }

    [Fact]
    public void Role_lists_granted_modules_before_ungranted_ones()
    {
        var role = new Role
        {
            Name = "Cashier",
            Permissions = new List<ModulePermission>
            {
                new() { Module = AppModules.Sales, Read = true, Create = true },
                new() { Module = AppModules.Stores, Read = false },
            },
        };

        var rows = RecordDetailsBuilder.ForRole(role).Permissions;

        Assert.Equal(ModuleCatalog.All.Count, rows.Count);
        var grantedCount = rows.Count(r => r.HasAccess);
        Assert.Equal(1, grantedCount);
        Assert.True(rows.Take(grantedCount).All(r => r.HasAccess));
        Assert.All(rows.Skip(grantedCount), r => Assert.False(r.HasAccess));

        var sales = rows.First();
        Assert.Equal(ModuleCatalog.All.First(m => m.Key == AppModules.Sales).Label, sales.Module);
        Assert.Equal("✓", sales.ReadMark);
        Assert.Equal("✓", sales.CreateMark);
        Assert.Equal(string.Empty, sales.DeleteMark);
    }

    [Fact]
    public void Role_module_missing_from_the_catalogue_shows_its_raw_key()
    {
        const string unknownKey = "legacy_module_x";
        var role = new Role
        {
            Name = "Old",
            Permissions = new List<ModulePermission> { new() { Module = unknownKey, Read = true } },
        };

        var rows = RecordDetailsBuilder.ForRole(role).Permissions;

        var row = Assert.Single(rows, r => r.Module == unknownKey);
        Assert.True(row.Read);
        Assert.Same(row, rows[0]); // granted, so listed first
    }

    [Fact]
    public void Role_summary_section_lists_one_chip_per_granted_area()
    {
        var role = new Role
        {
            Name = "Cashier",
            Permissions = new List<ModulePermission> { new() { Module = AppModules.Sales, Create = true } },
        };

        var details = RecordDetailsBuilder.ForRole(role);

        var summary = Assert.Single(details.Sections, s => s.Title == "Access summary");
        Assert.Contains(summary.Lines, l => l.Label == "Sales & Billing" && l.Value == "Create/Edit");
    }
}
