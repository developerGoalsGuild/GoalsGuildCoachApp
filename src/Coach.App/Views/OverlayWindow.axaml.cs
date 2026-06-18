using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Coach.App.Views;

public partial class OverlayWindow : Window
{
    private Point? _dragPointerStart;
    private PixelPoint _dragWindowStart;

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
        Position = new PixelPoint(wa.X + wa.Width - (int)Width - 24, wa.Y + 50);
    }

    private void HeaderBar_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        _dragPointerStart = e.GetPosition(this);
        _dragWindowStart = Position;
    }

    private void HeaderBar_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragPointerStart is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var current = e.GetPosition(this);
        var delta = current - _dragPointerStart.Value;
        Position = new PixelPoint(
            _dragWindowStart.X + (int)delta.X,
            _dragWindowStart.Y + (int)delta.Y);
    }

    private void HeaderBar_OnPointerReleased(object? sender, PointerReleasedEventArgs e) =>
        _dragPointerStart = null;
}
