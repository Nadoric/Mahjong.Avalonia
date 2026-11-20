using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Mahjong.App;
using Mahjong.App.Services;
using Mahjong.Core;

namespace Mahjong.Desktop
{
    public sealed class MainWindow : Window
    {
        public MainView View { get; }

        public GameEngine Game => View.Game;

        public bool AutoPlay => View.AutoPlay;

        public MainWindow() : this(new GameEngine(), UserPreferences.Load())
        {
        }

        public MainWindow(
            GameEngine game,
            UserPreferences preferences,
            bool startTimer = true,
            GameAudio? audio = null)
        {
            Title = "可爱多麻将 · Keaiduo Mahjong";
            Width = 1440;
            Height = 1000;
            MinWidth = 640;
            MinHeight = 360;
            Background = Avalonia.Media.Brushes.White;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            using var icon = AssetLoader.Open(new Uri("avares://Mahjong.App/Assets/app.ico"));
            Icon = new WindowIcon(icon);
            View = new MainView(game, preferences, startTimer, audio);
            Content = View;
            Closed += (_, _) => View.Dispose();
        }

        public T? FindControl<T>(string name) where T : Control
        {
            return View.FindControl<T>(name);
        }
    }
}
