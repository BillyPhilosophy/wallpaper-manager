using System;
using System.Net;
using System.Windows;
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
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            application.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs args)
            {
                MessageBox.Show(args.Exception.Message, "Wallpaper Atelier 桌面端", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };

            var settings = SettingsStore.Load();
            var login = new LoginWindow(settings);
            if (login.ShowDialog() != true) return;

            var main = new MainWindow(login.Api, settings, login.InitialPage, login.UserName, login.Password,
                login.OfflineMode);
            main.Closed += delegate { application.Shutdown(); };
            application.Run(main);
        }
    }
}
