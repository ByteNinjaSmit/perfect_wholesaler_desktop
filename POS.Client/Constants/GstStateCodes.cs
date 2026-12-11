namespace POS.Client.Constants;

/// <summary>GST state codes (first two digits of a GSTIN) as printed in "Place Of Supply".</summary>
public static class GstStateCodes
{
    private static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
    {
        ["01"] = "Jammu and Kashmir", ["02"] = "Himachal Pradesh", ["03"] = "Punjab", ["04"] = "Chandigarh",
        ["05"] = "Uttarakhand", ["06"] = "Haryana", ["07"] = "Delhi", ["08"] = "Rajasthan",
        ["09"] = "Uttar Pradesh", ["10"] = "Bihar", ["11"] = "Sikkim", ["12"] = "Arunachal Pradesh",
        ["13"] = "Nagaland", ["14"] = "Manipur", ["15"] = "Mizoram", ["16"] = "Tripura",
        ["17"] = "Meghalaya", ["18"] = "Assam", ["19"] = "West Bengal", ["20"] = "Jharkhand",
        ["21"] = "Odisha", ["22"] = "Chhattisgarh", ["23"] = "Madhya Pradesh", ["24"] = "Gujarat",
        ["26"] = "Dadra and Nagar Haveli and Daman and Diu", ["27"] = "Maharashtra", ["29"] = "Karnataka",
        ["30"] = "Goa", ["31"] = "Lakshadweep", ["32"] = "Kerala", ["33"] = "Tamil Nadu",
        ["34"] = "Puducherry", ["35"] = "Andaman and Nicobar Islands", ["36"] = "Telangana",
        ["37"] = "Andhra Pradesh", ["38"] = "Ladakh",
    };

    /// <summary>"27-Maharashtra" for the first GSTIN that starts with a known code; empty when none does.</summary>
    public static string PlaceOfSupply(params string?[] gstins)
    {
        foreach (var gstin in gstins)
        {
            var value = gstin?.Trim() ?? string.Empty;
            if (value.Length >= 2 && Names.TryGetValue(value[..2], out var name)) return $"{value[..2]}-{name}";
        }
        return string.Empty;
    }
}
