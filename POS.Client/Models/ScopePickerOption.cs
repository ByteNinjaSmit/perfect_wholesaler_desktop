namespace POS.Client.Models;

/// <summary>What one entry of the single scope picker stands for.</summary>
public enum ScopePickerKind { Company, Warehouse, AllStores, Header, Store }

/// <summary>
/// One entry of the reusable scope picker: an aggregate scope (company / warehouse /
/// all stores), a non-selectable group header, or one store.
/// </summary>
public sealed class ScopePickerOption
{
    public ScopePickerKind Kind { get; init; }
    public string Label { get; init; } = string.Empty;
    /// <summary>Server scope value (see <c>ReportScopes</c>); empty for a header.</summary>
    public string ScopeValue { get; init; } = string.Empty;
    /// <summary>Store id for <see cref="ScopePickerKind.Store"/> options; null otherwise.</summary>
    public string? StoreId { get; init; }

    public bool IsSelectable => Kind != ScopePickerKind.Header;
    public bool IsHeader => Kind == ScopePickerKind.Header;
    public bool IsStore => Kind == ScopePickerKind.Store;

    public override string ToString() => Label;
}
