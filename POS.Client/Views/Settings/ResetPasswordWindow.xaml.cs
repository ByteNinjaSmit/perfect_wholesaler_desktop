using System.Windows;
using System.Windows.Media;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Settings;

/// <summary>
/// Super-admin password reset for another user.
///
/// The dialog owns only input handling and the live rule checklist; the rule
/// itself lives in <see cref="PasswordPolicy"/> (shared with user creation) and
/// the server re-validates and revokes the target's sessions. Visibility of the
/// entry point is gated by IPermissionService.IsSuperAdmin in the view model.
/// </summary>
public partial class ResetPasswordWindow : Window
{
    private static readonly Brush PassBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
    private static readonly Brush FailBrush = new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E));

    private readonly IUserService _userService;
    private readonly AppUser _target;

    /// <summary>Set when the reset succeeded — the caller shows it as a status message.</summary>
    public string ResultMessage { get; private set; } = string.Empty;

    public ResetPasswordWindow(IUserService userService, AppUser target)
    {
        InitializeComponent();
        _userService = userService;
        _target = target;

        UserNameText.Text = target.Name;
        UserMetaText.Text = BuildMeta(target);

        UpdateRules();
        Loaded += (_, _) => NewPasswordBox.Focus();
    }

    private static string BuildMeta(AppUser user)
    {
        var role = string.IsNullOrWhiteSpace(user.RoleName) ? "—" : user.RoleName;
        return $"{user.Username}   •   Role: {role}   •   Store: {user.StoreName}";
    }

    // ── Current values (plain-text boxes mirror the PasswordBoxes) ─────────

    private string NewPassword =>
        ShowPasswordCheck.IsChecked == true ? NewPasswordPlain.Text : NewPasswordBox.Password;

    private string ConfirmPassword =>
        ShowPasswordCheck.IsChecked == true ? ConfirmPasswordPlain.Text : ConfirmPasswordBox.Password;

    private void SetPasswords(string value)
    {
        NewPasswordBox.Password = value;
        NewPasswordPlain.Text = value;
        ConfirmPasswordBox.Password = value;
        ConfirmPasswordPlain.Text = value;
        UpdateRules();
    }

    // ── Input events ───────────────────────────────────────────────────────

    private void NewPassword_Changed(object sender, RoutedEventArgs e)
    {
        NewPasswordPlain.Text = NewPasswordBox.Password;
        UpdateRules();
    }

    private void NewPasswordPlain_Changed(object sender, RoutedEventArgs e)
    {
        NewPasswordBox.Password = NewPasswordPlain.Text;
        UpdateRules();
    }

    private void ConfirmPassword_Changed(object sender, RoutedEventArgs e)
    {
        ConfirmPasswordPlain.Text = ConfirmPasswordBox.Password;
        UpdateRules();
    }

    private void ConfirmPasswordPlain_Changed(object sender, RoutedEventArgs e)
    {
        ConfirmPasswordBox.Password = ConfirmPasswordPlain.Text;
        UpdateRules();
    }

    private void ShowPassword_Toggled(object sender, RoutedEventArgs e)
    {
        var show = ShowPasswordCheck.IsChecked == true;
        NewPasswordPlain.Visibility     = show ? Visibility.Visible : Visibility.Collapsed;
        NewPasswordBox.Visibility       = show ? Visibility.Collapsed : Visibility.Visible;
        ConfirmPasswordPlain.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPasswordBox.Visibility   = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Generate_Click(object sender, RoutedEventArgs e)
    {
        var generated = PasswordPolicy.Generate();
        SetPasswords(generated);

        // Reveal it — a generated password nobody can read is useless.
        ShowPasswordCheck.IsChecked = true;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var value = NewPassword;
        if (string.IsNullOrEmpty(value))
        {
            DialogService.Warning("Nothing to copy — enter or generate a password first.", "Reset Password");
            return;
        }

        try
        {
            Clipboard.SetText(value);
            CopyBtn.Content = "✔ Copied";
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Clipboard can be locked by another process — not worth failing on.
            DialogService.Warning("Could not access the clipboard. Copy the password manually.", "Reset Password");
        }
    }

    // ── Rule checklist ─────────────────────────────────────────────────────

    private void UpdateRules()
    {
        var pwd = NewPassword;
        var confirm = ConfirmPassword;

        Mark(RuleLengthText, PasswordPolicy.HasMinLength(pwd), $"{PasswordPolicy.MinLength}+ characters");
        Mark(RuleUpperText,  PasswordPolicy.HasUpper(pwd),     "One uppercase letter");
        Mark(RuleLowerText,  PasswordPolicy.HasLower(pwd),     "One lowercase letter");
        Mark(RuleDigitText,  PasswordPolicy.HasDigit(pwd),     "One digit");
        Mark(RuleMatchText,  pwd.Length > 0 && pwd == confirm, "Both entries match");
    }

    private static void Mark(System.Windows.Controls.TextBlock target, bool ok, string label)
    {
        target.Text = (ok ? "✔  " : "•  ") + label;
        target.Foreground = ok ? PassBrush : FailBrush;
        target.FontWeight = ok ? FontWeights.SemiBold : FontWeights.Normal;
    }

    // ── Save ───────────────────────────────────────────────────────────────

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        var pwd = NewPassword;

        var ruleError = PasswordPolicy.Validate(pwd);
        if (ruleError != null)
        {
            DialogService.Warning(ruleError, "Reset Password");
            return;
        }

        if (pwd != ConfirmPassword)
        {
            DialogService.Warning("The two passwords do not match.", "Reset Password");
            return;
        }

        var confirmed = DialogService.Confirm(
            $"Reset the password for {_target.Name} ({_target.Username})?\n\n" +
            "They will be signed out of all devices and must log in with the new password.",
            "Confirm Password Reset");
        if (!confirmed) return;

        ResetBtn.IsEnabled = false;
        try
        {
            var result = await _userService.ResetPasswordAsync(_target.Id, pwd);
            if (result.Success)
            {
                ResultMessage = result.Message.Length > 0
                    ? result.Message
                    : $"Password reset for {_target.Name}.";
                DialogResult = true;
                return;
            }

            DialogService.Error(
                result.Message.Length > 0 ? result.Message : "Password reset failed.",
                "Reset Password");
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Reset Password");
        }
        finally
        {
            ResetBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
