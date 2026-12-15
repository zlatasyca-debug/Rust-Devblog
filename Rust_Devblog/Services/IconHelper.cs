using System.Windows;
using System.Windows.Media;

namespace Rust_Devblog;

public static class IconHelper
{
	public static readonly DependencyProperty IconProperty =
		DependencyProperty.RegisterAttached(
			"Icon",
			typeof(Geometry),
			typeof(IconHelper),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

	public static void SetIcon(UIElement element, Geometry? value) => element.SetValue(IconProperty, value);
	public static Geometry? GetIcon(UIElement element) => (Geometry?)element.GetValue(IconProperty);

	public static readonly DependencyProperty IconFillProperty =
		DependencyProperty.RegisterAttached(
			"IconFill",
			typeof(Brush),
			typeof(IconHelper),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

	public static void SetIconFill(UIElement element, Brush? value) => element.SetValue(IconFillProperty, value);
	public static Brush? GetIconFill(UIElement element) => (Brush?)element.GetValue(IconFillProperty);

	public static readonly DependencyProperty IconWidthProperty =
		DependencyProperty.RegisterAttached(
			"IconWidth",
			typeof(double),
			typeof(IconHelper),
			new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

	public static void SetIconWidth(UIElement element, double value) => element.SetValue(IconWidthProperty, value);
	public static double GetIconWidth(UIElement element) => (double)element.GetValue(IconWidthProperty);

	public static readonly DependencyProperty IconHeightProperty =
		DependencyProperty.RegisterAttached(
			"IconHeight",
			typeof(double),
			typeof(IconHelper),
			new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

	public static void SetIconHeight(UIElement element, double value) => element.SetValue(IconHeightProperty, value);
	public static double GetIconHeight(UIElement element) => (double)element.GetValue(IconHeightProperty);
}

