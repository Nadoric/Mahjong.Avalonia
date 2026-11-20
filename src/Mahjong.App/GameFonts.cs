using Avalonia.Media;

namespace Mahjong.App
{
    public static class GameFonts
    {
        public const string RegularSource =
            "avares://Mahjong.App/Assets/Fonts/KeaiduoSans-Regular.otf#Keaiduo Sans";

        private const string EmphasisSource =
            "avares://Mahjong.App/Assets/Fonts/KeaiduoSans-Bold.otf#Keaiduo Sans Emphasis";

        public static FontFamily Regular { get; } = new(RegularSource);

        // 直接加载较粗的字形，避免按字重合成字体时丢失中文。
        public static FontFamily Emphasis { get; } = new(EmphasisSource);
    }
}
