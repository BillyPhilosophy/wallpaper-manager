using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WallpaperManager.Desktop
{
    internal static class UiTheme
    {
        public static readonly SolidColorBrush WindowBg = Solid("#0D0C0A");
        public static readonly SolidColorBrush WindowBgSoft = Solid("#13110E");
        public static readonly SolidColorBrush Surface = Solid("#161410");
        public static readonly SolidColorBrush SurfaceHover = Solid("#201C15");
        public static readonly SolidColorBrush SurfaceSelected = Solid("#2A2319");
        public static readonly SolidColorBrush FieldBg = Solid("#12110E");
        public static readonly SolidColorBrush Border = Solid("#2B261F");
        public static readonly SolidColorBrush BorderStrong = Solid("#544736");
        public static readonly SolidColorBrush TextPrimary = Solid("#F2EEE5");
        public static readonly SolidColorBrush TextSecondary = Solid("#B4AB9C");
        public static readonly SolidColorBrush TextMuted = Solid("#8B8171");
        public static readonly SolidColorBrush Accent = Solid("#E7B67A");
        public static readonly SolidColorBrush AccentHover = Solid("#F4C891");
        public static readonly SolidColorBrush AccentPressed = Solid("#D4A066");
        public static readonly SolidColorBrush AccentInk = Solid("#1A1308");
        public static readonly SolidColorBrush Success = Solid("#6DD5A2");
        public static readonly SolidColorBrush Danger = Solid("#E9A08E");
        public static readonly SolidColorBrush DangerBg = Solid("#2A1815");
        public static readonly SolidColorBrush DangerBorder = Solid("#6B4036");
        public static readonly SolidColorBrush Info = Solid("#9CB6CC");
        public static readonly FontFamily Font = new FontFamily("Microsoft YaHei UI, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Noto Serif SC, 瀹嬩綋, Georgia");
        public static readonly FontFamily MonoFont = new FontFamily("Consolas, Microsoft YaHei UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe MDL2 Assets");

        public static readonly Style PrimaryButton;
        public static readonly Style SecondaryButton;
        public static readonly Style SubtleButton;
        public static readonly Style WindowButton;
        public static readonly Style WindowCloseButton;
        public static readonly Style ChipCheckBox;
        public static readonly Style ChipRadioButton;
        public static readonly Style TextInput;
        public static readonly Style PasswordInput;
        public static readonly Style VolumeSlider;
        public static readonly Style WallpaperList;
        public static readonly Style WallpaperListItem;
        public static readonly Style ScrollBarStyle;

        static UiTheme()
        {
            PrimaryButton = ParseStyle(PrimaryButtonXaml);
            SecondaryButton = ParseStyle(SecondaryButtonXaml);
            SubtleButton = ParseStyle(SubtleButtonXaml);
            WindowButton = ParseStyle(WindowButtonXaml);
            WindowCloseButton = ParseStyle(WindowCloseButtonXaml);
            ChipCheckBox = ParseStyle(ChipCheckBoxXaml);
            ChipRadioButton = ParseStyle(ChipRadioButtonXaml);
            TextInput = ParseStyle(TextInputXaml);
            PasswordInput = ParseStyle(PasswordInputXaml);
            VolumeSlider = ParseStyle(SliderXaml);
            WallpaperList = ParseStyle(WallpaperListXaml);
            WallpaperListItem = ParseStyle(WallpaperListItemXaml);
            ScrollBarStyle = ParseStyle(ScrollBarXaml);
        }

        public static SolidColorBrush Solid(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static LinearGradientBrush Gradient(string from, string to)
        {
            var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), 135);
            brush.Freeze();
            return brush;
        }

        public static TextBlock Text(string text, double size, Brush color, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = color,
                FontWeight = weight,
                FontFamily = Font,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static TextBlock Glyph(string glyph, double size, Brush color)
        {
            return new TextBlock
            {
                Text = glyph,
                FontSize = size,
                Foreground = color,
                FontFamily = IconFont,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false
            };
        }

        public static StackPanel ButtonContent(string text, string glyph, Brush color, double glyphSize)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(glyph))
            {
                var icon = Glyph(glyph, glyphSize, color);
                icon.Margin = new Thickness(0, 0, 8, 0);
                panel.Children.Add(icon);
            }
            panel.Children.Add(new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = color });
            return panel;
        }

        public static Border Badge(string text, Brush foreground, Brush background, Brush borderBrush)
        {
            var label = new TextBlock { Text = text, FontSize = 11.5, Foreground = foreground, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            return new Border
            {
                Background = background,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 3, 8, 3),
                Child = label,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static void ApplyRoundedClip(Border border, double radius)
        {
            border.SizeChanged += delegate
            {
                if (border.ActualWidth <= 0 || border.ActualHeight <= 0) return;
                border.Clip = new RectangleGeometry(new Rect(0, 0, border.ActualWidth, border.ActualHeight), radius, radius);
            };
        }

        private static Style ParseStyle(string xaml)
        {
            return (Style)XamlReader.Parse(xaml);
        }

        private const string StyleOpen = "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" ";

        private const string PrimaryButtonXaml = StyleOpen + "TargetType=\"{x:Type Button}\">" +
            "<Setter Property=\"Foreground\" Value=\"#1A1308\"/>" +
            "<Setter Property=\"Background\" Value=\"#E7B67A\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"FontWeight\" Value=\"SemiBold\"/>" +
            "<Setter Property=\"FontSize\" Value=\"13.5\"/>" +
            "<Setter Property=\"Padding\" Value=\"18,0\"/>" +
            "<Setter Property=\"Height\" Value=\"44\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"HorizontalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Button}\">" +
            "<Border Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"10\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"{TemplateBinding VerticalContentAlignment}\" RecognizesAccessKey=\"True\"/>" +
            "</Border></ControlTemplate></Setter.Value></Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter Property=\"Background\" Value=\"#F4C891\"/></Trigger>" +
            "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Background\" Value=\"#D4A066\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.4\"/></Trigger>" +
            "</Style.Triggers></Style>";

        private const string SecondaryButtonXaml = StyleOpen + "TargetType=\"{x:Type Button}\">" +
            "<Setter Property=\"Foreground\" Value=\"#F2EEE5\"/>" +
            "<Setter Property=\"Background\" Value=\"#1C1914\"/>" +
            "<Setter Property=\"BorderBrush\" Value=\"#40362A\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"1\"/>" +
            "<Setter Property=\"FontWeight\" Value=\"SemiBold\"/>" +
            "<Setter Property=\"FontSize\" Value=\"12.5\"/>" +
            "<Setter Property=\"Padding\" Value=\"16,0\"/>" +
            "<Setter Property=\"Height\" Value=\"40\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"HorizontalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Button}\">" +
            "<Border Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"10\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"{TemplateBinding VerticalContentAlignment}\"/>" +
            "</Border></ControlTemplate></Setter.Value></Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter Property=\"Background\" Value=\"#292318\"/><Setter Property=\"BorderBrush\" Value=\"#65533B\"/></Trigger>" +
            "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Background\" Value=\"#12100C\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.38\"/></Trigger>" +
            "</Style.Triggers></Style>";

        private const string SubtleButtonXaml = StyleOpen + "TargetType=\"{x:Type Button}\">" +
            "<Setter Property=\"Foreground\" Value=\"#B4AB9C\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"FontSize\" Value=\"12\"/>" +
            "<Setter Property=\"Padding\" Value=\"10,0\"/>" +
            "<Setter Property=\"Height\" Value=\"32\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"HorizontalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Button}\">" +
            "<Border Background=\"{TemplateBinding Background}\" CornerRadius=\"7\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"{TemplateBinding VerticalContentAlignment}\"/>" +
            "</Border></ControlTemplate></Setter.Value></Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter Property=\"Background\" Value=\"#221C14\"/><Setter Property=\"Foreground\" Value=\"#F2EEE5\"/></Trigger>" +
            "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Background\" Value=\"#2C241A\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.35\"/></Trigger>" +
            "</Style.Triggers></Style>";

        private const string WindowButtonXaml = StyleOpen + "TargetType=\"{x:Type Button}\">" +
            "<Setter Property=\"Foreground\" Value=\"#B4AB9C\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"Width\" Value=\"40\"/>" +
            "<Setter Property=\"Height\" Value=\"30\"/>" +
            "<Setter Property=\"Padding\" Value=\"0\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Button}\">" +
            "<Border Background=\"{TemplateBinding Background}\" CornerRadius=\"8\">" +
            "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/>" +
            "</Border></ControlTemplate></Setter.Value></Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter Property=\"Background\" Value=\"#241E16\"/><Setter Property=\"Foreground\" Value=\"#F2EEE5\"/></Trigger>" +
            "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Background\" Value=\"#31271C\"/></Trigger>" +
            "</Style.Triggers></Style>";

        private const string WindowCloseButtonXaml = StyleOpen + "TargetType=\"{x:Type Button}\">" +
            "<Setter Property=\"Foreground\" Value=\"#B4AB9C\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"Width\" Value=\"40\"/>" +
            "<Setter Property=\"Height\" Value=\"30\"/>" +
            "<Setter Property=\"Padding\" Value=\"0\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Button}\">" +
            "<Border Background=\"{TemplateBinding Background}\" CornerRadius=\"8\">" +
            "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/>" +
            "</Border></ControlTemplate></Setter.Value></Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter Property=\"Background\" Value=\"#C94242\"/><Setter Property=\"Foreground\" Value=\"#FFFFFF\"/></Trigger>" +
            "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Background\" Value=\"#A63232\"/></Trigger>" +
            "</Style.Triggers></Style>";

        private const string ChipCheckBoxXaml = StyleOpen + "TargetType=\"{x:Type CheckBox}\">" +
            "<Setter Property=\"Foreground\" Value=\"#AFA594\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"FontSize\" Value=\"12\"/>" +
            "<Setter Property=\"Padding\" Value=\"9,5,9,7\"/>" +
            "<Setter Property=\"Margin\" Value=\"0,0,2,0\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type CheckBox}\">" +
            "<Border x:Name=\"Bd\" Background=\"{TemplateBinding Background}\" CornerRadius=\"3\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<Grid>" +
            "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\" RecognizesAccessKey=\"True\"/>" +
            "<Border x:Name=\"Rule\" Height=\"1.5\" VerticalAlignment=\"Bottom\" Background=\"Transparent\" Margin=\"0,0,0,-1\"/>" +
            "</Grid>" +
            "</Border>" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Background\" Value=\"#1B1711\"/></Trigger>" +
            "<Trigger Property=\"IsChecked\" Value=\"True\"><Setter TargetName=\"Rule\" Property=\"Background\" Value=\"#E7B67A\"/><Setter Property=\"Foreground\" Value=\"#F0C58D\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.45\"/></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

        private const string ChipRadioButtonXaml = StyleOpen + "TargetType=\"{x:Type RadioButton}\">" +
            "<Setter Property=\"Foreground\" Value=\"#AFA594\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"FontSize\" Value=\"12\"/>" +
            "<Setter Property=\"Padding\" Value=\"9,5,9,7\"/>" +
            "<Setter Property=\"Margin\" Value=\"0,0,2,0\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type RadioButton}\">" +
            "<Border x:Name=\"Bd\" Background=\"{TemplateBinding Background}\" CornerRadius=\"3\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<Grid>" +
            "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\" RecognizesAccessKey=\"True\"/>" +
            "<Border x:Name=\"Rule\" Height=\"1.5\" VerticalAlignment=\"Bottom\" Background=\"Transparent\" Margin=\"0,0,0,-1\"/>" +
            "</Grid>" +
            "</Border>" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Background\" Value=\"#1B1711\"/></Trigger>" +
            "<Trigger Property=\"IsChecked\" Value=\"True\"><Setter TargetName=\"Rule\" Property=\"Background\" Value=\"#E7B67A\"/><Setter Property=\"Foreground\" Value=\"#F0C58D\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.45\"/></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

        private const string TextInputXaml = StyleOpen + "TargetType=\"{x:Type TextBox}\">" +
            "<Setter Property=\"Foreground\" Value=\"#F2EEE5\"/>" +
            "<Setter Property=\"Background\" Value=\"#12110E\"/>" +
            "<Setter Property=\"BorderBrush\" Value=\"#3A3126\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0,0,0,1\"/>" +
            "<Setter Property=\"Padding\" Value=\"2,0,2,0\"/>" +
            "<Setter Property=\"FontSize\" Value=\"13.5\"/>" +
            "<Setter Property=\"CaretBrush\" Value=\"#E7B67A\"/>" +
            "<Setter Property=\"SelectionBrush\" Value=\"#E7B67A\"/>" +
            "<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type TextBox}\">" +
            "<Border x:Name=\"Root\" Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"2\" SnapsToDevicePixels=\"True\">" +
            "<ScrollViewer x:Name=\"PART_ContentHost\" Margin=\"{TemplateBinding Padding}\" VerticalAlignment=\"Center\" Focusable=\"False\" HorizontalScrollBarVisibility=\"Hidden\" VerticalScrollBarVisibility=\"Hidden\"/>" +
            "</Border>" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsKeyboardFocused\" Value=\"True\"><Setter TargetName=\"Root\" Property=\"BorderBrush\" Value=\"#E7B67A\"/><Setter TargetName=\"Root\" Property=\"Background\" Value=\"#1A1610\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.5\"/></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

        private const string PasswordInputXaml = StyleOpen + "TargetType=\"{x:Type PasswordBox}\">" +
            "<Setter Property=\"Foreground\" Value=\"#F2EEE5\"/>" +
            "<Setter Property=\"Background\" Value=\"#12110E\"/>" +
            "<Setter Property=\"BorderBrush\" Value=\"#3A3126\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0,0,0,1\"/>" +
            "<Setter Property=\"Padding\" Value=\"2,0,2,0\"/>" +
            "<Setter Property=\"FontSize\" Value=\"13.5\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type PasswordBox}\">" +
            "<Border x:Name=\"Root\" Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"2\" SnapsToDevicePixels=\"True\">" +
            "<ScrollViewer x:Name=\"PART_ContentHost\" Margin=\"{TemplateBinding Padding}\" VerticalAlignment=\"Center\" Focusable=\"False\" HorizontalScrollBarVisibility=\"Hidden\" VerticalScrollBarVisibility=\"Hidden\"/>" +
            "</Border>" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsKeyboardFocused\" Value=\"True\"><Setter TargetName=\"Root\" Property=\"BorderBrush\" Value=\"#E7B67A\"/><Setter TargetName=\"Root\" Property=\"Background\" Value=\"#1A1610\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.5\"/></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

        private const string SliderXaml = StyleOpen + "TargetType=\"{x:Type Slider}\">" +
            "<Setter Property=\"Height\" Value=\"22\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Slider}\">" +
            "<Grid Background=\"Transparent\">" +
            "<Border Height=\"4\" CornerRadius=\"2\" Background=\"#3A3025\" VerticalAlignment=\"Center\"/>" +
            "<Track x:Name=\"PART_Track\" Orientation=\"Horizontal\">" +
            "<Track.DecreaseRepeatButton><RepeatButton Command=\"{x:Static Slider.DecreaseLarge}\" Focusable=\"False\"><RepeatButton.Template><ControlTemplate TargetType=\"{x:Type RepeatButton}\"><Border Background=\"#D9AB72\" CornerRadius=\"2\" Height=\"4\" VerticalAlignment=\"Center\"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>" +
            "<Track.IncreaseRepeatButton><RepeatButton Command=\"{x:Static Slider.IncreaseLarge}\" Focusable=\"False\"><RepeatButton.Template><ControlTemplate TargetType=\"{x:Type RepeatButton}\"><Border Background=\"Transparent\" Height=\"4\" VerticalAlignment=\"Center\"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>" +
            "<Track.Thumb><Thumb Width=\"14\" Height=\"14\" Focusable=\"False\"><Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\"><Border Background=\"#F0C086\" CornerRadius=\"7\" BorderBrush=\"#1A1308\" BorderThickness=\"2\"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
            "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";

        private const string WallpaperListXaml = StyleOpen + "TargetType=\"{x:Type ListBox}\">" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
            "<Setter Property=\"Padding\" Value=\"0\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Disabled\"/>" +
            "<Setter Property=\"ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"/>" +
            "<Setter Property=\"VirtualizingStackPanel.IsVirtualizing\" Value=\"True\"/>" +
            "<Setter Property=\"VirtualizingStackPanel.ScrollUnit\" Value=\"Pixel\"/>" +
            "</Style>";

        private const string WallpaperListItemXaml = StyleOpen + "TargetType=\"{x:Type ListBoxItem}\">" +
            "<Setter Property=\"Margin\" Value=\"0\"/>" +
            "<Setter Property=\"Padding\" Value=\"10,12\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"BorderBrush\" Value=\"#292318\"/>" +
            "<Setter Property=\"BorderThickness\" Value=\"0,0,0,1\"/>" +
            "<Setter Property=\"HorizontalContentAlignment\" Value=\"Stretch\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Cursor\" Value=\"Hand\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type ListBoxItem}\">" +
            "<Border x:Name=\"Card\" Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"0\" Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
            "<ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"Center\"/>" +
            "</Border>" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Card\" Property=\"Background\" Value=\"#1B1711\"/><Setter TargetName=\"Card\" Property=\"BorderBrush\" Value=\"#40362A\"/></Trigger>" +
            "<Trigger Property=\"IsSelected\" Value=\"True\"><Setter TargetName=\"Card\" Property=\"Background\" Value=\"#241E15\"/><Setter TargetName=\"Card\" Property=\"BorderBrush\" Value=\"#B48B56\"/></Trigger>" +
            "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Opacity\" Value=\"0.55\"/></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

        private const string ScrollBarXaml = StyleOpen + "TargetType=\"{x:Type ScrollBar}\">" +
            "<Setter Property=\"Width\" Value=\"8\"/>" +
            "<Setter Property=\"MinWidth\" Value=\"8\"/>" +
            "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type ScrollBar}\">" +
            "<Grid Background=\"Transparent\">" +
            "<Track x:Name=\"PART_Track\" IsDirectionReversed=\"True\">" +
            "<Track.DecreaseRepeatButton><RepeatButton Command=\"{x:Static ScrollBar.PageUpCommand}\" Opacity=\"0\" Focusable=\"False\"/></Track.DecreaseRepeatButton>" +
            "<Track.IncreaseRepeatButton><RepeatButton Command=\"{x:Static ScrollBar.PageDownCommand}\" Opacity=\"0\" Focusable=\"False\"/></Track.IncreaseRepeatButton>" +
            "<Track.Thumb><Thumb Focusable=\"False\"><Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\"><Border Background=\"#43392C\" CornerRadius=\"4\" Margin=\"1,0\"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
            "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
    }

    internal sealed class WallpaperTypeLabelConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string type = value as string;
            if (type == "video") return "视频";
            if (type == "scene") return "Scene";
            if (type == "web") return "Web";
            return type ?? "未知";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    internal sealed class WallpaperRatingLabelConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string rating = value as string;
            if (rating == "everyone") return "全年龄";
            if (rating == "pg13") return "PG13";
            if (rating == "mature") return "成人";
            return "未分级";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    internal sealed class WallpaperTypeCodeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string type = value as string;
            if (type == "video") return "VID";
            if (type == "scene") return "SCN";
            if (type == "web") return "WEB";
            return "W";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    internal sealed class WallpaperMetaConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            var item = value as WallpaperItem;
            if (item == null) return string.Empty;
            string type = item.type == "video" ? "视频" : item.type == "scene" ? "Scene" : item.type == "web" ? "Web" : (item.type ?? "未知");
            string rating = item.contentRating == "everyone" ? "全年龄" : item.contentRating == "pg13" ? "PG13" : item.contentRating == "mature" ? "成人" : "未分级";
            return "工坊 " + item.workshopId + "   ·   " + type + "   ·   " + rating;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    internal sealed class WallpaperTypeBrushConverter : IValueConverter
    {
        private static readonly Brush VideoBrush = UiTheme.Gradient("#8E6848", "#5D432E");
        private static readonly Brush SceneBrush = UiTheme.Gradient("#4D578B", "#353B5C");
        private static readonly Brush WebBrush = UiTheme.Gradient("#3E777D", "#2C5055");

        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string type = value as string;
            if (type == "video") return VideoBrush;
            if (type == "scene") return SceneBrush;
            if (type == "web") return WebBrush;
            return UiTheme.SurfaceHover;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    internal sealed class LocalCacheVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            var item = value as WallpaperItem;
            return item != null && OfflineLibrary.HasLocalCache(item) ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
