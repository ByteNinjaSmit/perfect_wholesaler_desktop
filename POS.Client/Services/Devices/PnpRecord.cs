namespace POS.Client.Services.Devices;

/// <summary>One present Plug and Play device node, as Windows describes it.</summary>
public sealed record PnpRecord(
    string InstanceId,
    string? ParentId = null,
    string? ClassName = null,
    string? Service = null,
    string? BusName = null,
    string? FriendlyName = null,
    string? Description = null);
