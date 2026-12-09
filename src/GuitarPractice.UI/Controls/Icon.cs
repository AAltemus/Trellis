using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace GuitarPractice.App.Controls;

/// <summary>
/// A line icon: <see cref="Data"/> is drawn in a 24×24 box (the Icon… geometries in TrellisStyles.axaml), scaled to the
/// control's size, stroked with rounded ends in the inherited text colour, so it follows a button's normal, hover and
/// disabled colours like its text would. Used instead of ◀ ▶ ▴ characters, which every font draws differently.
/// </summary>
public sealed class Icon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<Icon, Geometry?>(nameof(Data));

    /// <summary>Stroke width in the 24×24 box (scaled with the icon).</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<Icon, double>(nameof(StrokeThickness), 2);

    private const double Box = 24;

    static Icon()
    {
        AffectsRender<Icon>(DataProperty, StrokeThicknessProperty, TextElement.ForegroundProperty);
        WidthProperty.OverrideDefaultValue<Icon>(18);
        HeightProperty.OverrideDefaultValue<Icon>(18);
        VerticalAlignmentProperty.OverrideDefaultValue<Icon>(Avalonia.Layout.VerticalAlignment.Center);
        HorizontalAlignmentProperty.OverrideDefaultValue<Icon>(Avalonia.Layout.HorizontalAlignment.Center);
    }

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Data is not { } data || TextElement.GetForeground(this) is not { } brush) return;
        var scale = Math.Min(Bounds.Width, Bounds.Height) / Box;
        if (scale <= 0) return;
        var offset = new Vector((Bounds.Width - Box * scale) / 2, (Bounds.Height - Box * scale) / 2);
        var pen = new Pen(brush, StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset)))
            context.DrawGeometry(null, pen, data);
    }
}
