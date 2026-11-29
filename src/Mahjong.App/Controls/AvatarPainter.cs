using Avalonia;
using Avalonia.Media;

namespace Mahjong.App.Controls
{
    public static class AvatarPainter
    {
        private static readonly string[] Names =
            ["奶橘猫", "软糖兔", "团子熊猫", "小狐狸", "焦糖熊", "布丁狗", "小企鹅", "元气虎"];

        private static readonly string[] Backgrounds =
            ["#F2D8AE", "#F2DCE6", "#D9E8E7", "#EFDCCB",
                "#E5D9C9", "#D9E7CE", "#DFE1F1", "#E7E9BD"];

        private static readonly Dictionary<string, Geometry> Shapes = [];

        public const int Count = 8;

        public static string Name(int avatarId)
        {
            return avatarId is >= 0 and < Count ? Names[avatarId] : "等待入座";
        }

        public static void Draw(DrawingContext context, Rect bounds, int avatarId, bool active = false)
        {
            var scale = Math.Min(bounds.Width, bounds.Height) / 64;
            var x = bounds.Center.X - 32 * scale;
            var y = bounds.Center.Y - 32 * scale;

            using var transform = context.PushTransform(
                Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y));

            context.DrawEllipse(TilePainter.Brush("#2811241C"), null, new Point(32, 34), 31.5, 31.5);
            context.DrawEllipse(TilePainter.Brush(active ? "#F4DFA1" : "#FBF7E8"), null,
                new Point(32, 32), 31.5, 31.5);

            using (context.PushGeometryClip(new EllipseGeometry(new Rect(3, 3, 58, 58))))
            {
                Ellipse(context, 32, 32, 30, 30,
                    avatarId is >= 0 and < Count ? Backgrounds[avatarId] : "#DDE4D6");
                Ellipse(context, 18, 13, 17, 13, "#20FFFFFF");

                switch (avatarId)
                {
                    case 0:
                        Cat(context);
                        break;
                    case 1:
                        Rabbit(context);
                        break;
                    case 2:
                        Panda(context);
                        break;
                    case 3:
                        Fox(context);
                        break;
                    case 4:
                        Bear(context);
                        break;
                    case 5:
                        Dog(context);
                        break;
                    case 6:
                        Penguin(context);
                        break;
                    case 7:
                        Tiger(context);
                        break;
                    default:
                        Ellipse(context, 32, 27, 9, 10, "#A2B39F");
                        Ellipse(context, 32, 61, 20, 20, "#A2B39F");
                        break;
                }
            }

            context.DrawEllipse(null,
                new Pen(TilePainter.Brush(active ? "#E9C96F" : "#B1BEA8"), active ? 2.4 : 1.0),
                new Point(32, 32), 31, 31);
            context.DrawEllipse(null,
                new Pen(TilePainter.Brush("#55FFFFFF"), 0.8),
                new Point(32, 31.5), 28.2, 28.2);
        }

        private static void Cat(DrawingContext context)
        {
            Shape(context, "M 12,31 L 10,9 Q 20,9 28,23 Z", "#DC9C59", "#966439");
            Shape(context, "M 36,23 Q 44,9 54,9 L 52,31 Z", "#DC9C59", "#966439");
            Shape(context, "M 15,24 L 14,14 L 24,24 Z", "#EFA898");
            Shape(context, "M 40,24 L 50,14 L 49,25 Z", "#EFA898");
            Ellipse(context, 32, 39, 24, 22, "#E6AD6C", "#966439");
            Ellipse(context, 32, 47, 15, 12, "#FFF0D8");
            Line(context, 26, 21, 28, 28, "#AF713D", 2);
            Line(context, 32, 20, 32, 27, "#AF713D", 2);
            Line(context, 38, 21, 36, 28, "#AF713D", 2);
            Eyes(context, 24, 39, 40);
            Cheeks(context, 17, 46, 47);
            NoseAndSmile(context, 32, 45, "#B77B72");
            Line(context, 11, 40, 18, 42, "#A37145", 0.9);
            Line(context, 10, 46, 18, 46, "#A37145", 0.9);
            Line(context, 46, 42, 53, 40, "#A37145", 0.9);
            Line(context, 46, 46, 54, 46, "#A37145", 0.9);
        }

        private static void Rabbit(DrawingContext context)
        {
            Ellipse(context, 23, 16, 6, 18, "#FFFBF0", "#B6A49B");
            Ellipse(context, 42, 16, 6, 18, "#FFFBF0", "#B6A49B");
            Ellipse(context, 23, 15, 2.5, 12, "#E9AFBA");
            Ellipse(context, 42, 15, 2.5, 12, "#E9AFBA");
            Ellipse(context, 32, 41, 23, 21, "#FFFBF0", "#B6A49B");
            Eyes(context, 24, 40, 40);
            Cheeks(context, 17, 46, 47);
            NoseAndSmile(context, 32, 44, "#D18D97");
            Shape(context, "M 31,51 L 31,55 L 34,55 L 34,51", "#FFFFFF", "#B6A49B");
        }

        private static void Panda(DrawingContext context)
        {
            Ellipse(context, 17, 21, 8, 9, "#3B4044");
            Ellipse(context, 47, 21, 8, 9, "#3B4044");
            Ellipse(context, 32, 39, 24, 23, "#FFFCF0", "#7A8680");
            Ellipse(context, 22, 37, 7, 9, "#454B4C");
            Ellipse(context, 42, 37, 7, 9, "#454B4C");
            Ellipse(context, 23, 36, 2.3, 3, "#FBF6E5");
            Ellipse(context, 41, 36, 2.3, 3, "#FBF6E5");
            Ellipse(context, 23.5, 37, 1.4, 2, "#30383A");
            Ellipse(context, 40.5, 37, 1.4, 2, "#30383A");
            Cheeks(context, 16, 46, 48);
            NoseAndSmile(context, 32, 46, "#42484A");
            Shape(context, "M 40,14 Q 45,8 50,11 Q 48,17 42,17 Z", "#7CA578");
            Line(context, 40, 18, 47, 12, "#4F7D54", 0.8);
        }

        private static void Fox(DrawingContext context)
        {
            Shape(context, "M 11,32 L 12,8 L 29,23 Z", "#D98A51", "#9B643F");
            Shape(context, "M 35,23 L 52,8 L 53,32 Z", "#D98A51", "#9B643F");
            Shape(context, "M 16,23 L 16,14 L 23,23 Z", "#5A4B43");
            Shape(context, "M 41,23 L 48,14 L 48,23 Z", "#5A4B43");
            Shape(context,
                "M 10,31 Q 12,18 32,19 Q 52,18 54,31 L 59,42 "
                + "Q 48,55 32,60 Q 16,55 5,42 Z", "#E39C61", "#9B643F");
            Shape(context,
                "M 11,34 Q 27,35 32,48 Q 37,35 53,34 L 54,45 "
                + "Q 44,56 32,58 Q 20,56 10,45 Z", "#FFF2DC");
            Eyes(context, 23, 37, 41);
            Cheeks(context, 17, 43, 47);
            NoseAndSmile(context, 32, 48, "#4F423C");
        }

        private static void Bear(DrawingContext context)
        {
            Ellipse(context, 15, 21, 10, 10, "#AF855F", "#7F6048");
            Ellipse(context, 49, 21, 10, 10, "#AF855F", "#7F6048");
            Ellipse(context, 15, 21, 5, 5, "#D8B38C");
            Ellipse(context, 49, 21, 5, 5, "#D8B38C");
            Ellipse(context, 32, 40, 24, 23, "#BB9169", "#7F6048");
            Ellipse(context, 32, 47, 12, 10, "#EBD2AD");
            Eyes(context, 23, 37, 41);
            Cheeks(context, 16, 45, 48);
            NoseAndSmile(context, 32, 44, "#57483C");
        }

        private static void Dog(DrawingContext context)
        {
            Ellipse(context, 12, 35, 9, 18, "#AE805A", "#85664B");
            Ellipse(context, 52, 35, 9, 18, "#AE805A", "#85664B");
            Ellipse(context, 32, 40, 22, 23, "#F4DFB8", "#AE936C");
            Ellipse(context, 42, 33, 9, 11, "#BD9067");
            Ellipse(context, 30, 48, 13, 10, "#FFF0D8");
            Eyes(context, 23, 37, 41);
            Cheeks(context, 16, 45, 48);
            NoseAndSmile(context, 32, 43, "#51483F");
            Shape(context, "M 29,52 Q 32,49 35,52 L 35,56 Q 32,60 29,56 Z", "#DB9693");
            Line(context, 32, 52, 32, 56, "#AF6F71", 0.65);
        }

        private static void Penguin(DrawingContext context)
        {
            Ellipse(context, 32, 38, 25, 28, "#415568", "#344755");
            Ellipse(context, 24, 39, 14, 18, "#FFF8E8");
            Ellipse(context, 40, 39, 14, 18, "#FFF8E8");
            Ellipse(context, 32, 51, 20, 15, "#FFF8E8");
            Eyes(context, 23, 37, 41);
            Cheeks(context, 16, 44, 48);
            Shape(context, "M 27,44 Q 32,41 37,44 L 32,50 Z", "#E7AE57", "#B18649");
            Shape(context, "M 27,12 Q 32,5 38,12 Q 34,10 32,15 Z", "#415568");
        }

        private static void Tiger(DrawingContext context)
        {
            Ellipse(context, 16, 21, 9, 10, "#DCA25D", "#8C6742");
            Ellipse(context, 48, 21, 9, 10, "#DCA25D", "#8C6742");
            Ellipse(context, 16, 21, 4.5, 5, "#F0CAB1");
            Ellipse(context, 48, 21, 4.5, 5, "#F0CAB1");
            Ellipse(context, 32, 40, 24, 23, "#ECB975", "#9F7649");
            Ellipse(context, 32, 48, 15, 11, "#FFF1D9");
            Line(context, 27, 22, 37, 22, "#6A513E", 2.3);
            Line(context, 32, 21, 32, 30, "#6A513E", 2.3);
            Line(context, 27, 28, 37, 28, "#6A513E", 2.3);
            Shape(context, "M 8,33 L 18,35 L 9,38 Z", "#6A513E");
            Shape(context, "M 56,33 L 46,35 L 55,38 Z", "#6A513E");
            Shape(context, "M 8,43 L 17,44 L 10,48 Z", "#6A513E");
            Shape(context, "M 56,43 L 47,44 L 54,48 Z", "#6A513E");
            Eyes(context, 24, 39, 40);
            Cheeks(context, 18, 46, 46);
            NoseAndSmile(context, 32, 45, "#A8766B");
        }

        private static void Eyes(DrawingContext context, double left, double y, double right)
        {
            Ellipse(context, left, y, 2.5, 3.2, "#3F3C3A");
            Ellipse(context, right, y, 2.5, 3.2, "#3F3C3A");
            Ellipse(context, left - 0.7, y - 1.2, 0.85, 0.85, "#FFFDF3");
            Ellipse(context, right - 0.7, y - 1.2, 0.85, 0.85, "#FFFDF3");
        }

        private static void Cheeks(DrawingContext context, double left, double y, double right)
        {
            Ellipse(context, left, y, 4.1, 2.3, "#88D99089");
            Ellipse(context, right, y, 4.1, 2.3, "#88D99089");
        }

        private static void NoseAndSmile(DrawingContext context, double x, double y, string color)
        {
            Ellipse(context, x, y, 2.7, 1.9, color);
            var path = new StreamGeometry();

            using (var geometry = path.Open())
            {
                geometry.BeginFigure(new Point(x, y + 1), false);
                geometry.LineTo(new Point(x, y + 4));
                geometry.QuadraticBezierTo(new Point(x - 3, y + 8), new Point(x - 5, y + 4));
                geometry.EndFigure(false);
                geometry.BeginFigure(new Point(x, y + 4), false);
                geometry.QuadraticBezierTo(new Point(x + 3, y + 8), new Point(x + 5, y + 4));
                geometry.EndFigure(false);
            }

            context.DrawGeometry(null, new Pen(TilePainter.Brush("#755B50"), 1.1), path);
        }

        private static void Ellipse(
            DrawingContext context,
            double x,
            double y,
            double radiusX,
            double radiusY,
            string fill,
            string? stroke = null)
        {
            context.DrawEllipse(TilePainter.Brush(fill),
                stroke is null ? null : new Pen(TilePainter.Brush(stroke), 0.9),
                new Point(x, y), radiusX, radiusY);
        }

        private static void Line(
            DrawingContext context,
            double x1,
            double y1,
            double x2,
            double y2,
            string color,
            double width)
        {
            context.DrawLine(new Pen(TilePainter.Brush(color), width, lineCap: PenLineCap.Round),
                new Point(x1, y1), new Point(x2, y2));
        }

        private static void Shape(
            DrawingContext context,
            string path,
            string fill,
            string? stroke = null)
        {
            if (!Shapes.TryGetValue(path, out var geometry))
            {
                geometry = Geometry.Parse(path);
                Shapes.Add(path, geometry);
            }

            context.DrawGeometry(TilePainter.Brush(fill),
                stroke is null ? null : new Pen(TilePainter.Brush(stroke), 0.9), geometry);
        }
    }
}
