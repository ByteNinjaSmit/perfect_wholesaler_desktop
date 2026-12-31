using System.Windows;
using POS.Client.ViewModels.Messaging;

namespace POS.Client.Views.Messaging;

public partial class MessageTemplateWindow : Window
{
    public MessageTemplateWindow(MessageTemplateEditorViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Saved += () => DialogResult = true;
        Loaded += (_, _) => NameBox.Focus();
    }
}
