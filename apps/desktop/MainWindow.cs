using System;
using System.ComponentModel;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace WallpaperManager.Desktop
{
    public sealed class MainWindow : Window
    {
        private static readonly Brush WindowBrush = Brush("#0B0F16");
        private static readonly Brush PanelBrush = Brush("#141B26");
        private static readonly Brush AccentBrush = Brush("#4B9CFF");
        private static readonly Brush MutedBrush = Brush("#94A3B8");
        private readonly ApiClient api = new ApiClient();
        private readonly DesktopSettings settings = SettingsStore.Load();
        private readonly TextBox serverInput = new TextBox();
        private readonly TextBox userInput = new TextBox();
        private readonly PasswordBox passwordInput = new PasswordBox();
        private readonly TextBox otpInput = new TextBox();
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
        private readonly ComboBox stretchInput = new ComboBox();
        private readonly TextBlock statusText = new TextBlock();
        private readonly CheckBox everyoneInput = new CheckBox();
        private readonly CheckBox pg13Input = new CheckBox();
        private readonly CheckBox matureInput = new CheckBox();
        private readonly CheckBox unratedInput = new CheckBox();
        private WallpaperItem[] loadedItems = new WallpaperItem[0];
        private VideoWallpaperWindow wallpaper;
        private AuthenticatedMediaProxy previewProxy;
        private AuthenticatedMediaProxy wallpaperProxy;
        private Uri currentVideoUri;
        private Uri currentRemoteVideoUri;
        private PreviewDescriptor currentDescriptor;
        private CancellationTokenSource downloadCancellation;
        private string mediaSourceError;
        private int selectionVersion;
        private bool exitConfirmed;
        private string sessionServer;

        public MainWindow()
        {
            Title = "Wallpaper Atelier · Windows 视频桌面";
            Icon = AppIcon.Create();
            Width = 1080;
            Height = 765;
            MinWidth = 850;
            MinHeight = 635;
            Background = WindowBrush;
            Foreground = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = BuildContent();
            System.Windows.Automation.AutomationProperties.SetAutomationId(refreshButton, "Refresh");
            System.Windows.Automation.AutomationProperties.SetAutomationId(wallpaperList, "WallpaperList");
            System.Windows.Automation.AutomationProperties.SetAutomationId(applyButton, "ApplyWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(stopButton, "StopWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(pauseButton, "PauseWallpaper");
            System.Windows.Automation.AutomationProperties.SetAutomationId(serverInput, "ServerAddress");
            System.Windows.Automation.AutomationProperties.SetAutomationId(userInput, "UserName");
            System.Windows.Automation.AutomationProperties.SetAutomationId(passwordInput, "Password");
            System.Windows.Automation.AutomationProperties.SetAutomationId(otpInput, "OneTimeCode");
            System.Windows.Automation.AutomationProperties.SetAutomationId(everyoneInput, "RatingEveryone");
            System.Windows.Automation.AutomationProperties.SetAutomationId(pg13Input, "RatingPg13");
            System.Windows.Automation.AutomationProperties.SetAutomationId(matureInput, "RatingMature");
            System.Windows.Automation.AutomationProperties.SetAutomationId(unratedInput, "RatingUnrated");
            ApplyButtonStyle(refreshButton, true);
            ApplyButtonStyle(applyButton, true);
            ApplyButtonStyle(stopButton, false);
            ApplyButtonStyle(pauseButton, false);
            serverInput.Text = settings.ServerUrl;
            userInput.Text = settings.UserName;
            volumeSlider.Value = settings.Volume;
            muteInput.IsChecked = settings.Muted;
            stretchInput.SelectedIndex = settings.FillScreen ? 0 : 1;
            everyoneInput.IsChecked = settings.RatingEveryone;
            pg13Input.IsChecked = settings.RatingPg13;
            matureInput.IsChecked = settings.RatingMature;
            unratedInput.IsChecked = settings.RatingUnrated;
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
            applyButton.Click += delegate { ApplyWallpaper(); };
            stopButton.Click += delegate { StopWallpaper(); };
            pauseButton.Click += delegate { ToggleWallpaperPlayback(); };
            volumeSlider.ValueChanged += delegate { UpdateAudio(); };
            muteInput.Checked += delegate { UpdateAudio(); };
            muteInput.Unchecked += delegate { UpdateAudio(); };
            stretchInput.SelectionChanged += delegate { UpdateStretch(); };
            preview.MediaFailed += delegate(object sender, ExceptionRoutedEventArgs args)
            {
                string detail = mediaSourceError ?? args.ErrorException.Message + "。可能是视频编码不受 Windows MediaElement 支持（如 HEVC/AV1/WebM），或视频源响应异常。";
                SetStatus("预览失败：" + detail, true);
            };
            preview.MediaOpened += delegate
            {
                mediaSourceError = null;
                SetStatus("预览已打开：" + preview.NaturalVideoWidth + "×" + preview.NaturalVideoHeight + "。大文件首次读取索引可能需要几十秒。", false);
            };
            preview.MediaEnded += delegate { preview.Position = TimeSpan.Zero; preview.Play(); };
            Loaded += async delegate { await RefreshAsync(); };
            Application.Current.SessionEnding += delegate { exitConfirmed = true; };
            Closing += OnClosing;
            UpdateButtons();
        }

        private UIElement BuildContent()
        {
            var root = new Grid { Margin = new Thickness(20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var connection = new Border { Background = PanelBrush, CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 16) };
            var connectionGrid = new Grid();
            connectionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            connectionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            connectionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            connectionGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            connectionGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            connectionGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            connectionGrid.Children.Add(Text("设备地址", 0, 0));
            serverInput.Margin = new Thickness(12, 0, 12, 6);
            serverInput.VerticalContentAlignment = VerticalAlignment.Center;
            serverInput.Padding = new Thickness(8, 6, 8, 6);
            serverInput.ToolTip = "局域网填 http://树莓派IP:8083；带认证的域名通常应填 HTTPS";
            Grid.SetColumn(serverInput, 1);
            connectionGrid.Children.Add(serverInput);
            connectionGrid.Children.Add(Text("Basic Auth", 1, 0));
            var credentials = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
            userInput.Width = 180;
            userInput.Padding = new Thickness(8, 5, 8, 5);
            userInput.ToolTip = "可选。服务器返回 401 时填写 Basic Auth 账号";
            credentials.Children.Add(userInput);
            passwordInput.Width = 180;
            passwordInput.Margin = new Thickness(8, 0, 8, 0);
            passwordInput.Padding = new Thickness(8, 5, 8, 5);
            passwordInput.ToolTip = "密码仅用于本次运行，不会保存到磁盘";
            credentials.Children.Add(passwordInput);
            var passwordNote = Text("账号 / 密码（密码不保存）", 0, 0);
            passwordNote.FontSize = 11;
            credentials.Children.Add(passwordNote);
            Grid.SetRow(credentials, 1);
            Grid.SetColumn(credentials, 1);
            connectionGrid.Children.Add(credentials);
            connectionGrid.Children.Add(Text("动态验证码", 2, 0));
            otpInput.Width = 180;
            otpInput.MaxLength = 6;
            otpInput.Margin = new Thickness(12, 6, 0, 0);
            otpInput.Padding = new Thickness(8, 5, 8, 5);
            otpInput.HorizontalAlignment = HorizontalAlignment.Left;
            otpInput.ToolTip = "可选。输入 Authenticator 当前 6 位验证码，仅用于本次登录，不保存";
            Grid.SetRow(otpInput, 2);
            Grid.SetColumn(otpInput, 1);
            connectionGrid.Children.Add(otpInput);
            refreshButton.Content = "连接并读取";
            refreshButton.Padding = new Thickness(16, 7, 16, 7);
            refreshButton.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRowSpan(refreshButton, 3);
            Grid.SetColumn(refreshButton, 2);
            connectionGrid.Children.Add(refreshButton);
            connection.Child = connectionGrid;
            root.Children.Add(connection);

            var content = new Grid();
            Grid.SetRow(content, 1);
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var library = new Grid { Margin = new Thickness(0, 0, 16, 0) };
            library.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            library.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            library.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            searchInput.Padding = new Thickness(10, 8, 10, 8);
            searchInput.Margin = new Thickness(0, 0, 0, 10);
            searchInput.ToolTip = "按标题搜索，回车刷新";
            searchInput.Text = string.Empty;
            library.Children.Add(searchInput);
            var ratings = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            everyoneInput.Content = "全年龄";
            pg13Input.Content = "PG13";
            matureInput.Content = "成人";
            unratedInput.Content = "未分级";
            foreach (CheckBox input in new[] { everyoneInput, pg13Input, matureInput, unratedInput })
            {
                input.Foreground = Brushes.White;
                input.Margin = new Thickness(0, 0, 12, 0);
                ratings.Children.Add(input);
            }
            Grid.SetRow(ratings, 1);
            library.Children.Add(ratings);
            wallpaperList.Background = PanelBrush;
            wallpaperList.BorderThickness = new Thickness(0);
            wallpaperList.Padding = new Thickness(6);
            wallpaperList.ItemTemplate = CreateWallpaperTemplate();
            Grid.SetRow(wallpaperList, 2);
            library.Children.Add(wallpaperList);
            content.Children.Add(library);

            var playerPanel = new Grid();
            Grid.SetColumn(playerPanel, 1);
            playerPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            playerPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            playerPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            playerPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var titlePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            heading.FontSize = 22;
            heading.FontWeight = FontWeights.SemiBold;
            heading.Text = "选择一张已下载的视频壁纸";
            heading.TextTrimming = TextTrimming.CharacterEllipsis;
            titlePanel.Children.Add(heading);
            details.Foreground = MutedBrush;
            details.Margin = new Thickness(0, 5, 0, 0);
            details.Text = "视频流式播放；认证流量仅通过本机转发";
            titlePanel.Children.Add(details);
            playerPanel.Children.Add(titlePanel);
            var previewBorder = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(12), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 14) };
            preview.LoadedBehavior = MediaState.Manual;
            preview.UnloadedBehavior = MediaState.Manual;
            preview.Stretch = Stretch.Uniform;
            previewBorder.Child = preview;
            Grid.SetRow(previewBorder, 1);
            playerPanel.Children.Add(previewBorder);

            var actions = new UniformGrid { Rows = 1, Columns = 3, Margin = new Thickness(0, 0, 0, 12) };
            applyButton.Content = "设为桌面壁纸";
            applyButton.Margin = new Thickness(0, 0, 8, 0);
            applyButton.Padding = new Thickness(12, 10, 12, 10);
            actions.Children.Add(applyButton);
            pauseButton.Content = "暂停桌面";
            pauseButton.Margin = new Thickness(0, 0, 8, 0);
            pauseButton.Padding = new Thickness(12, 10, 12, 10);
            actions.Children.Add(pauseButton);
            stopButton.Content = "停止桌面壁纸";
            stopButton.Padding = new Thickness(12, 10, 12, 10);
            actions.Children.Add(stopButton);
            Grid.SetRow(actions, 2);
            playerPanel.Children.Add(actions);

            var options = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetRow(options, 3);
            options.Children.Add(Text("画面", 0, 0));
            stretchInput.Width = 175;
            stretchInput.Margin = new Thickness(8, 0, 20, 0);
            stretchInput.Items.Add("填充屏幕（可能裁切）");
            stretchInput.Items.Add("完整画面（可能黑边）");
            options.Children.Add(stretchInput);
            options.Children.Add(Text("音量", 0, 0));
            volumeSlider.Minimum = 0;
            volumeSlider.Maximum = 1;
            volumeSlider.Width = 130;
            volumeSlider.Margin = new Thickness(8, 0, 16, 0);
            volumeSlider.VerticalAlignment = VerticalAlignment.Center;
            options.Children.Add(volumeSlider);
            muteInput.Content = "静音";
            muteInput.Foreground = Brushes.White;
            muteInput.VerticalAlignment = VerticalAlignment.Center;
            options.Children.Add(muteInput);
            playerPanel.Children.Add(options);
            content.Children.Add(playerPanel);
            root.Children.Add(content);

            statusText.Foreground = MutedBrush;
            statusText.Margin = new Thickness(2, 14, 2, 0);
            statusText.Text = "输入设备地址后连接。关闭按钮默认最小化，可勾选退出程序。";
            statusText.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(statusText, 2);
            root.Children.Add(statusText);
            return root;
        }

        private async Task<string> PrepareSessionAsync(string server)
        {
            string code = otpInput.Text.Trim();
            if (code.Length > 0 && sessionServer != server)
            {
                await api.LoginAsync(server, code, userInput.Text.Trim(), passwordInput.Password);
                sessionServer = server;
            }
            return api.GetCookieHeader(server);
        }

        private async Task RefreshAsync()
        {
            refreshButton.IsEnabled = false;
            try
            {
                string server = ApiClient.NormalizeServer(serverInput.Text);
                serverInput.Text = server;
                settings.ServerUrl = server;
                SaveSettings();
                SetStatus("正在验证会话并读取已下载视频…", false);
                await PrepareSessionAsync(server);
                WallpaperPage page = await api.GetVideosAsync(server, searchInput.Text, userInput.Text.Trim(), passwordInput.Password);
                selectionVersion++;
                loadedItems = page.items ?? new WallpaperItem[0];
                ApplyRatingFilter();
                currentVideoUri = null;
                currentRemoteVideoUri = null;
                currentDescriptor = null;
                CancelDownload();
                DisposePreviewProxy();
                preview.Stop();
                preview.Close();
                preview.Source = null;
                int count = loadedItems.Length;
                int visibleCount = ((WallpaperItem[])wallpaperList.ItemsSource).Length;
                SetStatus(visibleCount == 0 ? "当前筛选条件下没有壁纸，请调整年龄分级或搜索条件。" :
                    "显示 " + visibleCount + " / " + count + " 张已缓存支持的壁纸" + (page.total > count ? "，本期最多读取前 100 张" : string.Empty) + "。", false);
            }
            catch (AuthenticationRequiredException)
            {
                sessionServer = null;
                wallpaperList.ItemsSource = null;
                SetStatus("会话已失效，请重新输入当前动态验证码后再次连接。", true);
            }
            catch (Exception error)
            {
                wallpaperList.ItemsSource = null;
                SetStatus("连接失败：" + FriendlyError(error), true);
            }
            finally
            {
                refreshButton.IsEnabled = true;
                UpdateButtons();
            }
        }

        private async Task LoadSelectedPreviewAsync()
        {
            var item = wallpaperList.SelectedItem as WallpaperItem;
            int version = ++selectionVersion;
            currentVideoUri = null;
            currentRemoteVideoUri = null;
            currentDescriptor = null;
            CancelDownload();
            mediaSourceError = null;
            DisposePreviewProxy();
            preview.Stop();
            preview.Close();
            preview.Source = null;
            UpdateButtons();
            if (item == null) return;
            heading.Text = item.title;
            details.Text = "工坊 ID " + item.workshopId + " · " + TypeLabel(item.type) + " · " + RatingLabel(item.contentRating);
            SetStatus("正在加载视频预览…", false);
            AuthenticatedMediaProxy nextProxy = null;
            try
            {
                if (item.type == "scene" || item.type == "web")
                {
                    currentDescriptor = await api.GetDescriptorAsync(serverInput.Text, item.workshopId, userInput.Text.Trim(), passwordInput.Password);
                    if (version != selectionVersion) return;
                    if (currentDescriptor.mode != "webwallgl" && currentDescriptor.mode != "web-sandbox")
                        throw new InvalidOperationException(currentDescriptor.message ?? "该壁纸不支持 Scene/Web 实时渲染");
                    SetStatus((item.type == "scene" ? "Scene" : "Web") + " 壁纸需要完整缓存后才能设置。缓存完成后可在桌面上交互。", false);
                    return;
                }
                string userName = userInput.Text.Trim();
                string sessionCookie = await PrepareSessionAsync(serverInput.Text);
                Uri remote = await api.GetVideoUriAsync(serverInput.Text, item.workshopId, userName, passwordInput.Password);
                Uri source = remote;
                if (!string.IsNullOrWhiteSpace(userName) || !string.IsNullOrWhiteSpace(sessionCookie))
                {
                    nextProxy = new AuthenticatedMediaProxy(remote, userName, passwordInput.Password, sessionCookie);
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
                preview.Source = source;
                preview.Volume = volumeSlider.Value;
                preview.IsMuted = muteInput.IsChecked == true;
                preview.Play();
                SetStatus("正在缓冲视频。非 faststart 的大文件需要先读取尾部索引，可能需要几十秒。", false);
            }
            catch (AuthenticationRequiredException)
            {
                sessionServer = null;
                if (nextProxy != null && !ReferenceEquals(nextProxy, previewProxy)) nextProxy.Dispose();
                if (version == selectionVersion) SetStatus("会话已失效，请重新输入当前动态验证码后再次选择壁纸。", true);
            }
            catch (Exception error)
            {
                if (nextProxy != null && !ReferenceEquals(nextProxy, previewProxy)) nextProxy.Dispose();
                if (version == selectionVersion) SetStatus("无法加载视频：" + FriendlyError(error), true);
            }
            finally { if (version == selectionVersion) UpdateButtons(); }
        }

        private async void ApplyWallpaper()
        {
            var item = wallpaperList.SelectedItem as WallpaperItem;
            if (item == null) return;
            CancelDownload();
            var cancellation = new CancellationTokenSource();
            downloadCancellation = cancellation;
            wallpaperList.IsEnabled = false;
            applyButton.IsEnabled = false;
            try
            {
                var progress = new Progress<double>(value => SetStatus(value < 0 ? "正在缓存视频到本地…" :
                    "正在缓存视频到本地 " + value.ToString("0%") + "，完成后自动设为壁纸。", false));
                string sessionCookie = await PrepareSessionAsync(serverInput.Text);
                if (currentDescriptor != null && currentDescriptor.mode != "local-video")
                {
                    PackageCacheResult package = await PackageCache.GetAsync(api, serverInput.Text, currentDescriptor,
                        userInput.Text.Trim(), passwordInput.Password, sessionCookie, progress, cancellation.Token);
                    var playbackDescriptor = new PreviewDescriptor
                    {
                        workshopId = currentDescriptor.workshopId,
                        mode = currentDescriptor.mode,
                        type = currentDescriptor.type,
                        resourceBaseUrl = package.ResourceBaseUrl,
                        entry = package.Entry
                    };
                    StopWallpaper();
                    StartWallpaper(item, new VideoWallpaperWindow(playbackDescriptor, package.RootPath,
                        volumeSlider.Value, muteInput.IsChecked == true, stretchInput.SelectedIndex == 0));
                }
                else
                {
                    if (currentRemoteVideoUri == null) return;
                    Uri localFile = await VideoCache.GetFileAsync(currentRemoteVideoUri, item.workshopId,
                        userInput.Text.Trim(), passwordInput.Password, sessionCookie, progress, cancellation.Token);
                    StopWallpaper();
                    StartWallpaper(item, new VideoWallpaperWindow(localFile,
                        volumeSlider.Value, muteInput.IsChecked == true, stretchInput.SelectedIndex == 0));
                }
            }
            catch (AuthenticationRequiredException)
            {
                sessionServer = null;
                SetStatus("会话已失效，请重新输入当前动态验证码后再次设置壁纸。", true);
            }
            catch (OperationCanceledException)
            {
                SetStatus("已取消视频缓存。", false);
            }
            catch (Exception error)
            {
                SetStatus("视频缓存失败：" + FriendlyError(error), true);
            }
            finally
            {
                wallpaperList.IsEnabled = true;
                UpdateButtons();
            }
        }

        private void StartWallpaper(WallpaperItem item, VideoWallpaperWindow next)
        {
            wallpaper = next;
            next.PlaybackFailed += delegate(string message) { SetStatus("桌面播放失败：" + message, true); };
            next.PlaybackStarted += delegate(string info)
            {
                SetStatus("本地缓存播放：" + item.title + " · " + info + "。默认关闭仅最小化，勾选退出后才会停止壁纸。", false);
            };
            next.Closed += delegate
            {
                if (ReferenceEquals(wallpaper, next)) wallpaper = null;
                DisposeWallpaperProxy();
                UpdateButtons();
            };
            if (!next.Start())
            {
                SetStatus(next.AttachError ?? "无法创建桌面播放窗口", true);
                return;
            }
            preview.Stop();
            SetStatus("正在打开本地视频：" + item.title, false);
            UpdateButtons();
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
                var dialog = new CloseConfirmWindow { Owner = this };
                if (dialog.ShowDialog() != true) return;
                if (dialog.ExitProgram)
                {
                    exitConfirmed = true;
                    Dispatcher.BeginInvoke(new Action(Close));
                }
                else
                {
                    WindowState = WindowState.Minimized;
                }
                return;
            }
            SaveSettings();
            CancelDownload();
            StopWallpaper();
            DisposePreviewProxy();
            preview.Stop();
            preview.Close();
        }

        private void StopWallpaper()
        {
            if (wallpaper != null)
            {
                var closing = wallpaper;
                wallpaper = null;
                closing.Close();
            }
            DisposeWallpaperProxy();
            pauseButton.Content = "暂停桌面";
            UpdateButtons();
        }

        private void ToggleWallpaperPlayback()
        {
            if (wallpaper == null) return;
            wallpaper.TogglePlayback();
            pauseButton.Content = wallpaper.IsPaused ? "继续桌面" : "暂停桌面";
            SetStatus(wallpaper.IsPaused ? "桌面视频已暂停。" : "桌面视频继续播放。", false);
        }

        private void UpdateAudio()
        {
            double volume = volumeSlider.Value;
            bool muted = muteInput.IsChecked == true;
            preview.Volume = volume;
            preview.IsMuted = muted;
            if (wallpaper != null) wallpaper.SetAudio(volume, muted);
            SaveSettings();
        }

        private void UpdateStretch()
        {
            if (wallpaper != null) wallpaper.SetStretch(stretchInput.SelectedIndex == 0);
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
            foreach (WallpaperItem item in loadedItems)
            {
                bool show = item.contentRating == "everyone" ? everyoneInput.IsChecked == true :
                    item.contentRating == "pg13" ? pg13Input.IsChecked == true :
                    item.contentRating == "mature" ? matureInput.IsChecked == true : unratedInput.IsChecked == true;
                if (show) items.Add(item);
            }
            wallpaperList.ItemsSource = items.ToArray();
        }

        private void UpdateButtons()
        {
            applyButton.IsEnabled = wallpaperList.SelectedItem != null && (currentRemoteVideoUri != null || currentDescriptor != null);
            stopButton.IsEnabled = wallpaper != null;
            pauseButton.IsEnabled = wallpaper != null;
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
            settings.ServerUrl = serverInput.Text;
            settings.UserName = userInput.Text.Trim();
            settings.Volume = volumeSlider.Value;
            settings.Muted = muteInput.IsChecked == true;
            settings.FillScreen = stretchInput.SelectedIndex != 1;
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
                if (message.Contains("401")) sessionServer = null;
                mediaSourceError = message;
                SetStatus(message + "。详细日志：%LocalAppData%\\WallpaperManager\\desktop-media.log", true);
            }));
        }

        private void SetStatus(string message, bool error)
        {
            statusText.Text = message;
            statusText.Foreground = error ? Brush("#FF8585") : MutedBrush;
        }

        private static DataTemplate CreateWallpaperTemplate()
        {
            var template = new DataTemplate();
            var panel = new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.MarginProperty, new Thickness(8, 9, 8, 9));
            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new Binding("title"));
            title.SetValue(TextBlock.ForegroundProperty, Brushes.White);
            title.SetValue(TextBlock.FontSizeProperty, 14.0);
            title.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            panel.AppendChild(title);
            var id = new FrameworkElementFactory(typeof(TextBlock));
            id.SetBinding(TextBlock.TextProperty, new Binding("workshopId"));
            id.SetValue(TextBlock.ForegroundProperty, MutedBrush);
            id.SetValue(TextBlock.FontSizeProperty, 11.0);
            id.SetValue(TextBlock.MarginProperty, new Thickness(0, 4, 0, 0));
            panel.AppendChild(id);
            template.VisualTree = panel;
            return template;
        }

        private static TextBlock Text(string value, int row, int column)
        {
            var text = new TextBlock { Text = value, Foreground = MutedBrush, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(text, row);
            Grid.SetColumn(text, column);
            return text;
        }

        private static Brush Brush(string color) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); }

        private static void ApplyButtonStyle(Button button, bool accent)
        {
            button.Background = accent ? AccentBrush : PanelBrush;
            button.Foreground = Brushes.White;
            button.BorderThickness = new Thickness(0);
            button.Cursor = Cursors.Hand;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            template.VisualTree = border;
            button.Template = template;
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
