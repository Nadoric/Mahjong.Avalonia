using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mahjong.App.Controls
{
    public sealed class BrandMark : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var scale = Math.Min(Bounds.Width / 64, Bounds.Height / 64);
            var x = (Bounds.Width - 64 * scale) / 2;
            var y = (Bounds.Height - 64 * scale) / 2;

            using var transform = context.PushTransform(
                Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y));

            context.DrawRectangle(TilePainter.Brush("#2411241C"), null,
                new RoundedRect(new Rect(7, 9, 50, 50), new CornerRadius(10)));

            var tile = new Rect(5, 5, 54, 54);
            context.DrawRectangle(TilePainter.Brush("#F8F1DC"),
                new Pen(TilePainter.Brush("#D5C9A7"), 1.2),
                new RoundedRect(tile, new CornerRadius(9)));

            context.DrawRectangle(TilePainter.Brush("#FBF7E8"), null,
                new RoundedRect(new Rect(9, 9, 46, 46), new CornerRadius(7)));

            context.DrawEllipse(TilePainter.Brush("#DCE8CE"), null,
                new Point(32, 35), 21, 21);

            var path = Geometry.Parse(
                "M 22,14 L 42,14 L 42,18 L 35,18 L 35,23 L 44,23 L 44,27 L 35,27 "
                + "L 35,31 L 45,31 L 45,35 L 35,35 L 35,49 L 29,49 L 29,35 L 19,35 "
                + "L 19,31 L 29,31 L 29,27 L 20,27 L 20,23 L 29,23 L 29,18 L 22,18 Z");
            context.DrawGeometry(TilePainter.Brush("#C8483A"),
                new Pen(TilePainter.Brush("#982E2A"), 0.7), path);

            context.DrawEllipse(TilePainter.Brush("#6B9B67"), null,
                new Point(23, 47), 4.5, 4.5);
            context.DrawEllipse(TilePainter.Brush("#86AF78"), null,
                new Point(41, 47), 4.5, 4.5);

            context.DrawRectangle(null,
                new Pen(TilePainter.Brush("#A4B09A"), 0.8),
                new RoundedRect(new Rect(7, 7, 50, 50), new CornerRadius(8)));
        }
    }
}
