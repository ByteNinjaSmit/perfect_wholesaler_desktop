using System.Windows;
using System.Windows.Controls;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Views;
using POS.Client.ViewModels;
using POS.Client.Views.Auth;
using Xunit;

namespace POS.Client.Tests.Auth;

/// <summary>The eye button on the login screen.</summary>
public class LoginPasswordRevealTests
{
    // Starts from an empty box whatever logins this PC remembers.
    private static LoginViewModel CreateEmpty()
    {
        var updates = System.Reflection.DispatchProxy.Create<IUpdateService, DefaultValues>();
        return new LoginViewModel(null!, updates) { Username = "", Password = "", IsPasswordVisible = false };
    }

    public class DefaultValues : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args) =>
            method!.ReturnType is { IsValueType: true } type && type != typeof(void) ? Activator.CreateInstance(type) : null;
    }

    [Fact]
    public void TypedPassword_CanBeShown()
    {
        var vm = CreateEmpty();
        vm.Password = "typed";
        Assert.True(vm.CanShowPassword);
    }

    [Fact]
    public void SavedPassword_IsHiddenAndCannotBeShown_EvenAfterAnEdit()
    {
        var vm = CreateEmpty();
        vm.IsPasswordVisible = true;

        vm.FillSavedLogin("ravi", "saved-secret");
        vm.Password = "saved-secret1";

        Assert.False(vm.IsPasswordVisible);
        Assert.False(vm.CanShowPassword);
    }

    [Theory]
    [InlineData("")]    // cleared
    [InlineData("n")]   // selected and typed over
    public void ReplacingTheSavedPassword_BringsTheEyeBack(string replaced)
    {
        var vm = CreateEmpty();
        vm.FillSavedLogin("ravi", "saved-secret");
        vm.Password = replaced;
        Assert.True(vm.CanShowPassword);
    }

    [Fact]
    public void Eye_SwapsTheBoxes_AndBothKeepTheSamePassword()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var vm = CreateEmpty();
            var window = new LoginWindow(vm);
            var hidden = (PasswordBox)window.FindName("PasswordBox");
            var plain = (TextBox)window.FindName("PasswordPlainBox");

            hidden.Password = "abc";
            vm.IsPasswordVisible = true;
            Assert.Equal((Visibility.Visible, Visibility.Collapsed),
                (plain.Visibility, hidden.Visibility));

            vm.Password = "abcd";
            vm.IsPasswordVisible = false;
            Assert.Equal((Visibility.Collapsed, Visibility.Visible, "abcd"),
                (plain.Visibility, hidden.Visibility, hidden.Password));
        });
    }
}
