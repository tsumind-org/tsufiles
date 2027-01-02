// A thin rounded progress bar in one colour: the fill eases towards the value (static without animations).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TsuFiles.Setup.Controls;

public sealed class SetupProgressBar : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<SetupProgressBar, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<SetupProgressBar, IBrush?>(nameof(Track));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<SetupProgressBar, IBrush?>(nameof(Fill));

    private readonly FrameLoop _loop;
    private double _shown;

    static SetupProgressBar()
    {
        AffectsRender<SetupProgressBar>(TrackProperty, FillProperty);
    }

    public SetupProgressBar()
    {
        Height = 6;
        _loop = new FrameLoop(this, _ =>
        {
            _shown += (Value - _shown) * 0.12;
            var settled = Math.Abs(Value - _shown) < 0.05;
            if (settled)
                _shown = Value;
            InvalidateVisual();
            return !settled;
        });
    }

    /// <summary>0 to 100.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            if (!SetupMotion.Enabled)
                _shown = Value;
            InvalidateVisual();
            _loop.Kick();
        }
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        var radius = bounds.Height / 2;
        context.DrawRectangle(Track, null, bounds, radius, radius);
        var value = Math.Clamp(SetupMotion.Enabled ? _shown : Value, 0, 100);
        if (value <= 0.1)
            return;
        var fill = new Rect(0, 0, Math.Max(bounds.Height, bounds.Width * value / 100), bounds.Height);
        context.DrawRectangle(Fill, null, fill, radius, radius);
    }
}
