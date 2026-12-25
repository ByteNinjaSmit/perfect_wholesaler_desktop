using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Settings;

/// <summary>Permission stub: central/head-office flag plus the modules the user may act on (all actions).</summary>
internal sealed class SettingsPermissions : IPermissionService
{
    private readonly HashSet<string> _modules;

    public SettingsPermissions(bool isCentralUser, params string[] modules)
    {
        IsCentralUser = isCentralUser;
        _modules = new HashSet<string>(modules, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsSuperAdmin => false;
    public bool IsCentralUser { get; }
    public bool CanUseWarehouseModule(string module, PermissionAction action) => IsCentralUser && Can(module, action);
    public bool Can(string module, PermissionAction action) => _modules.Contains(module);
    public bool CanCreate(string module) => Can(module, PermissionAction.Create);
    public bool CanRead(string module) => Can(module, PermissionAction.Read);
    public bool CanUpdate(string module) => Can(module, PermissionAction.Update);
    public bool CanDelete(string module) => Can(module, PermissionAction.Delete);
    public bool CanExport(string module) => Can(module, PermissionAction.Export);
    public bool HasModule(string module) => _modules.Contains(module);
}

/// <summary>Store service stub: create / update return scripted results and every call is recorded.</summary>
internal sealed class SettingsStoreService : IStoreService
{
    public const string CreatedStoreId = "new1";

    public List<StoreRequest> Creates { get; } = new();
    public List<(string Id, StoreRequest Request)> Updates { get; } = new();

    public Func<StoreRequest, ApiResponse<Store>> OnCreate { get; set; } = _ =>
        new ApiResponse<Store> { Success = true, Data = new Store { Id = CreatedStoreId } };

    public Func<string, StoreRequest, ApiResponse<Store>> OnUpdate { get; set; } = (id, _) =>
        new ApiResponse<Store> { Success = true, Data = new Store { Id = id } };

    public Task<List<Store>> GetAllAsync() => Task.FromResult(new List<Store>());
    public Task<List<Store>> GetAllAsync(CancellationToken ct) => Task.FromResult(new List<Store>());
    public Task<PagedResponse<Store>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null) =>
        Task.FromResult(new PagedResponse<Store>());

    public Task<ApiResponse<Store>> CreateAsync(StoreRequest request)
    {
        Creates.Add(request);
        return Task.FromResult(OnCreate(request));
    }

    public Task<ApiResponse<Store>> UpdateAsync(string id, StoreRequest request)
    {
        Updates.Add((id, request));
        return Task.FromResult(OnUpdate(id, request));
    }

    public Task<ApiResponse<Store>> SetActiveAsync(string id, bool isActive) => throw new NotSupportedException();
}

/// <summary>Franchise service stub: only the opening-balance pair is used by the store form.</summary>
internal sealed class SettingsFranchiseService : IFranchiseSalesService
{
    public Func<string, Task<FranchiseOpeningBalance>> OnGetOpeningBalance { get; set; } =
        _ => Task.FromResult(new FranchiseOpeningBalance());

    public Func<string, FranchiseOpeningBalance, Task> OnSaveOpeningBalance { get; set; } = (_, _) => Task.CompletedTask;

    /// <summary>Every load, in call order (a store id per call).</summary>
    public List<string> LoadedStoreIds { get; } = new();

    /// <summary>Every save attempt, including the ones the stub made fail.</summary>
    public List<(string StoreId, FranchiseOpeningBalance Balance)> Saves { get; } = new();

    public Task<FranchiseOpeningBalance> GetOpeningBalanceAsync(string storeId)
    {
        LoadedStoreIds.Add(storeId);
        return OnGetOpeningBalance(storeId);
    }

    public Task SaveOpeningBalanceAsync(string storeId, FranchiseOpeningBalance balance)
    {
        Saves.Add((storeId, balance));
        return OnSaveOpeningBalance(storeId, balance);
    }

    public Task<Warehouse?> GetWarehouseAsync() => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<SaleDetail?> GetDetailAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request) => throw new NotSupportedException();
    public Task<string> GetNextBillNoAsync() => throw new NotSupportedException();
    public Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<FranchiseBranchAccountDetail> GetBranchAccountAsync(string storeId, string? financialYearId) => throw new NotSupportedException();
    public Task<FranchiseBranchStatement> GetBranchStatementAsync(string storeId, DateTime? from, DateTime? to, string? financialYearId) => throw new NotSupportedException();
    public Task<FranchiseLedger> GetLedgerAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<byte[]> DownloadLedgerPdfAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<PartyStatementWhatsAppResult> SendLedgerWhatsAppAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleBranchAsync(string storeId, SettleSaleRequest request, string? financialYearId) => throw new NotSupportedException();
}

/// <summary>User list stub: an empty list (the manager dropdown only needs it to load).</summary>
internal sealed class SettingsUserService : IUserService
{
    public Task<PagedResponse<AppUser>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null) =>
        Task.FromResult(new PagedResponse<AppUser>());

    public Task<ApiResponse<AppUser>> CreateAsync(UserCreateRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<AppUser>> UpdateAsync(string id, UserUpdateRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<bool>> DeactivateAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<bool>> ResetPasswordAsync(string id, string newPassword) => throw new NotSupportedException();
}

/// <summary>Upload stub: the opening-credit tests never upload a signature.</summary>
internal sealed class SettingsUploadService : IUploadService
{
    public Task<ApiResponse<UploadedAsset>> UploadImageAsync(string filePath, string folder) => throw new NotSupportedException();
}

public class StoreOpeningCreditTests
{
    private const string FranchiseStoreId = "f1";
    private const string OtherFranchiseStoreId = "f2";

    private sealed class Harness
    {
        public required StoreSettingsViewModel Vm { get; init; }
        public required SettingsStoreService Stores { get; init; }
        public required SettingsFranchiseService Franchise { get; init; }
    }

    /// <summary>Head office with Stores and FranchiseSales rights unless the test says otherwise.</summary>
    private static Harness Build(bool isCentral = true, params string[] modules)
    {
        if (modules.Length == 0) modules = new[] { AppModules.Stores, AppModules.FranchiseSales };
        var stores = new SettingsStoreService();
        var franchise = new SettingsFranchiseService();
        var vm = new StoreSettingsViewModel(stores, new SettingsUserService(), new SettingsUploadService(),
            new SettingsPermissions(isCentral, modules), franchise);
        return new Harness { Vm = vm, Stores = stores, Franchise = franchise };
    }

    private static Store FranchiseStore(string id = FranchiseStoreId, string name = "Pune Branch") => new()
    {
        Id = id,
        Name = name,
        StoreType = "franchise",
        IsActive = true,
    };

    private static FranchiseOpeningBalance Balance(decimal amount, string? asOf = "2026-12-01", string? note = null) =>
        new() { Amount = amount, AsOf = asOf, Note = note };

    private static void FillNewFranchise(StoreSettingsViewModel vm, string openingCreditText)
    {
        vm.Name = "Alpha Branch";
        vm.IsFranchise = true;
        vm.OpeningCreditText = openingCreditText;
    }

    [Fact]
    public async Task Creating_a_franchise_with_an_amount_creates_the_store_once_then_saves_the_credit_for_the_new_id()
    {
        var h = Build();
        FillNewFranchise(h.Vm, "500");

        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Creates);
        Assert.Empty(h.Stores.Updates);
        var save = Assert.Single(h.Franchise.Saves);
        Assert.Equal(SettingsStoreService.CreatedStoreId, save.StoreId);
        Assert.Equal(500m, save.Balance.Amount);
        Assert.False(h.Vm.HasError);
    }

    [Fact]
    public async Task Creating_a_franchise_with_an_empty_amount_never_saves_a_credit()
    {
        var h = Build();
        FillNewFranchise(h.Vm, string.Empty);

        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Creates);
        Assert.Empty(h.Franchise.Saves);
    }

    [Fact]
    public async Task Editing_with_nothing_changed_saves_the_store_but_not_the_credit()
    {
        var h = Build();
        h.Franchise.OnGetOpeningBalance = _ => Task.FromResult(Balance(300m, "2026-12-01", "Old dues"));
        h.Vm.EditStore(FranchiseStore());

        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Updates);
        Assert.Equal(FranchiseStoreId, h.Stores.Updates[0].Id);
        Assert.Empty(h.Franchise.Saves);
    }

    [Fact]
    public async Task Editing_with_a_changed_amount_saves_the_credit_once_and_keeps_the_stored_note()
    {
        var h = Build();
        h.Franchise.OnGetOpeningBalance = _ => Task.FromResult(Balance(300m, "2026-12-01", "Old dues"));
        h.Vm.EditStore(FranchiseStore());
        h.Vm.OpeningCreditText = "350";

        await h.Vm.SaveAsync();

        var save = Assert.Single(h.Franchise.Saves);
        Assert.Equal(FranchiseStoreId, save.StoreId);
        Assert.Equal(350m, save.Balance.Amount);
        Assert.Equal("Old dues", save.Balance.Note);
        Assert.Equal("2026-12-01", save.Balance.AsOf);
    }

    [Fact]
    public async Task When_loading_the_credit_fails_fields_are_disabled_and_saving_the_store_never_saves_a_credit()
    {
        var h = Build();
        h.Franchise.OnGetOpeningBalance = _ => Task.FromException<FranchiseOpeningBalance>(new InvalidOperationException("server down"));
        h.Vm.EditStore(FranchiseStore());

        Assert.False(h.Vm.IsOpeningCreditEnabled);
        Assert.Equal(StoreSettingsViewModel.CreditLoadFailedText, h.Vm.OpeningCreditNotice);

        // Even a typed value must not reach the server while the stored balance is unknown.
        h.Vm.OpeningCreditText = "999";
        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Updates);
        Assert.Empty(h.Franchise.Saves);
    }

    [Fact]
    public async Task An_advance_is_disabled_and_never_saved()
    {
        var h = Build();
        h.Franchise.OnGetOpeningBalance = _ => Task.FromResult(Balance(-200m));
        h.Vm.EditStore(FranchiseStore());

        Assert.False(h.Vm.IsOpeningCreditEnabled);
        Assert.StartsWith("Advance ", h.Vm.OpeningCreditNotice);
        Assert.Equal(string.Empty, h.Vm.OpeningCreditText);

        h.Vm.OpeningCreditText = "100";
        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Updates);
        Assert.Empty(h.Franchise.Saves);
    }

    [Fact]
    public async Task When_the_store_is_created_but_the_credit_save_fails_the_form_stays_on_the_new_store_and_save_again_updates_it()
    {
        var h = Build();
        var attempts = 0;
        h.Franchise.OnSaveOpeningBalance = (_, _) =>
            ++attempts == 1
                ? Task.FromException(new InvalidOperationException("boom"))
                : Task.CompletedTask;
        FillNewFranchise(h.Vm, "500");

        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Creates);
        Assert.True(h.Vm.IsEditing);
        Assert.Equal(SettingsStoreService.CreatedStoreId, h.Vm.EditingId);
        Assert.True(h.Vm.HasError);
        Assert.StartsWith(StoreSettingsViewModel.CreditNotSavedPrefix, h.Vm.ErrorMessage);
        Assert.Contains("boom", h.Vm.ErrorMessage);

        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Creates);
        var update = Assert.Single(h.Stores.Updates);
        Assert.Equal(SettingsStoreService.CreatedStoreId, update.Id);
        Assert.Equal(2, h.Franchise.Saves.Count);
        Assert.All(h.Franchise.Saves, s => Assert.Equal(SettingsStoreService.CreatedStoreId, s.StoreId));
        Assert.Equal(500m, h.Franchise.Saves[1].Balance.Amount);
        Assert.False(h.Vm.HasError);
    }

    [Fact]
    public async Task A_slow_credit_load_for_one_store_does_not_fill_the_form_after_another_store_was_opened()
    {
        var h = Build();
        var slowLoad = new TaskCompletionSource<FranchiseOpeningBalance>();
        h.Franchise.OnGetOpeningBalance = id => id == FranchiseStoreId
            ? slowLoad.Task
            : Task.FromResult(Balance(900m, "2026-11-01"));

        h.Vm.EditStore(FranchiseStore(FranchiseStoreId, "Pune Branch"));
        h.Vm.EditStore(FranchiseStore(OtherFranchiseStoreId, "Nashik Branch"));

        Assert.Equal("900.00", h.Vm.OpeningCreditText);

        // The first store's answer arrives late, after the form has moved on.
        slowLoad.SetResult(Balance(111m, "2026-10-01"));
        await slowLoad.Task;

        Assert.Equal("900.00", h.Vm.OpeningCreditText);
        Assert.Equal(new DateTime(2026, 11, 1), h.Vm.OpeningCreditDate);
        Assert.Equal(OtherFranchiseStoreId, h.Vm.EditingId);
        Assert.Equal(string.Empty, h.Vm.OpeningCreditNotice);
    }

    [Theory]
    [InlineData("12.345")]
    [InlineData("abc")]
    [InlineData("-5")]
    public async Task An_invalid_amount_saves_nothing_not_even_the_store(string amountText)
    {
        var h = Build();
        FillNewFranchise(h.Vm, amountText);

        await h.Vm.SaveAsync();

        Assert.True(h.Vm.HasError);
        Assert.Empty(h.Stores.Creates);
        Assert.Empty(h.Stores.Updates);
        Assert.Empty(h.Franchise.Saves);
    }

    [Fact]
    public void Opening_credit_is_shown_only_to_a_central_user_with_franchise_sales_update()
    {
        var withoutFranchiseSales = Build(isCentral: true, AppModules.Stores);
        withoutFranchiseSales.Vm.IsFranchise = true;
        Assert.False(withoutFranchiseSales.Vm.ShowOpeningCredit);

        var storeUser = Build(isCentral: false, AppModules.Stores, AppModules.FranchiseSales);
        storeUser.Vm.IsFranchise = true;
        Assert.False(storeUser.Vm.ShowOpeningCredit);

        var headOffice = Build(isCentral: true, AppModules.Stores, AppModules.FranchiseSales);
        headOffice.Vm.IsFranchise = true;
        Assert.True(headOffice.Vm.ShowOpeningCredit);
    }

    [Fact]
    public async Task Unticking_franchise_changes_nothing_about_the_stored_balance()
    {
        var h = Build();
        FillNewFranchise(h.Vm, "500");
        h.Vm.IsFranchise = false;

        Assert.False(h.Vm.ShowOpeningCredit);
        await h.Vm.SaveAsync();

        Assert.Single(h.Stores.Creates);
        Assert.Empty(h.Franchise.Saves);
    }
}
