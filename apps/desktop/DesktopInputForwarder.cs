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

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder className, int count);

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
            if (code >= 0 && webView.CoreWebView2 != null && IsDesktopForeground())
            {
                var data = Marshal.PtrToStructure<MouseData>(lParam);
                if (data.Point.X >= 0 && data.Point.Y >= 0 && data.Point.X < GetSystemMetrics(0) && data.Point.Y < GetSystemMetrics(1))
                {
                    int message = wParam.ToInt32();
                    if (message == 0x0201) buttons |= 1;
                    if (message == 0x0202) buttons &= ~1;
                    if (message == 0x0204) buttons |= 2;
                    if (message == 0x0205) buttons &= ~2;
                    if (message == 0x0207) buttons |= 0x10;
                    if (message == 0x0208) buttons &= ~0x10;
                    if (message == 0x0200 && (DateTime.UtcNow - lastMove).TotalMilliseconds < 30) return CallNextHookEx(hook, code, wParam, lParam);
                    string type = EventType(message);
                    if (type != null)
                    {
                        lastMove = DateTime.UtcNow;
                        int button = message == 0x0204 || message == 0x0205 ? 1 : message == 0x0207 || message == 0x0208 ? 2 : 0;
                        string script;
                        if (message == 0x020A || message == 0x020E)
                        {
                            int delta = unchecked((short)(data.MouseDataValue >> 16));
                            script = "(()=>{let d=document;const f=d.querySelector('#preview iframe');if(f&&f.contentDocument)d=f.contentDocument;d.elementFromPoint(" + data.Point.X + "," + data.Point.Y + ")?.dispatchEvent(new WheelEvent('" + type + "',{bubbles:true,cancelable:true,clientX:" + data.Point.X + ",clientY:" + data.Point.Y + ",deltaY:" + delta.ToString(CultureInfo.InvariantCulture) + ",deltaX:0}));})();";
                        }
                        else
                        {
                            string eventTypes = message == 0x0202 ? "['mouseup','click']" : "['" + type + "']";
                            script = "(()=>{let d=document;const f=d.querySelector('#preview iframe');if(f&&f.contentDocument)d=f.contentDocument;const target=d.elementFromPoint(" + data.Point.X + "," + data.Point.Y + ");if(target)for(const t of " + eventTypes + ")target.dispatchEvent(new MouseEvent(t,{bubbles:true,cancelable:true,clientX:" + data.Point.X + ",clientY:" + data.Point.Y + ",button:" + button + ",buttons:" + buttons + "}));})();";
                        }
                        if (webView.CoreWebView2 != null)
                        {
                            foreach (CoreWebView2Frame frame in frames.ToArray())
                            {
                                try { Task<string> task = frame.ExecuteScriptAsync(script); }
                                catch { }
                            }
                        }
                    }
                }
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        private static bool IsDesktopForeground()
        {
            var className = new System.Text.StringBuilder(64);
            GetClassName(GetForegroundWindow(), className, className.Capacity);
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
