using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using Avalonia;
using Avalonia.Android;
using Mahjong.App;
using Mahjong.App.Services;
using FontManagerOptions = Avalonia.Media.FontManagerOptions;
using GameApplication = Mahjong.App.App;

namespace Mahjong.Android
{
    [Activity(
        Label = "可爱多麻将",
        Theme = "@style/Theme.Keaiduo",
        Icon = "@mipmap/icon",
        RoundIcon = "@mipmap/icon",
        MainLauncher = true,
        Exported = true,
        ScreenOrientation = ScreenOrientation.SensorLandscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize
            | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.ScreenLayout)]
    public sealed class MainActivity : AvaloniaMainActivity<GameApplication>
    {
        private const long ExitBackIntervalMilliseconds = 2000;
        private long? lastExitBack;
        private Toast? exitHint;
        private MainView? gameView;

        protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
        {
            return base.CustomizeAppBuilder(builder).With(new FontManagerOptions
            {
                DefaultFamilyName = GameFonts.RegularSource
            });
        }

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            GameAudio.OutputFactory = () => new AndroidWaveOutput();
            base.OnCreate(savedInstanceState);
            if (Avalonia.Application.Current is GameApplication gameApplication)
            {
                gameApplication.EnsureMobileView();
                gameView = gameApplication.GameView;
            }

            BackRequested += OnSystemBackRequested;
            Window?.AddFlags(WindowManagerFlags.KeepScreenOn | WindowManagerFlags.LayoutInScreen
                | WindowManagerFlags.LayoutNoLimits);
            Window?.SetBackgroundDrawable(new ColorDrawable(Color.ParseColor("#173E34")));
            ConfigureDisplayCutout();
            HideSystemBars();

            var content = FindViewById<global::Android.Views.View>(global::Android.Resource.Id.Content);
            if (content is not null)
            {
                content.SetBackgroundColor(Color.ParseColor("#173E34"));
                // 背景铺满屏幕，仅将牌面与按钮排在安全区域内。
                content.SetPadding(0, 0, 0, 0);

                if (OperatingSystem.IsAndroidVersionAtLeast(28))
                {
                    content.SetOnApplyWindowInsetsListener(new CutoutListener());
                    content.RequestApplyInsets();
                }
            }
        }

        protected override void OnResume()
        {
            base.OnResume();
            (Avalonia.Application.Current as GameApplication)?.GameView?.SetAppActive(true);
            HideSystemBars();
        }

        protected override void OnPause()
        {
            ResetExitBack();
            (Avalonia.Application.Current as GameApplication)?.GameView?.SetAppActive(false);
            base.OnPause();
        }

        protected override void OnDestroy()
        {
            if (IsFinishing)
            {
                ReleaseGameView();
            }

            BackRequested -= OnSystemBackRequested;
            base.OnDestroy();
        }

        private void OnSystemBackRequested(object? sender, AndroidBackRequestedEventArgs e)
        {
            e.Handled = true;

            if (gameView?.ActiveDialog is { } dialog)
            {
                ResetExitBack();
                dialog.Close();
                return;
            }

            var now = SystemClock.ElapsedRealtime();

            if (lastExitBack is long previous && now - previous <= ExitBackIntervalMilliseconds)
            {
                ResetExitBack();
                ReleaseGameView();
                FinishAndRemoveTask();
                return;
            }

            ResetExitBack();
            lastExitBack = now;
            exitHint = Toast.MakeText(this, "再按一次返回键退出游戏", ToastLength.Short);
            exitHint?.Show();
        }

        private void ReleaseGameView()
        {
            if (gameView is { } view && Avalonia.Application.Current is GameApplication gameApplication)
            {
                gameApplication.ReleaseMobileView(view);
                gameView = null;
            }
        }

        private void ResetExitBack()
        {
            lastExitBack = null;
            exitHint?.Cancel();
            exitHint?.Dispose();
            exitHint = null;
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);

            if (hasFocus)
            {
                HideSystemBars();
            }
        }

        private void ConfigureDisplayCutout()
        {
            if (Window is null || !OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                return;
            }

            var attributes = Window.Attributes;
            if (attributes is null)
            {
                return;
            }

            // 短边刘海区域也使用牌桌背景。
            attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            Window.Attributes = attributes;
        }

        private sealed class CutoutListener : Java.Lang.Object,
            global::Android.Views.View.IOnApplyWindowInsetsListener
        {
            public WindowInsets OnApplyWindowInsets(global::Android.Views.View view, WindowInsets insets)
            {
                if (OperatingSystem.IsAndroidVersionAtLeast(28))
                {
                    var cutout = insets.DisplayCutout;
                    var density = view.Resources?.DisplayMetrics?.Density ?? 1f;
                    var safe = cutout is null ? default : new Thickness(
                        cutout.SafeInsetLeft / density,
                        cutout.SafeInsetTop / density,
                        cutout.SafeInsetRight / density,
                        cutout.SafeInsetBottom / density);
                    (Avalonia.Application.Current as GameApplication)?.GameView?.SetTableSafeInsets(safe);
                }

                return insets;
            }
        }

        private void HideSystemBars()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                Window?.InsetsController?.Hide(WindowInsets.Type.SystemBars());
            }
            else if (Window?.DecorView is { } decor)
            {
                // API 24–29 使用旧的沉浸模式接口。
#pragma warning disable CS0618
                decor.SystemUiVisibility = (StatusBarVisibility)(
                    SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation
                    | SystemUiFlags.ImmersiveSticky | SystemUiFlags.LayoutStable
                    | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation);
#pragma warning restore CS0618
            }
        }
    }
}