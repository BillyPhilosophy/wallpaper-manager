using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace WallpaperManager.Desktop
{
    public sealed class CloseConfirmWindow : Window
    {
        private readonly CheckBox exitInput = new CheckBox();
        private readonly Button confirmButton = new Button();

        public CloseConfirmWindow()
        {
            Title = "关闭 Wallpaper Atelier";
            Icon = AppIcon.Create();
            Width = 500;
            Height = 300;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Foreground = UiTheme.TextPrimary;
            FontFamily = UiTheme.Font;

            var card = new Border
            {
                Background = UiTheme.Surface,
                BorderBrush = UiTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(24, 22, 24, 20),
                Margin = new Thickness(14),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 30, ShadowDepth = 8, Opacity = 0.45 }
            };

            var root = new StackPanel();
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            var iconBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = UiTheme.Solid("#2A2114"),
                Child = UiTheme.Glyph("\uE7BA", 16, UiTheme.Accent),
                Margin = new Thickness(0, 0, 11, 0)
            };
            header.Children.Add(iconBadge);
            header.Children.Add(new TextBlock
            {
                Text = "最小化到任务栏，还是退出程序？",
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(header);
            root.Children.Add(new TextBlock
            {
                Text = "默认仅最小化管理窗口，动态壁纸继续在后台播放。勾选退出后才会停止壁纸并恢复静态壁纸。",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 21,
                Margin = new Thickness(0, 14, 0, 16)
            });

            exitInput.Content = "退出程序并停止桌面壁纸";
            exitInput.Style = UiTheme.ChipCheckBox;
            exitInput.Margin = new Thickness(0, 0, 0, 18);
            exitInput.HorizontalAlignment = HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetAutomationId(exitInput, "ExitProgramCheckBox");
            exitInput.Checked += delegate { confirmButton.Content = UiTheme.ButtonContent("退出程序", null, UiTheme.AccentInk, 12.5); };
            exitInput.Unchecked += delegate { confirmButton.Content = UiTheme.ButtonContent("最小化到任务栏", null, UiTheme.AccentInk, 12.5); };
            root.Children.Add(exitInput);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelButton = new Button
            {
                Content = "取消",
                Style = UiTheme.SecondaryButton,
                IsCancel = true,
                Margin = new Thickness(0, 0, 10, 0),
                Padding = new Thickness(18, 0, 18, 0)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(cancelButton, "CancelCloseAction");
            cancelButton.Click += delegate { DialogResult = false; };
            actions.Children.Add(cancelButton);

            confirmButton.Style = UiTheme.PrimaryButton;
            confirmButton.Content = UiTheme.ButtonContent("最小化到任务栏", null, UiTheme.AccentInk, 12.5);
            confirmButton.Padding = new Thickness(18, 0, 18, 0);
            confirmButton.IsDefault = true;
            System.Windows.Automation.AutomationProperties.SetAutomationId(confirmButton, "ConfirmCloseAction");
            confirmButton.Click += delegate { DialogResult = true; };
            actions.Children.Add(confirmButton);
            root.Children.Add(actions);

            card.Child = root;
            Content = card;
            card.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args)
            {
                if (args.ButtonState != MouseButtonState.Pressed) return;
                try { DragMove(); } catch { }
            };
        }

        public bool ExitProgram { get { return exitInput.IsChecked == true; } }
    }
}
