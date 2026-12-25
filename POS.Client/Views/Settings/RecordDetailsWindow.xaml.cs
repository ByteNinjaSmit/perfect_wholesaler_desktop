using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.Settings;

/// <summary>Read-only details window of the settings lists (stores, users, roles).</summary>
public partial class RecordDetailsWindow : Window
{
    public RecordDetailsWindow(RecordDetails details)
    {
        InitializeComponent();
        DataContext = details;
        Title = details.Title;
    }

    /// <summary>Show <paramref name="details"/> as a dialog over <paramref name="owner"/>.</summary>
    public static void Open(Window? owner, RecordDetails details) =>
        new RecordDetailsWindow(details) { Owner = owner }.ShowDialog();
}
