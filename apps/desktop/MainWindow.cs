using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace WallpaperManager.Desktop
{
    public sealed class MainWindow : Window
    {
        private ApiClient api;
        private readonly DesktopSettings settings;
        private string serverUrl;
        private string accountUserName;
        private string accountPassword;

        private readonly TextBox searchInput = new TextBox();
        private readonly Button refreshButton = new Button();
        private readonly ListBox wallpaperList = new ListBox();
        private readonly TextBlock heading = new TextBlock();
        private readonly TextBlock details = new TextBlock();
        private readonly MediaElement preview = new MediaElement();
        private readonly Button applyButton = new Button();
        private readonly Button stopButton = new Button();
        private readonly Button pauseButton = new Button();
        private readonly Slider volumeSlider = new Slider();
        private readonly CheckBox muteInput = new CheckBox();
        private readonly TextBlock volumeValue = new TextBlock();
        private readonly RadioButton fillScreenInput = new RadioButton();
        private readonly RadioButton fitScreenInput = new RadioButton();
        private readonly TextBlock statusText = new TextBlock();
        private readonly Ellipse statusDot = new Ellipse();
        private readonly CheckBox everyoneInput = new CheckBox();
        private readonly CheckBox pg13Input = new CheckBox();
        private readonly CheckBox matureInput = new CheckBox();
        private readonly CheckBox unratedInput = new CheckBox();
        private readonly TextBlock accountNameText = new TextBlock();
        private readonly TextBlock accountServerText = new TextBlock();
        private readonly TextBlock avatarText = new TextBlock();
        private readonly Button switchAccountButton = new Button();
        private readonly Button minimizeButton = new Button();
        private readonly Button maximizeButton = new Button();
        private readonly Button closeButton = new Button();
        private readonly Button openCacheFolderButton = new Button();
        private readonly Button deleteCacheButton = new Button();
        private readonly StackPanel cacheActionBar = new StackPanel();
        private readonly Grid previewPlaceholder = new Grid();
        private readonly TextBlock placeholderGlyph = new TextBlock();
        private readonly TextBlock placeholderTitle = new TextBlock();
        private readonly TextBlock placeholderSub = new TextBlock();
        private readonly TextBlock libraryCountText = new TextBlock();
        private readonly StackPanel libraryEmptyState = new StackPanel();
        private readonly TextBlock libraryEmptyTitle = new TextBlock();
        private readonly TextBlock libraryEmptyHint = new TextBlock();

        private WallpaperItem[] loadedItems = new WallpaperItem[0];
        private VideoWallpaperWindow wallpaper;
        private string activeWallpaperId;
        private AuthenticatedMediaProxy previewProxy;
        private AuthenticatedMediaProxy wallpaperProxy;
        private Uri currentVideoUri;
        private Uri currentRemoteVideoUri;
        private PreviewDescriptor currentDescriptor;
        private CancellationTokenSource downloadCancellation;
        private string mediaSourceError;
        private int selectionVersion;
        private bool exitConfirmed;
        private bool applying;
        private bool reloginOpen;
        private bool offlineMode;
        private Forms.NotifyIcon trayIcon;
        private Forms.ContextMenuStrip trayMenu;
        private Forms.ToolStripMenuItem trayPauseItem;
        private Forms.ToolStripMenuItem trayStopItem;
        private bool trayHintShown;

        public MainWindow(ApiClient api, DesktopSettings settings, WallpaperPage initialPage, string userName, string password, bool offlineMode = false)
        {
            this.api = api;
            this.settings = settings;
            this.offlineMode = offlineMode;
            serverUrl = settings.ServerUrl;
            accountUserName = userName ?? string.Empty;
            accountPassword = password ?? string.Empty;

            Title = "Wallpaper Atelier";
            Icon = AppIcon.Create();
            Width = 1200;
            Height = 780;
            MinWidth = 1010;
            MinHeight = 660;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            Background = UiTheme.WindowBg;
            Foreground = UiTheme.TextPrimary;
            FontFamily = UiTheme.Font;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 54,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            Content = BuildContent();

            System.Windows.Automation.AutomationProperties.SetAutomationId(refreshButton, "Refresh");
            System.Windows.Automation.AutomationProperties.SetAutomationId(wallpaperList, "WallpaperList");
            System.Windows.Automation.AutomationProperties.SetAutomationId(applyButton, "ApplyWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(stopButton, "StopWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(pauseButton, "PauseWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(searchInput, "SearchInput");
            System.Windows.Automation.AutomationProperties.SetAutomationId(statusText, "DesktopStatus");
            System.Windows.Automation.AutomationProperties.SetAutomationId(everyoneInput, "RatingEveryone");
            System.Windows.Automation.AutomationProperties.SetAutomationId(pg13Input, "RatingPg13");
            System.Windows.Automation.AutomationProperties.SetAutomationId(matureInput, "RatingMature");
            System.Windows.Automation.AutomationProperties.SetAutomationId(unratedInput, "RatingUnrated");
            System.Windows.Automation.AutomationProperties.SetAutomationId(switchAccountButton, "SwitchAccount");
            System.Windows.Automation.AutomationProperties.SetAutomationId(minimizeButton, "WindowMinimize");
            System.Windows.Automation.AutomationProperties.SetAutomationId(maximizeButton, "WindowMaximize");
            System.Windows.Automation.AutomationProperties.SetAutomationId(closeButton, "WindowClose");
            System.Windows.Automation.AutomationProperties.SetAutomationId(openCacheFolderButton, "OpenCacheFolder");
            System.Windows.Automation.AutomationProperties.SetAutomationId(deleteCacheButton, "DeleteLocalCache");
            System.Windows.Automation.AutomationProperties.SetAutomationId(fillScreenInput, "FillScreen");
            System.Windows.Automation.AutomationProperties.SetAutomationId(fitScreenInput, "FitScreen");
            System.Windows.Automation.AutomationProperties.SetAutomationId(volumeSlider, "Volume");
            System.Windows.Automation.AutomationProperties.SetAutomationId(muteInput, "Mute");
            System.Windows.Automation.AutomationProperties.SetAutomationId(heading, "PreviewTitle");

            searchInput.Text = string.Empty;
            volumeSlider.Value = Math.Max(volumeSlider.Minimum, Math.Min(volumeSlider.Maximum, settings.Volume));
            volumeValue.Text = Math.Round(volumeSlider.Value * 100) + "%";
            muteInput.IsChecked = settings.Muted;
            fillScreenInput.IsChecked = settings.FillScreen;
            fitScreenInput.IsChecked = !settings.FillScreen;
            everyoneInput.IsChecked = settings.RatingEveryone;
            pg13Input.IsChecked = settings.RatingPg13;
            matureInput.IsChecked = settings.RatingMature;
            unratedInput.IsChecked = settings.RatingUnrated;
            // 离线视频没有保存分级信息，默认把“未分级”也显示出来，避免缓存的视频在离线模式下消失。
            if (offlineMode) unratedInput.IsChecked = true;
            preview.Volume = volumeSlider.Value;
            preview.IsMuted = muteInput.IsChecked == true;
            ConfigureRatingInput(everyoneInput);
            ConfigureRatingInput(pg13Input);
            ConfigureRatingInput(matureInput);
            ConfigureRatingInput(unratedInput);

            refreshButton.Click += async delegate { await RefreshAsync(); };
            searchInput.KeyDown += async delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Enter) await RefreshAsync();
            };
            wallpaperList.SelectionChanged += async delegate { await LoadSelectedPreviewAsync(); };
            // 真实鼠标点击仍在 WPF 输入事件分发中时直接创建第二个 WebView2 controller，会让
            // CreateCoreWebView2ControllerAsync 返回 0x8007139F。等当前点击事件返回后再开始准备。
            applyButton.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { ApplyWallpaper(); })); };
            stopButton.Click += delegate { StopWallpaper(); };
            pauseButton.Click += delegate { ToggleWallpaperPlayback(); };
            openCacheFolderButton.Click += delegate { OpenSelectedCacheFolder(); };
            deleteCacheButton.Click += async delegate { await DeleteSelectedCacheAsync(); };
            volumeSlider.ValueChanged += delegate { UpdateAudio(); };
            muteInput.Checked += delegate { UpdateAudio(); };
            muteInput.Unchecked += delegate { UpdateAudio(); };
            fillScreenInput.Checked += delegate { UpdateStretch(); };
            fitScreenInput.Checked += delegate { UpdateStretch(); };
            switchAccountButton.Click += async delegate { await SwitchAccountAsync(); };
            minimizeButton.Click += delegate { WindowState = WindowState.Minimized; };
            maximizeButton.Click += delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            closeButton.Click += delegate { Close(); };
            StateChanged += delegate { UpdateMaximizeGlyph(); };
            preview.MediaFailed += delegate(object sender, ExceptionRoutedEventArgs args)
            {
                string detail = mediaSourceError ?? args.ErrorException.Message + "。可能是视频编码不受 Windows MediaElement 支持（如 HEVC/AV1/WebM），或视频源响应异常。";
                ShowStage("\uE7BA", "预览加载失败", detail);
                SetStatus("预览失败：" + detail, true);
            };
            preview.MediaOpened += delegate
            {
                mediaSourceError = null;
                HideStage();
                SetStatus("预览已打开：" + preview.NaturalVideoWidth + "×" + preview.NaturalVideoHeight + "。大文件首次读取索引可能需要几十秒。", false);
            };
            preview.MediaEnded += delegate { preview.Position = TimeSpan.Zero; preview.Play(); };
            Application.Current.SessionEnding += delegate { exitConfirmed = true; };
            Closing += OnClosing;
            CreateTrayIcon();

            UpdateAccountDisplay();
            UpdateMaximizeGlyph();
            UpdateStageDefault();
            if (initialPage != null) ApplyPage(initialPage);
            else Loaded += async delegate { await RefreshAsync(); };
            UpdateButtons();
        }

        private UIElement BuildContent()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var backdrop = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            backdrop.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#181510"), 0));
            backdrop.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#0C0B09"), 1));
            root.Background = backdrop;
            var ambience = new System.Windows.Shapes.Ellipse
            {
                Width = 780,
                Height = 560,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -300, -150, 0),
                IsHitTestVisible = false,
                Fill = new RadialGradientBrush(Color.FromArgb(40, 231, 182, 122), Color.FromArgb(0, 231, 182, 122))
            };
            Grid.SetRowSpan(ambience, 2);
            root.Children.Add(ambience);

            root.Children.Add(BuildTopBar());
            var body = BuildBody();
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            return root;
        }

        private UIElement BuildTopBar()
        {
            var bar = new Grid { Margin = new Thickness(26, 0, 14, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(new Image { Source = AppIcon.Create(), Width = 28, Height = 28, Margin = new Thickness(0, 0, 11, 0) });
            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock
            {
                Text = "Wallpaper Atelier",
                FontFamily = UiTheme.DisplayFont,
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary
            });
            brandText.Children.Add(new TextBlock
            {
                Text = "DESKTOP STUDIO  /  桌面工作台",
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextMuted,
                Margin = new Thickness(0, 2, 0, 0)
            });
            brand.Children.Add(brandText);
            bar.Children.Add(brand);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            avatarText.FontSize = 12;
            avatarText.FontWeight = FontWeights.SemiBold;
            avatarText.Foreground = UiTheme.Accent;
            avatarText.HorizontalAlignment = HorizontalAlignment.Center;
            avatarText.VerticalAlignment = VerticalAlignment.Center;
            var avatar = new Border
            {
                Width = 30,
                Height = 28,
                CornerRadius = new CornerRadius(5),
                Background = UiTheme.Solid("#1D1A14"),
                BorderBrush = UiTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                Child = avatarText,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            right.Children.Add(avatar);

            var account = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            accountNameText.FontSize = 12.5;
            accountNameText.FontWeight = FontWeights.SemiBold;
            accountNameText.Foreground = UiTheme.TextPrimary;
            accountNameText.TextTrimming = TextTrimming.CharacterEllipsis;
            accountNameText.MaxWidth = 180;
            accountServerText.FontSize = 11;
            accountServerText.Foreground = UiTheme.TextMuted;
            accountServerText.TextTrimming = TextTrimming.CharacterEllipsis;
            accountServerText.MaxWidth = 180;
            accountServerText.Margin = new Thickness(0, 1, 0, 0);
            account.Children.Add(accountNameText);
            account.Children.Add(accountServerText);
            right.Children.Add(account);

            switchAccountButton.Style = UiTheme.SubtleButton;
            switchAccountButton.Content = "切换账号";
            switchAccountButton.FontSize = 11.5;
            switchAccountButton.Height = 30;
            switchAccountButton.Margin = new Thickness(0, 0, 8, 0);
            switchAccountButton.ToolTip = "切换设备或账号";
            WindowChrome.SetIsHitTestVisibleInChrome(switchAccountButton, true);
            right.Children.Add(switchAccountButton);
            right.Children.Add(new Border { Width = 1, Height = 18, Background = UiTheme.Border, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });

            minimizeButton.Style = UiTheme.WindowButton;
            minimizeButton.Content = UiTheme.Glyph("\uE921", 10, UiTheme.TextSecondary);
            minimizeButton.ToolTip = "最小化";
            minimizeButton.IsTabStop = false;
            WindowChrome.SetIsHitTestVisibleInChrome(minimizeButton, true);
            right.Children.Add(minimizeButton);

            maximizeButton.Style = UiTheme.WindowButton;
            maximizeButton.Content = UiTheme.Glyph("\uE922", 10, UiTheme.TextSecondary);
            maximizeButton.ToolTip = "最大化";
            maximizeButton.IsTabStop = false;
            WindowChrome.SetIsHitTestVisibleInChrome(maximizeButton, true);
            right.Children.Add(maximizeButton);

            closeButton.Style = UiTheme.WindowCloseButton;
            closeButton.Content = UiTheme.Glyph("\uE711", 10, UiTheme.TextSecondary);
            closeButton.ToolTip = "关闭";
            closeButton.IsTabStop = false;
            WindowChrome.SetIsHitTestVisibleInChrome(closeButton, true);
            closeButton.Margin = new Thickness(2, 0, 0, 0);
            right.Children.Add(closeButton);

            Grid.SetColumn(right, 2);
            bar.Children.Add(right);
            return new Border
            {
                BorderBrush = UiTheme.Border,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = bar
            };
        }

        private UIElement BuildBody()
        {
            var grid = new Grid { Margin = new Thickness(26, 2, 26, 0) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new Grid();
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(new TextBlock { Text = "ATELIER LIBRARY  /  01", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Accent });
            titles.Children.Add(new TextBlock { Text = "壁纸库", FontFamily = UiTheme.DisplayFont, FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.TextPrimary, Margin = new Thickness(0, 3, 0, 0) });
            titles.Children.Add(new TextBlock { Text = "选择一张已缓存的壁纸，让它成为你的桌面。", FontSize = 12.5, Foreground = UiTheme.TextSecondary, Margin = new Thickness(0, 4, 0, 0) });
            header.Children.Add(titles);

            refreshButton.Style = UiTheme.SecondaryButton;
            refreshButton.Height = 38;
            refreshButton.Padding = new Thickness(14, 0, 16, 0);
            refreshButton.Content = UiTheme.ButtonContent("刷新", "\uE72C", UiTheme.TextPrimary, 12);
            refreshButton.HorizontalAlignment = HorizontalAlignment.Right;
            refreshButton.VerticalAlignment = VerticalAlignment.Center;
            refreshButton.ToolTip = "按当前搜索和筛选重新读取壁纸库";
            header.Children.Add(refreshButton);
            var headerBorder = new Border
            {
                BorderBrush = UiTheme.Border,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 14),
                Child = header
            };
            grid.Children.Add(headerBorder);

            var content = new Grid { Margin = new Thickness(0, 20, 0, 12) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(338) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.Children.Add(BuildLibrary());
            var player = BuildPlayer();
            Grid.SetColumn(player, 2);
            content.Children.Add(player);
            Grid.SetRow(content, 1);
            grid.Children.Add(content);

            var footer = new Grid { Margin = new Thickness(2, 0, 2, 12) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusDot.Width = 6;
            statusDot.Height = 6;
            statusDot.Fill = UiTheme.Accent;
            statusDot.VerticalAlignment = VerticalAlignment.Center;
            statusDot.Margin = new Thickness(0, 0, 9, 0);
            footer.Children.Add(statusDot);
            statusText.FontSize = 12;
            statusText.Foreground = UiTheme.TextSecondary;
            statusText.TextWrapping = TextWrapping.Wrap;
            statusText.VerticalAlignment = VerticalAlignment.Center;
            statusText.Text = "正在准备壁纸库…";
            Grid.SetColumn(statusText, 1);
            footer.Children.Add(statusText);
            var hint = new TextBlock { Text = "关闭窗口将隐藏到系统托盘", FontSize = 11, Foreground = UiTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            Grid.SetColumn(hint, 2);
            footer.Children.Add(hint);
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);
            return grid;
        }

        private UIElement BuildLibrary()
        {
            var card = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = UiTheme.Border,
                BorderThickness = new Thickness(0, 0, 1, 0),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(0, 0, 18, 0)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var search = new Grid();
            searchInput.Style = UiTheme.TextInput;
            searchInput.Height = 40;
            searchInput.Padding = new Thickness(34, 0, 12, 0);
            searchInput.FontSize = 12.5;
            searchInput.ToolTip = "按标题搜索，回车刷新";
            search.Children.Add(searchInput);
            var searchGlyph = UiTheme.Glyph("\uE721", 13, UiTheme.TextMuted);
            searchGlyph.HorizontalAlignment = HorizontalAlignment.Left;
            searchGlyph.Margin = new Thickness(12, 0, 0, 0);
            searchGlyph.IsHitTestVisible = false;
            search.Children.Add(searchGlyph);
            var placeholder = new TextBlock
            {
                Text = "搜索壁纸标题…",
                FontSize = 12.5,
                Foreground = UiTheme.TextMuted,
                Margin = new Thickness(36, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            searchInput.TextChanged += delegate { placeholder.Visibility = string.IsNullOrEmpty(searchInput.Text) ? Visibility.Visible : Visibility.Collapsed; };
            search.Children.Add(placeholder);
            grid.Children.Add(search);

            var ratings = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 11, 0, 4) };
            everyoneInput.Content = "全年龄";
            pg13Input.Content = "PG13";
            matureInput.Content = "成人";
            unratedInput.Content = "未分级";
            foreach (CheckBox input in new[] { everyoneInput, pg13Input, matureInput, unratedInput })
            {
                input.Style = UiTheme.ChipCheckBox;
                ratings.Children.Add(input);
            }
            Grid.SetRow(ratings, 1);
            grid.Children.Add(ratings);

            libraryCountText.FontSize = 11.5;
            libraryCountText.Foreground = UiTheme.TextMuted;
            libraryCountText.Margin = new Thickness(2, 3, 0, 10);
            Grid.SetRow(libraryCountText, 2);
            grid.Children.Add(libraryCountText);

            var listHost = new Grid();
            wallpaperList.Style = UiTheme.WallpaperList;
            wallpaperList.ItemContainerStyle = UiTheme.WallpaperListItem;
            wallpaperList.ItemTemplate = CreateWallpaperTemplate();
            wallpaperList.Resources.Add(typeof(ScrollBar), UiTheme.ScrollBarStyle);
            listHost.Children.Add(wallpaperList);

            libraryEmptyState.HorizontalAlignment = HorizontalAlignment.Center;
            libraryEmptyState.VerticalAlignment = VerticalAlignment.Center;
            libraryEmptyState.IsHitTestVisible = false;
            libraryEmptyState.Visibility = Visibility.Collapsed;
            libraryEmptyState.Children.Add(UiTheme.Glyph("\uE8B9", 30, UiTheme.TextMuted));
            libraryEmptyTitle.FontSize = 13;
            libraryEmptyTitle.FontWeight = FontWeights.SemiBold;
            libraryEmptyTitle.Foreground = UiTheme.TextSecondary;
            libraryEmptyTitle.TextAlignment = TextAlignment.Center;
            libraryEmptyTitle.Margin = new Thickness(0, 10, 0, 0);
            libraryEmptyTitle.Text = "还没有可用的壁纸";
            libraryEmptyState.Children.Add(libraryEmptyTitle);
            libraryEmptyHint.FontSize = 11;
            libraryEmptyHint.Foreground = UiTheme.TextMuted;
            libraryEmptyHint.TextWrapping = TextWrapping.Wrap;
            libraryEmptyHint.TextAlignment = TextAlignment.Center;
            libraryEmptyHint.MaxWidth = 230;
            libraryEmptyHint.LineHeight = 18;
            libraryEmptyHint.Margin = new Thickness(0, 6, 0, 0);
            libraryEmptyHint.Text = "连接设备并下载壁纸后，这里会出现已缓存的作品。";
            libraryEmptyState.Children.Add(libraryEmptyHint);
            listHost.Children.Add(libraryEmptyState);
            Grid.SetRow(listHost, 3);
            grid.Children.Add(listHost);

            card.Child = grid;
            return card;
        }

        private UIElement BuildPlayer()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var titlePanel = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            titlePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titlePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock { Text = "ATELIER PREVIEW  /  当前预览", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Accent });
            heading.FontFamily = UiTheme.DisplayFont;
            heading.FontSize = 26;
            heading.FontWeight = FontWeights.SemiBold;
            heading.Foreground = UiTheme.TextPrimary;
            heading.TextTrimming = TextTrimming.CharacterEllipsis;
            heading.TextWrapping = TextWrapping.NoWrap;
            heading.Text = "选择一张壁纸开始";
            heading.Margin = new Thickness(0, 3, 0, 0);
            titleStack.Children.Add(heading);
            details.FontSize = 12;
            details.Foreground = UiTheme.TextSecondary;
            details.TextTrimming = TextTrimming.CharacterEllipsis;
            details.TextWrapping = TextWrapping.NoWrap;
            details.Margin = new Thickness(0, 5, 0, 0);
            details.Text = "从左侧壁纸库挑选一张已缓存的视频、Scene 或 Web 壁纸。";
            titleStack.Children.Add(details);
            titlePanel.Children.Add(titleStack);

            cacheActionBar.Orientation = Orientation.Horizontal;
            cacheActionBar.VerticalAlignment = VerticalAlignment.Bottom;
            cacheActionBar.Margin = new Thickness(10, 0, 0, 0);
            cacheActionBar.Visibility = Visibility.Collapsed;
            openCacheFolderButton.Style = UiTheme.SubtleButton;
            openCacheFolderButton.Height = 30;
            openCacheFolderButton.Padding = new Thickness(9, 0, 9, 0);
            openCacheFolderButton.Content = UiTheme.ButtonContent("打开文件目录", "\uE838", UiTheme.TextSecondary, 10.5);
            openCacheFolderButton.ToolTip = "在资源管理器中打开这张壁纸的本地缓存位置";
            cacheActionBar.Children.Add(openCacheFolderButton);
            deleteCacheButton.Style = UiTheme.SubtleButton;
            deleteCacheButton.Height = 30;
            deleteCacheButton.Padding = new Thickness(9, 0, 9, 0);
            deleteCacheButton.Margin = new Thickness(2, 0, 0, 0);
            deleteCacheButton.Content = UiTheme.ButtonContent("删除本地缓存", "\uE74D", UiTheme.Danger, 10.5);
            deleteCacheButton.ToolTip = "删除这张壁纸在本机上的缓存文件";
            cacheActionBar.Children.Add(deleteCacheButton);
            Grid.SetColumn(cacheActionBar, 1);
            titlePanel.Children.Add(cacheActionBar);
            root.Children.Add(titlePanel);

            var stageBorder = new Border
            {
                Background = UiTheme.Solid("#080705"),
                BorderBrush = UiTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 12)
            };
            UiTheme.ApplyRoundedClip(stageBorder, 14);
            var stage = new Grid();
            preview.LoadedBehavior = MediaState.Manual;
            preview.UnloadedBehavior = MediaState.Manual;
            preview.Stretch = Stretch.Uniform;
            stage.Children.Add(preview);

            previewPlaceholder.IsHitTestVisible = false;
            previewPlaceholder.Margin = new Thickness(24);
            var placeholderContent = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 460 };
            placeholderGlyph.FontFamily = UiTheme.IconFont;
            placeholderGlyph.FontSize = 34;
            placeholderGlyph.Foreground = UiTheme.TextMuted;
            placeholderGlyph.HorizontalAlignment = HorizontalAlignment.Center;
            placeholderGlyph.Text = "\uE8B9";
            placeholderContent.Children.Add(placeholderGlyph);
            placeholderTitle.FontFamily = UiTheme.DisplayFont;
            placeholderTitle.FontSize = 18;
            placeholderTitle.FontWeight = FontWeights.SemiBold;
            placeholderTitle.Foreground = UiTheme.TextPrimary;
            placeholderTitle.TextAlignment = TextAlignment.Center;
            placeholderTitle.Margin = new Thickness(0, 12, 0, 0);
            placeholderTitle.Text = "选择一张壁纸开始";
            placeholderContent.Children.Add(placeholderTitle);
            placeholderSub.FontSize = 12;
            placeholderSub.Foreground = UiTheme.TextSecondary;
            placeholderSub.TextWrapping = TextWrapping.Wrap;
            placeholderSub.TextAlignment = TextAlignment.Center;
            placeholderSub.LineHeight = 19;
            placeholderSub.Margin = new Thickness(0, 7, 0, 0);
            placeholderSub.Text = "视频、Scene 与 Web 壁纸都会在这里预览。";
            placeholderContent.Children.Add(placeholderSub);
            previewPlaceholder.Children.Add(placeholderContent);
            stage.Children.Add(previewPlaceholder);
            stageBorder.Child = stage;
            Grid.SetRow(stageBorder, 1);
            root.Children.Add(stageBorder);

            var actions = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            applyButton.Style = UiTheme.PrimaryButton;
            applyButton.Height = 46;
            applyButton.Padding = new Thickness(18, 0, 18, 0);
            applyButton.Content = UiTheme.ButtonContent("设为桌面壁纸", null, UiTheme.AccentInk, 13);
            actions.Children.Add(applyButton);
            pauseButton.Style = UiTheme.SecondaryButton;
            pauseButton.Height = 42;
            pauseButton.Padding = new Thickness(14, 0, 14, 0);
            pauseButton.Margin = new Thickness(8, 0, 0, 0);
            pauseButton.Content = UiTheme.ButtonContent("暂停桌面", "\uE769", UiTheme.TextPrimary, 11);
            Grid.SetColumn(pauseButton, 1);
            actions.Children.Add(pauseButton);
            stopButton.Style = UiTheme.SecondaryButton;
            stopButton.Height = 42;
            stopButton.Padding = new Thickness(14, 0, 14, 0);
            stopButton.Margin = new Thickness(8, 0, 0, 0);
            stopButton.Content = UiTheme.ButtonContent("停止壁纸", "\uE71A", UiTheme.TextPrimary, 11);
            stopButton.ToolTip = "停止桌面壁纸并恢复静态壁纸";
            Grid.SetColumn(stopButton, 2);
            actions.Children.Add(stopButton);
            Grid.SetRow(actions, 2);
            root.Children.Add(actions);

            var optionsBorder = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = UiTheme.Border,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(0, 12, 0, 0)
            };
            var options = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var modeLabel = UiTheme.Text("画面", 11.5, UiTheme.TextMuted, FontWeights.Normal);
            modeLabel.Margin = new Thickness(0, 0, 7, 0);
            options.Children.Add(modeLabel);
            fillScreenInput.Content = "填充";
            fillScreenInput.Style = UiTheme.ChipRadioButton;
            fillScreenInput.GroupName = "StretchMode";
            fillScreenInput.ToolTip = "填充屏幕，可能裁切画面";
            fillScreenInput.VerticalAlignment = VerticalAlignment.Center;
            options.Children.Add(fillScreenInput);
            fitScreenInput.Content = "完整";
            fitScreenInput.Style = UiTheme.ChipRadioButton;
            fitScreenInput.GroupName = "StretchMode";
            fitScreenInput.ToolTip = "保留完整画面，可能产生黑边";
            fitScreenInput.VerticalAlignment = VerticalAlignment.Center;
            options.Children.Add(fitScreenInput);
            options.Children.Add(new Border { Width = 1, Height = 16, Background = UiTheme.Border, Margin = new Thickness(8, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center });
            var volumeLabel = UiTheme.Text("音量", 11.5, UiTheme.TextMuted, FontWeights.Normal);
            volumeLabel.Margin = new Thickness(0, 0, 7, 0);
            options.Children.Add(volumeLabel);
            volumeSlider.Style = UiTheme.VolumeSlider;
            volumeSlider.Minimum = 0;
            volumeSlider.Maximum = 1;
            volumeSlider.Width = 140;
            volumeSlider.VerticalAlignment = VerticalAlignment.Center;
            volumeSlider.ToolTip = "桌面壁纸音量";
            options.Children.Add(volumeSlider);
            volumeValue.FontSize = 11.5;
            volumeValue.Foreground = UiTheme.TextSecondary;
            volumeValue.Width = 36;
            volumeValue.TextAlignment = TextAlignment.Right;
            volumeValue.VerticalAlignment = VerticalAlignment.Center;
            volumeValue.Margin = new Thickness(8, 0, 10, 0);
            options.Children.Add(volumeValue);
            muteInput.Content = "静音";
            muteInput.Style = UiTheme.ChipCheckBox;
            muteInput.Margin = new Thickness(0);
            muteInput.VerticalAlignment = VerticalAlignment.Center;
            options.Children.Add(muteInput);
            optionsBorder.Child = options;
            Grid.SetRow(optionsBorder, 3);
            root.Children.Add(optionsBorder);
            return root;
        }

        private static DataTemplate CreateWallpaperTemplate()
        {
            var template = new DataTemplate();
            var dock = new FrameworkElementFactory(typeof(DockPanel));
            dock.SetValue(DockPanel.LastChildFillProperty, true);

            var tile = new FrameworkElementFactory(typeof(Border));
            tile.SetValue(FrameworkElement.WidthProperty, 40.0);
            tile.SetValue(FrameworkElement.HeightProperty, 40.0);
            tile.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            tile.SetValue(DockPanel.DockProperty, Dock.Left);
            tile.SetBinding(Border.BackgroundProperty, new Binding("type") { Converter = new WallpaperTypeBrushConverter() });
            var code = new FrameworkElementFactory(typeof(TextBlock));
            code.SetBinding(TextBlock.TextProperty, new Binding("type") { Converter = new WallpaperTypeCodeConverter() });
            code.SetValue(TextBlock.ForegroundProperty, UiTheme.Solid("#FFF3E4"));
            code.SetValue(TextBlock.FontSizeProperty, 10.5);
            code.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            code.SetValue(TextBlock.FontFamilyProperty, UiTheme.Font);
            code.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            code.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            tile.AppendChild(code);
            dock.AppendChild(tile);

            var cachedBadge = new FrameworkElementFactory(typeof(Border));
            cachedBadge.SetValue(FrameworkElement.WidthProperty, 22.0);
            cachedBadge.SetValue(FrameworkElement.HeightProperty, 22.0);
            cachedBadge.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            cachedBadge.SetValue(Border.BackgroundProperty, UiTheme.Solid("#2B2216"));
            cachedBadge.SetValue(Border.BorderBrushProperty, UiTheme.Solid("#765A36"));
            cachedBadge.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cachedBadge.SetValue(DockPanel.DockProperty, Dock.Right);
            cachedBadge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cachedBadge.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 4, 0));
            cachedBadge.SetValue(FrameworkElement.ToolTipProperty, "已缓存到本机，可离线使用");
            cachedBadge.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, "已缓存到本机");
            cachedBadge.SetBinding(FrameworkElement.VisibilityProperty,
                new Binding(".") { Converter = new LocalCacheVisibilityConverter() });
            var cachedCheck = new FrameworkElementFactory(typeof(TextBlock));
            cachedCheck.SetValue(TextBlock.TextProperty, "\uE73E");
            cachedCheck.SetValue(TextBlock.FontFamilyProperty, UiTheme.IconFont);
            cachedCheck.SetValue(TextBlock.FontSizeProperty, 9.0);
            cachedCheck.SetValue(TextBlock.ForegroundProperty, UiTheme.Accent);
            cachedCheck.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cachedCheck.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cachedCheck.SetValue(FrameworkElement.IsHitTestVisibleProperty, false);
            cachedBadge.AppendChild(cachedCheck);
            dock.AppendChild(cachedBadge);

            var info = new FrameworkElementFactory(typeof(StackPanel));
            info.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            info.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 4, 0));
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new Binding("title"));
            title.SetValue(TextBlock.ForegroundProperty, UiTheme.TextPrimary);
            title.SetValue(TextBlock.FontSizeProperty, 14.0);
            title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            title.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            title.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
            info.AppendChild(title);
            var meta = new FrameworkElementFactory(typeof(TextBlock));
            meta.SetBinding(TextBlock.TextProperty, new Binding(".") { Converter = new WallpaperMetaConverter() });
            meta.SetValue(TextBlock.ForegroundProperty, UiTheme.TextMuted);
            meta.SetValue(TextBlock.FontSizeProperty, 11.5);
            meta.SetValue(TextBlock.MarginProperty, new Thickness(0, 5, 0, 0));
            meta.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            meta.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
            info.AppendChild(meta);
            dock.AppendChild(info);

            template.VisualTree = dock;
            return template;
        }

        private void UpdateAccountDisplay()
        {
            if (offlineMode)
            {
                accountNameText.Text = "离线模式";
                avatarText.Text = "W";
                accountServerText.Text = "仅显示本机缓存";
                switchAccountButton.Content = "联网登录";
                switchAccountButton.ToolTip = "登录设备或切换账号";
                return;
            }
            string name = string.IsNullOrWhiteSpace(accountUserName) ? "已连接设备" : accountUserName;
            accountNameText.Text = name;
            avatarText.Text = string.IsNullOrWhiteSpace(accountUserName) ? "W" : accountUserName.Substring(0, 1).ToUpperInvariant();
            string serverLabel = serverUrl ?? string.Empty;
            try
            {
                var uri = new Uri(serverUrl);
                serverLabel = uri.IsDefaultPort ? uri.Host : uri.Host + ":" + uri.Port;
            }
            catch { }
            accountServerText.Text = serverLabel;
            switchAccountButton.Content = "切换账号";
            switchAccountButton.ToolTip = "当前设备：" + serverUrl;
        }

        private void UpdateMaximizeGlyph()
        {
            bool maximized = WindowState == WindowState.Maximized;
            maximizeButton.Content = UiTheme.Glyph(maximized ? "\uE923" : "\uE922", 10, UiTheme.TextSecondary);
            maximizeButton.ToolTip = maximized ? "还原" : "最大化";
        }

        private void UpdateStageDefault()
        {
            ShowStage("\uE8B9", "选择一张壁纸开始", "视频、Scene 与 Web 壁纸都会在这里预览。");
            heading.Text = "选择一张壁纸开始";
            details.Text = "从左侧壁纸库挑选一张已缓存的视频、Scene 或 Web 壁纸。";
        }

        private void ShowStage(string glyph, string title, string subtitle)
        {
            placeholderGlyph.Text = glyph;
            placeholderTitle.Text = title;
            placeholderSub.Text = subtitle;
            previewPlaceholder.Visibility = Visibility.Visible;
        }

        private void HideStage()
        {
            previewPlaceholder.Visibility = Visibility.Collapsed;
        }

        private void ApplyPage(WallpaperPage page)
        {
            loadedItems = page == null || page.items == null ? new WallpaperItem[0] : page.items;
            if (!offlineMode) OfflineLibrary.RememberServerItems(loadedItems);
            ApplyRatingFilter();
            int count = loadedItems.Length;
            int visibleCount = wallpaperList.ItemsSource == null ? 0 : ((WallpaperItem[])wallpaperList.ItemsSource).Length;
            if (offlineMode)
            {
                SetStatus(count == 0
                    ? "没有找到可用的本机离线壁纸。请先联网登录并缓存壁纸。"
                    : (visibleCount == 0 ? "当前筛选条件下没有离线壁纸，请调整年龄分级或搜索条件。"
                        : "离线模式：显示 " + visibleCount + " / " + count + " 张本机缓存壁纸。"), false);
            }
            else
            {
                SetStatus(visibleCount == 0
                    ? (count == 0 ? "设备上还没有已下载的壁纸。先在 Web 端下载喜欢的作品。" : "当前筛选条件下没有壁纸，请调整年龄分级或搜索条件。")
                    : "显示 " + visibleCount + " / " + count + " 张已缓存支持的壁纸" + (page != null && page.total > count ? "，本期最多读取前 100 张" : string.Empty) + "。", false);
            }
            UpdateButtons();
        }

        private void ClearLibrary()
        {
            loadedItems = new WallpaperItem[0];
            wallpaperList.ItemsSource = null;
            libraryCountText.Text = string.Empty;
            libraryEmptyState.Visibility = Visibility.Collapsed;
            UpdateButtons();
        }

        private void ResetPreviewAll()
        {
            CancelDownload();
            currentVideoUri = null;
            currentRemoteVideoUri = null;
            currentDescriptor = null;
            mediaSourceError = null;
            DisposePreviewProxy();
            preview.Stop();
            preview.Close();
            preview.Source = null;
            UpdateStageDefault();
            UpdateButtons();
        }

        private void ClearLoadedPreview()
        {
            CancelDownload();
            currentVideoUri = null;
            currentRemoteVideoUri = null;
            currentDescriptor = null;
            mediaSourceError = null;
            DisposePreviewProxy();
            preview.Stop();
            preview.Close();
            preview.Source = null;
        }

        private async Task RefreshAsync(bool canRelogin = true)
        {
            if (offlineMode)
            {
                selectionVersion++;
                ResetPreviewAll();
                SetStatus("正在读取本机离线缓存…", false);
                ApplyPage(OfflineLibrary.LoadPage());
                return;
            }
            refreshButton.IsEnabled = false;
            bool expired = false;
            try
            {
                SetStatus("正在读取已缓存的壁纸…", false);
                WallpaperPage page = await api.GetVideosAsync(serverUrl, searchInput.Text, accountUserName, accountPassword);
                selectionVersion++;
                ResetPreviewAll();
                ApplyPage(page);
            }
            catch (AuthenticationRequiredException)
            {
                expired = true;
                ClearLibrary();
            }
            catch (Exception error)
            {
                ClearLibrary();
                SetStatus("连接失败：" + FriendlyError(error), true);
            }
            finally
            {
                refreshButton.IsEnabled = true;
                UpdateButtons();
            }
            if (expired)
            {
                if (canRelogin && PromptRelogin("登录已过期，请重新验证当前设备。"))
                {
                    await RefreshAsync(false);
                    return;
                }
                SetStatus(canRelogin ? "登录已过期，请点击右上角“切换账号”重新登录。" : "重新登录后仍无法访问，请检查 Basic Auth 或动态验证码。", true);
            }
        }

        private async Task LoadSelectedPreviewAsync(bool canRelogin = true)
        {
            var item = wallpaperList.SelectedItem as WallpaperItem;
            int version = ++selectionVersion;
            ClearLoadedPreview();
            UpdateButtons();
            if (item == null)
            {
                UpdateStageDefault();
                return;
            }
            heading.Text = item.title;
            details.Text = "工坊 ID " + item.workshopId + " · " + TypeLabel(item.type) + " · " + RatingLabel(item.contentRating);
            ShowStage("\uE768", "正在加载预览…", "请稍候。");
            SetStatus("正在加载预览…", false);
            AuthenticatedMediaProxy nextProxy = null;
            bool expired = false;
            try
            {
                if (offlineMode)
                {
                    if (item.type == "scene" || item.type == "web")
                    {
                        currentDescriptor = OfflineLibrary.LoadDescriptor(item);
                        if (currentDescriptor == null)
                            throw new InvalidOperationException("找不到这张壁纸的完整离线缓存，请重新登录并缓存壁纸。");
                        ShowStage(item.type == "scene" ? "\uE714" : "\uE774",
                            item.type == "scene" ? "Scene 壁纸 · 离线缓存" : "Web 壁纸 · 离线缓存",
                            "已在本机找到完整缓存，可以直接设为桌面壁纸。");
                        SetStatus("离线模式：" + (item.type == "scene" ? "Scene" : "Web") + " 壁纸已缓存，可直接设置。", false);
                        return;
                    }
                    Uri localVideo = OfflineLibrary.FindCachedVideo(item.workshopId);
                    if (localVideo == null)
                        throw new InvalidOperationException("找不到这张壁纸的离线视频文件，请重新登录并缓存壁纸。");
                    currentVideoUri = localVideo;
                    currentRemoteVideoUri = localVideo;
                    ShowStage("\uE768", "正在读取本地视频…", "离线模式使用本机缓存播放。");
                    preview.Source = localVideo;
                    preview.Volume = volumeSlider.Value;
                    preview.IsMuted = muteInput.IsChecked == true;
                    preview.Play();
                    SetStatus("离线模式：正在读取本地视频。", false);
                    return;
                }
                if (item.type == "scene" || item.type == "web")
                {
                    currentDescriptor = await api.GetDescriptorAsync(serverUrl, item.workshopId, accountUserName, accountPassword);
                    if (version != selectionVersion) return;
                    if (currentDescriptor.mode != "webwallgl" && currentDescriptor.mode != "web-sandbox")
                        throw new InvalidOperationException(currentDescriptor.message ?? "该壁纸不支持 Scene/Web 实时渲染");
                    ShowStage(item.type == "scene" ? "\uE714" : "\uE774", item.type == "scene" ? "Scene 壁纸" : "Web 壁纸", "需要完整缓存后才能设置，完成后可在桌面上直接交互。");
                    SetStatus((item.type == "scene" ? "Scene" : "Web") + " 壁纸需要完整缓存后才能设置。缓存完成后可在桌面上交互。", false);
                    return;
                }
                Uri remote = await api.GetVideoUriAsync(serverUrl, item.workshopId, accountUserName, accountPassword);
                Uri source = remote;
                string sessionCookie = api.GetCookieHeader(serverUrl);
                if (!string.IsNullOrWhiteSpace(accountUserName) || !string.IsNullOrWhiteSpace(sessionCookie))
                {
                    nextProxy = new AuthenticatedMediaProxy(remote, accountUserName, accountPassword, sessionCookie);
                    nextProxy.Failed += OnMediaSourceError;
                    source = nextProxy.Start();
                }
                if (version != selectionVersion)
                {
                    if (nextProxy != null) nextProxy.Dispose();
                    return;
                }
                previewProxy = nextProxy;
                currentVideoUri = source;
                currentRemoteVideoUri = remote;
                ShowStage("\uE768", "正在缓冲视频…", "加载完成后会自动开始播放。");
                preview.Source = source;
                preview.Volume = volumeSlider.Value;
                preview.IsMuted = muteInput.IsChecked == true;
                preview.Play();
                SetStatus("正在缓冲视频。非 faststart 的大文件需要先读取尾部索引，可能需要几十秒。", false);
            }
            catch (AuthenticationRequiredException)
            {
                expired = true;
                if (nextProxy != null && !ReferenceEquals(nextProxy, previewProxy)) nextProxy.Dispose();
                if (version == selectionVersion) SetStatus("登录已过期，正在等待重新验证…", true);
            }
            catch (Exception error)
            {
                if (nextProxy != null && !ReferenceEquals(nextProxy, previewProxy)) nextProxy.Dispose();
                if (version == selectionVersion)
                {
                    ShowStage("\uE7BA", "无法加载预览", FriendlyError(error));
                    SetStatus("无法加载预览：" + FriendlyError(error), true);
                }
            }
            finally { if (version == selectionVersion) UpdateButtons(); }
            if (expired && version == selectionVersion)
            {
                if (canRelogin && PromptRelogin("登录已过期，请重新验证当前设备。"))
                {
                    await LoadSelectedPreviewAsync(false);
                    return;
                }
                SetStatus(canRelogin ? "登录已过期，请点击右上角“切换账号”重新登录。" : "重新登录后仍无法加载预览，请检查账号或 Basic Auth。", true);
            }
        }

        private async void ApplyWallpaper(bool canRelogin = true)
        {
            var item = wallpaperList.SelectedItem as WallpaperItem;
            if (item == null || applying) return;
            RuntimeLog.Write("ApplyWallpaper 开始：" + item.workshopId +
                " focus=" + (Keyboard.FocusedElement == null ? "null" : Keyboard.FocusedElement.GetType().Name) +
                " captured=" + (Mouse.Captured == null ? "null" : Mouse.Captured.GetType().Name) +
                " left=" + Mouse.LeftButton + " right=" + Mouse.RightButton);
            CancelDownload();
            var cancellation = new CancellationTokenSource();
            downloadCancellation = cancellation;
            applying = true;
            wallpaperList.IsEnabled = false;
            UpdateButtons();
            bool expired = false;
            try
            {
                var progress = new Progress<double>(value => SetStatus(value < 0 ? "正在缓存壁纸到本地…" :
                    "正在缓存到本地 " + value.ToString("0%") + "，完成后自动设为壁纸。", false));
                string sessionCookie = api.GetCookieHeader(serverUrl);
                if (currentDescriptor != null && currentDescriptor.mode != "local-video")
                {
                    PackageCacheResult package = await PackageCache.GetAsync(api, serverUrl, currentDescriptor,
                        accountUserName, accountPassword, sessionCookie, progress, cancellation.Token);
                    var playbackDescriptor = new PreviewDescriptor
                    {
                        workshopId = currentDescriptor.workshopId,
                        mode = currentDescriptor.mode,
                        type = currentDescriptor.type,
                        resourceBaseUrl = package.ResourceBaseUrl,
                        entry = package.Entry
                    };
                    await StartWallpaperAsync(item, new VideoWallpaperWindow(playbackDescriptor, package.RootPath,
                        volumeSlider.Value, muteInput.IsChecked == true, fillScreenInput.IsChecked == true));
                }
                else
                {
                    if (currentRemoteVideoUri == null) return;
                    Uri localFile = await VideoCache.GetFileAsync(currentRemoteVideoUri, item.workshopId,
                        accountUserName, accountPassword, sessionCookie, progress, cancellation.Token);
                    await StartWallpaperAsync(item, new VideoWallpaperWindow(localFile,
                        volumeSlider.Value, muteInput.IsChecked == true, fillScreenInput.IsChecked == true));
                }
            }
            catch (AuthenticationRequiredException)
            {
                expired = true;
                SetStatus("登录已过期，正在等待重新验证…", true);
            }
            catch (OperationCanceledException)
            {
                SetStatus(cancellation.IsCancellationRequested ? "已取消缓存。" : "缓存请求超时，请稍后重试。", !cancellation.IsCancellationRequested);
            }
            catch (Exception error)
            {
                SetStatus("缓存失败：" + FriendlyError(error), true);
            }
            finally
            {
                applying = false;
                wallpaperList.IsEnabled = true;
                UpdateButtons();
            }
            if (expired)
            {
                if (canRelogin && PromptRelogin("登录已过期，请重新验证当前设备。"))
                {
                    ApplyWallpaper(false);
                    return;
                }
                SetStatus(canRelogin ? "登录已过期，请点击右上角“切换账号”重新登录。" : "重新登录后仍无法缓存壁纸，请检查账号、Basic Auth 或动态验证码。", true);
            }
        }

        private async Task SwitchAccountAsync()
        {
            if (reloginOpen || applying) return;
            reloginOpen = true;
            try
            {
                var login = new LoginWindow(settings) { Owner = this };
                if (login.ShowDialog() != true) return;
                api = login.Api;
                serverUrl = login.ServerUrl;
                accountUserName = login.UserName;
                accountPassword = login.Password;
                offlineMode = login.OfflineMode;
                UpdateAccountDisplay();
                searchInput.Text = string.Empty;
                selectionVersion++;
                ResetPreviewAll();
                if (login.InitialPage != null) ApplyPage(login.InitialPage);
                else await RefreshAsync(false);
            }
            finally
            {
                reloginOpen = false;
            }
        }

        private bool PromptRelogin(string notice)
        {
            if (reloginOpen) return false;
            reloginOpen = true;
            try
            {
                var login = new LoginWindow(settings, notice) { Owner = this };
                if (login.ShowDialog() != true) return false;
                api = login.Api;
                serverUrl = login.ServerUrl;
                accountUserName = login.UserName;
                accountPassword = login.Password;
                offlineMode = login.OfflineMode;
                UpdateAccountDisplay();
                if (offlineMode)
                {
                    searchInput.Text = string.Empty;
                    selectionVersion++;
                    ResetPreviewAll();
                    ApplyPage(login.InitialPage);
                }
                return true;
            }
            finally
            {
                reloginOpen = false;
            }
        }

        private async Task<bool> StartWallpaperAsync(WallpaperItem item, VideoWallpaperWindow next)
        {
            string lastPlaybackInfo = null;
            next.PlaybackFailed += delegate(string message) { SetStatus("桌面播放失败：" + message, true); };
            next.PlaybackStarted += delegate(string info)
            {
                lastPlaybackInfo = info;
                SetStatus("本地缓存播放：" + item.title + " · " + info + "。关闭窗口会隐藏到托盘，桌面壁纸继续播放。", false);
            };
            next.Closed += delegate
            {
                if (ReferenceEquals(wallpaper, next))
                {
                    wallpaper = null;
                    if (activeWallpaperId == item.workshopId) activeWallpaperId = null;
                }
                DisposeWallpaperProxy();
                UpdateButtons();
            };

            RuntimeLog.Write("StartWallpaperAsync：" + item.workshopId);
            SetStatus("正在准备壁纸：" + item.title, false);
            bool prepared;
            try { prepared = await next.PrepareAsync(); }
            catch (Exception exception)
            {
                SetStatus("壁纸准备失败：" + FriendlyError(exception), true);
                return false;
            }
            if (!prepared) return false;

            // 新壁纸已经准备好，再关闭旧壁纸并快速挂到桌面；准备阶段旧壁纸继续显示。
            RuntimeLog.Write("StartWallpaperAsync：准备完成，挂载前一键释放旧壁纸 " + item.workshopId);
            StopWallpaper();
            string attachFailure;
            try { attachFailure = next.AttachToDesktop(); }
            catch (Exception exception) { attachFailure = FriendlyError(exception); }
            if (attachFailure != null)
            {
                SetStatus("桌面播放失败：" + attachFailure, true);
                try { next.Close(); } catch { }
                return false;
            }
            wallpaper = next;
            activeWallpaperId = item.workshopId;
            // 缓存标记由转换器读取磁盘状态；刚完成缓存后刷新一次列表容器。
            wallpaperList.Items.Refresh();
            preview.Stop();
            if (lastPlaybackInfo != null)
                SetStatus("本地缓存播放：" + item.title + " · " + lastPlaybackInfo + "。关闭窗口会隐藏到托盘，桌面壁纸继续播放。", false);
            else
                SetStatus("正在打开本地壁纸：" + item.title, false);
            UpdateButtons();
            return true;
        }

        private void CancelDownload()
        {
            if (downloadCancellation == null) return;
            downloadCancellation.Cancel();
            downloadCancellation.Dispose();
            downloadCancellation = null;
            wallpaperList.IsEnabled = true;
        }

        private void OnClosing(object sender, CancelEventArgs args)
        {
            if (!exitConfirmed)
            {
                args.Cancel = true;
                HideToTray();
                return;
            }
            SaveSettings();
            CancelDownload();
            StopWallpaper();
            DisposePreviewProxy();
            preview.Stop();
            preview.Close();
            DisposeTrayIcon();
        }

        private void CreateTrayIcon()
        {
            trayMenu = new Forms.ContextMenuStrip();
            var openItem = new Forms.ToolStripMenuItem("打开主窗口");
            openItem.Click += delegate { ShowFromTray(); };
            trayMenu.Items.Add(openItem);
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            trayPauseItem = new Forms.ToolStripMenuItem("暂停桌面");
            trayPauseItem.Click += delegate { ToggleWallpaperPlayback(); };
            trayMenu.Items.Add(trayPauseItem);
            trayStopItem = new Forms.ToolStripMenuItem("停止桌面");
            trayStopItem.Click += delegate { StopWallpaper(); };
            trayMenu.Items.Add(trayStopItem);
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            var exitItem = new Forms.ToolStripMenuItem("退出程序");
            exitItem.Click += delegate { ExitFromTray(); };
            trayMenu.Items.Add(exitItem);
            trayMenu.Opening += delegate { UpdateTrayMenu(); };

            trayIcon = new Forms.NotifyIcon();
            trayIcon.Icon = AppIcon.CreateTrayIcon();
            trayIcon.Text = "Wallpaper Atelier";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.MouseClick += delegate(object sender, Forms.MouseEventArgs args)
            {
                if (args.Button == Forms.MouseButtons.Left) ShowFromTray();
            };
        }

        private void UpdateTrayMenu()
        {
            if (trayPauseItem == null || trayStopItem == null) return;
            bool available = wallpaper != null && !applying;
            trayPauseItem.Enabled = available;
            trayStopItem.Enabled = available;
            trayPauseItem.Text = wallpaper != null && wallpaper.IsPaused ? "继续桌面" : "暂停桌面";
        }

        private void HideToTray()
        {
            Hide();
            if (!trayHintShown && trayIcon != null)
            {
                trayHintShown = true;
                trayIcon.ShowBalloonTip(3000, "Wallpaper Atelier",
                    "主窗口已隐藏到系统托盘，桌面壁纸继续播放。右键托盘图标可退出程序。",
                    Forms.ToolTipIcon.Info);
            }
        }

        private void ShowFromTray()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(ShowFromTray));
                return;
            }
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Focus();
        }

        private void ExitFromTray()
        {
            exitConfirmed = true;
            Dispatcher.BeginInvoke(new Action(delegate { Close(); }));
        }

        private void DisposeTrayIcon()
        {
            if (trayIcon == null) return;
            var icon = trayIcon.Icon;
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIcon = null;
            if (trayMenu != null)
            {
                trayMenu.Dispose();
                trayMenu = null;
            }
            trayPauseItem = null;
            trayStopItem = null;
            if (icon != null) icon.Dispose();
        }

        private void StopWallpaper()
        {
            activeWallpaperId = null;
            if (wallpaper != null)
            {
                var closing = wallpaper;
                wallpaper = null;
                closing.Close();
            }
            DisposeWallpaperProxy();
            pauseButton.Content = UiTheme.ButtonContent("暂停桌面", "\uE769", UiTheme.TextPrimary, 11);
            UpdateButtons();
        }

        private void ToggleWallpaperPlayback()
        {
            if (wallpaper == null) return;
            wallpaper.TogglePlayback();
            if (wallpaper.IsPaused)
                pauseButton.Content = UiTheme.ButtonContent("继续桌面", "\uE768", UiTheme.TextPrimary, 11);
            else
                pauseButton.Content = UiTheme.ButtonContent("暂停桌面", "\uE769", UiTheme.TextPrimary, 11);
            SetStatus(wallpaper.IsPaused ? "桌面壁纸已暂停。" : "桌面壁纸继续播放。", false);
        }

        private void UpdateAudio()
        {
            double volume = volumeSlider.Value;
            bool muted = muteInput.IsChecked == true;
            volumeValue.Text = Math.Round(volume * 100) + "%";
            preview.Volume = volume;
            preview.IsMuted = muted;
            if (wallpaper != null) wallpaper.SetAudio(volume, muted);
            SaveSettings();
        }

        private void UpdateStretch()
        {
            bool fill = fillScreenInput.IsChecked == true;
            if (wallpaper != null) wallpaper.SetStretch(fill);
            SaveSettings();
        }

        private void ConfigureRatingInput(CheckBox input)
        {
            RoutedEventHandler changed = delegate
            {
                SaveSettings();
                ApplyRatingFilter();
            };
            input.Checked += changed;
            input.Unchecked += changed;
        }

        private void ApplyRatingFilter()
        {
            var items = new System.Collections.Generic.List<WallpaperItem>();
            string query = offlineMode ? (searchInput.Text ?? string.Empty).Trim() : string.Empty;
            foreach (WallpaperItem item in loadedItems)
            {
                bool show = item.contentRating == "everyone" ? everyoneInput.IsChecked == true :
                    item.contentRating == "pg13" ? pg13Input.IsChecked == true :
                    item.contentRating == "mature" ? matureInput.IsChecked == true : unratedInput.IsChecked == true;
                if (show && query.Length > 0)
                {
                    string title = item.title ?? string.Empty;
                    string id = item.workshopId ?? string.Empty;
                    show = title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                }
                if (show) items.Add(item);
            }
            wallpaperList.ItemsSource = items.ToArray();
            int total = loadedItems.Length;
            int visible = items.Count;
            libraryCountText.Text = total == 0 ? "暂无可用壁纸" : "显示 " + visible + " / " + total + " 张";
            if (visible == 0)
            {
                libraryEmptyState.Visibility = Visibility.Visible;
                libraryEmptyTitle.Text = total == 0 ? "还没有可用的壁纸" : "没有符合条件的壁纸";
                libraryEmptyHint.Text = total == 0
                    ? (offlineMode ? "离线模式只显示已经完整缓存到本机的壁纸。请先联网登录并缓存。" : "连接设备并下载壁纸后，这里会出现已缓存的作品。")
                    : "试试调整搜索关键词或年龄分级筛选。";
            }
            else
            {
                libraryEmptyState.Visibility = Visibility.Collapsed;
            }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var selected = wallpaperList.SelectedItem as WallpaperItem;
            bool isCurrent = selected != null && wallpaper != null && !string.IsNullOrEmpty(activeWallpaperId) &&
                string.Equals(selected.workshopId, activeWallpaperId, StringComparison.Ordinal);
            applyButton.IsEnabled = !applying && selected != null && !isCurrent &&
                (currentRemoteVideoUri != null || currentDescriptor != null);
            applyButton.Content = isCurrent
                ? UiTheme.ButtonContent("当前桌面壁纸", "\uE73E", UiTheme.AccentInk, 13)
                : UiTheme.ButtonContent("设为桌面壁纸", null, UiTheme.AccentInk, 13);
            stopButton.IsEnabled = !applying && wallpaper != null;
            pauseButton.IsEnabled = !applying && wallpaper != null;
            bool hasLocalCache = selected != null && OfflineLibrary.HasLocalCache(selected);
            cacheActionBar.Visibility = hasLocalCache ? Visibility.Visible : Visibility.Collapsed;
            openCacheFolderButton.IsEnabled = hasLocalCache && !applying;
            deleteCacheButton.IsEnabled = hasLocalCache && !applying;
        }

        private void OpenSelectedCacheFolder()
        {
            var item = wallpaperList.SelectedItem as WallpaperItem;
            if (item == null) return;
            string path = OfflineLibrary.GetLocalCachePath(item);
            if (string.IsNullOrEmpty(path))
            {
                SetStatus("找不到这张壁纸的本地缓存，可能已被移动或删除。", true);
                UpdateButtons();
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "/select,\"" + path + "\"",
                    UseShellExecute = true
                });
            }
            catch (Exception error)
            {
                SetStatus("无法打开文件目录：" + FriendlyError(error), true);
            }
        }

        private async Task DeleteSelectedCacheAsync()
        {
            if (applying) return;
            var item = wallpaperList.SelectedItem as WallpaperItem;
            if (item == null) return;
            string path = OfflineLibrary.GetLocalCachePath(item);
            if (string.IsNullOrEmpty(path))
            {
                SetStatus("找不到这张壁纸的本地缓存，可能已被移动或删除。", true);
                UpdateButtons();
                return;
            }

            bool wasActive = wallpaper != null && string.Equals(activeWallpaperId, item.workshopId, StringComparison.Ordinal);
            string message = "确定要删除《" + item.title + "》的本地缓存吗？\n\n";
            if (wasActive) message += "这是当前桌面壁纸，删除前会先停止壁纸并恢复静态壁纸。\n\n";
            message += "将删除：" + path + "\n\n这不会影响服务器上的壁纸列表。";
            if (MessageBox.Show(message, "删除本地缓存", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK)
                return;

            applying = true;
            wallpaperList.IsEnabled = false;
            UpdateButtons();
            try
            {
                if (wasActive) StopWallpaper();
                selectionVersion++;
                ClearLoadedPreview();
                UpdateStageDefault();
                wallpaperList.IsEnabled = false;
                await Task.Delay(120);
                string detail;
                if (!OfflineLibrary.DeleteLocalCache(item, out detail))
                {
                    SetStatus("删除本地缓存失败：" + detail, true);
                    return;
                }
                await RefreshAsync(false);
                SetStatus((wasActive ? "已停止当前壁纸并删除本地缓存：" : "已删除本地缓存：") + item.title + "。", false);
            }
            catch (Exception error)
            {
                SetStatus("删除本地缓存失败：" + FriendlyError(error), true);
            }
            finally
            {
                applying = false;
                wallpaperList.IsEnabled = true;
                UpdateButtons();
            }
        }

        private void DisposePreviewProxy()
        {
            if (previewProxy == null) return;
            previewProxy.Dispose();
            previewProxy = null;
        }

        private void DisposeWallpaperProxy()
        {
            if (wallpaperProxy == null) return;
            wallpaperProxy.Dispose();
            wallpaperProxy = null;
        }

        private void SaveSettings()
        {
            settings.Volume = volumeSlider.Value;
            settings.Muted = muteInput.IsChecked == true;
            settings.FillScreen = fillScreenInput.IsChecked == true;
            settings.RatingEveryone = everyoneInput.IsChecked == true;
            settings.RatingPg13 = pg13Input.IsChecked == true;
            settings.RatingMature = matureInput.IsChecked == true;
            settings.RatingUnrated = unratedInput.IsChecked == true;
            SettingsStore.Save(settings);
        }

        private void OnMediaSourceError(string message)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                mediaSourceError = message;
                SetStatus(message + "。详细日志：%LocalAppData%\\WallpaperManager\\desktop-media.log", true);
            }));
        }

        private void SetStatus(string message, bool error)
        {
            statusText.Text = message;
            statusText.Foreground = error ? UiTheme.Danger : UiTheme.TextSecondary;
            statusDot.Fill = error ? UiTheme.Danger : UiTheme.Accent;
        }

        private static string TypeLabel(string type)
        {
            if (type == "video") return "视频";
            if (type == "scene") return "Scene";
            if (type == "web") return "Web";
            return type;
        }

        private static string RatingLabel(string rating)
        {
            if (rating == "everyone") return "全年龄";
            if (rating == "pg13") return "PG13";
            if (rating == "mature") return "成人";
            return "未分级";
        }

        private static string FriendlyError(Exception error)
        {
            string details = ExceptionDetails(error);
            if (error is HttpRequestException) return "网络请求失败：" + details;
            var taskError = error as TaskCanceledException;
            if (taskError != null) return "等待服务器响应超时（140 秒）。请检查服务器是否仍在处理请求，或稍后重试。";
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
