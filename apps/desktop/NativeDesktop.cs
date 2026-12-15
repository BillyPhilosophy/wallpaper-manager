using System;
using System.Runtime.InteropServices;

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
        private static IntPtr wallpaperLayer;
        private static IntPtr systemWallpaperLayer;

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

        public static string Attach(IntPtr wallpaper)
        {
            RestoreWallpaperLayer();
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return "没有找到 Windows 桌面窗口";
            IntPtr result;
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out result);
            IntPtr shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shellView == IntPtr.Zero) return "没有找到桌面图标层";
            IntPtr worker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            SetParent(wallpaper, progman);
            int windowStyle = GetWindowLong(wallpaper, GwlpStyle);
            SetWindowLong(wallpaper, GwlpStyle, (windowStyle & ~WsPopup) | WsChild | WsVisible);
            int style = GetWindowLong(wallpaper, GwlpExStyle);
            SetWindowLong(wallpaper, GwlpExStyle, style | WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate);
            if (!SetLayeredWindowAttributes(wallpaper, 0, 255, LwaAlpha)) return "无法设置壁纸窗口透明度";
            if (!SetWindowPos(wallpaper, shellView, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1),
                    SwpNoActivate | SwpFrameChanged | SwpShowWindow))
                return "无法把播放窗口放到图标层下方，错误码 " + Marshal.GetLastWin32Error();
            if (worker != IntPtr.Zero)
                SetWindowPos(worker, wallpaper, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            ShowWindow(wallpaper, 5);
            wallpaperLayer = wallpaper;
            systemWallpaperLayer = worker;
            return null;
        }

        public static void MaintainWallpaperZOrder(IntPtr wallpaper)
        {
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return;
            IntPtr shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            IntPtr worker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (shellView != IntPtr.Zero)
                SetWindowPos(wallpaper, shellView, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            if (worker != IntPtr.Zero)
                SetWindowPos(worker, wallpaper, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
            systemWallpaperLayer = worker;
        }

        public static void RestoreWallpaperLayer()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr shellView = progman == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            IntPtr worker = progman == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (worker == IntPtr.Zero && systemWallpaperLayer != IntPtr.Zero && IsWindow(systemWallpaperLayer)) worker = systemWallpaperLayer;
            if (worker != IntPtr.Zero)
            {
                ShowWindow(worker, 5);
                if (shellView != IntPtr.Zero)
                    SetWindowPos(worker, shellView, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate | SwpFrameChanged);
            }
            if (progman != IntPtr.Zero) RedrawWindow(progman, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0100);
            wallpaperLayer = IntPtr.Zero;
            systemWallpaperLayer = IntPtr.Zero;
        }
    }
}
