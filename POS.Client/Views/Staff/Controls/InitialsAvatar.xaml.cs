using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace POS.Client.Views.Staff.Controls;

/// <summary>Round initials badge; the colour is stable per name.</summary>
public partial class InitialsAvatar : UserControl
{
    private static readonly (string Back, string Fore)[] Palette =
    {
        ("#E0E7FF", "#4338CA"), ("#D1FAE5", "#047857"), ("#FEF3C7", "#B45309"),
        ("#FCE7F3", "#BE185D"), ("#E0F2FE", "#0369A1"), ("#EDE9FE", "#6D28D9"),
    };

    public static readonly DependencyProperty DisplayNameProperty =
        DependencyProperty.Register(nameof(DisplayName), typeof(string), typeof(InitialsAvatar),
            new PropertyMetadata(string.Empty, (d, e) => ((InitialsAvatar)d).Apply((string?)e.NewValue)));

    public string DisplayName { get => (string)GetValue(DisplayNameProperty); set => SetValue(DisplayNameProperty, value); }

    public InitialsAvatar()
    {
        InitializeComponent();
        Apply(DisplayName);
    }

    /// <summary>First letters of the first and last word ("Ravi Kumar Patil" → "RP").</summary>
    public static string Initials(string? name)
    {
        var words = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        var letters = words.Length == 1 ? words[0][..1] : words[0][..1] + words[^1][..1];
        return letters.ToUpperInvariant();
    }

    private void Apply(string? name)
    {
        var (back, fore) = Palette[(name ?? string.Empty).Sum(c => c) % Palette.Length];
        Circle.Background = (Brush)new BrushConverter().ConvertFromString(back)!;
        Letters.Foreground = (Brush)new BrushConverter().ConvertFromString(fore)!;
        Letters.Text = Initials(name);
    }
}
