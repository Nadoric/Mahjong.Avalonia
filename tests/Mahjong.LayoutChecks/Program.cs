using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mahjong.Core;
using Mahjong.Desktop;
using Mahjong.App;
using Mahjong.App.Controls;
using Mahjong.App.Services;

namespace Mahjong.LayoutChecks
{
    internal static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                AppBuilder.Configure<Mahjong.App.App>()
                    .UseSkia()
                    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                    .SetupWithoutStarting();
                if (args.Contains("--audio-smoke"))
                {
                    return CheckNativePlayback();
                }

                var output = args.Length > 0 ? args[0] : "artifacts";
                Directory.CreateDirectory(output);

                foreach (var (width, height) in new[] { (1440, 1000), (1120, 800), (1920, 1080) })
                {
                    CheckLayout(width, height, output);
                }

                foreach (var (width, height) in new[] { (844, 390), (720, 360), (1280, 800), (568, 320) })
                {
                    CheckMobileLayout(width, height, output);
                }

                CheckDesktopResize(output);
                CheckAndroidTextAndScoreEditing(output);
                CheckSeatOrientation();
                CheckSoundDefaults(output);
                CheckTileFaces(output);
                CheckAudio();
                CheckAudioIntegration();
                CheckAvatars(output);
                CheckStartTimer();
                CheckInteraction(output);
                CheckDialogsAndKeyboard(output);
                Console.WriteLine("PASS all desktop UI checks");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void CheckMobileLayout(int width, int height, string output)
        {
            var game = new GameEngine(42);
            var window = new MainWindow(game, new UserPreferences { SoundEnabled = false }, false)
            {
                Width = width,
                Height = height,
                MinWidth = 0,
                MinHeight = 0
            };
            window.View.FullscreenTable = true;
            window.View.UseOverlayDialogs = true;
            window.Show();
            var cutout = width == 568 ? new Thickness(36, 0, 16, 0) : default;
            window.View.SetTableSafeInsets(cutout);
            Dispatcher.UIThread.RunJobs();
            Capture(window, Path.Combine(output, $"android-welcome-{width}x{height}.png"));
            var table = window.FindControl<MahjongTable>("Table")!;
            Require(table.CompactLayout, "手机应使用全屏紧凑牌桌");
            Require(table.Bounds.Width >= width - 2 && table.Bounds.Height >= height - 2,
                "牌桌未铺满屏幕");
            Require(!window.FindControl<Grid>("HeaderGrid")!.IsVisible, "手机不应显示顶部信息栏");
            Require(!window.FindControl<Border>("JournalPanel")!.IsVisible, "手机不应显示右侧面板");
            Require(!window.FindControl<Border>("ActionSurface")!.IsVisible, "手机不应显示桌面操作栏背景");
            var welcome = BoundsIn(window.FindControl<Border>("StartPanel")!, window);
            var start = BoundsIn(window.FindControl<Button>("StartButton")!, window);
            var preview = BoundsIn(window.FindControl<MahjongTilePreview>("WelcomePreview")!, window);
            Require(welcome.Left >= cutout.Left && welcome.Right <= width - cutout.Right,
                "手机开局面板必须避开屏幕挖孔");
            Require(start.Right <= preview.Left && start.Width >= 100 && start.Height >= 40,
                "开局按钮与牌面预览必须分栏");
            StartGame(window);
            Capture(window, Path.Combine(output, $"android-playing-{width}x{height}.png"));
            Require(table.HandHitRegions.Count == 14, "手机手牌不完整");
            var first = table.HandHitRegions[0];
            var local = table.ToControlPoint(first.Bounds.Center);
            var touch = table.TranslatePoint(local, window)!.Value;
            window.MouseDown(touch, MouseButton.Left);
            window.MouseUp(touch, MouseButton.Left);
            Require(table.SelectedTile == first.Tile, "手机布局下选牌位置不正确");
            var menu = window.FindControl<Button>("MobileMenuButton")!;
            Require(menu.IsVisible && menu.Bounds.Width >= 36, "缺少可触控的菜单入口");
            var discard = window.FindControl<Button>("DiscardButton")!;
            var actionBounds = BoundsIn(discard, window);
            var zone = MahjongTable.CompactActionZone;
            var zoneBounds = new Rect(table.ToControlPoint(zone.TopLeft), table.ToControlPoint(zone.BottomRight));
            Require(actionBounds.Left >= zoneBounds.Left - 1 && actionBounds.Top >= zoneBounds.Top - 1
                && actionBounds.Right <= zoneBounds.Right + 1 && actionBounds.Bottom <= zoneBounds.Bottom + 1,
                "出牌按钮必须位于独立操作区");

            foreach (var (bounds, _) in table.HandHitRegions)
            {
                var hit = new Rect(table.ToControlPoint(bounds.TopLeft), table.ToControlPoint(bounds.BottomRight));
                Require(!hit.Intersects(actionBounds), "出牌按钮遮住了手牌");
                Require(hit.Left >= cutout.Left && hit.Top >= cutout.Top && hit.Right <= width - cutout.Right
                    && hit.Bottom <= height - cutout.Bottom, "手牌超出安全区");
            }

            var menuBounds = BoundsIn(menu, window);
            Require(menuBounds.Left >= cutout.Left && menuBounds.Top >= cutout.Top
                && menuBounds.Right <= width - cutout.Right, "菜单入口必须避开刘海和挖孔");
            menu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.OwnedWindows.Count == 0, "手机弹窗不能创建桌面窗口");
            var dialog = window.View.ActiveDialog!;
            Require(dialog is not null && window.FindControl<Border>("DialogLayer")!.IsVisible,
                "点击菜单未显示页面内弹窗");
            Capture(window, Path.Combine(output, $"android-menu-{width}x{height}.png"));
            var menuOptions = dialog!.Content.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Name?.StartsWith("Menu", StringComparison.Ordinal) == true)
                .ToArray();
            var menuViewport = BoundsIn(dialog.Content.GetVisualDescendants().OfType<ScrollViewer>().Single(), window);
            Require(menuOptions.Length == 6 && menuOptions.All(button =>
            {
                var bounds = BoundsIn(button, window);
                return bounds.Top >= menuViewport.Top - 1 && bounds.Bottom <= menuViewport.Bottom + 1
                    && bounds.Width >= 104;
            }), "短屏下菜单六个入口应同时可见");
            var settings = dialog!.Content.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Name == "MenuSettings");
            settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.View.ActiveDialog?.Title == "对局设置", "菜单未打开音效设置");
            Capture(window, Path.Combine(output, $"android-settings-{width}x{height}.png"));
            var card = window.FindControl<Border>("DialogCard")!;
            var cardBounds = BoundsIn(card, window);
            Require(cardBounds.Left >= cutout.Left && cardBounds.Top >= cutout.Top
                && cardBounds.Right <= width - cutout.Right && cardBounds.Bottom <= height - cutout.Bottom,
                "弹窗必须位于屏幕安全区内");
            window.View.ActiveDialog!.Close();
            Dispatcher.UIThread.RunJobs();
            window.FindControl<Button>("DiscardButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(game.Players[0].Hand.Count == 13, "手机出牌按钮未生效");
            if (width is 844 or 568)
            {
                // 同时检查完整手牌、四组副露和弃牌很多的座位。
                int[] discardCounts = width == 568 ? [35, 18, 17, 13] : [17, 16, 15, 16];

                for (var seat = 0; seat < 4; seat++)
                {
                    var player = game.Players[seat];

                    if (seat != 1 || width == 568)
                    {
                        var meldCount = seat is 1 or 2 ? 4 : 3;
                        var handCount = meldCount == 4 ? 1 : 4;
                        player.Hand.RemoveRange(handCount, player.Hand.Count - handCount);

                        for (var meld = 0; meld < meldCount; meld++)
                        {
                            var kind = meld == 0 ? MeldKind.Peng : MeldKind.ExposedKong;
                            player.Melds.Add(new Meld(new Tile(seat * 7 + meld), kind, seat));
                        }
                    }

                    player.Discards.AddRange(Enumerable.Range(0, discardCounts[seat] - player.Discards.Count)
                        .Select(index => new Tile((index + seat * 4) % 34)));
                }

                table.InvalidateVisual();
                var fileName = width == 844 ? "android-dense-table.png" : "android-dense-table-568x320.png";
                Capture(window, Path.Combine(output, fileName));
            }

            window.Close();
            Console.WriteLine($"PASS fullscreen Android layout {width}x{height}, selection and in-view menus");
        }

        private static Rect BoundsIn(Control control, Visual relativeTo)
        {
            var origin = control.TranslatePoint(default, relativeTo)!.Value;
            return new Rect(origin, control.Bounds.Size);
        }

        private static void CheckAndroidTextAndScoreEditing(string output)
        {
            var game = new GameEngine(42);
            game.StartRound();
            var matchingTile = new Tile(0);
            var openingDiscard = new Tile(4);
            game.Players[0].Hand.Clear();
            game.Players[0].Hand.AddRange(Enumerable.Repeat(matchingTile, 3).Append(openingDiscard));

            foreach (var player in game.Players.Skip(1))
            {
                player.Hand.Clear();
            }

            game.Players[1].Hand.Add(matchingTile);
            Require(game.Discard(0, openingDiscard) && game.AdvanceAi() && game.CurrentPlayer == 1,
                "无法设置碰杠测试牌局");
            Require(game.Discard(1, matchingTile), "无法触发碰杠");

            var window = new MainWindow(game, new UserPreferences { SoundEnabled = false }, false)
            {
                Width = 720,
                Height = 360
            };
            window.View.FullscreenTable = true;
            window.View.UseOverlayDialogs = true;
            window.Show();
            Capture(window, Path.Combine(output, "android-claim-buttons.png"));

            foreach (var name in new[] { "PengButton", "KongButton", "PassButton" })
            {
                var button = window.FindControl<Button>(name)!;
                Require(button.IsVisible && button.Content is TextBlock, "碰杠过须显示实际中文标签");
                var label = (TextBlock)button.Content!;
                RequireEmbeddedText(label, GameFonts.Regular);
            }

            var menu = window.FindControl<Button>("MobileMenuButton")!;
            menu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var menuContent = window.View.ActiveDialog!.Content;
            var dialogTitle = window.FindControl<TextBlock>("DialogTitle")!;
            var labels = menuContent.GetVisualDescendants().OfType<TextBlock>().ToArray();
            string[] headings =
            [
                "音效与对局设置", "玩法说明", "牌友与动态", "出牌提示", "开启托管", "重新开局"
            ];
            RequireEmbeddedText(dialogTitle, GameFonts.Emphasis);

            foreach (var heading in headings)
            {
                var label = labels.Single(label => label.Text == heading);
                RequireEmbeddedText(label, GameFonts.Emphasis);
            }

            foreach (var label in labels.Where(label => !headings.Contains(label.Text)))
            {
                RequireEmbeddedText(label, GameFonts.Regular);
            }

            var menuJournal = menuContent.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Name == "MenuJournal");
            menuJournal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var journal = window.View.ActiveDialog!.Content;
            journal.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "JournalEditScoresButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.View.ActiveDialog?.Title == "修改积分", "安卓菜单未打开积分编辑");
            var editor = window.View.ActiveDialog!.Content;
            var fields = editor.GetVisualDescendants().OfType<TextBox>().OrderBy(field => field.Name).ToArray();
            var save = editor.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "SaveScoresButton");
            Require(fields.Length == 4 && fields.All(field => field.Text == "1000"), "积分编辑未读取四家当前分数");
            fields[0].Text = "1200";
            fields[1].Text = "非法";
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(game.Players.All(player => player.Score == 1000) && window.View.ActiveDialog is not null,
                "非法积分输入不应部分保存或关闭弹窗");

            int[] expected = [1200, -50, 0, 2600];

            for (var index = 0; index < expected.Length; index++)
            {
                fields[index].Text = expected[index].ToString(System.Globalization.CultureInfo.CurrentCulture);
            }

            Capture(window, Path.Combine(output, "android-score-editor.png"));
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.View.ActiveDialog is null && game.Players.Select(player => player.Score).SequenceEqual(expected),
                "四家积分应同时保存");
            game.AbandonRound();
            game.StartRound();
            Require(game.Players.Select(player => player.Score).SequenceEqual(expected), "下一局应保留手动积分");
            window.Close();
            Console.WriteLine("PASS Android-sized menu and claim fonts, score validation and save");
        }

        private static void RequireEmbeddedText(TextBlock label, FontFamily family)
        {
            var value = label.Text ?? "";
            var characters = value.Where(character => character is >= '\u3400' and <= '\u9fff').ToArray();

            if (characters.Length == 0)
            {
                return;
            }

            Require(label.FontFamily == family && label.FontWeight == FontWeight.Normal,
                "中文控件必须直接使用指定的内置字形：" + value);
            var font = new Typeface(family).GlyphTypeface;
            Require(font.FamilyName == family.Name, "字体加载回退至系统字族：" + value);

            foreach (var character in characters.Distinct())
            {
                Require(font.TryGetGlyph(character, out var glyph) && glyph != 0, "中文控件缺字：" + character);
            }

            var runs = label.TextLayout.TextLines.SelectMany(line => line.TextRuns)
                .OfType<ShapedTextRun>().ToArray();
            Require(runs.Length > 0, "中文控件未生成可绘制的文字：" + value);
            foreach (var run in runs)
            {
                Require(run.GlyphRun.GlyphTypeface.FamilyName == family.Name
                    && run.GlyphRun.GlyphInfos.ToArray().All(glyph => glyph.GlyphIndex != 0),
                    "文字绘制时回退至其他字族或出现缺字：" + value);
            }
        }

        private static void CheckSeatOrientation()
        {
            var center = new Point(50, 50);
            Point[] expected = [new(50, 62), new(62, 50), new(50, 38), new(38, 50)];

            for (var seat = 0; seat < expected.Length; seat++)
            {
                var transform = TilePainter.SeatTransform(center, seat);
                var bottom = new Point(0, 12).Transform(transform);
                var offset = bottom - expected[seat];
                Require(Math.Abs(offset.X) < 0.001 && Math.Abs(offset.Y) < 0.001, "牌面下沿必须朝向座位");
                var size = TilePainter.SeatLocalSize(new Size(48, 66), seat);
                Require((size.Width > size.Height) == (seat is 1 or 3), "两侧座位的牌尺寸必须互换");
            }

            Console.WriteLine("PASS tile orientations face all four seats");
        }

        private static void CheckSoundDefaults(string output)
        {
            var path = Path.Combine(output, "test-sound-settings.json");
            File.WriteAllText(path, "{\"SoundEnabled\":false,\"SoundVolume\":0}");
            var migrated = UserPreferences.Load(path);
            Require(migrated.SoundEnabled && migrated.SoundVolume == 70,
                "旧配置应迁移为默认开启音效");
            Require(migrated.VoiceStyle == VoiceStyle.SweetFemale, "旧配置应使用原女声");
            migrated.SoundEnabled = false;
            migrated.VoiceStyle = VoiceStyle.SteadyMale;
            Require(migrated.Save(path), "测试配置无法保存");
            var saved = UserPreferences.Load(path);
            Require(saved.VoiceStyle == VoiceStyle.SteadyMale, "重启后应保留语音风格");
            Require(!saved.SoundEnabled, "迁移后仍应保留用户手动关闭音效的选择");
            Require(new UserPreferences().SoundEnabled, "新安装音效应默认开启");
            var font = new Typeface(GameFonts.Regular).GlyphTypeface;

            foreach (var character in "可爱多麻将开始游戏碰杠胡一万筒条东南西北中發福音效设置")
            {
                Require(font.TryGetGlyph(character, out var glyph) && glyph != 0, "手机内嵌字体缺字");
            }

            Console.WriteLine("PASS sound defaults, one-time migration, persisted mute and embedded Chinese font");
        }

        private static void CheckLayout(int width, int height, string output)
        {
            var window = new MainWindow(new GameEngine(42), new UserPreferences { SoundEnabled = false }, false)
            {
                Width = width,
                Height = height
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var table = window.FindControl<MahjongTable>("Table")!;
            Require(table.Bounds.Width > 650 && table.Bounds.Height > 500, "牌桌尺寸不足");
            Require(window.Title == "可爱多麻将 · Keaiduo Mahjong", "窗口名称没有更新");
            Require(window.Game.RoundNumber == 0, "点击开始前不应开局");
            Require(window.Game.Players.All(player => player.Hand.Count == 0), "点击开始前不应发牌");
            Require(table.HandHitRegions.Count == 0, "欢迎页不能有可点击的手牌");
            Require(window.FindControl<Border>("StartPanel")!.IsVisible, "欢迎页没有开始入口");
            Require(!window.FindControl<Button>("NextButton")!.IsVisible, "欢迎页不能显示下一局");
            Require(!window.FindControl<Button>("AutoButton")!.IsEnabled, "欢迎页不能开启托管");
            Capture(window, Path.Combine(output, $"welcome-{width}x{height}.png"));
            var start = window.FindControl<Button>("StartButton")!;
            var point = start.TranslatePoint(new Point(start.Bounds.Width / 2, start.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Require(window.Game.RoundNumber == 1, "点击开始按钮后未进入第一局");
            Require(!window.FindControl<Border>("StartPanel")!.IsVisible, "开始后未隐藏欢迎页");
            Require(window.Game.Players.Sum(player => player.Hand.Count) == 53, "首轮发牌数量错误");
            Capture(window, Path.Combine(output, $"table-{width}x{height}.png"));
            Require(table.HandHitRegions.Count == 14, "玩家手牌未完整渲染");
            var assignedAvatars = table.Avatars.AvatarIds.ToArray();
            Require(assignedAvatars.Distinct().Count() == 4, "牌桌头像应当各不相同");

            for (var seat = 0; seat < 4; seat++)
            {
                var avatar = window.FindControl<PlayerAvatar>($"Avatar{seat}")!;
                Require(avatar.AvatarId == assignedAvatars[seat], "牌桌与右侧列表头像不一致");
                Require(avatar.IsCurrent == (seat == 0), "头像行动提示不正确");
            }
            StartGame(window);
            Require(window.Game.RoundNumber == 1, "重复触发开始不应重复发牌");

            foreach (var (bounds, _) in table.HandHitRegions)
            {
                var corner = table.ToControlPoint(bounds.BottomRight);
                Require(corner.X <= table.Bounds.Width && corner.Y <= table.Bounds.Height,
                    "手牌超出牌桌");
            }

            var typeface = new Typeface(new FontFamily("Microsoft YaHei UI")).GlyphTypeface;

            foreach (var character in "可爱多麻将東南西北中發萬")
            {
                Require(typeface.TryGetGlyph(character, out var glyph) && glyph != 0, "中文字形缺失");
            }

            Capture(window, Path.Combine(output, $"table-{width}x{height}.png"));
            Console.WriteLine($"PASS layout {width}x{height}, table {table.Bounds.Width:0}x{table.Bounds.Height:0}");
            window.Close();
        }

        private static void CheckDesktopResize(string output)
        {
            var game = new GameEngine(42);
            var window = new MainWindow(game, new UserPreferences { SoundEnabled = false }, false)
            {
                Width = 1280,
                Height = 800
            };
            window.Show();
            StartGame(window);
            var table = window.FindControl<MahjongTable>("Table")!;
            var journal = window.FindControl<Border>("JournalPanel")!;
            var journalButton = window.FindControl<Button>("JournalToggleButton")!;
            var bar = window.FindControl<Grid>("ActionBar")!;
            window.UpdateLayout();
            var expandedWidth = table.Bounds.Width;
            Require(journal.IsVisible, "桌面宽窗口应显示牌友侧栏");

            journalButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            Require(!journal.IsVisible && table.Bounds.Width > expandedWidth + 200,
                "收起侧栏应把空间还给牌桌");
            journalButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            Require(journal.IsVisible, "桌面侧栏应能够重新展开");

            table.Focus();
            window.WindowState = WindowState.Maximized;
            window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.F11, RawInputModifiers.None);
            Require(window.WindowState == WindowState.FullScreen, "F11 应进入全屏");
            window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.F11, RawInputModifiers.None);
            Require(window.WindowState == WindowState.Maximized, "退出全屏应恢复原窗口状态");
            window.WindowState = WindowState.Normal;

            var discards = new[] { 25, 18, 22, 15 };

            for (var seat = 0; seat < game.Players.Count; seat++)
            {
                var player = game.Players[seat];
                var group = new Tile(seat * 4);
                player.Melds.Add(new Meld(group, MeldKind.Peng, seat));
                player.Hand.RemoveRange(0, 3);
                player.Discards.AddRange(Enumerable.Range(0, discards[seat])
                    .Select(index => new Tile((index + seat * 8) % 34)));
            }

            table.InvalidateVisual();
            Capture(window, Path.Combine(output, "desktop-dense-table.png"));

            foreach (var (width, height) in new[] { (960, 540), (640, 360) })
            {
                window.Width = width;
                window.Height = height;
                Capture(window, Path.Combine(output, $"desktop-compact-{width}x{height}.png"));
                Require(table.CompactLayout && !journal.IsVisible, "小窗口应改用紧凑牌桌");
                Require(table.HandHitRegions.Count == game.Players[0].Hand.Count, "缩小窗口后手牌不完整");
                Require(!BoundsIn(table, window).Intersects(BoundsIn(bar, window)), "操作栏不能盖住牌桌");
                Require(!window.FindControl<Button>("MobileMenuButton")!.IsVisible, "电脑版应保留桌面工具栏");
                var tile = table.HandHitRegions[0];
                var point = table.TranslatePoint(table.ToControlPoint(tile.Bounds.Center), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Require(table.SelectedTile == tile.Tile, "缩放后点击位置未对齐牌面");
            }

            journalButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.OwnedWindows.SingleOrDefault()?.Title == "牌友与对局动态",
                "小窗口内应能打开牌友与动态");
            window.OwnedWindows.Single().Close();
            window.Close();
            Console.WriteLine("PASS desktop sidebar, F11, dense table, 640x360 and 960x540 resize");
        }

        private static void CheckInteraction(string output)
        {
            var game = new GameEngine(42);
            var window = new MainWindow(game, new UserPreferences { ConfirmRestart = false, SoundEnabled = false }, false);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            StartGame(window);
            Capture(window, Path.Combine(output, "interaction-start.png"));
            var table = window.FindControl<MahjongTable>("Table")!;
            var first = table.HandHitRegions[0];
            var position = table.ToControlPoint(first.Bounds.Center);
            var point = table.TranslatePoint(position, window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Require(table.SelectedTile == first.Tile, "鼠标选牌失败");
            var discard = window.FindControl<Button>("DiscardButton")!;
            discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(game.Players[0].Hand.Count == 13 && game.Players[0].Discards.Count == 1,
                "点击出牌按钮未打出选中牌");
            Require(!discard.IsEnabled && table.SelectedTile is null, "出牌后按钮状态错误");

            for (var step = 0; step < 1000 && game.Phase != GamePhase.Finished; step++)
            {
                if (game.IsHumanTurn || game.IsHumanResponse)
                {
                    game.PlayHumanAutomatically();
                }
                else
                {
                    game.AdvanceAi();
                }
            }

            // 点击托管以刷新窗口，验证结束状态的按钮与结算绘制。
            window.FindControl<Button>("AutoButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.FindControl<Button>("NextButton")!.IsVisible, "结算未显示下一局");
            Require(!window.FindControl<Button>("AutoButton")!.IsEnabled, "结算应禁用托管");
            Capture(window, Path.Combine(output, "round-result.png"));
            var finishedAvatars = table.Avatars.AvatarIds.ToArray();
            window.FindControl<Button>("NextButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(game.RoundNumber == 2 && game.Phase != GamePhase.Finished, "下一局未启动");
            Require(!table.Avatars.AvatarIds.SequenceEqual(finishedAvatars), "下一局头像没有重新分配");
            window.FindControl<Button>("RestartButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(game.RoundNumber == 3 && game.Players.Sum(player => player.Discards.Count) == 0,
                "重新开局未重置牌桌");

            // 第二次开局后庄家可能不是玩家，等待游戏重新轮到玩家。
            for (var step = 0; step < 300 && !game.IsHumanTurn && game.Phase != GamePhase.Finished; step++)
            {
                if (game.IsHumanResponse)
                {
                    game.Respond(ClaimAction.Pass);
                }
                else
                {
                    game.AdvanceAi();
                }
            }

            Require(game.IsHumanTurn, "测试未能回到玩家回合");
            window.FindControl<Button>("AutoButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.FindControl<Button>("AutoButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.FindControl<Button>("HintButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(table.SelectedTile.HasValue || game.CanSelfHu, "提示未选中建议牌");
            Require(window.FindControl<TextBlock>("HintText")!.Text!.Length > 0, "提示文本为空");
            window.Close();
            Console.WriteLine("PASS mouse selection, discard, result, next round, restart, hint and autoplay controls");
        }

        private static void CheckDialogsAndKeyboard(string output)
        {
            var game = new GameEngine(7);
            var window = new MainWindow(game, new UserPreferences { SoundEnabled = false }, false);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            // 欢迎页中也可以查看规则和设置，但这些操作不能开始对局。
            window.FindControl<Button>("RulesButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.OwnedWindows.Single().Close();
            Dispatcher.UIThread.RunJobs();
            window.FindControl<Button>("SettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.OwnedWindows.Single().Close();
            Dispatcher.UIThread.RunJobs();
            Require(game.RoundNumber == 0 && game.History.Count == 0, "查看设置或规则不应开局");
            StartGame(window);
            var table = window.FindControl<MahjongTable>("Table")!;
            table.Focus();
            window.KeyPressQwerty(PhysicalKey.Digit1, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Digit1, RawInputModifiers.None);
            Require(table.SelectedTile == game.Players[0].Hand[0], "数字键选牌失败");
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Require(game.Players[0].Hand.Count == 13, "Enter 出牌失败");
            window.FindControl<Button>("RulesButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var rules = window.OwnedWindows.Single();
            Require(rules.Bounds.Height > 400 && rules.Bounds.Height <= 770, "规则对话框尺寸错误");
            Capture(rules, Path.Combine(output, "rules.png"));
            rules.Close();
            Dispatcher.UIThread.RunJobs();
            window.FindControl<Button>("SettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var settings = window.OwnedWindows.Single();
            Require(settings.Bounds.Height > 200, "设置对话框未布局");
            Capture(settings, Path.Combine(output, "settings.png"));
            settings.Close();
            Dispatcher.UIThread.RunJobs();
            window.Close();

            // 在真实可响应的局面检查按钮和 Esc 过牌，而非仅检查静态布局。
            var responseGame = new GameEngine(61);
            responseGame.StartRound();

            for (var step = 0; step < 800 && !responseGame.IsHumanResponse
                && responseGame.Phase != GamePhase.Finished; step++)
            {
                if (responseGame.IsHumanTurn)
                {
                    responseGame.PlayHumanAutomatically();
                }
                else
                {
                    responseGame.AdvanceAi();
                }
            }

            Require(responseGame.IsHumanResponse, "未能生成响应局面");
            var response = new MainWindow(responseGame, new UserPreferences { SoundEnabled = false }, false);
            response.Show();
            Dispatcher.UIThread.RunJobs();
            Require(response.FindControl<Button>("PassButton")!.IsVisible, "响应时缺少过牌按钮");
            Require(!response.FindControl<Button>("DiscardButton")!.IsVisible, "响应时不应显示出牌按钮");
            Capture(response, Path.Combine(output, "table-playing.png"));
            response.FindControl<MahjongTable>("Table")!.Focus();
            response.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            response.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Require(!responseGame.IsHumanResponse, "Esc 没有选择过牌");
            response.Close();
            Console.WriteLine("PASS keyboard selection/discard, dialogs, claim buttons and Escape");
        }

        private static void CheckStartTimer()
        {
            var game = new GameEngine(42);
            var window = new MainWindow(game, new UserPreferences { Speed = 2, SoundEnabled = false });
            window.Show();
            Pump(TimeSpan.FromMilliseconds(700));
            Require(game.RoundNumber == 0 && game.History.Count == 0,
                "欢迎页停留时不能由定时器自动开始对局");
            Require(game.Players.All(player => player.Hand.Count == 0),
                "欢迎页定时器不能偷偷发牌");
            StartGame(window);
            Require(game.RoundNumber == 1 && game.IsHumanTurn, "开始按钮未正常发牌");
            window.FindControl<Button>("AutoButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(TimeSpan.FromMilliseconds(700));
            Require(game.History.Count > 2, "点击开始后未启动自动对局定时器");
            window.View.SetAppActive(false);
            var pausedCount = game.History.Count;
            Pump(TimeSpan.FromMilliseconds(350));
            Require(game.History.Count == pausedCount, "应用进入后台时不能继续对局");
            window.View.SetAppActive(true);
            Pump(TimeSpan.FromMilliseconds(350));
            Require(game.History.Count > pausedCount, "回到前台后应继续对局");
            window.Close();
            Console.WriteLine("PASS timer idle/start and Android background pause/resume");
        }

        private static void Pump(TimeSpan duration)
        {
            // 定时器需要完整的调度循环，RunJobs 只排空已入队工作。
            using var cancellation = new CancellationTokenSource(duration);
            Dispatcher.UIThread.MainLoop(cancellation.Token);
        }

        private static int CheckNativePlayback()
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("原生音效检查需要 Windows。");
            }

            using var audio = new GameAudio { Volume = 30 };

            foreach (var cue in new[] { SoundCue.Discard, SoundCue.Peng, SoundCue.Hu })
            {
                Require(audio.Play(cue, true), "Windows 音频设备未接受音效：" + cue);
                Thread.Sleep(cue == SoundCue.Discard ? 220 : 750);
            }

            foreach (var tile in new[] { new Tile(0), new Tile(17), new Tile(31) })
            {
                Require(audio.PlayDiscard(tile), "报牌播放失败：" + tile.Name);
                Thread.Sleep(700);
            }

            Console.WriteLine("PASS native playback and spoken tile names: 一万、九筒、红中");
            return 0;
        }

        private static void CheckAudioIntegration()
        {
            var output = new RecordingAudioOutput();
            var audio = new GameAudio(output);
            var preferences = new UserPreferences { SoundEnabled = true, SoundVolume = 70 };
            var game = new GameEngine(42);
            var window = new MainWindow(game, preferences, false, audio);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Require(output.PlayCount == 0, "等待开始时不应自动播放声音");
            StartGame(window);
            Require(output.PlayCount == 1, "开局洗牌声应优先于紧随其后的摸牌和按钮声");
            var opening = ReadAudio(GameAudio.AssetName(SoundCue.Shuffle), 70);
            Require(opening.Duration.TotalSeconds is >= 0.5 and < 0.6
                && output.LastWave!.SequenceEqual(opening.Data), "开局应播放新版短提示音");

            audio.Volume = 69;
            var table = window.FindControl<MahjongTable>("Table")!;
            table.SelectedTile = game.Players[0].Hand[0];
            window.FindControl<Button>("DiscardButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(output.PlayCount == 2, "合法出牌应触发出牌声");
            using var source = AssetLoader.Open(new Uri("avares://Mahjong.App/Assets/Audio/"
                + GameAudio.DiscardAssetName(game.LastDiscard!.Value) + ".wav"));
            using var memory = new MemoryStream();
            source.CopyTo(memory);
            Require(output.LastWave!.SequenceEqual(WaveClip.Parse(memory.ToArray(), 69).Data),
                "出牌动作播放了不正确的声音");

            window.FindControl<Button>("SettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var settings = window.OwnedWindows.Single();
            var controls = settings.GetVisualDescendants().ToArray();
            var volume = controls.OfType<Slider>().Single(item => item.Name == "SoundVolumeSlider");
            var preview = controls.OfType<Button>().Single(item => item.Name == "SoundPreviewButton");
            var sounds = controls.OfType<CheckBox>().Single(item => item.Name == "SoundEnabledBox");
            var style = controls.OfType<ComboBox>().Single(item => item.Name == "VoiceStyleBox");
            Require(style.ItemCount == 4, "设置应显示四种语音");
            style.SelectedIndex = (int)VoiceStyle.BrightMale;
            volume.Value = 30;
            preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(output.PlayCount == 3 && audio.Volume == 30 && audio.Style == VoiceStyle.BrightMale,
                "试听未使用选中的音量和语音风格");
            var sample = ReadAudio(GameAudio.DiscardAssetName(new Tile(0), VoiceStyle.BrightMale), 30);
            Require(output.LastWave!.SequenceEqual(sample.Data), "试听应播报所选音色的一万");
            sounds.IsChecked = false;
            Require(!preview.IsEnabled && !volume.IsEnabled && !audio.Enabled, "关闭音效没有立即生效");
            settings.Close();
            Dispatcher.UIThread.RunJobs();
            Require(audio.Enabled && audio.Volume == 70 && preferences.SoundVolume == 70
                && audio.Style == VoiceStyle.SweetFemale && preferences.VoiceStyle == VoiceStyle.SweetFemale,
                "取消设置应恢复原来的音效偏好");
            window.Close();
            Require(output.Disposed, "关闭窗口应释放音效播放器");
            Console.WriteLine("PASS audio events, preview, immediate mute, cancel restoration and cleanup");
        }

        private static WaveClip ReadAudio(string name, int volume)
        {
            using var stream = AssetLoader.Open(new Uri("avares://Mahjong.App/Assets/Audio/" + name + ".wav"));
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return WaveClip.Parse(memory.ToArray(), volume);
        }

        private static void CheckAudio()
        {
            var resources = "avares://Mahjong.App/Assets/Audio/";

            foreach (var cue in Enum.GetValues<SoundCue>())
            {
                using var stream = AssetLoader.Open(new Uri(resources + GameAudio.AssetName(cue) + ".wav"));
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                var wave = memory.ToArray();
                var full = WaveClip.Parse(wave, 100);
                var quiet = WaveClip.Parse(wave, 0);
                Require(full.Duration.TotalSeconds is > 0.02 and < 3, "音效长度不合理");
                Require(quiet.Data.Skip(44).All(value => value == 0), "零音量应输出静音样本");
                Require(full.Data.Skip(44).Any(value => value != 0), "音效不能是空白");

                if (cue == SoundCue.Hu)
                {
                    var half = WaveClip.Parse(wave, 50);

                    for (var offset = 44; offset + 1 < wave.Length; offset += 2)
                    {
                        var original = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(wave.AsSpan(offset, 2));
                        var scaled = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(half.Data.AsSpan(offset, 2));
                        Require(scaled == original / 2, "音量缩放不能修改系统音量或破坏样本");
                    }
                }
            }

            var output = new RecordingAudioOutput();
            using var audio = new GameAudio(output);

            var samples = new HashSet<string>();
            var actions = new[] { SoundCue.Peng, SoundCue.Kong, SoundCue.Hu, SoundCue.SelfDraw, SoundCue.DrawRound };

            foreach (var style in Enum.GetValues<VoiceStyle>())
            {
                audio.Style = style;

                foreach (var tile in Tile.All)
                {
                    var clip = ReadAudio(GameAudio.DiscardAssetName(tile, style), 70);
                    Require(clip.Duration.TotalSeconds is > 0.2 and < 2, "报牌语音长度不合理");
                    Require(clip.Channels == 1 && clip.SampleRate == 44100, "报牌语音格式不兼容安卓");
                    Require(audio.PlayDiscard(tile), "报牌语音没有送入播放器");
                    Require(output.LastWave!.SequenceEqual(clip.Data), "播报的牌名或语音风格不正确");

                    if (tile.Id == 0)
                    {
                        samples.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(clip.Data)));
                    }
                }

                foreach (var cue in actions)
                {
                    var clip = ReadAudio(GameAudio.AssetName(cue, style), 70);
                    Require(audio.Play(cue, true) && output.LastWave!.SequenceEqual(clip.Data),
                        "碰杠胡等语音没有使用所选风格");
                }
            }

            Require(samples.Count == 4, "四种风格必须使用不同的语音");

            var existing = output.PlayCount;
            audio.Enabled = false;
            Require(!audio.Play(SoundCue.Peng) && output.PlayCount == existing, "关闭音效后不能播放");
            audio.Enabled = true;
            audio.Volume = 0;
            Require(!audio.Play(SoundCue.Peng) && output.PlayCount == existing, "零音量不能播放");
            audio.Volume = 70;
            Require(audio.Play(SoundCue.Hu) && output.PlayCount == existing + 1, "胡牌音效未送入播放器");
            Require(!audio.Play(SoundCue.Draw) && output.PlayCount == existing + 1, "摸牌声不应截断胡牌配音");
            audio.Enabled = false;
            Require(output.StopCount > 0, "关闭音效应停止播放");
            Console.WriteLine("PASS opening cue, all 156 voice clips, volume, mute and priority");
        }

        private sealed class RecordingAudioOutput : IAudioOutput
        {
            public int PlayCount { get; private set; }

            public int StopCount { get; private set; }

            public byte[]? LastWave { get; private set; }

            public bool Disposed { get; private set; }

            public bool TryPlay(byte[] wave)
            {
                PlayCount++;
                LastWave = wave;
                return true;
            }

            public void Stop()
            {
                StopCount++;
            }

            public void Dispose()
            {
                Disposed = true;
                Stop();
            }
        }

        private static void CheckAvatars(string output)
        {
            var roster = new AvatarRoster(new Random(12));
            roster.AssignForRound(0);
            Require(roster.AvatarIds.All(id => id == -1), "开始前不应分配牌局头像");
            int[]? previous = null;

            for (var round = 1; round <= 30; round++)
            {
                roster.AssignForRound(round);
                var assigned = roster.AvatarIds.ToArray();
                Require(assigned.Length == 4 && assigned.Distinct().Count() == 4,
                    "每局的四个玩家头像必须不同");
                Require(assigned.All(id => id >= 0 && id < AvatarPainter.Count), "头像索引越界");

                if (previous is not null)
                {
                    Require(!assigned.SequenceEqual(previous), "新一局应重新随机分配头像");
                }

                roster.AssignForRound(round);
                Require(roster.AvatarIds.SequenceEqual(assigned), "重绘时不应重新随机头像");
                previous = assigned;
            }

            var window = new Window
            {
                Width = 820,
                Height = 480,
                Background = TilePainter.Brush("#F3F0E5"),
                Content = new AvatarGallery()
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Capture(window, Path.Combine(output, "cartoon-avatars.png"));
            window.Close();
            Console.WriteLine("PASS avatar roster: unique per round, stable during play, randomized next round");
        }

        private sealed class AvatarGallery : Control
        {
            public override void Render(DrawingContext context)
            {
                base.Render(context);
                TilePainter.Text(context, "可爱多麻将 · 卡通头像", 30, 18, 22, "#294C39");

                for (var index = 0; index < AvatarPainter.Count; index++)
                {
                    var x = 55 + index % 4 * 190;
                    var y = 83 + index / 4 * 190;
                    AvatarPainter.Draw(context, new Rect(x, y, 108, 108), index, index == 0);
                    TilePainter.Text(context, AvatarPainter.Name(index), x + 54, y + 122,
                        14, "#65715C", true);
                }
            }
        }

        private static void CheckTileFaces(string output)
        {
            Require(TilePainter.TileAssetName(new Tile(31)) == "z7.gif", "红中应映射到上游 z7");
            Require(TilePainter.TileAssetName(new Tile(32)) == "z6.gif", "发财应映射到上游 z6");
            Require(TilePainter.TileAssetName(new Tile(33)) == "z5.gif", "白板应映射到上游 z5");
            var names = Tile.All.Select(TilePainter.TileAssetName).ToArray();
            Require(names.Distinct().Count() == 34, "34 种正面必须有各自的资源");
            var resourceRoot = "avares://Mahjong.App/Assets/Tiles/Majiang/";
            using var manifestStream = AssetLoader.Open(new Uri(resourceRoot + "UPSTREAM.json"));
            using var manifest = System.Text.Json.JsonDocument.Parse(manifestStream);
            var entries = manifest.RootElement.GetProperty("files").EnumerateArray().ToArray();
            Require(entries.Length == 34, "牌面清单只应包含 34 种正面");

            foreach (var entry in entries)
            {
                var name = entry.GetProperty("name").GetString()!;
                using var stream = AssetLoader.Open(new Uri(resourceRoot + name));
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
                Require(hash == entry.GetProperty("sha256").GetString(), "正面资源与上游哈希不一致");
            }

            var window = new Window
            {
                Width = 1040,
                Height = 720,
                Background = TilePainter.Brush("#F3F0E5"),
                Content = new TileAtlas()
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Capture(window, Path.Combine(output, "mahjong-tiles.png"));
            window.Close();
            Console.WriteLine("PASS 34 original Majiang faces, red/green/white mapping, hashes and green back");
        }

        private static void StartGame(MainWindow window)
        {
            window.FindControl<Button>("StartButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Require(window.Game.RoundNumber > 0, "开始操作未进入牌局");
        }

        private sealed class TileAtlas : Control
        {
            public override void Render(DrawingContext context)
            {
                base.Render(context);
                TilePainter.Text(context, "可爱多麻将 · Majiang 风格牌面", 30, 13, 22, "#294C39");

                for (var index = 0; index < 36; index++)
                {
                    var x = 32 + index % 9 * 110;
                    var y = 65 + index / 9 * 160;
                    Tile? tile = index < 34 ? new Tile(index) : index == 35 ? new Tile(32) : null;
                    TilePainter.Draw(context, new Rect(x, y, 82, 113), tile, index == 35);
                    var label = index < 34 ? tile!.Value.Name : index == 34 ? "牌背" : "选中效果";
                    TilePainter.Text(context, label, x + 41, y + 120, 12, "#65715C", true);
                }
            }
        }

        private static void Capture(Window window, string path)
        {
            // 先更新场景再绘制，确保截取的是本次状态而非上一帧欢迎页。
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
            Dispatcher.UIThread.RunJobs();
            using var capture = window.CaptureRenderedFrame();
            Require(capture is not null, "无法渲染窗口截图");
            capture!.Save(path);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
