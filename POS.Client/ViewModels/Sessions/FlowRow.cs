using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.Sessions;

public enum FlowRowKind { Opening, Line, Expected }

/// <summary>One row of the money flow table: the opening cash, one movement or the expected cash.</summary>
public sealed class FlowRow
{
    private const string TimeFormat = "dd-MMM hh:mm tt";
    public const string OpeningType = "Opening cash";
    public const string CorrectionMark = "Correction";
    public const string SupersededMark = "Changed later";

    public FlowRowKind Kind { get; init; } = FlowRowKind.Line;
    public DateTime? At { get; init; }
    public string Type { get; init; } = string.Empty;
    public string RefNo { get; init; } = string.Empty;
    public string Party { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public string By { get; init; } = string.Empty;
    public decimal? MoneyIn { get; init; }
    public decimal? MoneyOut { get; init; }
    public decimal? Balance { get; init; }
    public bool IsCorrection { get; init; }
    public bool IsSuperseded { get; init; }

    public bool IsSummary => Kind != FlowRowKind.Line;
    public string TimeText => At?.ToString(TimeFormat) ?? string.Empty;
    public string TypeText => Type
        + (IsCorrection ? $"\n{CorrectionMark}" : string.Empty)
        + (IsSuperseded ? $"\n{SupersededMark}" : string.Empty);
    public string InText => MoneyIn is { } amount ? SessionMoney.Full(amount) : string.Empty;
    public string OutText => MoneyOut is { } amount ? SessionMoney.Full(amount) : string.Empty;
    public string BalanceText => SessionMoney.Full(Balance);

    public static FlowRow Of(FlowLine line) => new()
    {
        At = line.At,
        Type = string.IsNullOrWhiteSpace(line.TypeLabel) ? CashEnums.SourceLabel(line.Source) : line.TypeLabel,
        RefNo = line.TxnNo ?? string.Empty,
        Party = line.Party ?? string.Empty,
        Note = line.Note ?? string.Empty,
        By = line.CreatedByName,
        MoneyIn = line.Received != 0 ? line.Received : null,
        MoneyOut = line.Paid != 0 ? line.Paid : null,
        Balance = line.Running,
        IsCorrection = line.IsCorrection,
        IsSuperseded = line.Superseded,
    };
}
