using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mahjong.Core;

namespace Mahjong.App.Controls
{
    public static class TilePainter
    {
        private static readonly Typeface Font = new(GameFonts.Emphasis);

        private static readonly Typeface TileFont = new(
            OperatingSystem.IsAndroid()
                ? GameFonts.Regular
                : new FontFamily("KaiTi, STKaiti, Noto Serif CJK SC, serif"));

        private static readonly IBrush WhiteFace = Brush("#FFFFFF");
        private static readonly IBrush IvoryEdge = Gradient("#E9E3D2", "#BEB9A7", true);
        private static readonly IBrush JadeEdge = Gradient("#348A68", "#164E3D", true);
        private static readonly IBrush GreenBack = Gradient("#387E5A", "#1C573D", false);

        private static readonly string[] HonorAssets =
            ["z1.gif", "z2.gif", "z3.gif", "z4.gif", "z7.gif", "z6.gif", "z5.gif"];

        private static readonly Lazy<Bitmap[]> Faces = new(() =>
            Tile.All.Select(LoadFace).ToArray());

        public static IBrush Brush(string color)
        {
            return new SolidColorBrush(Color.Parse(color));
        }

        public static string TileAssetName(Tile tile)
        {
            if (tile.Id is < 0 or >= 34)
            {
                throw new ArgumentOutOfRangeException(nameof(tile));
            }

            if (tile.Id >= 27)
            {
                // 上游字牌的顺序是东南西北白发中，不能直接使用本地牌面索引。
                return HonorAssets[tile.Id - 27];
            }

            var suit = tile.Suit switch
            {
                0 => "m",
                1 => "p",
                _ => "s"
            };
            return $"{suit}{tile.Rank}.gif";
        }

        public static void Text(
            DrawingContext context,
            string value,
            double x,
            double y,
            double size,
            string color,
            bool centered = false)
        {
            DrawText(context, value, x, y, size, Brush(color), Font, centered);
        }

        public static Size SeatLocalSize(Size size, int seat)
        {
            return seat is 1 or 3 ? new Size(size.Height, size.Width) : size;
        }

        public static Matrix SeatTransform(Point center, int seat)
        {
            // 正面下沿指向持牌者：玩家在下、南家在右、对家在上、北家在左。
            var angle = seat switch
            {
                0 => 0,
                1 => -Math.PI / 2,
                2 => Math.PI,
                3 => Math.PI / 2,
                _ => throw new ArgumentOutOfRangeException(nameof(seat))
            };

            return Matrix.CreateRotation(angle) * Matrix.CreateTranslation(center.X, center.Y);
        }

        public static void DrawForSeat(DrawingContext context, Rect bounds, Tile? tile, int seat)
        {
            var size = SeatLocalSize(bounds.Size, seat);
            using var rotation = context.PushTransform(SeatTransform(bounds.Center, seat));
            Draw(context, new Rect(-size.Width / 2, -size.Height / 2, size.Width, size.Height), tile);
        }

        public static void Draw(
            DrawingContext context,
            Rect bounds,
            Tile? tile,
            bool selected = false,
            bool suggested = false)
        {
            using var transform = context.PushTransform(
                Matrix.CreateScale(bounds.Width / 48, bounds.Height / 66)
                * Matrix.CreateTranslation(bounds.X, bounds.Y));

            // 保留原来的树脂侧壁、绿色背板和绿色“福”字牌背，仅替换正面。
            context.DrawRectangle(Brush("#38102018"), null, new Rect(1, 3, 48, 63), 6, 6);
            context.DrawRectangle(Brush("#28102018"), null, new Rect(2, 5, 47, 62), 6, 6);
            context.DrawRectangle(JadeEdge, new Pen(Brush("#153D2F"), 0.7),
                new Rect(0, 4, 48, 62), 5.5, 5.5);
            context.DrawRectangle(IvoryEdge, null, new Rect(0.4, 1.5, 47.2, 59.5), 5.2, 5.2);
            context.DrawLine(new Pen(Brush("#F7F2DF"), 0.9),
                new Point(4, 59.5), new Point(44, 59.5));
            context.DrawRectangle(tile.HasValue ? WhiteFace : GreenBack,
                new Pen(Brush(tile.HasValue ? "#BBB7A4" : "#597454"), 0.75),
                new Rect(0.6, 0.5, 46.8, 56.5), 5, 5);
            context.DrawRectangle(null, new Pen(Brush(tile.HasValue ? "#FFFDF5" : "#66936B"), 0.7),
                new Rect(2, 1.9, 44, 53.4), 4, 4);
            context.DrawLine(new Pen(Brush("#B3C19C"), 0.55),
                new Point(4, 63), new Point(44, 63));

            if (!tile.HasValue)
            {
                DrawBack(context);
            }
            else
            {
                DrawFace(context, tile.Value);
            }

            if (selected || suggested)
            {
                context.DrawRectangle(null, new Pen(Brush("#F3CC73"), selected ? 2.1 : 1.5),
                    new Rect(0.2, 0.2, 47.6, 65), 5.5, 5.5);
            }
        }

        private static Bitmap LoadFace(Tile tile)
        {
            var uri = new Uri("avares://Mahjong.App/Assets/Tiles/Majiang/" + TileAssetName(tile));
            using var stream = AssetLoader.Open(uri);
            return new Bitmap(stream);
        }

        private static void DrawFace(DrawingContext context, Tile tile)
        {
            var bitmap = Faces.Value[tile.Id];
            var source = new Rect(4, 4, bitmap.PixelSize.Width - 8, bitmap.PixelSize.Height - 8);
            var scale = Math.Min(43 / source.Width, 53.5 / source.Height);
            var width = source.Width * scale;
            var height = source.Height * scale;
            var target = new Rect((48 - width) / 2, 1.5, width, height);

            using var options = context.PushRenderOptions(new RenderOptions
            {
                BitmapInterpolationMode = BitmapInterpolationMode.HighQuality
            });

            // 去除上游图片自带的外框，以原始比例嵌入本项目保留的立体牌身。
            context.DrawImage(bitmap, source, target);
        }

        private static void DrawBack(DrawingContext context)
        {
            context.DrawRectangle(null, new Pen(Brush("#86A677"), 0.65),
                new Rect(5.5, 6, 37, 44.5), 2.5, 2.5);

            using var clip = context.PushClip(new Rect(7, 7.5, 34, 41.5));

            for (var diagonal = -35; diagonal < 70; diagonal += 6)
            {
                context.DrawLine(new Pen(Brush("#4E865E"), 0.55),
                    new Point(diagonal, 8), new Point(diagonal + 42, 50));
                context.DrawLine(new Pen(Brush("#4E865E"), 0.55),
                    new Point(diagonal + 42, 8), new Point(diagonal, 50));
            }

            context.DrawEllipse(GreenBack, new Pen(Brush("#9BB486"), 0.8),
                new Point(24, 28), 10, 13);
            DrawText(context, "福", 24, 17, 19, Brush("#B6C39A"), TileFont, true);
        }

        private static void DrawText(
            DrawingContext context,
            string value,
            double x,
            double y,
            double size,
            IBrush brush,
            Typeface typeface,
            bool centered)
        {
            var text = new FormattedText(
                value,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                size,
                brush);
            context.DrawText(text, new Point(centered ? x - text.Width / 2 : x, y));
        }

        private static IBrush Gradient(string start, string end, bool vertical)
        {
            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(vertical ? 0.25 : 1, 1, RelativeUnit.Relative),
                GradientStops =
                [
                    new GradientStop(Color.Parse(start), 0),
                    new GradientStop(Color.Parse(end), 1)
                ]
            };
        }
    }
}
