namespace POS.Client.Helpers;

public static class AmountToWords
{
    private static readonly string[] Ones =
        ["", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
         "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
         "Seventeen", "Eighteen", "Nineteen"];

    private static readonly string[] Tens =
        ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

    public static string Convert(decimal amount)
    {
        var rupees = (long)Math.Floor(amount);
        var paise  = (int)Math.Round((amount - rupees) * 100);

        var words = ConvertInteger(rupees);
        if (string.IsNullOrEmpty(words)) words = "Zero";

        var result = $"{words} Rupees";
        if (paise > 0) result += $" and {ConvertInteger(paise)} Paise";
        result += " Only";
        return result;
    }

    private static string ConvertInteger(long n)
    {
        if (n == 0) return string.Empty;
        if (n < 20) return Ones[n];
        if (n < 100) return Tens[n / 10] + (n % 10 > 0 ? " " + Ones[n % 10] : "");
        if (n < 1_000) return Ones[n / 100] + " Hundred" + (n % 100 > 0 ? " " + ConvertInteger(n % 100) : "");
        if (n < 1_00_000) return ConvertInteger(n / 1_000) + " Thousand" + (n % 1_000 > 0 ? " " + ConvertInteger(n % 1_000) : "");
        if (n < 1_00_00_000) return ConvertInteger(n / 1_00_000) + " Lakh" + (n % 1_00_000 > 0 ? " " + ConvertInteger(n % 1_00_000) : "");
        return ConvertInteger(n / 1_00_00_000) + " Crore" + (n % 1_00_00_000 > 0 ? " " + ConvertInteger(n % 1_00_00_000) : "");
    }
}
