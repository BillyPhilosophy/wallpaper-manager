using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WallpaperManager.Desktop
{
    public sealed class VideoWallpaperWindow : Window
    {
        private readonly Microsoft.Web.WebView2.Wpf.WebView2 webView = new Microsoft.Web.WebView2.Wpf.WebView2();
        private DesktopInputForwarder inputForwarder;
        private readonly DispatcherTimer zOrderTimer = new DispatcherTimer();
        private readonly Uri source;
        private readonly PreviewDescriptor descriptor;
        private readonly string packageRoot;
        private string attachError;

        public event Action<string> PlaybackFailed;
        public event Action<string> PlaybackStarted;

        public VideoWallpaperWindow(Uri source, double volume, bool muted, bool fillScreen)
        {
            this.source = source;
            InitializeWindow();
        }

        public VideoWallpaperWindow(PreviewDescriptor descriptor, string packageRoot, double volume, bool muted, bool fillScreen)
        {
            this.descriptor = descriptor;
            this.packageRoot = packageRoot;
            InitializeWindow();
        }

        private void InitializeWindow()
        {
            Title = "Wallpaper Atelier Desktop Player";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = false;
            Background = Brushes.Black;
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            webView.DefaultBackgroundColor = System.Drawing.Color.Black;
            webView.CreationProperties = new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties
            {
                AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"
            };
            Content = webView;
            zOrderTimer.Interval = TimeSpan.FromMilliseconds(1000);
            zOrderTimer.Tick += delegate { NativeDesktop.MaintainWallpaperZOrder(new WindowInteropHelper(this).Handle); };
            Closed += delegate
            {
                zOrderTimer.Stop();
                if (inputForwarder != null) inputForwarder.Dispose();
                try { webView.Dispose(); }
                finally { NativeDesktop.RestoreWallpaperLayer(); }
            };
        }

        public bool Start()
        {
            ContentRendered += async delegate
            {
                try
                {
                    if (descriptor != null) inputForwarder = new DesktopInputForwarder(webView);
                    await InitializePlayerAsync();
                    attachError = NativeDesktop.Attach(new WindowInteropHelper(this).Handle);
                    if (attachError != null)
                    {
                        if (PlaybackFailed != null) PlaybackFailed(attachError);
                        Close();
                        return;
                    }
                    if (descriptor != null) inputForwarder.Start();
                    zOrderTimer.Start();
                }
                catch (Exception error)
                {
                    if (PlaybackFailed != null) PlaybackFailed("WebView2 初始化失败：" + error.Message);
                    Close();
                }
            };
            Show();
            return true;
        }

        private async Task InitializePlayerAsync()
        {
            await webView.EnsureCoreWebView2Async();
            var settings = webView.CoreWebView2.Settings;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.AreDefaultScriptDialogsEnabled = false;
            webView.CoreWebView2.NewWindowRequested += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs args) { args.Handled = true; };
            webView.CoreWebView2.FrameCreated += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2FrameCreatedEventArgs args)
            {
                if (inputForwarder != null) inputForwarder.SetTargetFrame(args.Frame);
            };
            webView.CoreWebView2.WebMessageReceived += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs args)
            {
                var serializer = new DataContractJsonSerializer(typeof(PlayerMessage));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(args.WebMessageAsJson)))
                {
                    var message = (PlayerMessage)serializer.ReadObject(stream);
                    if (message.type == "opened" && PlaybackStarted != null)
                    {
                        string text = !string.IsNullOrWhiteSpace(message.message) ? message.message :
                            message.width + "×" + message.height + " · " + message.duration.ToString("0.0") + " 秒";
                        PlaybackStarted(text);
                    }
                    if (message.type == "failed" && PlaybackFailed != null) PlaybackFailed(message.message);
                }
            };
            if (descriptor != null) InitializePackagePlayer();
            else InitializeVideoPlayer();
        }

        private void InitializeVideoPlayer()
        {
            string mediaUri = source.AbsoluteUri;
            if (source.IsFile)
            {
                webView.CoreWebView2.SetVirtualHostNameToFolderMapping("wallpaper.local",
                    Path.GetDirectoryName(source.LocalPath),
                    Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
                mediaUri = "https://wallpaper.local/" + Uri.EscapeDataString(Path.GetFileName(source.LocalPath));
            }
            string encodedUri = System.Web.HttpUtility.JavaScriptStringEncode(mediaUri);
            string html = "<!doctype html><html><head><meta charset='utf-8'><style>html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#000}video{width:100%;height:100%;object-fit:cover}</style></head><body>" +
                "<video id='player' src='" + encodedUri + "' autoplay loop playsinline></video><script>" +
                "const player=document.getElementById('player');" +
                "player.addEventListener('loadedmetadata',()=>chrome.webview.postMessage({type:'opened',width:player.videoWidth,height:player.videoHeight,duration:player.duration}));" +
                "player.addEventListener('error',()=>chrome.webview.postMessage({type:'failed',message:player.error&&player.error.message||'视频加载失败'}));" +
                "player.play().catch(error=>chrome.webview.postMessage({type:'failed',message:error.message}));" +
                "</script></body></html>";
            webView.NavigateToString(html);
        }

        private void InitializePackagePlayer()
        {
            webView.CoreWebView2.SetVirtualHostNameToFolderMapping("wallpaper.local", packageRoot,
                Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
            webView.CoreWebView2.SetVirtualHostNameToFolderMapping("runtime.local", Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Runtime"),
                Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
            string json = Serialize(descriptor);
            string html = "<!doctype html><html><head><meta charset='utf-8'><style>html,body,iframe{margin:0;width:100%;height:100%;overflow:hidden;background:#000;border:0}</style></head><body>" +
                "<iframe id='preview' src='https://runtime.local/preview.html' sandbox='allow-scripts allow-same-origin allow-pointer-lock'></iframe><script>" +
                "const descriptor=" + json + ";const frame=document.getElementById('preview');" +
                "frame.addEventListener('load',()=>frame.contentWindow.postMessage({type:'wm-preview-mount',descriptor,options:{fit:'cover',fps:45,interactive:true,autoQuality:true}},'*'));" +
                "window.addEventListener('message',event=>{" +
                "if(event.data&&event.data.type==='wm-preview-quality')chrome.webview.postMessage({type:'opened',message:'" + (descriptor.type == "scene" ? "Scene" : "Web") + " · '+(event.data.fps||0)+' FPS'});" +
                "if(event.data&&event.data.type==='wm-preview-error')chrome.webview.postMessage({type:'failed',message:event.data.message||'壁纸渲染失败'});" +
                "});</script></body></html>";
            webView.NavigateToString(html);
        }

        private string Serialize(PreviewDescriptor value)
        {
            var serializer = new DataContractJsonSerializer(typeof(PreviewDescriptor));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public string AttachError { get { return attachError; } }
        public bool IsPaused { get; private set; }

        public void TogglePlayback()
        {
            if (webView.CoreWebView2 == null) return;
            IsPaused = !IsPaused;
            if (descriptor != null)
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('preview').contentWindow.postMessage({type:'wm-preview-pause',paused:" + (IsPaused ? "true" : "false") + "},'*')");
            }
            else
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("player.paused?player.play():player.pause()");
            }
        }

        public void SetAudio(double volume, bool muted)
        {
            if (webView.CoreWebView2 == null) return;
            if (descriptor != null)
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('preview').contentWindow.postMessage({type:'wm-preview-audio',enabled:" + (!muted).ToString().ToLowerInvariant() + ",volume:" + volume.ToString(System.Globalization.CultureInfo.InvariantCulture) + "},'*')");
            }
            else
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("player.volume=" + volume.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";player.muted=" + (muted ? "true" : "false"));
            }
        }

        public void SetStretch(bool fillScreen)
        {
            if (webView.CoreWebView2 == null) return;
            if (descriptor != null)
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('preview').contentWindow.postMessage({type:'wm-preview-fit',fit:'" + (fillScreen ? "cover" : "contain") + "'},'*')");
            }
            else
            {
                Task task = webView.CoreWebView2.ExecuteScriptAsync("player.style.objectFit='" + (fillScreen ? "cover" : "contain") + "'");
            }
        }

        [DataContract]
        private sealed class PlayerMessage
        {
            [DataMember] public string type { get; set; }
            [DataMember] public int width { get; set; }
            [DataMember] public int height { get; set; }
            [DataMember] public double duration { get; set; }
            [DataMember] public string message { get; set; }
        }
    }
}
