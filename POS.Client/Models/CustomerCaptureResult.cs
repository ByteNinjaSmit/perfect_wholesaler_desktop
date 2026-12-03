namespace POS.Client.Models;

/// <summary>Customer captured by <see cref="Views.Sales.CustomerCaptureDialog"/> (name + 10-digit mobile).</summary>
public class CustomerCaptureResult
{
    public string Name   { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
}

/// <summary>What a <see cref="Views.Sales.CustomerCaptureDialog"/> asks for and why.</summary>
public class CustomerCaptureRequest
{
    public string  Title         { get; set; } = "Customer Details";
    public string  Caption       { get; set; } = string.Empty;
    public decimal Amount        { get; set; }
    public string  Hint          { get; set; } = string.Empty;
    public string  ConfirmText   { get; set; } = "Confirm";
    public string? PrefillName   { get; set; }
    public string? PrefillMobile { get; set; }
}
