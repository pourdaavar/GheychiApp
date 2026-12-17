using Avalonia.Media;

namespace Gillet.App.ViewModels;

public sealed record DateSeparatorItem(string Text)
{
    public static IBrush Background { get; } = Palette.Pick("#DFE3E8", "#1C1F24");

    public static IBrush TextColor { get; } = Palette.Brush("#8A8F98");
}
