using System.Collections;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Reports;
using POS.Client.Views.Cash;
using POS.Client.Views.FranchiseSales;
using POS.Client.Views.Parties;
using POS.Client.Views.Products;
using POS.Client.Views.Purchase;
using POS.Client.Views.Reports;
using POS.Client.Views.SaleRefund;
using POS.Client.Views.Sales;
using POS.Client.Views.Settings;
using POS.Client.Views.Staff;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>Screens that must fit a 1280 x 720 layout: nothing in their grids is off screen or squeezed.</summary>
public class NarrowScreenLayoutTests
{
    private const double Width = 1280;
    private const double Height = 720;
    private const int Rows = 6;

    [Theory]
    [InlineData(typeof(PartyView), "Parties", null)]
    [InlineData(typeof(PurchaseView), "InvoiceItems", null)]
    [InlineData(typeof(FranchiseSalesView), "InvoiceItems", null)]
    [InlineData(typeof(PurchaseReturnView), "ReturnItems", "IsPurchaseLoaded")]
    [InlineData(typeof(SaleReturnView), "ReturnLines", "IsSaleLoaded")]
    [InlineData(typeof(SaleRefundView), "Lines", null)]
    [InlineData(typeof(UserSettingsView), "Users", null)]
    [InlineData(typeof(StaffListView), "Staff", null)]
    [InlineData(typeof(StaffSalaryView), "Rows", null)]
    [InlineData(typeof(AuditLogView), "Rows", null)]
    [InlineData(typeof(CreditStatementView), "Rows", null)]
    [InlineData(typeof(ProductView), "Products", null)]
    [InlineData(typeof(CashBankView), "Accounts", null)]
    public void Grids_At1280_DoNotScrollSideways(Type view, string list, string? loadedFlag)
    {
        using var host = Show(view, list, loadedFlag);
        host.Do(() =>
        {
            var grids = DataGridFitterTests.VisibleGrids(host).Where(g => g.Items.Count > 0).ToList();
            Assert.NotEmpty(grids);
            Assert.All(grids, grid =>
            {
                DataGridFitterTests.AssertNoHorizontalScroll(grid);
                AssertNotSqueezed(grid);
            });
        });
    }

    [Fact]
    public void PartySearchBox_At1280_KeepsItsRoom()
    {
        using var host = Show(typeof(PartyView), "Parties", null);
        host.Do(() =>
        {
            var search = (TextBox)host.Content.FindName("SearchBox");
            Assert.True(search.ActualWidth >= 150, $"search box is {search.ActualWidth:0} wide");
        });
    }

    // A grid with a star column does not scroll: it draws the other columns narrower than designed instead.
    // A vertical scroll bar may take a pixel or two from each.
    private static void AssertNotSqueezed(DataGrid grid) =>
        Assert.All(grid.Columns.Where(c => c.Visibility == Visibility.Visible && c.Width.IsAbsolute), column =>
            Assert.True(column.ActualWidth + 2 >= column.Width.Value,
                $"{column.Header}: {column.ActualWidth:0} of {column.Width.Value:0}"));

    private static FittedViewHost Show(Type viewType, string list, string? loadedFlag)
    {
        var permissions = new CreditPermissions(superAdmin: true);
        var auth = new FakeAuth(new UserInfo { Role = "super_admin", FullName = "Ramesh Kulkarni" });
        object vm = null!;
        var host = new FittedViewHost(() =>
        {
            var view = viewType.GetConstructors().Single();
            var vmCtor = view.GetParameters()[0].ParameterType.GetConstructors()
                .OrderByDescending(c => c.GetParameters().Length).First();
            vm = vmCtor.Invoke(vmCtor.GetParameters().Select(p =>
                p.ParameterType == typeof(IPermissionService) ? permissions
                : p.ParameterType == typeof(IAuthService) ? (object)auth
                : null).ToArray());
            return (FrameworkElement)view.Invoke(view.GetParameters().Select((p, i) =>
                i == 0 ? vm : p.ParameterType == typeof(IPermissionService) ? permissions : (object?)null).ToArray());
        }, Width, Height);

        host.Do(() =>
        {
            Set(vm, "IsSuperAdmin", true);
            if (loadedFlag != null) Set(vm, loadedFlag, true);
            var rows = (IList)vm.GetType().GetProperty(list)!.GetValue(vm)!;
            var rowType = rows.GetType().GetGenericArguments()[0];
            rows.Clear();
            for (var i = 0; i < Rows; i++)
            {
                var row = SampleRows.Fill(rowType, Sample);
                (row as SalaryBoardRow)?.ApplyRights(true, true);
                rows.Add(row);
            }
        });
        return host;
    }

    private static void Set(object target, string name, object value)
    {
        var property = target.GetType().GetProperty(name);
        if (property?.SetMethod != null) property.SetValue(target, value);
    }

    // Values of the size the shop really has: long names, lakh amounts, two-digit quantities.
    private static object? Sample(Type owner, string name, Type kind)
    {
        bool Has(string part) => name.Contains(part, StringComparison.Ordinal);

        if (kind == typeof(string))
            return Has("Mobile") || Has("Phone") ? "9876543210"
                : Has("Gst") ? "27ABCDE1234F1Z5"
                : Has("Email") ? "sunita.gaikwad@gmail.com"
                : Has("Store") || Has("Warehouse") || Has("Location") ? "PERFECT WHOLESALER SANGAMNER"
                : Has("Product") || Has("Item") ? "Ladies Cotton Printed Kurti Set With Dupatta XL"
                : Has("Barcode") || Has("Hsn") ? "8901234567890"
                : Has("Role") ? "Store Manager"
                : Has("Name") ? "Sunita Balasaheb Gaikwad"
                : Has("Summary") ? "Created sale bill 124 for Mahalaxmi Traders, total 12,540.00 paid by cash"
                : Has("Unit") ? "PCS"
                : Has("No") || Has("Ref") || Has("Code") ? "PR-2026-00124"
                : "Active";
        if (kind == typeof(decimal) || kind == typeof(double))
        {
            var number = Has("Qty") || Has("Quantity") || Has("Gst") || Has("Percent") ? 12m
                : Has("Rate") || Has("Mrp") || Has("Price") ? 1250m
                : 125430.50m;
            return kind == typeof(double) ? (double)number : number;
        }
        if (kind == typeof(int)) return 12;
        if (kind == typeof(DateTime)) return new DateTime(2026, 12, 30, 17, 45, 0);
        // Policy flags, so that every row button shows.
        return kind == typeof(bool) && (name.StartsWith("Can", StringComparison.Ordinal) || name == "IsActive")
            ? true : null;
    }
}
