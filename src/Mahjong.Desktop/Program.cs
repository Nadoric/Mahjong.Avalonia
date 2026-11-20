using Avalonia;
using Mahjong.App;

namespace Mahjong.Desktop
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<Mahjong.App.App>()
                .UsePlatformDetect()
                .LogToTrace();
        }
    }
}
