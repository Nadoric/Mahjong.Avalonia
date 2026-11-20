namespace Mahjong.Core
{
    public readonly record struct Tile(int Id) : IComparable<Tile>
    {
        public int Suit => Id < 27 ? Id / 9 : 3;

        public int Rank => Id < 27 ? Id % 9 + 1 : Id - 26;

        public string Name => Id < 27
            ? $"{ChineseNumbers[Rank - 1]}{SuitNames[Suit]}"
            : HonorNames[Id - 27];

        public string Glyph => Id < 27 ? ChineseNumbers[Rank - 1] : HonorGlyphs[Id - 27];

        private static readonly string[] ChineseNumbers =
            ["一", "二", "三", "四", "五", "六", "七", "八", "九"];

        private static readonly string[] SuitNames = ["万", "筒", "条"];

        private static readonly string[] HonorNames =
            ["东风", "南风", "西风", "北风", "红中", "发财", "白板"];

        private static readonly string[] HonorGlyphs = ["東", "南", "西", "北", "中", "發", "白"];

        public static IEnumerable<Tile> All => Enumerable.Range(0, 34).Select(id => new Tile(id));

        public int CompareTo(Tile other)
        {
            return Id.CompareTo(other.Id);
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public enum MeldKind
    {
        Peng,
        ExposedKong,
        ConcealedKong,
        AddedKong
    }

    public sealed record Meld(Tile Tile, MeldKind Kind, int Provider)
    {
        public int Count => Kind == MeldKind.Peng ? 3 : 4;

        public string Name => Kind switch
        {
            MeldKind.Peng => "碰",
            MeldKind.ConcealedKong => "暗杠",
            MeldKind.AddedKong => "补杠",
            _ => "明杠"
        };
    }

    public sealed class Player
    {
        public int Seat { get; }

        public string Name { get; }

        public string Wind => new[] { "东", "南", "西", "北" }[Seat];

        public List<Tile> Hand { get; } = [];

        public List<Tile> Discards { get; } = [];

        public List<Meld> Melds { get; } = [];

        public int Score { get; internal set; } = 1000;

        public Player(int seat, string name)
        {
            Seat = seat;
            Name = name;
        }
    }
}
