using System.Globalization;
using System.Windows;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Reports;

/// <summary>Head-office entry of a branch's old balance; validation lives in <see cref="FranchiseOpeningBalance.TryCreate"/>.</summary>
public partial class BranchOpeningBalanceDialog : Window
{
    private const int OwesIndex = 0;
    private const int AdvanceIndex = 1;

    public FranchiseOpeningBalance? Result { get; private set; }

    public BranchOpeningBalanceDialog(string branchName, FranchiseOpeningBalance current)
    {
        InitializeComponent();
        BranchText.Text = branchName;
        NoteBox.MaxLength = FranchiseOpeningBalance.NoteMaxLength;
        AmountBox.Text = Math.Abs(current.Amount).ToString("0.00", CultureInfo.InvariantCulture);
        DirectionBox.SelectedIndex = current.Amount < 0 ? AdvanceIndex : OwesIndex;
        AsOfPicker.SelectedDate = current.AsOfDate ?? IstDateTime.Today;
        ReceivedText.Text = current.ReceivedText;
        ReceivedText.Visibility = current.ReceivedText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoteBox.Text = current.Note ?? string.Empty;
        Loaded += (_, _) => { AmountBox.Focus(); AmountBox.SelectAll(); };
    }

    /// <summary>Show the dialog over <paramref name="owner"/>; null when it was cancelled.</summary>
    public static FranchiseOpeningBalance? Prompt(Window? owner, string branchName, FranchiseOpeningBalance current)
    {
        var dialog = new BranchOpeningBalanceDialog(branchName, current) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!FranchiseOpeningBalance.TryCreate(AmountBox.Text, DirectionBox.SelectedIndex == AdvanceIndex,
                AsOfPicker.SelectedDate, NoteBox.Text, IstDateTime.Today, out var result, out var error))
        {
            ErrorText.Text = error;
            return;
        }
        Result = result;
        DialogResult = true;
    }
}
