using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Views.Cash;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The "Account belongs to" picker of the add / edit window, loaded off screen.</summary>
public class AccountWindowOwnerTests
{
    // Window.Show runs every queued binding of the app, also those of views other tests built with null services.
    // Draining first (and pumping from the test thread) sends their failures to the host's handler, not to this test.
    private static (AccountWindow Window, ComboBox Owner, TextBlock Hint, Button Save) Open(
        bool headOffice, AccountOwnerOption? filter, Account? existing)
    {
        AccountWindow window = null!;
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = new AccountWindow(
                new FakeCashBankService(),
                new FakeStoreService { OnGetAll = _ => Task.FromResult(new List<Store> { new() { Id = "s1", Name = "Sangamner" } }) },
                new FakeWarehouseService { OnGet = _ => Task.FromResult<Warehouse?>(new Warehouse { Id = "w1", Name = "Godown" }) },
                headOffice, headOffice ? null : "s1", filter, existing)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false,
            };
            window.Show();
        });
        // Loaded is queued on the dispatcher: pump it so the owner list is there before asserting.
        WpfStaHost.Drain();

        (AccountWindow, ComboBox, TextBlock, Button) controls = default;
        WpfStaHost.Run(() => controls = (window, (ComboBox)window.FindName("OwnerCombo"),
            (TextBlock)window.FindName("OwnerHint"), (Button)window.FindName("SaveBtn")));
        return controls;
    }

    [Fact]
    public void Head_office_picks_the_owner_with_the_current_filter_preselected()
    {
        var (window, owner, hint, save) = Open(true, AccountOwnerOption.ForWarehouse("w1", "Godown"), null);
        WpfStaHost.Run(() =>
        {
            Assert.Equal(new[] { "Central (Head Office)", "Godown", "Sangamner" },
                owner.Items.Cast<AccountOwnerOption>().Select(o => o.Name));
            Assert.Equal("Godown", ((AccountOwnerOption)owner.SelectedItem).Name);
            Assert.Equal(Visibility.Visible, hint.Visibility);
            Assert.True(save.IsEnabled);

            owner.SelectedIndex = 2;
            Assert.Equal(Visibility.Collapsed, hint.Visibility);
            window.Close();
        });
    }

    [Fact]
    public void Editing_preselects_the_accounts_owner_and_the_system_drawer_cannot_move()
    {
        var drawer = new Account { Id = "a1", Type = "cash", Name = "Cash in Hand", IsSystem = true };
        var (window, owner, _, _) = Open(true, AccountOwnerOption.ForStore("s1", "Sangamner"), drawer);
        WpfStaHost.Run(() =>
        {
            Assert.Equal("Central (Head Office)", ((AccountOwnerOption)owner.SelectedItem).Name);
            Assert.False(owner.IsEnabled);
            window.Close();
        });
    }

    [Fact]
    public void Store_user_sees_no_owner_picker()
    {
        var (window, owner, _, save) = Open(false, null, null);
        WpfStaHost.Run(() =>
        {
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("OwnerPanel")).Visibility);
            Assert.Null(owner.ItemsSource);
            Assert.True(save.IsEnabled);
            window.Close();
        });
    }
}
