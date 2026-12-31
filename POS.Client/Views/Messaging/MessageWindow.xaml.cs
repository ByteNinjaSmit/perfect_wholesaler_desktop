using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Messaging;

namespace POS.Client.Views.Messaging;

/// <summary>The message window. Code-behind only opens the template editor and keeps the queue in view.</summary>
public partial class MessageWindow : Window
{
    public MessageWindow(MessageComposerViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.ShowEditor = editor => new MessageTemplateWindow(editor) { Owner = this }.ShowDialog() == true;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnQueueSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (QueueList.SelectedItem is { } item) QueueList.ScrollIntoView(item);
    }
}
