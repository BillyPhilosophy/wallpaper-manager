using System;
using System.Net;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace WallpaperManager.Desktop
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var application = new Application();
            application.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs args)
            {
                MessageBox.Show(args.Exception.Message, "Wallpaper Atelier 桌面端", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };
            application.Run(new MainWindow());
        }
    }
}
