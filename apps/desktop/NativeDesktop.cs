using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WallpaperManager.Desktop
{
    public static class NativeDesktop
    {
        private const int GwlpExStyle = -20;
        private const int GwlpStyle = -16;
        private const int WsChild = 0x40000000;
        private const int WsPopup = unchecked((int)0x80000000);
        private const int WsVisible = 0x10000000;
        private const int WsExLayered = 0x00080000;
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;
        private const uint LwaAlpha = 0x2;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;
        private const uint SwpShowWindow = 0x0040;
        private const uint RedrawFlags = 0x0001 | 0x0004 | 0x0080 | 0x0100;
        private static IntPtr wallpaperLayer;
        private static DesktopLayout layout;

        private enum DesktopLayoutKind
        {
            ProgmanChild,
            TopLevelWorkerW
        }

        private sealed class DesktopLayout
        {
            public DesktopLayoutKind Kind;
            public IntPtr Progman;
            public IntPtr ShellView;
            public IntPtr IconHost;
            public IntPtr WallpaperHost;
            public IntPtr SystemLayer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam,
            uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr child, IntPtr parent);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint colorKey, byte alpha, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hwnd, IntPtr updateRect, IntPtr updateRegion, uint flags);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

        public static string Attach(IntPtr wallpaper)
        {
            RestoreWallpaperLayer();
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return "没有找到 Windows 桌面窗口";
            IntPtr result;
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out result);

            // Explorer 收到 0x052C 后可能异步重建桌面层级，短暂重试几次窗口树探测。
            DesktopLayout next = null;
            for (int attempt = 0; attempt < 5 && next == null; attempt++)
            {
                if (attempt > 0) Thread.Sleep(80);
                next = ResolveLayout(progman);
            }
            if (next == null) return BuildLayoutError(progman);

            SetParent(wallpaper, next.WallpaperHost);
            int windowStyle = GetWindowLong(wallpaper, GwlpStyle);
            SetWindowLong(wallpaper, GwlpStyle, (windowStyle & ~WsPopup) | WsChild | WsVisible);
            int style = GetWindowLong(wallpaper, GwlpExStyle);
            SetWindowLong(wallpaper, GwlpExStyle, style | WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate);
            if (!SetLayeredWindowAttributes(wallpaper, 0, 255, LwaAlpha)) return "无法设置壁纸窗口透明度";
            IntPtr insertAfter = next.Kind == DesktopLayoutKind.ProgmanChild ? next.ShellView : IntPtr.Zero;
            if (!SetWindowPos(wallpaper, insertAfter, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1),
                    SwpNoActivate | SwpFrameChanged | SwpShowWindow))
                return "无法把播放窗口放到桌面图标层下方，错误码 " + Marshal.GetLastWin32Error();
            if (next.Kind == DesktopLayoutKind.ProgmanChild)
            {
                if (next.SystemLayer != IntPtr.Zero)
                    SetWindowPos(next.SystemLayer, wallpaper, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            }
            else
            {
                // 经典桌面结构里壁纸宿主应排在图标宿主后面（z-order 更低）。
                SetWindowPos(next.WallpaperHost, next.IconHost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            }
            ShowWindow(wallpaper, 5);
            wallpaperLayer = wallpaper;
            layout = next;
            return null;
        }

        public static void MaintainWallpaperZOrder(IntPtr wallpaper)
        {
            if (wallpaper == IntPtr.Zero || !IsWindow(wallpaper)) return;
            DesktopLayout current = layout;
            if (current == null) return;
            if (current.Kind == DesktopLayoutKind.ProgmanChild)
            {
                if (IsWindow(current.ShellView))
                    SetWindowPos(wallpaper, current.ShellView, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
                if (current.SystemLayer != IntPtr.Zero && IsWindow(current.SystemLayer))
                    SetWindowPos(current.SystemLayer, wallpaper, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            }
            else
            {
                if (IsWindow(current.WallpaperHost) && IsWindow(current.IconHost))
                    SetWindowPos(current.WallpaperHost, current.IconHost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            }
        }

        public static void RestoreWallpaperLayer()
        {
            DesktopLayout current = layout;
            layout = null;
            wallpaperLayer = IntPtr.Zero;
            if (current != null)
            {
                if (current.Kind == DesktopLayoutKind.ProgmanChild)
                {
                    if (current.SystemLayer != IntPtr.Zero && IsWindow(current.SystemLayer))
                    {
                        ShowWindow(current.SystemLayer, 5);
                        if (IsWindow(current.ShellView))
                            SetWindowPos(current.SystemLayer, current.ShellView, 0, 0, 0, 0,
                                SwpNoSize | SwpNoMove | SwpNoActivate | SwpFrameChanged);
                    }
                    if (IsWindow(current.Progman)) RedrawWindow(current.Progman, IntPtr.Zero, IntPtr.Zero, RedrawFlags);
                }
                else
                {
                    if (IsWindow(current.WallpaperHost))
                    {
                        ShowWindow(current.WallpaperHost, 5);
                        if (IsWindow(current.IconHost))
                            SetWindowPos(current.WallpaperHost, current.IconHost, 0, 0, 0, 0,
                                SwpNoSize | SwpNoMove | SwpNoActivate | SwpFrameChanged);
                        RedrawWindow(current.WallpaperHost, IntPtr.Zero, IntPtr.Zero, RedrawFlags);
                    }
                    if (IsWindow(current.Progman)) RedrawWindow(current.Progman, IntPtr.Zero, IntPtr.Zero, RedrawFlags);
                }
                return;
            }

            // 没有记录布局时做一次旧结构的兜底刷新（例如上一次进程异常退出后）。
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return;
            IntPtr shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            IntPtr worker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (worker != IntPtr.Zero)
            {
                ShowWindow(worker, 5);
                if (shellView != IntPtr.Zero)
                    SetWindowPos(worker, shellView, 0, 0, 0, 0,
                        SwpNoSize | SwpNoMove | SwpNoActivate | SwpFrameChanged);
            }
            RedrawWindow(progman, IntPtr.Zero, IntPtr.Zero, RedrawFlags);
        }

        // 桌面窗口结构有两种已知形态，按窗口树探测而不是按 Windows 版本号判断：
        // 1) Progman 直接包含 SHELLDLL_DefView（Windows 11 24H2 起），壁纸窗口挂到 Progman，
        //    排到 DefView 后面，并让 Progman 的 WorkerW 垫在壁纸窗口后面。
        // 2) 顶层 WorkerW 包含 SHELLDLL_DefView（Windows 10 1909 / 部分 Windows 11 版本），
        //    紧跟其后的同进程可见全屏 WorkerW 才是壁纸宿主，窗口挂到它下面。
        private static DesktopLayout ResolveLayout(IntPtr progman)
        {
            IntPtr directView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (directView != IntPtr.Zero)
            {
                return new DesktopLayout
                {
                    Kind = DesktopLayoutKind.ProgmanChild,
                    Progman = progman,
                    ShellView = directView,
                    IconHost = progman,
                    WallpaperHost = progman,
                    SystemLayer = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null)
                };
            }

            uint progmanPid;
            GetWindowThreadProcessId(progman, out progmanPid);
            IntPtr fallbackHost = IntPtr.Zero;
            IntPtr fallbackView = IntPtr.Zero;
            IntPtr iconHost = IntPtr.Zero;
            IntPtr shellView = IntPtr.Zero;
            IntPtr worker = IntPtr.Zero;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                if (!IsWindowVisible(worker)) continue;
                IntPtr view = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view == IntPtr.Zero) continue;
                if (fallbackHost == IntPtr.Zero)
                {
                    fallbackHost = worker;
                    fallbackView = view;
                }
                uint pid;
                GetWindowThreadProcessId(worker, out pid);
                if (pid == progmanPid)
                {
                    iconHost = worker;
                    shellView = view;
                    break;
                }
            }
            if (iconHost == IntPtr.Zero)
            {
                iconHost = fallbackHost;
                shellView = fallbackView;
            }
            if (iconHost == IntPtr.Zero) return null;

            uint iconPid;
            GetWindowThreadProcessId(iconHost, out iconPid);

            // 先沿 z-order 往后找：经典结构里壁纸宿主通常是紧跟在图标宿主后面的那个 WorkerW。
            worker = iconHost;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                if (!IsUsableWallpaperHost(worker, iconPid)) continue;
                return CreateClassicLayout(progman, shellView, iconHost, worker);
            }

            // 个别桌面整理工具会重排 WorkerW 的 z-order，退而求其次在其余顶层 WorkerW 里找。
            worker = IntPtr.Zero;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                if (worker == iconHost || !IsUsableWallpaperHost(worker, iconPid)) continue;
                return CreateClassicLayout(progman, shellView, iconHost, worker);
            }
            return null;
        }

        private static DesktopLayout CreateClassicLayout(IntPtr progman, IntPtr shellView, IntPtr iconHost, IntPtr wallpaperHost)
        {
            return new DesktopLayout
            {
                Kind = DesktopLayoutKind.TopLevelWorkerW,
                Progman = progman,
                ShellView = shellView,
                IconHost = iconHost,
                WallpaperHost = wallpaperHost,
                SystemLayer = wallpaperHost
            };
        }

        private static bool IsUsableWallpaperHost(IntPtr worker, uint iconHostPid)
        {
            if (!IsWindowVisible(worker)) return false;
            if (FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return false;
            uint pid;
            GetWindowThreadProcessId(worker, out pid);
            if (pid != iconHostPid) return false;
            return CoversPrimaryScreen(worker);
        }

        private static bool CoversPrimaryScreen(IntPtr hwnd)
        {
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect)) return false;
            return rect.Left <= 0 && rect.Top <= 0 &&
                rect.Right >= GetSystemMetrics(0) && rect.Bottom >= GetSystemMetrics(1);
        }

        private static string BuildLayoutError(IntPtr progman)
        {
            var text = new StringBuilder("没有找到桌面图标层");
            int children = 0;
            IntPtr child = IntPtr.Zero;
            while ((child = FindWindowEx(progman, child, null, null)) != IntPtr.Zero) children++;
            int workerCount = 0;
            int defviewWorkers = 0;
            IntPtr worker = IntPtr.Zero;
            while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                if (!IsWindowVisible(worker)) continue;
                workerCount++;
                if (FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) defviewWorkers++;
            }
            text.Append("（Progman 子窗口 ").Append(children).Append(" 个，顶层可见 WorkerW ").Append(workerCount).Append(" 个");
            if (defviewWorkers > 0)
                text.Append("，其中 ").Append(defviewWorkers).Append(" 个含 SHELLDLL_DefView，但没有找到可用的壁纸宿主");
            text.Append("）");
            return text.ToString();
        }
    }
}
