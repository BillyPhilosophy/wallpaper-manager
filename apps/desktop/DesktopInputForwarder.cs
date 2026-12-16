using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WallpaperManager.Desktop
{
    public sealed class DesktopInputForwarder : IDisposable
    {
        private readonly WebView2 webView;
        private readonly LowLevelMouseProc callback;
        private readonly System.Collections.Generic.List<CoreWebView2Frame> frames = new System.Collections.Generic.List<CoreWebView2Frame>();
        private IntPtr hook;
        private int buttons;
        private bool desktopActive;
        private DateTime lastMove = DateTime.MinValue;

        private delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData
        {
            public Point Point;
            public uint MouseDataValue;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder className, int count);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        public DesktopInputForwarder(WebView2 webView)
        {
            this.webView = webView;
            callback = OnMouse;
        }

        public void SetTargetFrame(CoreWebView2Frame frame)
        {
            if (!frames.Contains(frame)) frames.Add(frame);
            frame.Destroyed += delegate { frames.Remove(frame); };
        }

        public void Start()
        {
            if (hook != IntPtr.Zero) return;
            hook = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new InvalidOperationException("无法注册桌面鼠标交互钩子，错误码 " + Marshal.GetLastWin32Error());
        }

        private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code < 0 || webView.CoreWebView2 == null) return CallNextHookEx(hook, code, wParam, lParam);

            var data = Marshal.PtrToStructure<MouseData>(lParam);
            int message = wParam.ToInt32();
            // 以光标下真实的窗口为准，而非只看前台窗口：壁纸窗口本身通常只是 Progman
            // 的子窗口；桌面可见时其他窗口也可能仍拿着前台焦点。按下后则继续转发，
            // 模拟鼠标捕获，直到按键释放。
            if (!IsDesktopAt(data.Point) && buttons == 0)
            {
                // 光标在别的窗口或任务栏上时，通知适配器离开，避免残留悬停状态。
                if (desktopActive)
                {
                    desktopActive = false;
                    buttons = 0;
                    ExecuteInFrames("(()=>{const c=document.getElementById('preview');if(c)c.dispatchEvent(new MouseEvent('mouseleave'));})();");
                }
                return CallNextHookEx(hook, code, wParam, lParam);
            }
            desktopActive = true;

            if (message == 0x0201) buttons |= 1;
            if (message == 0x0202) buttons &= ~1;
            if (message == 0x0204) buttons |= 2;
            if (message == 0x0205) buttons &= ~2;
            if (message == 0x0207) buttons |= 0x10;
            if (message == 0x0208) buttons &= ~0x10;
            double x, y;
            if (!TryGetClientPoint(data, out x, out y)) return CallNextHookEx(hook, code, wParam, lParam);
            if (message == 0x0200 && (DateTime.UtcNow - lastMove).TotalMilliseconds < 30) return CallNextHookEx(hook, code, wParam, lParam);
            string type = EventType(message);
            if (type != null)
            {
                lastMove = DateTime.UtcNow;
                int button = message == 0x0204 || message == 0x0205 ? 1 : message == 0x0207 || message == 0x0208 ? 2 : 0;
                string script;
                if (message == 0x020A || message == 0x020E)
                {
                    // WM_MOUSEWHEEL 的正方向是“向前滚”（页面向上），与 DOM deltaY 相反。
                    int raw = unchecked((short)(data.MouseDataValue >> 16));
                    int deltaX = message == 0x020E ? raw : 0;
                    int deltaY = message == 0x020A ? -raw : 0;
                    script = WheelScript(x, y, deltaX, deltaY);
                }
                else
                {
                    script = MouseScript(type, x, y, button, buttons);
                }
                ExecuteInFrames(script);
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        // 物理屏幕像素 -> WebView 的 CSS 像素（WPF 的 DIP）。不能再拿鼠标钩子的原始像素
        // 直接当 clientX/clientY：在 125% 缩放下 1920 会落到 1536 宽的视口之外。
        private bool TryGetClientPoint(MouseData data, out double x, out double y)
        {
            x = 0;
            y = 0;
            try
            {
                if (data.Point.X < 0 || data.Point.Y < 0 || data.Point.X >= GetSystemMetrics(0) || data.Point.Y >= GetSystemMetrics(1)) return false;
                var point = webView.PointFromScreen(new System.Windows.Point(data.Point.X, data.Point.Y));
                if (point.X < 0 || point.Y < 0 || point.X >= webView.ActualWidth || point.Y >= webView.ActualHeight) return false;
                x = point.X;
                y = point.Y;
                return true;
            }
            catch
            {
                return false;
            }
        }

        // 事件必须派发在预览页自己的文档上：WebWallGL 适配器监听那里，再由它把坐标归一化后
        // 通过 pushPointer()/pushWheel() 注入 scene 画布或 web iframe。直接往壁纸 iframe 的
        // 文档里派发 MouseEvent 既进不了 WebWallGL 的指针桥，也绕过了对方的坐标映射。
        private static string MouseScript(string type, double x, double y, int button, int buttons)
        {
            string cx = x.ToString("0.##", CultureInfo.InvariantCulture);
            string cy = y.ToString("0.##", CultureInfo.InvariantCulture);
            return "(()=>{const t=document.elementFromPoint(" + cx + "," + cy + ");if(!t)return;" +
                "t.dispatchEvent(new MouseEvent('" + type + "',{bubbles:true,cancelable:true,view:window,clientX:" + cx + ",clientY:" + cy +
                ",button:" + button.ToString(CultureInfo.InvariantCulture) + ",buttons:" + buttons.ToString(CultureInfo.InvariantCulture) + "}));})();";
        }

        private static string WheelScript(double x, double y, int deltaX, int deltaY)
        {
            string cx = x.ToString("0.##", CultureInfo.InvariantCulture);
            string cy = y.ToString("0.##", CultureInfo.InvariantCulture);
            return "(()=>{const t=document.elementFromPoint(" + cx + "," + cy + ");if(!t)return;" +
                "t.dispatchEvent(new WheelEvent('wheel',{bubbles:true,cancelable:true,view:window,clientX:" + cx + ",clientY:" + cy +
                ",deltaX:" + deltaX.ToString(CultureInfo.InvariantCulture) + ",deltaY:" + deltaY.ToString(CultureInfo.InvariantCulture) + ",deltaMode:0}));})();";
        }

        private void ExecuteInFrames(string script)
        {
            if (webView.CoreWebView2 == null) return;
            foreach (CoreWebView2Frame frame in frames.ToArray())
            {
                try { Task<string> task = frame.ExecuteScriptAsync(script); }
                catch { }
            }
        }

        private static bool IsDesktopAt(Point point)
        {
            IntPtr hwnd = WindowFromPoint(point);
            if (hwnd == IntPtr.Zero) return false;
            IntPtr root = GetAncestor(hwnd, 2);
            if (root == IntPtr.Zero) root = hwnd;
            var className = new System.Text.StringBuilder(64);
            GetClassName(root, className, className.Capacity);
            string value = className.ToString();
            return value == "Progman" || value == "WorkerW";
        }

        private static string EventType(int message)
        {
            switch (message)
            {
                case 0x0200: return "mousemove";
                case 0x0201: return "mousedown";
                case 0x0202: return "mouseup";
                case 0x0203: return "dblclick";
                case 0x0204: return "mousedown";
                case 0x0205: return "mouseup";
                case 0x0207: return "mousedown";
                case 0x0208: return "mouseup";
                case 0x020A: return "wheel";
                case 0x020E: return "wheel";
                default: return null;
            }
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }
    }
}
