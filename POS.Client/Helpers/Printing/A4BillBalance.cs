using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Constants;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Common.Printing;

namespace POS.Client.Helpers.Printing;

/// <summary>Looks up the party's balance for a bill on screen and holds printing until the answer is in.</summary>
public static class A4BillBalance
{
    /// <summary>Where the lookup comes from; tests supply their own.</summary>
    public static Func<IBillBalanceService?> Service { get; set; } = () => App.ServiceProvider?.GetService<IBillBalanceService>();

    /// <summary>
    /// Adds the balance rows to the sheet. Both are left off (never printed as zero) when there is no
    /// answer, and the screen says why. No document id (test prints) = nothing to look up.
    /// </summary>
    public static async Task ApplyAsync(A4BillDocument document, string documentKey, string documentId)
    {
        var docType = BillBalanceConstants.DocType(documentKey);
        if (docType == null || string.IsNullOrWhiteSpace(documentId) || document.Model == null || Service() is not { } service) return;

        var balance = await service.GetAsync(docType, documentId);
        if (!balance.Available)
        {
            document.ShowNotice(BillBalanceConstants.Notice(balance.Reason));
            return;
        }
        if (A4BillMath.WithBalance(document.Model, balance.PreviousBalance, balance.Outstanding) is { } complete)
        {
            document.Show(complete);
            return;
        }
        System.Diagnostics.Trace.TraceWarning(
            $"A4 bill {document.Model.InvoiceNo}: balance {balance.PreviousBalance} -> {balance.Outstanding} does not match the bill's {document.Model.Balance}.");
        document.ShowNotice(BillBalanceConstants.Notice(BillBalanceConstants.ReasonMismatch));
    }

    /// <summary>Runs <paramref name="action"/> once the window is loaded, <paramref name="ready"/> has finished and layout is idle.</summary>
    public static void AfterLoaded(Window window, Task ready, Action action)
        => window.Loaded += async (_, _) =>
        {
            await ready;
            _ = window.Dispatcher.BeginInvoke(action, DispatcherPriority.ApplicationIdle);
        };
}
