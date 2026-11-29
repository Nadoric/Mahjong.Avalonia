using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Mahjong.Core;
using Mahjong.App.Services;

namespace Mahjong.App.Controls
{
    public sealed class MahjongTable : Control
    {
        public const double TableWidth = 1000;
        public const double TableHeight = 760;
        private readonly List<(Rect Bounds, Tile Tile)> hitRegions = [];
        private Tile? selectedTile;
        private Tile? suggestedTile;
        private int selectedHandIndex = -1;
        private int hoveredHandIndex = -1;
        private readonly List<int> hitHandIndices = [];

        private static readonly Size CompactOpponentHandTile = new(32, 44);
        private const double CompactPublicTileHeight = 39;

        private bool compactLayout;

        public bool CompactLayout
        {
            get => compactLayout;
            set
            {
                if (compactLayout != value)
                {
                    compactLayout = value;
                    InvalidateVisual();
                }
            }
        }

        public double VirtualHeight => CompactLayout ? 440 : TableHeight;

        public static Rect CompactActionZone { get; } = new(624, 318, 260, 53);

        public static Rect CompactMenuZone { get; } = new(890, 9, 86, 62);

        public Thickness ContentInsets { get; set; }

        public bool FullscreenPresentation { get; set; }

        public double TableScale
        {
            get
            {
                var insets = CompactLayout ? ContentInsets : default;
                var width = Math.Max(0, Bounds.Width - insets.Left - insets.Right);
                var height = Math.Max(0, Bounds.Height - insets.Top - insets.Bottom);
                return Math.Min(width / TableWidth, height / VirtualHeight);
            }
        }

        private Point TableOrigin
        {
            get
            {
                var scale = TableScale;
                var insets = CompactLayout ? ContentInsets : default;
                return new Point(
                    (Bounds.Width + insets.Left - insets.Right - TableWidth * scale) / 2,
                    (Bounds.Height + insets.Top - insets.Bottom - VirtualHeight * scale) / 2);
            }
        }

        private void DrawCompactGame(DrawingContext context)
        {
            var game = Game!;
            var publicTile = GetRiverTileSize(CompactRivers, game, CompactPublicTileHeight);

            if (FullscreenPresentation)
            {
                DrawMobileRoundHeader(context, game.RoundNumber);

                foreach (var river in CompactRivers)
                {
                    context.DrawRectangle(MobileRiverBrush, null, river.Bounds, 9, 9);
                }
            }

            DrawCompactSeat(context, 2, new Rect(443, 11, 114, 46));
            DrawCompactSeat(context, 3, new Rect(15, 73, 130, 46));
            DrawCompactSeat(context, 1, new Rect(855, 73, 130, 46), portraitOnRight: true);
            DrawCompactSeat(context, 0, new Rect(15, 390, 142, 44), portraitOnRight: true);
            DrawCompactOpponent(context, game.Players[2], publicTile);
            DrawCompactOpponent(context, game.Players[3], publicTile);
            DrawCompactOpponent(context, game.Players[1], publicTile);

            foreach (var river in CompactRivers)
            {
                DrawRiver(context, river, publicTile, game);
            }

            DrawCenter(context);
            DrawHumanHand(context, publicTile);

            DrawCompactScore(context, 2, new Rect(443, 11, 114, 46));
            DrawCompactScore(context, 3, new Rect(15, 73, 130, 46));
            DrawCompactScore(context, 1, new Rect(855, 73, 130, 46), portraitOnRight: true);
            DrawCompactScore(context, 0, new Rect(15, 390, 142, 44), portraitOnRight: true);
        }

        private void DrawCompactOpponent(DrawingContext context, Player player, Size publicTile)
        {
            var seat = player.Seat;
            var reveal = Game!.Phase == GamePhase.Finished;

            if (seat == 2)
            {
                const double handY = 61;
                const double gap = 3;
                const double groupGap = 4;
                var pitch = CompactOpponentHandTile.Width + gap;
                var handWidth = Math.Max(0, player.Hand.Count * pitch - gap);
                var meldWidth = GetHorizontalMeldWidth(player, publicTile.Width, groupGap);
                var separator = handWidth > 0 && meldWidth > 0 ? 10 : 0;
                var start = (TableWidth - handWidth - separator - meldWidth) / 2;

                for (var index = 0; index < player.Hand.Count; index++)
                {
                    var x = start + (player.Hand.Count - 1 - index) * pitch;
                    var bounds = new Rect(new Point(x, handY), CompactOpponentHandTile);
                    TilePainter.DrawForSeat(context, bounds, reveal ? player.Hand[index] : null, seat);
                }

                var meldStart = start + handWidth + separator;
                var meldY = handY + (CompactOpponentHandTile.Height - publicTile.Height) / 2;
                DrawHorizontalMelds(context, player,
                    meldStart, meldY, publicTile.Width, publicTile.Height, groupGap);
                return;
            }

            var handSize = TilePainter.SeatLocalSize(CompactOpponentHandTile, seat);
            const int handRows = 7;
            const double handPitch = 35;
            const double sideHandY = 147;

            for (var index = 0; index < player.Hand.Count; index++)
            {
                var left = 21 + index / handRows * 48;
                var x = seat == 1 ? TableWidth - left - handSize.Width : left;
                var row = seat == 1 ? handRows - 1 - index % handRows : index % handRows;
                var bounds = new Rect(new Point(x, sideHandY + row * handPitch), handSize);
                TilePainter.DrawForSeat(context, bounds, reveal ? player.Hand[index] : null, seat);
            }

            // 只有一组副露时，两列手牌仍可能占满，副露放在靠内的一列。
            var meldSize = TilePainter.SeatLocalSize(publicTile, seat);
            var groupsPerColumn = player.Melds.Count > 2 ? 2 : 1;
            var firstLane = player.Melds.Count == 1 ? 118 : 69;
            var firstY = player.Melds.Count switch
            {
                1 => 154,
                2 => 184,
                _ => 120
            };

            for (var group = 0; group < player.Melds.Count; group++)
            {
                var meld = player.Melds[group];
                var left = firstLane + group / groupsPerColumn * 40;
                var x = seat == 1 ? TableWidth - left - meldSize.Width : left;
                var y = firstY + group % groupsPerColumn * 122;

                for (var index = 0; index < meld.Count; index++)
                {
                    var hidden = meld.Kind == MeldKind.ConcealedKong && index is 0 or 3;
                    var row = seat == 1 ? meld.Count - 1 - index : index;
                    var bounds = new Rect(new Point(x, y + row * (meldSize.Height + 2)), meldSize);
                    TilePainter.DrawForSeat(context, bounds, hidden ? null : meld.Tile, seat);
                }
            }
        }

        public GameEngine? Game { get; set; }

        public AvatarRoster Avatars { get; set; } = new();

        public Action<Tile, bool>? TilePicked { get; set; }

        public Tile? SelectedTile
        {
            get => selectedTile;
            set
            {
                selectedTile = value;
                selectedHandIndex = value.HasValue
                    ? Game?.Players[0].Hand.FindIndex(tile => tile == value.Value) ?? -1
                    : -1;
                InvalidateVisual();
            }
        }

        public Tile? SuggestedTile
        {
            get => suggestedTile;
            set
            {
                suggestedTile = value;
                InvalidateVisual();
            }
        }

        public IReadOnlyList<(Rect Bounds, Tile Tile)> HandHitRegions => hitRegions;

        public MahjongTable()
        {
            ClipToBounds = true;
            Focusable = true;
            Cursor = new Cursor(StandardCursorType.Arrow);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var scale = TableScale;
            var origin = TableOrigin;
            hitRegions.Clear();
            hitHandIndices.Clear();

            if (CompactLayout || FullscreenPresentation)
            {
                var felt = FullscreenPresentation ? MobileCloth : FeltBrush;
                context.DrawRectangle(felt, null, new Rect(Bounds.Size));
            }

            if (scale <= 0)
            {
                return;
            }

            using var transform = context.PushTransform(
                Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin.X, origin.Y));

            if (!FullscreenPresentation)
            {
                DrawFelt(context, CompactLayout);
            }

            if (Game is null || Game.RoundNumber == 0)
            {
                return;
            }

            if (CompactLayout)
            {
                DrawCompactGame(context);
            }
            else
            {
                var publicTile = GetRiverTileSize(DesktopRivers, Game, 45);
                DrawSeat(context, 2, 500, 24);
                DrawSeat(context, 3, 73, 175);
                DrawSeat(context, 1, 927, 175);
                DrawSeat(context, 0, 65, 628);
                DrawDesktopOpponent(context, 2, publicTile);
                DrawDesktopOpponent(context, 3, publicTile);
                DrawDesktopOpponent(context, 1, publicTile);
                DrawDesktopRivers(context, publicTile);
                DrawCenter(context);
                DrawHumanHand(context, publicTile);
            }

            if (Game.Phase == GamePhase.Finished && Game.Result is not null)
            {
                DrawResult(context);
            }
        }

        public Point ToControlPoint(Point virtualPoint)
        {
            var origin = TableOrigin;
            return origin + new Vector(virtualPoint.X, virtualPoint.Y) * TableScale;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);

            if ((!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.Pointer.Type != PointerType.Touch)
                || Game?.IsHumanTurn != true)
            {
                return;
            }

            Focus();
            var point = FromControlPoint(e.GetPosition(this));

            for (var index = hitRegions.Count - 1; index >= 0; index--)
            {
                var region = hitRegions[index];

                if (!region.Bounds.Contains(point))
                {
                    continue;
                }

                selectedTile = region.Tile;
                selectedHandIndex = hitHandIndices[index];
                InvalidateVisual();
                TilePicked?.Invoke(region.Tile, e.ClickCount >= 2);
                e.Handled = true;
                return;
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var point = FromControlPoint(e.GetPosition(this));
            var hovered = -1;

            if (Game?.IsHumanTurn == true)
            {
                for (var index = 0; index < hitRegions.Count; index++)
                {
                    if (hitRegions[index].Bounds.Contains(point))
                    {
                        hovered = hitHandIndices[index];
                    }
                }
            }

            if (hovered != hoveredHandIndex)
            {
                hoveredHandIndex = hovered;
                Cursor = new Cursor(hovered >= 0 ? StandardCursorType.Hand : StandardCursorType.Arrow);
                InvalidateVisual();
            }
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            hoveredHandIndex = -1;
            InvalidateVisual();
        }

        private Point FromControlPoint(Point point)
        {
            var offset = point - TableOrigin;
            var scale = TableScale;
            return scale > 0 ? new Point(offset.X / scale, offset.Y / scale) : default;
        }

        private static readonly IBrush FeltBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#215446"), 0),
                new GradientStop(Color.Parse("#123C33"), 1)
            ]
        };

        private static readonly IBrush MobileCloth = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.44, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.36, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#37715A"), 0),
                new GradientStop(Color.Parse("#1C4D40"), 0.72),
                new GradientStop(Color.Parse("#153E34"), 1)
            ]
        };

        private static readonly IBrush MobileRiverBrush = TilePainter.Brush("#1C102E26");
        private static void DrawMobileRoundHeader(DrawingContext context, int roundNumber)
        {
            var bounds = new Rect(35, 19, 126, 42);
            context.DrawRectangle(TilePainter.Brush("#B9183D32"),
                new Pen(TilePainter.Brush("#677D5D"), 0.8), bounds, 10, 10);
            TilePainter.Text(context, "东风圈", bounds.X + 12, bounds.Y + 12, 13, "#EBE9D4");
            TilePainter.Text(context, $"第 {roundNumber} 局", bounds.Right - 34, bounds.Y + 13,
                12, "#B9CEB8", true);
        }

        private static void DrawFelt(DrawingContext context, bool compact)
        {
            var height = compact ? 440 : 760;
            var frame = new Rect(5, 5, TableWidth - 10, height - 10);
            var felt = new Rect(14, 14, TableWidth - 28, height - 28);
            context.DrawRectangle(FeltBrush, null, new Rect(0, 0, TableWidth, height), 18, 18);
            context.DrawRectangle(TilePainter.Brush("#183C33"),
                new Pen(TilePainter.Brush("#52715B"), 1), frame, 16, 16);
            context.DrawRectangle(FeltBrush, new Pen(TilePainter.Brush("#406750"), 1), felt, 10, 10);
        }

        private void DrawCompactSeat(
            DrawingContext context,
            int seat,
            Rect bounds,
            bool portraitOnRight = false)
        {
            var player = Game!.Players[seat];
            var active = IsSeatActive(seat);
            const double avatarSize = 40;
            const double padding = 6;
            var portraitX = portraitOnRight
                ? bounds.Right - padding - avatarSize
                : bounds.Left + padding;
            var portrait = new Rect(portraitX, bounds.Center.Y - avatarSize / 2,
                avatarSize, avatarSize);
            var labelX = portraitOnRight
                ? (bounds.Left + portrait.Left) / 2
                : (portrait.Right + bounds.Right) / 2;

            context.DrawRectangle(TilePainter.Brush("#C41A3B31"),
                new Pen(TilePainter.Brush(active ? "#BFA264" : "#547360"), 0.85),
                bounds, 10, 10);
            AvatarPainter.Draw(context, portrait, Avatars.AvatarIds[seat], active);

            var badgeX = portraitOnRight ? portrait.Left + 6 : portrait.Right - 6;
            DrawWindBadge(context, player.Wind, new Point(badgeX, portrait.Bottom - 7), 8, active);

            var dealer = Game.Dealer == seat ? " · 庄" : "";
            TilePainter.Text(context, player.Name + dealer, labelX,
                bounds.Y + 5, 13, "#E8EBDC", true);
        }

        private void DrawCompactScore(
            DrawingContext context,
            int seat,
            Rect bounds,
            bool portraitOnRight = false)
        {
            var player = Game!.Players[seat];
            const double avatarSize = 40;
            const double padding = 6;
            var portraitX = portraitOnRight
                ? bounds.Right - padding - avatarSize
                : bounds.Left + padding;
            var labelX = portraitOnRight
                ? (bounds.Left + portraitX) / 2
                : (portraitX + avatarSize + bounds.Right) / 2;

            TilePainter.Text(context, player.Score.ToString("N0"), labelX,
                bounds.Y + 24, 11, "#B7C9B6", true);
        }

        private void DrawSeat(DrawingContext context, int seat, double x, double y)
        {
            var player = Game!.Players[seat];
            var active = IsSeatActive(seat);
            AvatarPainter.Draw(context, new Rect(x - 25, y - 7, 50, 50),
                Avatars.AvatarIds[seat], active);
            DrawWindBadge(context, player.Wind, new Point(x + 21, y + 35), 10, active);
            var dealer = Game.Dealer == seat ? " · 庄" : "";
            if (seat == 2)
            {
                TilePainter.Text(context, player.Name + dealer, x - 27, y + 48,
                    13, "#E8EBDC", true);
                TilePainter.Text(context, player.Score.ToString("N0"), x + 31, y + 48,
                    11, "#A3BDA7", true);
            }
            else
            {
                TilePainter.Text(context, player.Name + dealer, x, y + 48, 13, "#E8EBDC", true);
                TilePainter.Text(context, player.Score.ToString("N0"), x, y + 69,
                    11, "#A3BDA7", true);
            }
        }

        private bool IsSeatActive(int seat)
        {
            var game = Game!;
            return game.Phase != GamePhase.Finished
                && (game.CurrentPlayer == seat || seat == 0 && game.IsHumanResponse);
        }

        private static void DrawWindBadge(
            DrawingContext context,
            string wind,
            Point center,
            double radius,
            bool active)
        {
            context.DrawEllipse(TilePainter.Brush(active ? "#E8C57D" : "#35614F"),
                new Pen(TilePainter.Brush(active ? "#FFE7B2" : "#9EB291"), 0.9),
                center, radius, radius);
            TilePainter.Text(context, wind, center.X, center.Y - radius * 0.8, radius * 1.2,
                active ? "#35533E" : "#E8EBDD", true);
        }

        private void DrawDesktopSideHand(DrawingContext context, int seat, Size publicTile)
        {
            var player = Game!.Players[seat];
            var reveal = Game.Phase == GamePhase.Finished;
            var west = seat == 3;
            const double handWidth = 33;
            const double handHeight = 25;
            var meldSize = TilePainter.SeatLocalSize(publicTile, seat);
            var rows = (player.Hand.Count + 1) / 2;
            var startY = 388 - (rows * 38 - 5) / 2.0;

            // 两列手牌与两列副露各占一条桌边，依座位转向，翻牌时也不会重叠。
            for (var index = 0; index < player.Hand.Count; index++)
            {
                var column = index / rows;
                var left = 24 + column * 38;
                var x = west ? left : TableWidth - left - handWidth;
                var row = west ? index % rows : rows - 1 - index % rows;
                var y = startY + row * 38;
                TilePainter.DrawForSeat(context, new Rect(x, y, handWidth, handHeight),
                    reveal ? player.Hand[index] : null, seat);
            }

            for (var group = 0; group < player.Melds.Count; group++)
            {
                var meld = player.Melds[group];
                var left = 102 + group / 2 * 49;
                var x = west ? left : TableWidth - left - meldSize.Width;
                var y = 254 + group % 2 * 145;

                for (var index = 0; index < meld.Count; index++)
                {
                    var hidden = meld.Kind == MeldKind.ConcealedKong && index is 0 or 3;
                    var row = west ? index : meld.Count - 1 - index;
                    var bounds = new Rect(new Point(x, y + row * (meldSize.Height + 2)), meldSize);
                    TilePainter.DrawForSeat(context, bounds, hidden ? null : meld.Tile, seat);
                }
            }
        }

        private void DrawDesktopOpponent(DrawingContext context, int seat, Size publicTile)
        {
            if (seat != 2)
            {
                DrawDesktopSideHand(context, seat, publicTile);
                return;
            }

            var player = Game!.Players[seat];
            var reveal = Game.Phase == GamePhase.Finished;
            const double width = 31;
            const double step = 35;
            var start = 500 - (player.Hand.Count * step - (step - width)) / 2;

            for (var index = 0; index < player.Hand.Count; index++)
            {
                TilePainter.DrawForSeat(context, new Rect(start + (player.Hand.Count - 1 - index) * step, 92, width, 43),
                    reveal ? player.Hand[index] : null, seat);
            }

            var meldWidth = GetHorizontalMeldWidth(player, publicTile.Width, 4);
            DrawHorizontalMelds(context, player,
                (TableWidth - meldWidth) / 2, 141, publicTile.Width, publicTile.Height, 4);
        }

        private static void DrawHorizontalMelds(
            DrawingContext context,
            Player player,
            double x,
            double y,
            double width,
            double height,
            double groupGap = 9)
        {
            var offset = 0.0;
            var extent = GetHorizontalMeldWidth(player, width, groupGap);

            foreach (var meld in player.Melds)
            {
                for (var index = 0; index < meld.Count; index++)
                {
                    var hidden = meld.Kind == MeldKind.ConcealedKong && index is 0 or 3;
                    var left = player.Seat == 2 ? x + extent - offset - width : x + offset;
                    var bounds = new Rect(left, y, width, height);
                    TilePainter.DrawForSeat(context, bounds, hidden ? null : meld.Tile, player.Seat);
                    offset += width + 2;
                }

                offset += groupGap;
            }
        }

        private static double GetHorizontalMeldWidth(Player player, double tileWidth, double groupGap)
        {
            var width = player.Melds.Sum(meld => meld.Count * (tileWidth + 2) + groupGap);
            return Math.Max(0, width - groupGap - 2);
        }

        private const double RiverTileAspect = 48.0 / 66.0;
        private const double RiverTileGap = 3;

        private readonly record struct RiverArea(int Seat, Rect Bounds)
        {
            // 留出最近一次出牌的指示点空间，避免压住相邻区域。
            public Size UsableSize => TilePainter.SeatLocalSize(
                new Size(Bounds.Width - 12, Bounds.Height - 12), Seat);
        }

        private static readonly RiverArea[] CompactRivers =
        [
            new(0, new Rect(338, 252, 292, 117)),
            new(1, new Rect(630, 155, 212, 167)),
            new(2, new Rect(338, 108, 292, 94)),
            new(3, new Rect(158, 155, 180, 167))
        ];

        private static readonly RiverArea[] DesktopRivers =
        [
            new(0, new Rect(356, 444, 288, 134)),
            new(1, new Rect(654, 258, 146, 285)),
            new(2, new Rect(356, 191, 288, 125)),
            new(3, new Rect(200, 258, 146, 285))
        ];

        private void DrawDesktopRivers(DrawingContext context, Size tile)
        {
            var game = Game!;

            foreach (var river in DesktopRivers)
            {
                context.DrawRectangle(TilePainter.Brush("#26102E26"),
                    new Pen(TilePainter.Brush("#3A6452"), 0.8), river.Bounds, 9, 9);
            }

            foreach (var river in DesktopRivers)
            {
                DrawRiver(context, river, tile, game);
            }
        }

        private static Size GetRiverTileSize(
            IReadOnlyList<RiverArea> rivers,
            GameEngine game,
            double height)
        {
            // 弃牌过多时统一缩放，四家弃牌与所有碰杠牌始终保持相同大小。
            foreach (var river in rivers)
            {
                var count = Math.Max(game.Players[river.Seat].Discards.Count, 1);
                height = FitRiverTileHeight(river.UsableSize, count, height);
            }

            // 向下取整，保证最后一行的牌不会超出牌区。
            height = Math.Floor(height * 100) / 100;
            return new Size(height * RiverTileAspect, height);
        }

        private static double FitRiverTileHeight(Size usable, int count, double maxHeight)
        {
            var best = 0.0;

            for (var columns = 1; columns <= count; columns++)
            {
                var rows = (count + columns - 1) / columns;
                var widthLimit = (usable.Width - (columns - 1) * RiverTileGap) / columns;
                var heightLimit = (usable.Height - (rows - 1) * RiverTileGap) / rows;
                best = Math.Max(best, Math.Min(heightLimit, widthLimit / RiverTileAspect));
            }

            return Math.Min(maxHeight, best);
        }

        private static void DrawRiver(
            DrawingContext context,
            RiverArea river,
            Size tile,
            GameEngine game)
        {
            var discards = game.Players[river.Seat].Discards;

            if (discards.Count == 0)
            {
                return;
            }

            var usable = river.UsableSize;
            var widthStep = tile.Width + RiverTileGap;
            var heightStep = tile.Height + RiverTileGap;
            var fittedColumns = Math.Max(1, (int)((usable.Width + RiverTileGap + 0.0001) / widthStep));
            var fittedRows = Math.Max(1, (int)((usable.Height + RiverTileGap + 0.0001) / heightStep));

            // 常规牌河六张一行，以排布槽位对齐，避免每打出一张便挪动整行。
            var neededColumns = (discards.Count + fittedRows - 1) / fittedRows;
            var stride = Math.Min(fittedColumns, Math.Max(6, neededColumns));
            var gridWidth = stride * widthStep - RiverTileGap;
            var originX = -gridWidth / 2;
            var originY = -usable.Height / 2;

            // 每家都在自己的坐标系中从左到右摆牌，牌河的第一行靠近牌桌中央。
            using var rotation = context.PushTransform(TilePainter.SeatTransform(river.Bounds.Center, river.Seat));

            for (var index = 0; index < discards.Count; index++)
            {
                var x = originX + index % stride * widthStep;
                var y = originY + index / stride * heightStep;
                var rect = new Rect(x, y, tile.Width, tile.Height);
                var last = game.LastDiscardPlayer == river.Seat && game.LastDiscard.HasValue
                    && index == discards.Count - 1;
                TilePainter.Draw(context, rect, discards[index], last);

                if (last)
                {
                    context.DrawEllipse(TilePainter.Brush("#E9B86C"), null,
                        new Point(rect.Center.X, rect.Y - 3.5), 2.1, 2.1);
                }
            }
        }

        private void DrawCenter(DrawingContext context)
        {
            // 方位字放在中央信息框内侧四边，不进入弃牌区，避免挡住牌面。
            var box = CompactLayout
                ? new Rect(402, 200, 196, 51)
                : new Rect(400, 322, 200, 116);
            context.DrawRectangle(TilePainter.Brush("#173D33"),
                new Pen(TilePainter.Brush("#72916A"), 1),
                box, 14, 14);
            var remaining = Game!.RemainingTiles.ToString("D2");

            if (CompactLayout)
            {
                var status = FullscreenPresentation
                    ? Game.IsHumanResponse ? "请选择操作" : Game.IsHumanTurn ? "轮到你出牌" : "等待出牌"
                    : "东风圈";
                TilePainter.Text(context, status, box.Center.X - 45, box.Y + 21, 9, "#D0DDC2", true);
                TilePainter.Text(context, remaining, box.Center.X, box.Y + 13, 20, "#F1E4BD", true);
                TilePainter.Text(context, "余牌", box.Center.X + 39, box.Y + 21, 9, "#90AC92", true);
            }
            else
            {
                TilePainter.Text(context, "东 风 圈", box.Center.X, box.Y + 22, 12, "#AFC19D", true);
                TilePainter.Text(context, remaining, box.Center.X, box.Y + 42, 34, "#F1E4BD", true);
                TilePainter.Text(context, "余 牌", box.Center.X, box.Y + 84, 10, "#90AC92", true);
            }

            var winds = new (string Wind, double X, double Y)[]
            {
                ("东", box.Center.X, box.Bottom - (CompactLayout ? 15 : 20)),
                ("南", box.Right - (CompactLayout ? 18 : 22), box.Center.Y - (CompactLayout ? 8 : 9)),
                ("西", box.Center.X, box.Y + (CompactLayout ? 2 : 4)),
                ("北", box.X + (CompactLayout ? 18 : 22), box.Center.Y - (CompactLayout ? 8 : 9))
            };

            for (var index = 0; index < winds.Length; index++)
            {
                var (wind, x, y) = winds[index];
                TilePainter.Text(context, wind, x, y, CompactLayout ? 10 : 14,
                    Game.CurrentPlayer == index ? "#E6BF79" : "#6E947B", true);
            }
        }

        private void DrawHumanHand(DrawingContext context, Size publicTile)
        {
            var player = Game!.Players[0];

            var width = CompactLayout ? 43.0 : 52.0;
            var gap = 4.0;
            var drawnIndex = Game.IsHumanTurn && Game.LastDraw.HasValue
                ? player.Hand.FindLastIndex(tile => tile == Game.LastDraw.Value)
                : -1;
            var order = Enumerable.Range(0, player.Hand.Count)
                .Where(index => index != drawnIndex).ToList();

            if (drawnIndex >= 0)
            {
                order.Add(drawnIndex);
            }

            const double meldGroupGap = 4;
            var handY = CompactLayout ? 378 : 650;
            var handHeight = CompactLayout ? 60 : 72;
            var selectedLift = CompactLayout ? 5 : 14;
            var hoverLift = CompactLayout ? 3 : 7;
            var handWidth = Math.Max(0, player.Hand.Count * (width + gap) - gap);
            handWidth += drawnIndex >= 0 ? 12 : 0;
            var meldWidth = GetHorizontalMeldWidth(player, publicTile.Width, meldGroupGap);
            var separator = handWidth > 0 && meldWidth > 0 ? 14 : 0;
            var x = (TableWidth - handWidth - separator - meldWidth) / 2;
            var meldX = x + handWidth + separator;
            DrawHorizontalMelds(context, player, meldX, handY + handHeight - publicTile.Height,
                publicTile.Width, publicTile.Height, meldGroupGap);

            foreach (var index in order)
            {
                var tile = player.Hand[index];

                if (index == drawnIndex)
                {
                    x += 12;
                }

                var selected = selectedHandIndex == index && Game.IsHumanTurn;
                var hover = hoveredHandIndex == index && Game.IsHumanTurn;
                var y = handY - (selected ? selectedLift : hover ? hoverLift : 0);
                var rect = new Rect(x, y, width, handHeight);
                TilePainter.Draw(context, rect, tile, selected, suggestedTile == tile && Game.IsHumanTurn);
                hitRegions.Add((rect, tile));
                hitHandIndices.Add(index);
                x += width + gap;
            }
        }

        private void DrawResult(DrawingContext context)
        {
            context.DrawRectangle(TilePainter.Brush("#780F2D24"), null,
                new Rect(0, 0, TableWidth, VirtualHeight), 18, 18);

            using var compactTransform = CompactLayout
                ? context.PushTransform(Matrix.CreateScale(0.72, 0.72)
                    * Matrix.CreateTranslation(140, -55))
                : context.PushTransform(Matrix.Identity);
            var result = Game!.Result!;
            context.DrawRectangle(TilePainter.Brush("#173D33"), null,
                new Rect(233, 244, 534, 272), 16, 16);
            context.DrawRectangle(null, new Pen(TilePainter.Brush("#C7A96A"), 1),
                new Rect(241, 252, 518, 256), 12, 12);
            TilePainter.Text(context, result.Winner == 0 ? "好牌，胡了" : result.Winner.HasValue
                ? Game.Players[result.Winner.Value].Name + "胡牌" : "本 局 流 局",
                500, 274, 30, "#F0DBA4", true);
            TilePainter.Text(context, result.Value?.Name ?? "牌墙摸完 · 静待下一局",
                500, 327, 15, "#C9D9BA", true);

            for (var seat = 0; seat < 4; seat++)
            {
                var x = 309 + seat * 127;
                AvatarPainter.Draw(context, new Rect(x - 17, 350, 34, 34),
                    Avatars.AvatarIds[seat], result.Winner == seat);
                TilePainter.Text(context, Game.Players[seat].Name, x, 389, 14, "#DDE5CC", true);
                var delta = result.Deltas[seat];
                TilePainter.Text(context, delta > 0 ? "+" + delta : delta.ToString(), x, 421, 25,
                    delta > 0 ? "#E5C67E" : "#A8C1AE", true);
            }

            TilePainter.Text(context, "点击「下一局」继续", 500, 478, 11, "#9FBA9E", true);
        }
    }
}
