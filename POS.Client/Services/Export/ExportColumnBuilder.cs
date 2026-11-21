namespace POS.Client.Services.Export;

/// <summary>
/// Entry point of the fluent column builder:
/// <c>ExportColumnBuilder.For&lt;SaleInvoice&gt;().Text("Bill No", r =&gt; r.BillNo).Currency("Total", r =&gt; r.GrandTotal, ExportTotal.Sum).Build()</c>
/// (Not named "ExportColumns" because that is the IExportableList property name.)
/// </summary>
public static class ExportColumnBuilder
{
    public static ExportColumnBuilder<T> For<T>() => new();
}

public sealed class ExportColumnBuilder<T>
{
    private readonly List<ExportColumn> _columns = new();

    public ExportColumnBuilder<T> Add(string header, Func<T, object?> value, ExportCellKind kind,
        ExportTotal total = ExportTotal.None, double widthHint = 0)
    {
        _columns.Add(new ExportColumn(header, row => value((T)row), kind, total, widthHint));
        return this;
    }

    public ExportColumnBuilder<T> Text(string header, Func<T, string?> value, double widthHint = 0) =>
        Add(header, r => value(r), ExportCellKind.Text, ExportTotal.None, widthHint);

    public ExportColumnBuilder<T> Integer(string header, Func<T, object?> value, ExportTotal total = ExportTotal.None) =>
        Add(header, value, ExportCellKind.Integer, total);

    public ExportColumnBuilder<T> Decimal(string header, Func<T, object?> value, ExportTotal total = ExportTotal.None) =>
        Add(header, value, ExportCellKind.Decimal, total);

    public ExportColumnBuilder<T> Currency(string header, Func<T, object?> value, ExportTotal total = ExportTotal.None) =>
        Add(header, value, ExportCellKind.Currency, total);

    public ExportColumnBuilder<T> Percent(string header, Func<T, object?> value) =>
        Add(header, value, ExportCellKind.Percent);

    public ExportColumnBuilder<T> Date(string header, Func<T, DateTime?> value) =>
        Add(header, r => value(r), ExportCellKind.Date);

    public ExportColumnBuilder<T> DateTime(string header, Func<T, DateTime?> value) =>
        Add(header, r => value(r), ExportCellKind.DateTime);

    public ExportColumnBuilder<T> Boolean(string header, Func<T, bool?> value) =>
        Add(header, r => value(r), ExportCellKind.Boolean);

    public IReadOnlyList<ExportColumn> Build() => _columns.ToArray();
}
