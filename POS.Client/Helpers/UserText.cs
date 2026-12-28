using System.Text.RegularExpressions;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>Name to show for a user reference that may arrive populated, as a plain name, or as a bare id.</summary>
public static partial class UserText
{
    public const string Unknown = "—";

    public static string Of(UserRef? user)
    {
        if (user == null) return Unknown;
        if (!string.IsNullOrWhiteSpace(user.Display)) return user.Display;
        return string.IsNullOrWhiteSpace(user.Id) || ObjectId().IsMatch(user.Id) ? Unknown : user.Id;
    }

    [GeneratedRegex("^[0-9a-fA-F]{24}$")]
    private static partial Regex ObjectId();
}
