using Avalonia;
using Avalonia.Controls;

namespace Coach.App.Views;

public partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
        Opened += (_, _) => PositionTopRight();
    }

    private void PositionTopRight()
    {
        var screen = Screens.Primary;
        if (screen is null)
            return;
        var wa = screen.WorkingArea;
        Position = new PixelPoint(wa.X + wa.Width - (int)Width - 24, wa.Y + 24);
    }
}
