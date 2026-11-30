using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
            Width = 480;
            Height = 245;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0B0F16"));
            Foreground = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            var root = new StackPanel { Margin = new Thickness(24) };
            var heading = new TextBlock
            {
                Text = "最小化到任务栏，还是退出程序？",
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(heading);
            root.Children.Add(new TextBlock
            {
                Text = "默认仅最小化管理窗口，动态壁纸继续在后台播放。勾选退出后才会停止壁纸并恢复静态壁纸。",
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8")),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 16)
            });
            exitInput.Content = "退出程序并停止桌面壁纸";
            exitInput.Foreground = Brushes.White;
            exitInput.Margin = new Thickness(0, 0, 0, 20);
            System.Windows.Automation.AutomationProperties.SetAutomationId(exitInput, "ExitProgramCheckBox");
            exitInput.Checked += delegate { confirmButton.Content = "退出程序"; };
            exitInput.Unchecked += delegate { confirmButton.Content = "最小化到任务栏"; };
            root.Children.Add(exitInput);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelButton = new Button { Content = "取消", Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(16, 7, 16, 7), IsCancel = true };
            System.Windows.Automation.AutomationProperties.SetAutomationId(cancelButton, "CancelCloseAction");
            cancelButton.Click += delegate { DialogResult = false; };
            actions.Children.Add(cancelButton);
            confirmButton.Content = "最小化到任务栏";
            confirmButton.Padding = new Thickness(16, 7, 16, 7);
            confirmButton.IsDefault = true;
            confirmButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4B9CFF"));
            confirmButton.Foreground = Brushes.White;
            confirmButton.BorderThickness = new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetAutomationId(confirmButton, "ConfirmCloseAction");
            confirmButton.Click += delegate { DialogResult = true; };
            actions.Children.Add(confirmButton);
            root.Children.Add(actions);
            Content = root;
        }

        public bool ExitProgram { get { return exitInput.IsChecked == true; } }
    }
}
