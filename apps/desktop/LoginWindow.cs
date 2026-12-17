using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace WallpaperManager.Desktop
{
    public sealed class LoginWindow : Window
    {
        private readonly DesktopSettings settings;
        private readonly ApiClient api = new ApiClient();
        private readonly ImageSource icon;
        private readonly TextBox serverInput = new TextBox();
        private readonly TextBox userInput = new TextBox();
        private readonly PasswordBox passwordInput = new PasswordBox();
        private readonly TextBox otpInput = new TextBox();
        private readonly Button signInButton = new Button();
        private readonly Button offlineButton = new Button();
        private readonly StackPanel basicPanel = new StackPanel();
        private readonly CheckBox basicToggle = new CheckBox();
        private readonly Border noticeBorder = new Border();
        private readonly TextBlock noticeText = new TextBlock();
        private readonly int offlineWallpaperCount;
        private bool busy;
        private bool closed;

        public ApiClient Api { get { return api; } }
        public WallpaperPage InitialPage { get; private set; }
        public string ServerUrl { get; private set; }
        public string UserName { get; private set; }
        public string Password { get; private set; }
        public bool OfflineMode { get; private set; }

        public LoginWindow(DesktopSettings settings) : this(settings, null) { }

        public LoginWindow(DesktopSettings settings, string noticeMessage)
        {
            this.settings = settings;
            icon = AppIcon.Create();
            WallpaperPage offlinePage = OfflineLibrary.LoadPage();
            offlineWallpaperCount = offlinePage == null || offlinePage.items == null ? 0 : offlinePage.items.Length;
            Title = "Wallpaper Atelier · 登录";
            Icon = icon;
            Width = 1000;
            Height = 720;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = UiTheme.WindowBg;
            Foreground = UiTheme.TextPrimary;
            FontFamily = UiTheme.Font;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            Content = BuildContent();

            System.Windows.Automation.AutomationProperties.SetAutomationId(serverInput, "ServerAddress");
            System.Windows.Automation.AutomationProperties.SetAutomationId(userInput, "UserName");
            System.Windows.Automation.AutomationProperties.SetAutomationId(passwordInput, "Password");
            System.Windows.Automation.AutomationProperties.SetAutomationId(otpInput, "OneTimeCode");
            System.Windows.Automation.AutomationProperties.SetAutomationId(signInButton, "LoginSubmit");
            System.Windows.Automation.AutomationProperties.SetAutomationId(noticeText, "LoginStatus");
            System.Windows.Automation.AutomationProperties.SetAutomationId(offlineButton, "OfflineModeButton");

            serverInput.Text = settings.ServerUrl ?? string.Empty;
            userInput.Text = settings.UserName ?? string.Empty;
            basicToggle.IsChecked = !string.IsNullOrWhiteSpace(settings.UserName);
            basicPanel.Visibility = basicToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            basicToggle.Checked += delegate { basicPanel.Visibility = Visibility.Visible; };
            basicToggle.Unchecked += delegate { basicPanel.Visibility = Visibility.Collapsed; };
            signInButton.Click += async delegate { await SignInAsync(); };
            offlineButton.Click += delegate { EnterOfflineMode(); };
            otpInput.PreviewTextInput += delegate(object sender, TextCompositionEventArgs args)
            {
                foreach (char value in args.Text) if (!char.IsDigit(value)) { args.Handled = true; return; }
            };
            DataObject.AddPastingHandler(otpInput, OnOtpPaste);
            Closed += delegate { closed = true; };

            if (!string.IsNullOrWhiteSpace(noticeMessage)) ShowNotice(noticeMessage, false);
            Loaded += delegate
            {
                if (string.IsNullOrWhiteSpace(serverInput.Text)) serverInput.Focus();
                else otpInput.Focus();
            };
        }

        private UIElement BuildContent()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(448) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var hero = BuildHero();
            root.Children.Add(hero);

            var form = BuildForm();
            Grid.SetColumn(form, 1);
            root.Children.Add(form);

            var close = new Button
            {
                Style = UiTheme.WindowCloseButton,
                Content = UiTheme.Glyph("\uE711", 11, UiTheme.TextSecondary),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 12, 0),
                ToolTip = "关闭"
            };
            close.Click += delegate { Close(); };
            Grid.SetColumn(close, 1);
            root.Children.Add(close);

            root.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args)
            {
                if (args.ChangedButton != MouseButton.Left) return;
                try { DragMove(); } catch { }
            };
            return root;
        }

        private UIElement BuildHero()
        {
            var hero = new Border
            {
                Background = new LinearGradientBrush(
                    (Color)ColorConverter.ConvertFromString("#231B12"),
                    (Color)ColorConverter.ConvertFromString("#0D0C0A"), 112),
                ClipToBounds = true,
                BorderBrush = UiTheme.Solid("#3A3023"),
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            var grid = new Grid();

            var halo = new System.Windows.Shapes.Ellipse
            {
                Width = 520,
                Height = 520,
                Stroke = UiTheme.Solid("#2BE7B67A"),
                StrokeThickness = 1,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -230, -240, 0),
                IsHitTestVisible = false
            };
            grid.Children.Add(halo);
            var halo2 = new System.Windows.Shapes.Ellipse
            {
                Width = 360,
                Height = 360,
                Stroke = UiTheme.Solid("#22E7B67A"),
                StrokeThickness = 1,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -150, -160, 0),
                IsHitTestVisible = false
            };
            grid.Children.Add(halo2);

            var glow = new System.Windows.Shapes.Ellipse
            {
                Width = 520,
                Height = 520,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(-230, 0, 0, -280),
                IsHitTestVisible = false
            };
            var glowBrush = new RadialGradientBrush();
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(72, 231, 182, 122), 0));
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 231, 182, 122), 1));
            glow.Fill = glowBrush;
            grid.Children.Add(glow);

            var content = new Grid { Margin = new Thickness(42, 36, 42, 34) };
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            brand.Children.Add(new Image { Source = icon, Width = 36, Height = 36, Margin = new Thickness(0, 0, 12, 0) });
            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock { Text = "Wallpaper Atelier", FontFamily = UiTheme.DisplayFont, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.TextPrimary });
            brandText.Children.Add(new TextBlock { Text = "DESKTOP STUDIO  /  桌面端", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.TextMuted, Margin = new Thickness(0, 2, 0, 0) });
            brand.Children.Add(brandText);
            content.Children.Add(brand);

            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) };
            var eyebrow = new TextBlock { Text = "AN ATELIER FOR YOUR DESKTOP", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Accent };
            middle.Children.Add(eyebrow);
            var headline = new TextBlock
            {
                FontFamily = UiTheme.DisplayFont,
                FontSize = 42,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 57,
                Margin = new Thickness(0, 14, 0, 0)
            };
            headline.Inlines.Add(new Run("把喜欢的画面，"));
            headline.Inlines.Add(new LineBreak());
            headline.Inlines.Add(new Run("放进桌面。") { Foreground = UiTheme.Accent });
            middle.Children.Add(headline);
            var paragraph = new TextBlock
            {
                Text = "视频、Scene 与 Web 壁纸的桌面工作台。\n在本地缓存中预览、选择，让壁纸真正属于你的桌面。",
                FontSize = 13.5,
                Foreground = UiTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 25,
                Margin = new Thickness(0, 20, 0, 0)
            };
            middle.Children.Add(paragraph);
            Grid.SetRow(middle, 1);
            content.Children.Add(middle);

            var features = new StackPanel();
            features.Children.Add(FeatureRow("01", "本地缓存播放，不重复占用带宽"));
            features.Children.Add(FeatureRow("02", "Scene / Web 壁纸可在桌面直接交互"));
            features.Children.Add(FeatureRow("03", "登录凭据仅保留在本次运行中"));
            Grid.SetRow(features, 2);
            content.Children.Add(features);

            grid.Children.Add(content);
            hero.Child = grid;
            return hero;
        }

        private static UIElement FeatureRow(string index, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 11) };
            row.Children.Add(new TextBlock { Text = index, FontFamily = UiTheme.MonoFont, FontSize = 10.5, Foreground = UiTheme.Accent, Width = 28, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = text, FontSize = 12.5, Foreground = UiTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        private UIElement BuildForm()
        {
            var panel = new Border { Background = UiTheme.WindowBg, Padding = new Thickness(50, 48, 50, 28) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420 };
            panel.Child = stack;

            stack.Children.Add(new TextBlock { Text = "DESKTOP CLIENT  /  SIGN IN", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Accent });
            var heading = new TextBlock { Text = "登录你的壁纸库", FontFamily = UiTheme.DisplayFont, FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.TextPrimary, Margin = new Thickness(0, 8, 0, 0) };
            stack.Children.Add(heading);
            stack.Children.Add(new TextBlock { Text = "验证通过后进入桌面壁纸工作台。", FontSize = 12.5, Foreground = UiTheme.TextSecondary, Margin = new Thickness(0, 8, 0, 0) });

            noticeBorder.Background = UiTheme.DangerBg;
            noticeBorder.BorderBrush = UiTheme.DangerBorder;
            noticeBorder.BorderThickness = new Thickness(1);
            noticeBorder.CornerRadius = new CornerRadius(10);
            noticeBorder.Padding = new Thickness(12, 9, 12, 9);
            noticeBorder.Margin = new Thickness(0, 16, 0, 0);
            noticeBorder.Visibility = Visibility.Collapsed;
            noticeText.FontSize = 12;
            noticeText.TextWrapping = TextWrapping.Wrap;
            noticeText.Foreground = UiTheme.Danger;
            noticeBorder.Child = noticeText;
            stack.Children.Add(noticeBorder);

            serverInput.Style = UiTheme.TextInput;
            serverInput.Height = 44;
            serverInput.FontSize = 13.5;
            serverInput.ToolTip = "局域网填 http://树莓派IP:8083；带认证的域名通常应填 HTTPS 地址";
            stack.Children.Add(BuildField("设备地址", "\uE774", serverInput, null));

            otpInput.Style = UiTheme.TextInput;
            otpInput.Height = 48;
            otpInput.MaxLength = 6;
            otpInput.FontSize = 22;
            otpInput.FontWeight = FontWeights.SemiBold;
            otpInput.TextAlignment = TextAlignment.Center;
            otpInput.ToolTip = "输入 Authenticator 当前显示的 6 位动态验证码，仅用于本次登录，不保存";
            stack.Children.Add(BuildField("动态验证码", "\uE72E", otpInput, "Authenticator 当前 6 位数字；若设备未启用验证码，可留空直接连接。"));

            basicToggle.Content = "HTTP Basic Auth（可选）";
            basicToggle.Style = UiTheme.ChipCheckBox;
            basicToggle.Margin = new Thickness(0, 6, 0, 10);
            basicToggle.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(basicToggle);

            basicPanel.Margin = new Thickness(0, 0, 0, 4);
            var credentialGrid = new Grid();
            credentialGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            credentialGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            credentialGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            userInput.Style = UiTheme.TextInput;
            userInput.Height = 40;
            userInput.ToolTip = "可选。服务器返回 401 时填写 Basic Auth 账号";
            var userField = BuildField("账号", null, userInput, null, false);
            credentialGrid.Children.Add(userField);

            passwordInput.Style = UiTheme.PasswordInput;
            passwordInput.Height = 40;
            passwordInput.ToolTip = "密码仅用于本次运行，不会保存到磁盘";
            var passwordField = BuildField("密码", null, passwordInput, null, false);
            Grid.SetColumn(passwordField, 2);
            credentialGrid.Children.Add(passwordField);
            basicPanel.Children.Add(credentialGrid);
            stack.Children.Add(basicPanel);

            signInButton.Style = UiTheme.PrimaryButton;
            signInButton.Height = 48;
            signInButton.Margin = new Thickness(0, 4, 0, 0);
            signInButton.IsDefault = true;
            signInButton.Content = UiTheme.ButtonContent("连接并进入", "\uE72A", UiTheme.AccentInk, 13);
            stack.Children.Add(signInButton);

            if (offlineWallpaperCount > 0)
            {
                var offlinePanel = new Border
                {
                    Background = UiTheme.Solid("#1B1711"),
                    BorderBrush = UiTheme.Border,
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    CornerRadius = new CornerRadius(0),
                    Padding = new Thickness(13, 11, 12, 11),
                    Margin = new Thickness(0, 14, 0, 0)
                };
                var offlineLayout = new Grid();
                offlineLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                offlineLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var offlineCopy = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                offlineCopy.Children.Add(new TextBlock { Text = "离线模式", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Solid("#F2CF9C") });
                offlineCopy.Children.Add(new TextBlock
                {
                    Text = "检测到 " + offlineWallpaperCount + " 张本机缓存壁纸，无需登录即可设置。",
                    FontSize = 11,
                    Foreground = UiTheme.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 17,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                offlineLayout.Children.Add(offlineCopy);
                offlineButton.Style = UiTheme.SecondaryButton;
                offlineButton.Height = 34;
                offlineButton.Padding = new Thickness(13, 0, 13, 0);
                offlineButton.Content = UiTheme.ButtonContent("进入离线壁纸库", "\uE72A", UiTheme.TextPrimary, 11);
                offlineButton.VerticalAlignment = VerticalAlignment.Center;
                offlineButton.ToolTip = "不登录，直接使用本机缓存的壁纸";
                Grid.SetColumn(offlineButton, 1);
                offlineLayout.Children.Add(offlineButton);
                offlinePanel.Child = offlineLayout;
                stack.Children.Add(offlinePanel);
            }

            var footer = new TextBlock
            {
                Text = "凭据仅用于本次运行，不会写入磁盘。服务器地址会被记住。",
                FontSize = 11.5,
                Foreground = UiTheme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 16, 0, 0)
            };
            stack.Children.Add(footer);

            return panel;
        }

        private static StackPanel BuildField(string label, string glyph, FrameworkElement input, string hint, bool topMargin = true)
        {
            var field = new StackPanel { Margin = new Thickness(0, topMargin ? 18 : 0, 0, 0) };
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            if (!string.IsNullOrEmpty(glyph))
            {
                var icon = UiTheme.Glyph(glyph, 11, UiTheme.TextMuted);
                icon.Margin = new Thickness(0, 0, 6, 0);
                icon.HorizontalAlignment = HorizontalAlignment.Left;
                labelRow.Children.Add(icon);
            }
            labelRow.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.TextSecondary });
            field.Children.Add(labelRow);
            field.Children.Add(input);
            if (!string.IsNullOrEmpty(hint))
            {
                var hintBlock = new TextBlock { Text = hint, FontSize = 11, Foreground = UiTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
                field.Children.Add(hintBlock);
            }
            return field;
        }

        private void OnOtpPaste(object sender, DataObjectPastingEventArgs args)
        {
            var text = args.DataObject.GetData(typeof(string)) as string;
            if (text == null) { args.CancelCommand(); return; }
            foreach (char value in text) if (!char.IsDigit(value)) { args.CancelCommand(); return; }
            args.DataObject.SetData(text.Trim());
        }

        private void ShowNotice(string message, bool error)
        {
            noticeText.Text = message;
            if (error)
            {
                noticeBorder.Background = UiTheme.DangerBg;
                noticeBorder.BorderBrush = UiTheme.DangerBorder;
                noticeText.Foreground = UiTheme.Danger;
            }
            else
            {
                noticeBorder.Background = UiTheme.Solid("#262013");
                noticeBorder.BorderBrush = UiTheme.Solid("#5B4728");
                noticeText.Foreground = UiTheme.Solid("#F2CF9C");
            }
            noticeBorder.Visibility = Visibility.Visible;
        }

        private void HideNotice()
        {
            noticeBorder.Visibility = Visibility.Collapsed;
        }

        private void SetBusy(bool value)
        {
            serverInput.IsEnabled = !value;
            userInput.IsEnabled = !value;
            passwordInput.IsEnabled = !value;
            otpInput.IsEnabled = !value;
            basicToggle.IsEnabled = !value;
            signInButton.IsEnabled = !value;
            offlineButton.IsEnabled = !value;
            signInButton.Content = value
                ? UiTheme.ButtonContent("正在验证…", null, UiTheme.AccentInk, 13)
                : UiTheme.ButtonContent("连接并进入", "\uE72A", UiTheme.AccentInk, 13);
        }

        private void EnterOfflineMode()
        {
            if (busy || closed) return;
            WallpaperPage page = OfflineLibrary.LoadPage();
            if (page == null || page.items == null || page.items.Length == 0)
            {
                ShowNotice("没有找到可用的离线壁纸，请先联网登录并缓存壁纸。", true);
                return;
            }
            OfflineMode = true;
            InitialPage = page;
            ServerUrl = settings.ServerUrl ?? string.Empty;
            UserName = settings.UserName ?? string.Empty;
            Password = string.Empty;
            DialogResult = true;
        }

        private async Task SignInAsync()
        {
            if (busy || closed) return;
            busy = true;
            SetBusy(true);
            HideNotice();
            try
            {
                string server = ApiClient.NormalizeServer(serverInput.Text);
                string userName = userInput.Text.Trim();
                string password = passwordInput.Password;
                string code = otpInput.Text.Trim();
                WallpaperPage page = null;
                bool authRequired = false;
                try
                {
                    page = await api.GetVideosAsync(server, string.Empty, userName, password);
                }
                catch (AuthenticationRequiredException)
                {
                    authRequired = true;
                }
                if (authRequired)
                {
                    if (code.Length == 0)
                    {
                        ShowNotice("此设备已启用登录验证，请输入 Authenticator 当前 6 位动态验证码。", true);
                        otpInput.Focus();
                        return;
                    }
                    await api.LoginAsync(server, code, userName, password);
                    page = await api.GetVideosAsync(server, string.Empty, userName, password);
                }
                if (closed) return;
                ServerUrl = server;
                UserName = userName;
                Password = password;
                InitialPage = page;
                settings.ServerUrl = server;
                settings.UserName = userName;
                SettingsStore.Save(settings);
                DialogResult = true;
            }
            catch (AuthenticationRequiredException)
            {
                if (!closed) ShowNotice("服务器要求认证。请检查 Basic Auth 账号密码，或输入当前 6 位动态验证码后重试。", true);
            }
            catch (Exception error)
            {
                if (!closed) ShowNotice(LoginError(error), true);
            }
            finally
            {
                busy = false;
                if (!closed) SetBusy(false);
            }
        }

        private static string LoginError(Exception error)
        {
            string details = ExceptionDetails(error);
            if (error is HttpRequestException) return "无法连接设备：" + details;
            if (error is TaskCanceledException) return "连接设备超时，请检查网络或服务器状态后重试。";
            return details;
        }

        private static string ExceptionDetails(Exception error)
        {
            if (error is AggregateException) error = ((AggregateException)error).Flatten().InnerExceptions[0];
            var messages = new System.Collections.Generic.List<string>();
            for (Exception current = error; current != null; current = current.InnerException)
            {
                if (!string.IsNullOrWhiteSpace(current.Message) && !messages.Contains(current.Message)) messages.Add(current.Message);
            }
            return string.Join(" → ", messages);
        }
    }
}
