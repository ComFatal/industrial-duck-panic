using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using IndustrialDuckPanic.ViewModels;

namespace IndustrialDuckPanic.Controls;

/// <summary>
/// Round status light with a symbol inside (✓ OK, ? checking, ✕ error), so the state does not depend on
/// telling green from red.
/// </summary>
public sealed class HealthBadge : Border
{
    public static readonly DependencyProperty HealthProperty = DependencyProperty.Register(
        nameof(Health), typeof(Health), typeof(HealthBadge), new PropertyMetadata(Health.Unknown, (d, _) => ((HealthBadge)d).Apply()));

    public Health Health
    {
        get => (Health)GetValue(HealthProperty);
        set => SetValue(HealthProperty, value);
    }

    public static readonly DependencyProperty GlowProperty = DependencyProperty.Register(
        nameof(Glow), typeof(bool), typeof(HealthBadge), new PropertyMetadata(false, (d, _) => ((HealthBadge)d).Apply()));

    /// <summary>Soft glow around the light (header).</summary>
    public bool Glow
    {
        get => (bool)GetValue(GlowProperty);
        set => SetValue(GlowProperty, value);
    }

    private readonly TextBlock _glyph = new()
    {
        FontFamily = new FontFamily("Segoe UI Symbol"),
        FontWeight = FontWeights.Bold,
        FontSize = 10,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0x0F, 0x0D)),
    };

    public HealthBadge()
    {
        Width = Height = 16;
        CornerRadius = new CornerRadius(8);
        Child = _glyph;
        Apply();
    }

    private void Apply()
    {
        var color = Health switch { Health.Ok => HealthToBrush.Ok, Health.Error => HealthToBrush.Error, _ => HealthToBrush.Unknown };
        Background = new SolidColorBrush(color);
        _glyph.Text = Health switch { Health.Ok => "✓", Health.Error => "✕", _ => "?" };
        _glyph.Foreground = Health == Health.Error ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x10, 0x0F, 0x0D));
        AutomationProperties.SetName(this, Health switch { Health.Ok => "OK", Health.Error => "Error", _ => "Checking" });
        Effect = Glow ? new DropShadowEffect { Color = color, BlurRadius = 8, ShadowDepth = 0 } : null;
    }
}
