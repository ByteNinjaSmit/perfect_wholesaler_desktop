using System.Globalization;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Audit;

public class AuditValueFormatterTests
{
    private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NullOrEmpty_IsDash(string? value)
        => Assert.Equal(AuditValueFormatter.EmptyText, AuditValueFormatter.Format(value));

    [Fact]
    public void JsonNull_IsDash()
        => Assert.Equal(AuditValueFormatter.EmptyText, AuditValueFormatter.Format(Json("null")));

    [Fact]
    public void StringifiedRef_ShowsName()
        => Assert.Equal("Manager", AuditValueFormatter.Format("{\"id\":\"6ae0aabbccddeeff00112233\",\"name\":\"Manager\"}"));

    [Fact]
    public void RefObject_WithRefNo_AppendsIt()
        => Assert.Equal("Sale (SAL/26-27/0001)", AuditValueFormatter.Format(Json("{\"label\":\"Sale\",\"refNo\":\"SAL/26-27/0001\"}")));

    [Fact]
    public void RefObject_BillNoAndUsernameAreNames()
    {
        Assert.Equal("B-101", AuditValueFormatter.Format(Json("{\"_id\":\"6ae0aabbccddeeff00112233\",\"billNo\":\"B-101\"}")));
        Assert.Equal("ravi", AuditValueFormatter.Format(Json("{\"username\":\"ravi\"}")));
    }

    [Fact]
    public void IdOnlyObject_IsShortId()
        => Assert.Equal("…112233", AuditValueFormatter.Format(Json("{\"_id\":\"6ae0aabbccddeeff00112233\"}")));

    [Fact]
    public void PlainObject_IsKeyValueLines()
    {
        var text = AuditValueFormatter.Format(Json("{\"retailRate\":120,\"isActive\":true}"));
        Assert.Equal("Retail rate: 120\nActive: Yes", text);
    }

    [Fact]
    public void NestedObject_IsIndented()
    {
        var text = AuditValueFormatter.Format(Json("{\"address\":{\"city\":\"Pune\",\"pin\":411001}}"));
        Assert.Equal("Address:\n  City: Pune\n  Pin: 411001", text);
    }

    [Fact]
    public void DeepObject_StopsAtMaxDepth()
    {
        var text = AuditValueFormatter.Format(Json("{\"a\":{\"b\":{\"c\":{\"d\":1}}}}"));
        Assert.Contains("{…}", text);
        Assert.DoesNotContain("\"", text);
    }

    [Fact]
    public void Array_IsBulletPerItem()
        => Assert.Equal("• Cash\n• UPI", AuditValueFormatter.Format(Json("[\"Cash\",\"UPI\"]")));

    [Fact]
    public void EmptyArray_IsDash()
        => Assert.Equal(AuditValueFormatter.EmptyText, AuditValueFormatter.Format(Json("[]")));

    [Fact]
    public void LegacyInspectText_WithName_ShowsName()
    {
        const string legacy = "{\n  _id: new ObjectId('6ae0aabbccddeeff00112233'),\n  name: 'Cashier',\n  isSystem: false\n}";
        Assert.Equal("Cashier", AuditValueFormatter.Format(legacy));
    }

    [Fact]
    public void LegacyInspectText_WithoutName_ShowsShortId()
    {
        const string legacy = "{ _id: new ObjectId('6ae0aabbccddeeff00445566'), isActive: true }";
        var text = AuditValueFormatter.Format(legacy);
        Assert.Equal("…445566", text);
        Assert.DoesNotContain("ObjectId", text);
    }

    [Fact]
    public void BareObjectId_IsShortId_RawKeepsFullId()
    {
        const string id = "6ae0aabbccddeeff00112233";
        Assert.Equal("…112233", AuditValueFormatter.Format(id));
        Assert.Equal(id, AuditValueFormatter.Raw(Json($"\"{id}\"")));
    }

    [Fact]
    public void IsoDateTime_IsLocalFormatted()
    {
        const string iso = "2026-11-21T09:00:00.000Z";
        var expected = DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture)
            .ToLocalTime().ToString(AuditValueFormatter.DateTimeFormat, CultureInfo.InvariantCulture);
        Assert.Equal(expected, AuditValueFormatter.Format(iso));
    }

    [Fact]
    public void Booleans_AreYesNo_NumbersAsIs()
    {
        Assert.Equal("Yes", AuditValueFormatter.Format(Json("true")));
        Assert.Equal("No", AuditValueFormatter.Format(false));
        Assert.Equal("135.5", AuditValueFormatter.Format(Json("135.5")));
        Assert.Equal("120", AuditValueFormatter.Format(120));
    }

    [Fact]
    public void PlainText_IsUnchanged_RedactionKept()
    {
        Assert.Equal("Walk-in customer", AuditValueFormatter.Format("Walk-in customer"));
        Assert.Equal("***", AuditValueFormatter.Format("***"));
    }

    [Fact]
    public void FormatMeta_HumanizesKeysAndValues()
    {
        var meta = new Dictionary<string, object>
        {
            ["billCount"] = Json("3"),
            ["storeId"] = Json("\"6ae0aabbccddeeff00112233\""),
            ["__v"] = Json("0"),
        };
        var rows = AuditValueFormatter.FormatMeta(meta);

        Assert.Equal(2, rows.Count);
        Assert.Equal(new KeyValuePair<string, string>("Bill count", "3"), rows[0]);
        Assert.Equal(new KeyValuePair<string, string>("Store", "…112233"), rows[1]);
        Assert.Empty(AuditValueFormatter.FormatMeta(null));
    }

    [Fact]
    public void RoleChange_ReadsAsNames_AndFieldLabelIsRole()
    {
        var change = new AuditChange
        {
            Field = "roleId",
            Before = Json("\"{\\\"id\\\":\\\"6ae0aabbccddeeff00000001\\\",\\\"name\\\":\\\"Cashier\\\"}\""),
            After = Json("\"{\\\"id\\\":\\\"6ae0aabbccddeeff00000002\\\",\\\"name\\\":\\\"Manager\\\"}\""),
        };

        Assert.Equal("Role", change.FieldLabel);
        Assert.Equal("Cashier", change.BeforeDisplay);
        Assert.Equal("Manager", change.AfterDisplay);
        Assert.True(change.IsModified);
    }

    [Theory]
    [InlineData("USER_ROLE_CHANGED", "User role changed")]
    [InlineData("retailRate", "Retail rate")]
    [InlineData("payment-split", "Payment split")]
    [InlineData("", "")]
    public void TextHumanizer_Humanizes(string input, string expected)
        => Assert.Equal(expected, TextHumanizer.Humanize(input));

    [Theory]
    [InlineData("roleId", "Role")]
    [InlineData("storeId", "Store")]
    [InlineData("brandId", "Brand")]
    [InlineData("wholesaleRate", "Wholesale rate")]
    public void AuditFieldLabels_MapFields(string field, string expected)
        => Assert.Equal(expected, AuditFieldLabels.For(field));

    [Fact]
    public void ListItem_ActionLabel_FallsBackToHumanizedEnum()
    {
        var item = new AuditLogListItem { Action = "USER_ROLE_CHANGED" };
        Assert.Equal("User role changed", item.ActionLabel);
        item.ActionLabel = "User role changed (meta)";
        Assert.Equal("User role changed (meta)", item.ActionLabel);
    }
}
