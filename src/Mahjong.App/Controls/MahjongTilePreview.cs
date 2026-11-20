using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mahjong.Core;

namespace Mahjong.App.Controls
{
    public sealed class MahjongTilePreview : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var scale = Math.Min(Bounds.Width / 240, Bounds.Height / 120);

            using var transform = context.PushTransform(
                Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation((Bounds.Width - 240 * scale) / 2, 0));

            using (context.PushTransform(
                Matrix.CreateRotation(-0.12) * Matrix.CreateTranslation(18, 11)))
            {
                TilePainter.Draw(context, new Rect(0, 0, 66, 91), new Tile(4));
            }

            using (context.PushTransform(
                Matrix.CreateRotation(0.12) * Matrix.CreateTranslation(156, 3)))
            {
                TilePainter.Draw(context, new Rect(0, 0, 66, 91), new Tile(13));
            }

            TilePainter.Draw(context, new Rect(86, 4, 70, 97), new Tile(32));
        }
    }
}
