using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;

namespace Mahjong.App
{
    public sealed partial class App : Application
    {
        public MainView? GameView { get; private set; }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                GameView = new MainView();
                using var icon = AssetLoader.Open(new Uri("avares://Mahjong.App/Assets/app.ico"));
                var window = new Window
                {
                    Title = "可爱多麻将 · Keaiduo Mahjong",
                    Width = 1440,
                    Height = 1000,
                    MinWidth = 640,
                    MinHeight = 360,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Icon = new WindowIcon(icon),
                    Content = GameView
                };
                window.Closed += (_, _) => GameView.Dispose();
                desktop.MainWindow = window;
            }
            else
            {
                EnsureMobileView();
            }

            base.OnFrameworkInitializationCompleted();
        }

        public void EnsureMobileView()
        {
            if (GameView is null && ApplicationLifetime is ISingleViewApplicationLifetime mobile)
            {
                GameView = new MainView();
                mobile.MainView = GameView;
            }
        }

        public void ReleaseMobileView(MainView view)
        {
            if (ReferenceEquals(GameView, view) && ApplicationLifetime is ISingleViewApplicationLifetime mobile)
            {
                mobile.MainView = null;
                GameView = null;
                view.Dispose();
            }
        }
    }
}
