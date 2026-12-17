using Avalonia.Controls;
using Gillet.App.Theming;
using Gillet.App.Ui;
using Gillet.App.ViewModels;

namespace Gillet.App.Controls;

public partial class ContactChip : UserControl
{
    public ContactChip()
    {
        InitializeComponent();
    }

    /// <summary>The number as it was picked out of the message.</summary>
    public string Number { get; private set; } = string.Empty;

    public void Show(string name, string number)
    {
        Number = number;
        ContactName.Text = name;
        var (bg, fg) = AvatarPalette.For(number, name);
        AvatarBadge.Background = bg;
        ContactIcon.Foreground = fg;
        ContactInitials.Foreground = fg;
        var icon = IconCatalog.Find(ThreadItem.DetectIcon(name, number));
        ContactIcon.Data = icon;
        ContactIcon.IsVisible = icon is not null;
        ContactInitials.Text = ThreadItem.GenerateInitials(name);
        ContactInitials.IsVisible = icon is null;
    }
}
