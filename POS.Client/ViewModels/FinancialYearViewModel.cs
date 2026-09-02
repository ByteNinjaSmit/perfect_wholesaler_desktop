using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Financial Years — read-only.
///
/// The FY follows the Indian calendar (1 April → 31 March) and rolls over
/// automatically on the server: crossing 1 April closes the previous year and
/// opens the new one. There is no manual create / open / close.
/// </summary>
public partial class FinancialYearViewModel : BaseViewModel
{
    private readonly IFinancialYearService _fyService;

    public ObservableCollection<FinancialYear> Years { get; } = new();

    public string AutoRolloverNote =>
        "Financial years advance automatically on 1 April (Indian calendar). " +
        "The current year is closed and the next one opened by the system — no action needed.";

    public FinancialYearViewModel(IFinancialYearService fyService)
    {
        _fyService = fyService;
    }

    [RelayCommand]
    public async Task InitAsync() => await LoadYearsAsync();

    private async Task LoadYearsAsync()
    {
        SetBusy(true, "Loading financial years…");
        try
        {
            var years = await _fyService.GetAllAsync();
            Years.Clear();
            foreach (var y in years.OrderByDescending(y => y.StartDate)) Years.Add(y);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
