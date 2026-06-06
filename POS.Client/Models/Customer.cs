namespace POS.Client.Models;

public class Customer
{
    public int Id { get; set; }
    public string EnglishName { get; set; } = string.Empty;
    public string MarathiName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Aadhar { get; set; } = string.Empty;
    public string Gstin { get; set; } = string.Empty;
    public decimal PendingAmount { get; set; }
    public bool IsActive { get; set; } = true;
}
