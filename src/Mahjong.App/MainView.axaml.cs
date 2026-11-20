using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mahjong.Core;
using Mahjong.App.Controls;
using Mahjong.App.Services;

namespace Mahjong.App
{
    public sealed partial class MainView : UserControl, IDisposable
    {
        private readonly DispatcherTimer timer;
        private readonly bool timerEnabled;
        private readonly UserPreferences preferences;
        private readonly AvatarRoster avatars = new();
        private readonly GameAudio audio;
        private int dialogDepth;
        private bool autoPlay;
        private bool journalPinned = true;
        private WindowState stateBeforeFullscreen;
        private string? hintOverride;

        public GameEngine Game { get; }

        public bool AutoPlay => autoPlay;

        public MainView() : this(new GameEngine(), UserPreferences.Load())
        {
        }

        public MainView(
            GameEngine game,
            UserPreferences userPreferences,
            bool startTimer = true,
            GameAudio? gameAudio = null)
        {
            InitializeComponent();
            if (OperatingSystem.IsAndroid())
            {
                TopLevel.SetAutoSafeAreaPadding(this, false);
                Background = new SolidColorBrush(Color.Parse("#173E34"));
            }

            Game = game;
            preferences = userPreferences;
            audio = gameAudio ?? new GameAudio();
            ApplyAudioPreferences();
            Game.ActionOccurred += OnGameAction;
            AddHandler(Button.ClickEvent, OnButtonSound, RoutingStrategies.Bubble, true);
            timerEnabled = startTimer;
            Game.AdvancedAi = preferences.AdvancedAi;
            Table.Game = Game;
            Table.Avatars = avatars;
            Table.TilePicked = OnTilePicked;
            timer = new DispatcherTimer();
            timer.Tick += OnTimer;
            ApplySpeed();
            KeyDown += OnGameKeyDown;
            SizeChanged += (_, _) => UpdateResponsiveLayout();
            Table.SizeChanged += (_, _) => UpdateTableControls();

            Refresh();

            if (startTimer && Game.RoundNumber > 0)
            {
                timer.Start();
            }
        }

        public bool FullscreenTable { get; set; } = OperatingSystem.IsAndroid();

        public bool IsCompact => FullscreenTable || Bounds.Width < 940 || Bounds.Height < 680;

        public bool IsAppActive { get; private set; } = true;

        public void SetAppActive(bool active)
        {
            IsAppActive = active;

            if (!active)
            {
                audio.Stop();
            }
        }

        public void SetTableSafeInsets(Thickness insets)
        {
            if (Table.ContentInsets == insets)
            {
                return;
            }

            Table.ContentInsets = insets;
            DialogLayer.Padding = insets;
            Table.InvalidateVisual();
            UpdateTableControls();
            UpdateWelcomeLayout();
            UpdateDialogSize();
        }

        private void UpdateTableControls()
        {
            if (!FullscreenTable || Table.TableScale <= 0)
            {
                return;
            }

            var scale = Table.TableScale;
            var action = MahjongTable.CompactActionZone;
            var right = Table.ToControlPoint(action.TopRight);
            var center = Table.ToControlPoint(action.Center);
            var height = Math.Min(50, Math.Floor(action.Height * scale));
            ActionButtons.Spacing = Math.Clamp(12 * scale, 6, 10);
            ActionBar.Margin = new Thickness(0, center.Y - height / 2,
                Table.Bounds.Width - right.X, 0);

            foreach (var button in new[] { PengButton, KongButton, HuButton, PassButton, DiscardButton, NextButton })
            {
                button.Height = height;
                button.MinHeight = 0;
                button.MinWidth = (button == DiscardButton ? 106 : 52) * scale;
                button.FontSize = Math.Clamp(17 * scale, 11, 17);
                button.Padding = new Thickness(Math.Clamp(10 * scale, 4, 10), 0);
                button.VerticalContentAlignment = VerticalAlignment.Center;
            }

            var menu = MahjongTable.CompactMenuZone;
            var menuAnchor = Table.ToControlPoint(menu.TopRight);
            MobileMenuButton.Margin = new Thickness(0, menuAnchor.Y,
                Table.Bounds.Width - menuAnchor.X, 0);
            MobileMenuButton.Width = Math.Min(52, Math.Floor(menu.Width * scale));
            MobileMenuButton.Height = Math.Min(44, Math.Floor(menu.Height * scale));
        }

        private void UpdateDialogSize()
        {
            if (activeDialog is null || !DialogLayer.IsVisible)
            {
                return;
            }

            var insets = Table.ContentInsets;
            DialogCard.Width = Math.Min(activeDialog.Width,
                Math.Max(0, Bounds.Width - insets.Left - insets.Right - 24));
            DialogCard.MaxHeight = Math.Max(0, Bounds.Height - insets.Top - insets.Bottom - 24);
        }

        private void UpdateResponsiveLayout()
        {
            var fullscreenTable = FullscreenTable;
            var compact = IsCompact;
            var showJournal = CanPinJournal && journalPinned;

            HeaderGrid.IsVisible = !fullscreenTable;
            RoundInfo.IsVisible = !fullscreenTable && !compact;
            MobileMenuButton.IsVisible = fullscreenTable;
            StatusPanel.IsVisible = !fullscreenTable;
            ActionSurface.IsVisible = !fullscreenTable;
            ActionButtons.Margin = fullscreenTable ? default : new Thickness(0, 0, 10, 0);
            ActionBar.Classes.Set("mobile-table", fullscreenTable);
            DiscardButton.Content = fullscreenTable ? "出牌" : "出牌  ↵";
            NextButton.Content = fullscreenTable ? "下一局" : "下一局 →";
            Grid.SetRow(ActionBar, fullscreenTable ? 1 : 2);
            ActionBar.VerticalAlignment = fullscreenTable ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            ActionBar.MinHeight = fullscreenTable ? 0 : compact ? 48 : 58;
            RootLayout.Margin = fullscreenTable ? new Thickness(0)
                : compact ? new Thickness(12, 8, 12, 8) : new Thickness(22, 14, 22, 14);
            HeaderGrid.Margin = compact ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 0, 12);
            BrandIcon.Width = compact ? 32 : 42;
            BrandIcon.Height = compact ? 32 : 42;
            BrandName.FontSize = compact ? 17 : 22;
            BrandGlyph.FontSize = compact ? 21 : 26;
            JournalPanel.IsVisible = showJournal;
            JournalToggleButton.IsVisible = !fullscreenTable;
            JournalToggleButton.Content = CanPinJournal && showJournal ? "收起侧栏"
                : CanPinJournal ? "展开侧栏" : "牌友与动态";
            GameColumns.ColumnDefinitions = new ColumnDefinitions(showJournal ? "*,248" : "*");
            GameColumns.ColumnSpacing = showJournal ? 14 : 0;
            Table.CompactLayout = compact;
            Table.FullscreenPresentation = fullscreenTable;
            UpdateWelcomeLayout();
            StatusText.FontSize = compact ? 13 : 15;
            InstructionText.FontSize = compact ? 10 : 12;

            if (fullscreenTable)
            {
                UpdateTableControls();
            }
            else
            {
                ActionBar.Margin = new Thickness(0, compact ? 6 : 10, 0, 0);
                ActionButtons.Spacing = 8;
                UpdateDesktopToolbar();

                foreach (var button in new[]
                {
                    PengButton, KongButton, HuButton, PassButton, HintButton, DiscardButton, NextButton
                })
                {
                    button.Height = compact ? 34 : 38;
                    button.MinHeight = 0;
                    button.MinWidth = button == DiscardButton ? (compact ? 70 : 100) : 0;
                    button.FontSize = compact ? 12 : 13;
                    button.Padding = new Thickness(compact ? 10 : 14, 0);
                    button.VerticalContentAlignment = VerticalAlignment.Center;
                }
            }

            UpdateActionVisibility();
            UpdateMobileActionSurface();
            UpdateDialogSize();
            Table.InvalidateVisual();
        }

        private void UpdateWelcomeLayout()
        {
            var mobile = FullscreenTable;
            var compact = IsCompact;
            var insets = mobile ? Table.ContentInsets : default;
            var safeWidth = Math.Max(0, Bounds.Width - insets.Left - insets.Right - 32);
            StartPanel.Width = mobile ? Math.Min(500, safeWidth)
                : compact ? Math.Min(360, Math.Max(0, Bounds.Width - 40)) : 390;
            StartPanel.Margin = insets;
            StartPanel.Padding = mobile ? new Thickness(26, 22)
                : compact ? new Thickness(20, 12) : new Thickness(28, 24);
            WelcomeLayout.ColumnDefinitions = new ColumnDefinitions(mobile ? "*,*" : "*");
            WelcomeLayout.RowDefinitions = new RowDefinitions(mobile ? "Auto,Auto,Auto" : "Auto,Auto,Auto,Auto");
            WelcomeLayout.RowSpacing = mobile ? 9 : 12;
            WelcomeLayout.ColumnSpacing = mobile ? 22 : 0;
            WelcomeTitle.HorizontalAlignment = mobile ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            WelcomeTitle.FontSize = mobile ? 24 : compact ? 21 : 28;
            WelcomePreview.Width = mobile ? double.NaN : 240;
            WelcomePreview.Height = mobile ? 106 : compact ? 68 : 112;
            WelcomePreview.Margin = compact ? default : new Thickness(0, 4, 0, 0);
            Grid.SetRow(WelcomePreview, mobile ? 0 : 1);
            Grid.SetColumn(WelcomePreview, mobile ? 1 : 0);
            Grid.SetRowSpan(WelcomePreview, mobile ? 3 : 1);
            Grid.SetRow(WelcomeFootnote, mobile ? 1 : 3);
            WelcomeFootnote.HorizontalAlignment = mobile ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            WelcomeFootnote.Text = mobile ? "四人单机 · 无需联网" : "四人单机 · 136 张 · 无需联网";
            WelcomeFootnote.IsVisible = mobile || !compact;
        }

        private void UpdateMobileActionSurface()
        {
            MobileActionSurface.IsVisible = FullscreenTable
                && ActionButtons.Children.OfType<Button>().Any(button => button.IsVisible);
        }

        private bool CanPinJournal => !FullscreenTable && Bounds.Width >= 1100 && Bounds.Height >= 690;

        private void OnJournalToggle(object? sender, RoutedEventArgs e)
        {
            if (CanPinJournal)
            {
                journalPinned = !journalPinned;
                UpdateResponsiveLayout();
            }
            else
            {
                OnJournal(sender, e);
            }
        }

        private void UpdateDesktopToolbar()
        {
            var window = TopLevel.GetTopLevel(this) as Window;
            FullscreenButton.IsVisible = window is not null;
            FullscreenButton.Content = window?.WindowState == WindowState.FullScreen ? "退出全屏" : "全屏";

            foreach (var button in new[] { JournalToggleButton, RulesButton, SettingsButton, FullscreenButton })
            {
                button.Height = IsCompact ? 32 : 38;
                button.Padding = IsCompact ? new Thickness(9, 0) : new Thickness(12, 0);
                button.FontSize = IsCompact ? 11 : 13;
                button.VerticalContentAlignment = VerticalAlignment.Center;
            }
        }

        private void OnToggleFullscreen(object? sender, RoutedEventArgs e)
        {
            if (FullscreenTable || dialogDepth > 0 || TopLevel.GetTopLevel(this) is not Window window)
            {
                return;
            }

            if (window.WindowState == WindowState.FullScreen)
            {
                window.WindowState = stateBeforeFullscreen;
            }
            else
            {
                stateBeforeFullscreen = window.WindowState;
                window.WindowState = WindowState.FullScreen;
            }

            UpdateDesktopToolbar();
        }

        private void UpdateActionVisibility()
        {
            var inRound = Game.RoundNumber > 0 && Game.Phase != GamePhase.Finished;
            var mainActions = inRound && !Game.IsHumanResponse;
            DiscardButton.IsVisible = mainActions && (!FullscreenTable || Game.IsHumanTurn && !autoPlay);
            HintButton.IsVisible = !FullscreenTable && mainActions;
        }

        private async void OnMobileMenu(object? sender, RoutedEventArgs e)
        {
            if (dialogDepth > 0)
            {
                return;
            }

            var body = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto"),
                ColumnSpacing = 10,
                RowSpacing = 8
            };
            var close = new Button
            {
                Content = "返回牌桌",
                Classes = { "primary" },
                MinHeight = 34
            };
            var footer = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ColumnSpacing = 12
            };
            footer.Children.Add(new TextBlock
            {
                Text = Game.RoundNumber == 0 ? "四人单机" : $"第 {Game.RoundNumber} 局 · 余牌 {Game.RemainingTiles} 张",
                FontSize = 11,
                Foreground = TilePainter.Brush("#84917D"),
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(close, 1);
            footer.Children.Add(close);
            var dialog = CreateDialog("牌桌菜单", body, footer, 560);
            var layout = (Grid)dialog.Content;
            layout.Margin = new Thickness(18, 12, 18, 14);
            layout.RowSpacing = 12;
            var selected = "";
            var options = new[]
            {
                ("settings", "音效与对局设置", "#E2EDDF",
                    "M4 6 H20 M4 12 H20 M4 18 H20 M9 3 V9 M15 9 V15 M8 15 V21"),
                ("rules", "玩法说明", "#E9E8D8",
                    "M5 3 H15 L20 8 V21 H5 Z M15 3 V8 H20 M8 12 H16 M8 16 H16"),
                ("journal", "牌友与动态", "#DDEAE7",
                    "M8 12 A4 4 0 1 0 8 4 A4 4 0 1 0 8 12 M2 21 V19 A6 6 0 0 1 14 19 V21 M17 5 A4 4 0 0 1 17 13 M17 16 A5 5 0 0 1 22 21"),
                ("hint", "出牌提示", "#F0E7CD",
                    "M9 18 H15 M9 21 H15 M8 14 C2 9 5 3 12 3 C19 3 22 9 16 14 L15 17 H9 Z"),
                ("auto", autoPlay ? "取消托管" : "开启托管", "#E1E5ED",
                    "M8 5 L20 12 L8 19 Z"),
                ("restart", "重新开局", "#EEE0D8",
                    "M4 10 A8 8 0 1 1 5 18 M4 4 V10 H10")
            };

            for (var index = 0; index < options.Length; index++)
            {
                var (key, title, color, path) = options[index];
                var icon = new Border
                {
                    Width = 32,
                    Height = 32,
                    CornerRadius = new CornerRadius(10),
                    Background = TilePainter.Brush(color),
                    Child = new Avalonia.Controls.Shapes.Path
                    {
                        Width = 24,
                        Height = 24,
                        Data = Geometry.Parse(path),
                        Stroke = TilePainter.Brush("#527254"),
                        StrokeThickness = 1.6,
                        StrokeLineCap = PenLineCap.Round,
                        StrokeJoin = PenLineJoin.Round,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                var content = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("32,*"),
                    ColumnSpacing = 8,
                    Children = { icon }
                };
                var label = new TextBlock
                {
                    Text = title,
                    FontSize = 12,
                    FontFamily = GameFonts.Emphasis,
                    Foreground = TilePainter.Brush("#35553E"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetColumn(label, 1);
                content.Children.Add(label);

                var enabled = key is "settings" or "rules" or "journal"
                    || Game.RoundNumber > 0 && (key != "hint" || Game.IsHumanTurn)
                    && (key != "auto" || Game.Phase != GamePhase.Finished);
                var button = new Button
                {
                    Name = "Menu" + char.ToUpperInvariant(key[0]) + key[1..],
                    Content = content,
                    Background = TilePainter.Brush("#F0F3EA"),
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(9, 8),
                    MinHeight = 52,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    IsEnabled = enabled
                };
                button.Click += (_, _) =>
                {
                    selected = key;
                    dialog.Close();
                };
                Grid.SetColumn(button, index % 3);
                Grid.SetRow(button, index / 3);
                body.Children.Add(button);
            }

            close.Click += (_, _) => dialog.Close();
            await ShowModal(dialog);

            switch (selected)
            {
                case "settings":
                    OnSettings(this, new RoutedEventArgs());
                    break;
                case "rules":
                    OnRules(this, new RoutedEventArgs());
                    break;
                case "journal":
                    OnJournal(this, new RoutedEventArgs());
                    break;
                case "hint":
                    OnHint(this, new RoutedEventArgs());
                    break;
                case "auto":
                    OnAuto(this, new RoutedEventArgs());
                    break;
                case "restart":
                    OnRestart(this, new RoutedEventArgs());
                    break;
            }
        }

        private async void OnEditScores(object? sender, RoutedEventArgs e)
        {
            if (dialogDepth > 0)
            {
                return;
            }

            var body = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
                ColumnSpacing = 16,
                RowSpacing = 12
            };
            var fields = new TextBox[Game.Players.Count];

            foreach (var player in Game.Players)
            {
                var seat = player.Seat;
                var label = $"{player.Wind} · {player.Name}";
                var input = new TextBox
                {
                    Name = $"ScoreInput{seat}",
                    Text = player.Score.ToString(CultureInfo.CurrentCulture),
                    MaxLength = 7,
                    Watermark = "当前积分"
                };
                AutomationProperties.SetName(input, label);
                fields[seat] = input;
                var entry = new StackPanel
                {
                    Spacing = 4,
                    Children = { Paragraph(label, 13, true), input }
                };
                Grid.SetColumn(entry, seat % 2);
                Grid.SetRow(entry, seat / 2);
                body.Children.Add(entry);
            }

            var error = Paragraph("请填写整数积分，可用负数。", 12);
            Grid.SetRow(error, 2);
            Grid.SetColumnSpan(error, 2);
            body.Children.Add(error);
            var cancel = new Button { Content = "取消" };
            var save = new Button { Name = "SaveScoresButton", Content = "保存积分", Classes = { "primary" } };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { cancel, save }
            };
            var dialog = CreateDialog("修改积分", body, actions, 460);
            cancel.Click += (_, _) => dialog.Close();
            save.Click += (_, _) =>
            {
                var scores = new int[fields.Length];

                for (var index = 0; index < fields.Length; index++)
                {
                    if (!int.TryParse(fields[index].Text, NumberStyles.Integer, CultureInfo.CurrentCulture,
                        out scores[index]) || Math.Abs((long)scores[index]) > GameEngine.ManualScoreLimit)
                    {
                        error.Text = $"请输入 −{GameEngine.ManualScoreLimit:N0} 至 {GameEngine.ManualScoreLimit:N0} 的整数。";
                        error.Foreground = TilePainter.Brush("#9E3D2E");
                        fields[index].Focus();
                        return;
                    }
                }

                Game.SetScores(scores);
                dialog.Close();
                Refresh();
            };

            await ShowModal(dialog);
        }

        private async void OnJournal(object? sender, RoutedEventArgs e)
        {
            var body = new StackPanel { Spacing = 12 };

            foreach (var player in Game.Players)
            {
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        new PlayerAvatar
                        {
                            Width = 36,
                            Height = 36,
                            AvatarId = avatars.AvatarIds[player.Seat]
                        },
                        Paragraph($"{player.Wind} · {player.Name}    {player.Score:N0}", 14)
                    }
                };
                body.Children.Add(row);
            }

            var editScores = new Button { Name = "JournalEditScoresButton", Content = "修改积分" };
            body.Children.Add(editScores);
            body.Children.Add(Paragraph(HintText.Text ?? "", 12));

            foreach (var message in Game.History.TakeLast(12).Reverse())
            {
                body.Children.Add(Paragraph(message, 11));
            }

            var auto = new Button
            {
                Content = autoPlay ? "取消托管" : "开启托管",
                IsEnabled = Game.RoundNumber > 0 && Game.Phase != GamePhase.Finished
            };
            var restart = new Button
            {
                Content = "重新开局",
                IsEnabled = Game.RoundNumber > 0
            };
            var close = new Button { Content = "返回牌桌", Classes = { "primary" } };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { auto, restart, close }
            };
            var dialog = CreateDialog("牌友与对局动态", body, actions, 460);
            close.Click += (_, _) => dialog.Close();
            auto.Click += (_, args) =>
            {
                OnAuto(auto, args);
                dialog.Close();
            };
            var wantsEdit = false;
            editScores.Click += (_, _) =>
            {
                wantsEdit = true;
                dialog.Close();
            };
            var wantsRestart = false;
            restart.Click += (_, _) =>
            {
                wantsRestart = true;
                dialog.Close();
            };
            await ShowModal(dialog);

            if (wantsEdit)
            {
                OnEditScores(editScores, new RoutedEventArgs());
            }
            else if (wantsRestart)
            {
                OnRestart(restart, new RoutedEventArgs());
            }
        }

        private void OnButtonSound(object? sender, RoutedEventArgs e)
        {
            audio.Play(SoundCue.Click);
        }

        private void OnGameAction(GameEventKind action)
        {
            if (action == GameEventKind.TileDiscarded && Game.LastDiscard is Tile tile)
            {
                audio.PlayDiscard(tile);
                return;
            }

            var cue = action switch
            {
                GameEventKind.RoundStarted => SoundCue.Shuffle,
                GameEventKind.TileDrawn => SoundCue.Draw,
                GameEventKind.TileDiscarded => SoundCue.Discard,
                GameEventKind.PengDeclared => SoundCue.Peng,
                GameEventKind.KongDeclared => SoundCue.Kong,
                GameEventKind.HuDeclared => SoundCue.Hu,
                GameEventKind.SelfDrawDeclared => SoundCue.SelfDraw,
                GameEventKind.RoundDrawn => SoundCue.DrawRound,
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
            audio.Play(cue);
        }

        private void ApplyAudioPreferences()
        {
            audio.Enabled = preferences.SoundEnabled;
            audio.Volume = preferences.SoundVolume;
            audio.Style = preferences.VoiceStyle;
        }

        private void ApplySpeed()
        {
            timer.Interval = TimeSpan.FromMilliseconds(preferences.Speed switch
            {
                0 => 1100,
                2 => 220,
                _ => 600
            });
        }

        private void OnTimer(object? sender, EventArgs e)
        {
            if (!IsAppActive || dialogDepth > 0 || Game.Phase == GamePhase.Finished || audio.IsBusy)
            {
                return;
            }

            if (autoPlay && (Game.IsHumanTurn || Game.IsHumanResponse))
            {
                Game.PlayHumanAutomatically();
            }
            else if (!Game.AdvanceAi())
            {
                return;
            }

            hintOverride = null;
            Table.SuggestedTile = null;
            Table.SelectedTile = null;
            Refresh();
        }

        private void OnTilePicked(Tile tile, bool doubleClick)
        {
            if (autoPlay || dialogDepth > 0)
            {
                Table.SelectedTile = null;
                return;
            }

            hintOverride = null;

            if (doubleClick)
            {
                DiscardSelected();
            }
            else
            {
                Refresh();
            }
        }

        private void OnDiscard(object? sender, RoutedEventArgs e)
        {
            DiscardSelected();
        }

        private void DiscardSelected()
        {
            if (!Game.IsHumanTurn || autoPlay || dialogDepth > 0)
            {
                return;
            }

            if (!Table.SelectedTile.HasValue)
            {
                InstructionText.Text = "先点击一张手牌，再按「出牌」或 Enter。";
                return;
            }

            if (Game.Discard(0, Table.SelectedTile.Value))
            {
                AfterAction();
            }
        }

        private void OnHint(object? sender, RoutedEventArgs e)
        {
            if (!Game.IsHumanTurn || autoPlay || dialogDepth > 0)
            {
                return;
            }

            if (Game.CanSelfHu)
            {
                hintOverride = "已经可以自摸胡牌，点击「胡」即可。";
                Refresh();
                return;
            }

            var tile = Game.RecommendDiscard();

            if (tile.HasValue)
            {
                Table.SelectedTile = tile;
                Table.SuggestedTile = tile;
                hintOverride = "建议打出 " + tile.Value.Name + "，优先保留对子与相连的数牌。";
                Refresh();
            }
        }

        private void OnPeng(object? sender, RoutedEventArgs e)
        {
            if (!autoPlay && dialogDepth == 0 && Game.Respond(ClaimAction.Peng))
            {
                AfterAction();
            }
        }

        private async void OnKong(object? sender, RoutedEventArgs e)
        {
            if (autoPlay || dialogDepth > 0)
            {
                return;
            }

            if (Game.IsHumanResponse)
            {
                if (Game.Respond(ClaimAction.Kong))
                {
                    AfterAction();
                }

                return;
            }

            if (!Game.IsHumanTurn)
            {
                return;
            }

            var tiles = Game.AvailableKongs();

            if (tiles.Count == 0)
            {
                return;
            }

            Tile? tile = null;

            if (tiles.Count == 1)
            {
                tile = tiles[0];
            }
            else if (Table.SelectedTile.HasValue && tiles.Contains(Table.SelectedTile.Value))
            {
                tile = Table.SelectedTile.Value;
            }
            else
            {
                tile = await ChooseKong(tiles);
            }

            if (tile.HasValue && Game.DeclareKong(tile.Value))
            {
                AfterAction();
            }
        }

        private void OnHu(object? sender, RoutedEventArgs e)
        {
            if (autoPlay || dialogDepth > 0)
            {
                return;
            }

            var success = Game.IsHumanResponse
                ? Game.Respond(ClaimAction.Hu)
                : Game.IsHumanTurn && Game.DeclareSelfHu();

            if (success)
            {
                AfterAction();
            }
        }

        private void OnPass(object? sender, RoutedEventArgs e)
        {
            if (!autoPlay && dialogDepth == 0 && Game.Respond(ClaimAction.Pass))
            {
                AfterAction();
            }
        }

        private void OnAuto(object? sender, RoutedEventArgs e)
        {
            if (Game.RoundNumber == 0)
            {
                return;
            }

            autoPlay = !autoPlay;
            Table.SelectedTile = null;
            Table.SuggestedTile = null;
            hintOverride = null;
            Refresh();
        }

        private void OnStart(object? sender, RoutedEventArgs e)
        {
            if (Game.RoundNumber != 0 || dialogDepth > 0)
            {
                return;
            }

            Game.StartRound();
            AfterAction();
            Table.Focus();
        }

        private void OnNext(object? sender, RoutedEventArgs e)
        {
            if (Game.RoundNumber > 0 && Game.Phase == GamePhase.Finished)
            {
                autoPlay = false;
                Game.StartRound();
                AfterAction();
            }
        }

        private async void OnRestart(object? sender, RoutedEventArgs e)
        {
            if (dialogDepth > 0 || Game.RoundNumber == 0)
            {
                return;
            }

            if (Game.Phase != GamePhase.Finished && preferences.ConfirmRestart
                && !await ConfirmRestart())
            {
                return;
            }

            autoPlay = false;
            Game.AbandonRound();
            Game.StartRound();
            AfterAction();
        }

        private void AfterAction()
        {
            Table.SelectedTile = null;
            Table.SuggestedTile = null;
            hintOverride = null;
            Refresh();
            timer.Stop();

            if (timerEnabled)
            {
                timer.Start();
            }
        }

        private void Refresh()
        {
            avatars.AssignForRound(Game.RoundNumber);
            var idle = Game.RoundNumber == 0;
            var finished = !idle && Game.Phase == GamePhase.Finished;
            StartPanel.IsVisible = idle;
            RestartButton.IsVisible = !idle;
            var human = Game.IsHumanTurn;
            var responding = Game.IsHumanResponse;
            RoundText.Text = idle ? "休闲牌桌 · 等你入座" : $"东风圈 · 第 {Game.RoundNumber} 局";
            AutoButton.Content = finished ? "本局已结束" : autoPlay ? "取消托管" : "开启托管";
            AutoButton.IsEnabled = !idle && !finished;
            UpdateActionVisibility();
            DiscardButton.IsEnabled = human && !autoPlay;
            HintButton.IsEnabled = human && !autoPlay;
            NextButton.IsVisible = finished;
            PengButton.IsVisible = responding && Game.HumanActions.Contains(ClaimAction.Peng);
            KongButton.IsVisible = responding
                ? Game.HumanActions.Contains(ClaimAction.Kong)
                : human && Game.AvailableKongs().Count > 0;
            HuButton.IsVisible = responding
                ? Game.HumanActions.Contains(ClaimAction.Hu)
                : human && Game.CanSelfHu;
            PassButton.IsVisible = responding;
            UpdateMobileActionSurface();
            TurnIndicator.Fill = TilePainter.Brush(human || responding ? "#C69740" : "#728D7D");
            PengButton.IsEnabled = !autoPlay;
            KongButton.IsEnabled = !autoPlay;
            HuButton.IsEnabled = !autoPlay;
            PassButton.IsEnabled = !autoPlay;
            var scoreFields = new[] { Score0, Score1, Score2, Score3 };
            PlayerAvatar[] avatarControls = [Avatar0, Avatar1, Avatar2, Avatar3];

            for (var seat = 0; seat < 4; seat++)
            {
                scoreFields[seat].Text = Game.Players[seat].Score.ToString("N0");
                avatarControls[seat].AvatarId = avatars.AvatarIds[seat];
                avatarControls[seat].IsCurrent = !idle && !finished
                    && (Game.CurrentPlayer == seat || seat == 0 && responding);
            }

            if (idle)
            {
                StatusText.Text = "准备好，就开一局";
                InstructionText.Text = "点击牌桌中央的「开始游戏」后洗牌、发牌。";
            }
            else if (finished)
            {
                StatusText.Text = Game.Result?.Winner == 0 ? "好牌！这一局你赢了。" : "本局结束";
                InstructionText.Text = Game.Result?.Summary;
            }
            else if (autoPlay)
            {
                StatusText.Text = "托管进行中";
                InstructionText.Text = "让牌局慢慢继续，也可随时取消托管。";
            }
            else if (responding)
            {
                StatusText.Text = Game.IsRobbingKong ? "有机会抢杠胡" : "这张牌，你要吗？";
                InstructionText.Text = Game.IsRobbingKong
                    ? "其他玩家尝试补杠，你可以胡牌或选择过。"
                    : $"{Game.Players[Game.LastDiscardPlayer].Name}打出 {Game.LastDiscard?.Name}，请选择操作。";
            }
            else if (human)
            {
                StatusText.Text = Game.CanSelfHu ? "好牌，可以自摸了" : "轮到你出牌";
                InstructionText.Text = Table.SelectedTile.HasValue
                    ? $"已选 {Table.SelectedTile.Value.Name} · 点击「出牌」或按 Enter 确认。"
                    : "选一张手牌，继续这局小闲。";
            }
            else
            {
                StatusText.Text = Game.Players[Game.CurrentPlayer].Name
                    + (Game.Phase == GamePhase.AwaitingResponse ? "刚刚出牌" : "正在思考");
                InstructionText.Text = "等待电脑完成操作。";
            }

            MoveText.Text = Game.Players.Sum(player => player.Discards.Count) + " 张弃牌";
            UpdateHint();
            HistoryPanel.Children.Clear();

            if (idle)
            {
                HistoryPanel.Children.Add(Paragraph("牌桌已备好，等你入座。", 11));
            }

            foreach (var message in Game.History.TakeLast(45).Reverse())
            {
                HistoryPanel.Children.Add(new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11,
                    LineHeight = 19,
                    Foreground = new SolidColorBrush(Color.Parse(
                        message.StartsWith("你", StringComparison.Ordinal) ? "#3D654C" : "#8C9683"))
                });
            }

            Table.InvalidateVisual();
        }

        private void UpdateHint()
        {
            if (Game.RoundNumber == 0)
            {
                HintText.Text = "点击「开始游戏」入座，和三位牌友一起碰、杠、胡。";
                return;
            }

            if (hintOverride is not null)
            {
                HintText.Text = hintOverride;
                return;
            }

            if (!preferences.ShowHints)
            {
                HintText.Text = "听牌提示已关闭。仍可点击「提示」获得出牌建议。";
                return;
            }

            if (Game.Phase == GamePhase.Finished)
            {
                HintText.Text = Game.Result?.Value is not null
                    ? $"本局 {Game.Result.Value.Fan} 番，基础分 {Game.Result.Value.Points}。点击玩法说明了解计分。"
                    : "流局不计分。喝口茶，再来一局。";
                return;
            }

            var player = Game.Players[0];
            var hand = player.Hand.ToList();

            if (Game.IsHumanTurn && Table.SelectedTile.HasValue)
            {
                hand.Remove(Table.SelectedTile.Value);
            }

            var waits = HandAnalyzer.WinningTiles(hand, player.Melds);

            if (waits.Count > 0)
            {
                var prefix = Game.IsHumanTurn ? "打出选中的牌后，听：" : "已听牌，等待：";
                HintText.Text = prefix + string.Join("、", waits.Select(tile => tile.Name));
            }
            else if (Game.IsHumanResponse)
            {
                HintText.Text = "胡优先于杠、杠优先于碰。没有合适的操作，就点「过」。";
            }
            else
            {
                HintText.Text = "四组顺子或刻子，加一对将。门清时也可以用七对胡牌。";
            }
        }

        private void OnGameKeyDown(object? sender, KeyEventArgs e)
        {
            if (dialogDepth > 0)
            {
                return;
            }

            if (e.Key == Key.F11 && !FullscreenTable)
            {
                OnToggleFullscreen(this, e);
                e.Handled = true;
                return;
            }

            if (autoPlay)
            {
                return;
            }

            if (e.Key == Key.Enter && Game.IsHumanTurn)
            {
                DiscardSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && Game.IsHumanResponse)
            {
                Game.Respond(ClaimAction.Pass);
                AfterAction();
                e.Handled = true;
            }
            else if (Game.IsHumanTurn && e.Key >= Key.D1 && e.Key <= Key.D9)
            {
                var index = (int)e.Key - (int)Key.D1;

                if (index < Game.Players[0].Hand.Count)
                {
                    Table.SelectedTile = Game.Players[0].Hand[index];
                    hintOverride = null;
                    Refresh();
                    e.Handled = true;
                }
            }
        }

        private async void OnRules(object? sender, RoutedEventArgs e)
        {
            var body = new StackPanel { Spacing = 14 };
            body.Children.Add(Paragraph("四人一桌 · 136 张牌", 20, true));
            body.Children.Add(Paragraph(
                "你坐东位，与三位电脑牌友对局。使用万、筒、条、东南西北中发白，每种四张；不带花牌。"
                + "庄家先摸牌，按东 → 南 → 西 → 北的顺序出牌。"));
            body.Children.Add(Paragraph("如何胡牌", 15, true));
            body.Children.Add(Paragraph(
                "标准胡牌为四组顺子或刻子，加一对将；门清也支持七对，四张同牌可作两对。"
                + "可以碰、明杠、暗杠、补杠，不吃牌。补杠允许抢杠胡，暗杠不允许抢。"
                + "杠后从牌墙尾部补牌，无补牌时不能杠。牌墙摸完则流局。"));
            body.Children.Add(Paragraph("操作与优先级", 15, true));
            body.Children.Add(Paragraph(
                "单击选牌，双击直接出牌，或按 Enter 确认；数字 1–9 选择前九张手牌。"
                + "可碰、杠、胡时会显示对应按钮，按 Esc 可过。胡 > 杠 > 碰，同级按顺位优先，"
                + "一炮一响。可随时开启或取消托管；打开说明、设置或确认窗口时牌局暂停。"));
            body.Children.Add(Paragraph("休闲计分", 15, true));
            body.Children.Add(Paragraph(
                "平胡 1 番，七对加 2 番，碰碰胡加 1 番，清一色加 2 番，自摸加 1 番，"
                + "杠上开花或抢杠胡再加 1 番，最多 6 番。基础分 = 10 × 2 的番数次方。"
                + "自摸三家各付一份基础分；点炮由放炮者付三份。杠不单独计分。"
                + "庄家胡牌连庄，其他结果轮庄；积分仅在本次应用运行期间累计。"));
            body.Children.Add(Paragraph(
                "玩法与分层设计参考 xiyoufang/mahjong；本应用使用 C# 与 Avalonia 独立实现，"
                + "正面牌图来自 kobalab/Majiang（MIT），绿色牌背和牌桌为程序绘制。", 11));
            var close = new Button { Content = "知道了", Classes = { "primary" } };
            var dialog = CreateDialog("玩法说明", body, close, 570);
            close.Click += (_, _) => dialog.Close();
            await ShowModal(dialog);
        }

        private async void OnSettings(object? sender, RoutedEventArgs e)
        {
            var speed = new ComboBox
            {
                ItemsSource = new[] { "悠闲 · 慢慢想", "标准 · 刚刚好", "快速 · 连续对局" },
                SelectedIndex = preferences.Speed,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var advanced = new CheckBox { Content = "启用进阶电脑策略", IsChecked = preferences.AdvancedAi };
            var hints = new CheckBox { Content = "显示听牌提示", IsChecked = preferences.ShowHints };
            var confirm = new CheckBox { Content = "重新开局前确认", IsChecked = preferences.ConfirmRestart };
            var sounds = new CheckBox
            {
                Name = "SoundEnabledBox",
                Content = "开启游戏音效与动作配音",
                IsChecked = preferences.SoundEnabled
            };
            var volumeText = Paragraph($"音效音量 · {preferences.SoundVolume}%", 12);
            var volume = new Slider
            {
                Name = "SoundVolumeSlider",
                Minimum = 0,
                Maximum = 100,
                Value = preferences.SoundVolume,
                TickFrequency = 10,
                IsSnapToTickEnabled = true,
                IsEnabled = preferences.SoundEnabled,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var voiceStyle = new ComboBox
            {
                Name = "VoiceStyleBox",
                ItemsSource = new[] { "清甜女声", "活泼女声", "清朗男声", "沉稳男声" },
                SelectedIndex = (int)preferences.VoiceStyle,
                MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var preview = new Button
            {
                Name = "SoundPreviewButton",
                Content = "试听",
                MinHeight = 34,
                IsEnabled = preferences.SoundEnabled
            };
            volume.PropertyChanged += (_, change) =>
            {
                if (change.Property == Slider.ValueProperty)
                {
                    volumeText.Text = $"音效音量 · {(int)Math.Round(volume.Value)}%";
                }
            };
            sounds.PropertyChanged += (_, change) =>
            {
                if (change.Property == CheckBox.IsCheckedProperty)
                {
                    var enabled = sounds.IsChecked == true;
                    volume.IsEnabled = enabled;
                    preview.IsEnabled = enabled;

                    if (!enabled)
                    {
                        audio.Enabled = false;
                    }
                }
            };
            preview.Click += (_, _) =>
            {
                audio.Enabled = sounds.IsChecked == true;
                audio.Volume = (int)Math.Round(volume.Value);
                audio.Style = (VoiceStyle)voiceStyle.SelectedIndex;
                audio.PlayDiscard(new Tile(0));
            };
            var voiceRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 8,
                Children = { voiceStyle }
            };
            Grid.SetColumn(preview, 1);
            voiceRow.Children.Add(preview);
            var soundSettings = new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    Paragraph("声音", 15, true), sounds,
                    Paragraph("语音风格", 12), voiceRow, volumeText, volume
                }
            };
            var gameSettings = new StackPanel
            {
                Spacing = 5,
                Children = { Paragraph("对局", 15, true), Paragraph("电脑出牌速度", 12),
                    speed, advanced, hints, confirm }
            };
            var columns = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                ColumnSpacing = 20
            };
            columns.Children.Add(soundSettings);
            Grid.SetColumn(gameSettings, 1);
            columns.Children.Add(gameSettings);

            var save = new Button { Content = "保存设置", Classes = { "primary" } };
            var cancel = new Button { Content = "取消" };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children = { cancel, save }
            };
            var dialog = CreateDialog("对局设置", columns, actions, 570);

            var layout = (Grid)dialog.Content;
            layout.Margin = new Thickness(20, 14, 20, 12);
            layout.RowSpacing = 10;
            cancel.Click += (_, _) => dialog.Close();
            save.Click += (_, _) =>
            {
                preferences.Speed = Math.Clamp(speed.SelectedIndex, 0, 2);
                preferences.AdvancedAi = advanced.IsChecked == true;
                preferences.ShowHints = hints.IsChecked == true;
                preferences.ConfirmRestart = confirm.IsChecked == true;
                preferences.SoundEnabled = sounds.IsChecked == true;
                preferences.SoundVolume = (int)Math.Round(volume.Value);
                preferences.VoiceStyle = (VoiceStyle)voiceStyle.SelectedIndex;
                ApplyAudioPreferences();
                Game.AdvancedAi = preferences.AdvancedAi;
                ApplySpeed();
                var saved = preferences.Save();
                dialog.Close();
                hintOverride = saved ? "设置已保存，祝你手气常在。" : "本次设置已生效，但无法保存到本机。";
                Refresh();
            };
            try
            {
                await ShowModal(dialog);
            }
            finally
            {
                // 试听使用临时设置，关闭弹窗后恢复已保存的偏好。
                ApplyAudioPreferences();
            }
        }

        private async Task<bool> ConfirmRestart()
        {
            var body = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    Paragraph("重新开一局？", 20, true),
                    Paragraph("当前这一局将结束且不计分，累计积分保留。")
                }
            };
            var cancel = new Button { Content = "继续本局" };
            var restart = new Button { Content = "重新开局", Classes = { "primary" } };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children = { cancel, restart }
            };
            var dialog = CreateDialog("重新开局", body, actions, 420);
            var accepted = false;
            cancel.Click += (_, _) => dialog.Close();
            restart.Click += (_, _) =>
            {
                accepted = true;
                dialog.Close();
            };
            await ShowModal(dialog);
            return accepted;
        }

        private async Task<Tile?> ChooseKong(IReadOnlyList<Tile> tiles)
        {
            var body = new StackPanel { Spacing = 12 };
            body.Children.Add(Paragraph("选择要杠的牌", 19, true));
            var cancel = new Button { Content = "取消" };
            var dialog = CreateDialog("杠牌", body, cancel, 370);
            Tile? chosen = null;

            foreach (var tile in tiles)
            {
                var button = new Button
                {
                    Content = tile.Name,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                button.Click += (_, _) =>
                {
                    chosen = tile;
                    dialog.Close();
                };
                body.Children.Add(button);
            }

            cancel.Click += (_, _) => dialog.Close();
            await ShowModal(dialog);
            return chosen;
        }

        private static TextBlock Paragraph(string text, double size = 13, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontFamily = bold ? GameFonts.Emphasis : GameFonts.Regular,
                FontWeight = FontWeight.Normal,
                Foreground = new SolidColorBrush(Color.Parse(bold ? "#2E4D39" : "#71806D")),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = size * 1.8
            };
        }

        private static GameDialog CreateDialog(string title, Control body, Control actions, double width)
        {
            var layout = new Grid
            {
                RowDefinitions = new RowDefinitions("*,Auto"),
                Margin = new Thickness(22),
                RowSpacing = 16
            };
            layout.Children.Add(new ScrollViewer
            {
                Content = body,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            });
            Grid.SetRow(actions, 1);
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            layout.Children.Add(actions);
            return new GameDialog(title, layout, width);
        }

        public bool UseOverlayDialogs { get; set; } = OperatingSystem.IsAndroid();

        public GameDialog? ActiveDialog => activeDialog;

        private GameDialog? activeDialog;

        private async Task ShowModal(GameDialog dialog)
        {
            dialogDepth++;
            activeDialog = dialog;

            try
            {
                if (!UseOverlayDialogs && TopLevel.GetTopLevel(this) is Window owner)
                {
                    var native = new Window
                    {
                        Title = dialog.Title,
                        Width = dialog.Width,
                        MaxHeight = Math.Min(770, Math.Max(220, owner.Bounds.Height - 30)),
                        SizeToContent = SizeToContent.Height,
                        CanResize = false,
                        Background = new SolidColorBrush(Color.Parse("#FAFAF4")),
                        WindowStartupLocation = WindowStartupLocation.CenterOwner,
                        Content = dialog.Content
                    };
                    dialog.NativeWindow = native;
                    await native.ShowDialog(owner);
                }
                else
                {
                    DialogTitle.Text = dialog.Title;
                    DialogCard.MaxWidth = dialog.Width;
                    DialogContent.Content = dialog.Content;
                    DialogLayer.IsVisible = true;
                    UpdateDialogSize();
                    await dialog.Completion;
                }
            }
            finally
            {
                DialogLayer.IsVisible = false;
                DialogContent.Content = null;
                activeDialog = null;
                dialogDepth--;
            }
        }

        public void Dispose()
        {
            activeDialog?.Close();
            timer.Stop();
            timer.Tick -= OnTimer;
            Game.ActionOccurred -= OnGameAction;
            audio.Dispose();
            Table.TilePicked = null;
        }
    }
}
