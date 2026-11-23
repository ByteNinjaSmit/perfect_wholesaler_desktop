using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Cash;

public class DenominationTests
{
    [Fact]
    public void ComputeTotal_SumsNotes500To10AndCoins()
    {
        var d = new Denomination { Notes500 = 2, Notes200 = 1, Notes100 = 3, Notes50 = 1, Notes20 = 2, Notes10 = 5, Coins = 37m };
        Assert.Equal(1677m, d.ComputeTotal());
    }

    [Fact]
    public void Deserialize_IgnoresLegacyNotes2000FromOldServer()
    {
        const string json = """{"notes2000":3,"notes500":1,"notes200":0,"notes100":0,"notes50":0,"notes20":0,"notes10":0,"coins":10,"total":6510}""";
        var d = JsonSerializer.Deserialize<Denomination>(json)!;
        Assert.Equal(510m, d.ComputeTotal());
        Assert.Equal(6510m, d.Total); // stored historical total stays as the server reported it
    }

    [Fact]
    public void Payload_DoesNotSerializeNotes2000()
    {
        var json = JsonSerializer.Serialize(new DenominationPayload { Notes500 = 1 });
        Assert.DoesNotContain("notes2000", json);
        Assert.Contains("\"notes500\":1", json);
    }
}
