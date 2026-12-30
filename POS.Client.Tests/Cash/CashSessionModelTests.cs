using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;
using static POS.Client.Tests.Cash.CashSessionTestData;

namespace POS.Client.Tests.Cash;

public class CashSessionModelTests
{
    [Fact]
    public void The_flow_contract_is_read()
    {
        var flow = Read<ApiResponse<CashSessionFlow>>("""
        { "success": true, "data": {
          "session": { "_id": "s1", "storeId": { "_id": "st1", "name": "Sangamner" }, "status": "open",
            "openedAt": "2026-12-30T03:42:00.000Z", "closedAt": null, "openedBy": { "_id": "u1", "name": "Ramesh" },
            "closedBy": null, "notes": "", "openingDenomination": { "notes500": 2, "total": 1000 }, "closingDenomination": null },
          "linkedAccount": { "_id": "a1", "name": "Cash in Hand", "type": "cash", "currentBalance": 6400, "isSystem": true },
          "totals": { "opening": 1000, "cashIn": 5400, "cashOut": 0, "expected": 6400, "counted": null, "difference": null, "bookBalance": 6400 },
          "groups": [ { "key": "sale", "label": "Cash sales", "direction": "in", "count": 12, "amount": 5400 } ],
          "lines": [ { "_id": "l1", "at": "2026-12-30T04:00:00.000Z", "source": "sale", "typeLabel": "Cash sales", "txnNo": "124",
            "party": "Walk-in", "note": "", "received": 5400, "paid": 0, "running": 6400, "isCorrection": false,
            "superseded": false, "createdBy": "Ramesh" } ],
          "linesAvailable": true, "truncated": false,
          "checks": [ { "code": "BOOK_MATCH", "level": "warn", "title": "Books", "detail": "d", "amount": 10,
            "items": [ { "refNo": "124", "party": "Walk-in", "amount": 10, "at": "2026-12-30T04:00:00.000Z" } ] } ]
        } }
        """).Data!;

        Assert.Equal(("Sangamner", true, "Ramesh"), (flow.Session!.StoreName, flow.Session.IsOpen, flow.Session.OpenedByName));
        Assert.Equal((1000m, 5400m, 0m, 6400m, 6400m),
            (flow.Totals.Opening, flow.Totals.CashIn, flow.Totals.CashOut, flow.Totals.Expected, flow.Totals.BookBalance));
        Assert.Null(flow.Totals.Counted);
        var line = Assert.Single(flow.Lines);
        Assert.Equal((5400m, 6400m, "Ramesh", DateTimeKind.Local),
            (line.Received, line.Running, line.CreatedByName, line.At!.Value.Kind));
        Assert.Equal(12, Assert.Single(flow.Groups).Count);
        Assert.True(Assert.Single(flow.Checks).IsWarning);
        Assert.Equal("124", flow.Checks[0].Items[0].RefNo);
    }

    [Fact]
    public void A_reply_with_missing_fields_leaves_figures_unknown_not_zero()
    {
        var flow = Read<CashSessionFlow>("""{ "session": { "_id": "s1", "status": "open" }, "totals": { "opening": 100 } }""");

        var items = SessionFigures.FromTotals(flow.Totals, isOpen: true).Items();

        Assert.Equal("₹ 100.00", items[0].Value);
        Assert.All(items.Skip(1), i => Assert.Equal(SessionMoney.NotAvailable, i.Value));
        Assert.True(flow.LinesAvailable);
        Assert.Empty(flow.Lines);
    }

    [Fact]
    public void A_row_whose_figures_are_unavailable_says_so()
    {
        var row = Read<CashSession>("""
            { "_id": "s1", "status": "open", "openingCash": 500, "expectedUnavailable": true,
              "summary": { "cashSales": 0 } }
            """);

        Assert.Equal((SessionMoney.NotAvailable, SessionMoney.NotAvailable, SessionMoney.NotAvailable),
            (row.ExpectedDisplay, row.CashInDisplay, row.CashOutDisplay));
        Assert.Equal((SessionMoney.Blank, SessionMoney.Blank), (row.CountedDisplay, row.DifferenceLabel));
    }

    [Fact]
    public void Rows_show_paise_only_when_there_are_some()
    {
        var row = Read<CashSession>("""
            { "status": "closed", "openingCash": 125000, "cashIn": 1250.5, "cashOut": 0, "expectedClosingCash": 126250.5,
              "actualClosingCash": 126250, "difference": -0.5, "openedBy": "665f1c2a9b1e4a0012345678" }
            """);

        Assert.Equal(("₹ 1,25,000", "₹ 1,250.50", "₹ 0", "₹ 1,26,250.50", "₹ 1,26,250"),
            (row.OpeningDisplay, row.CashInDisplay, row.CashOutDisplay, row.ExpectedDisplay, row.CountedDisplay));
        Assert.Equal("Short ₹ 0.50", row.DifferenceLabel);
        Assert.Equal(SessionMoney.Blank, row.ClosedByName);
    }

    [Fact]
    public void A_closed_session_of_an_older_server_takes_cash_in_and_out_from_its_summary()
    {
        var row = Read<CashSession>("""
            { "status": "closed", "summary": { "cashSales": 100, "cashReceived": 20, "cashToOnlineIn": 5,
              "cashExpenses": 10, "cashGiven": 3, "onlineToCashIn": 2, "salaryPaid": 1 } }
            """);

        Assert.Equal((125m, 16m), (row.CashInValue, row.CashOutValue));
    }
}
