namespace Mahjong.Core
{
    public static class MahjongAi
    {
        public static Tile ChooseDiscard(
            Player player,
            IEnumerable<Tile> visibleTiles,
            bool advanced = true)
        {
            if (player.Hand.Count == 0)
            {
                throw new ArgumentException("没有可打出的手牌。", nameof(player));
            }

            var visible = HandAnalyzer.Counts(visibleTiles);
            var best = player.Hand[0];
            var bestValue = double.NegativeInfinity;

            foreach (var tile in player.Hand.Distinct())
            {
                var remaining = player.Hand.ToList();
                remaining.Remove(tile);
                var counts = HandAnalyzer.Counts(remaining);
                var waits = HandAnalyzer.WinningTiles(remaining, player.Melds);
                var outs = waits.Sum(wait => Math.Max(0, 4 - visible[wait.Id] - counts[wait.Id]));
                var value = waits.Count > 0 ? 1000 + outs * 15 : ShapeScore(counts);

                if (advanced)
                {
                    // 仅使用自己的手牌与公开牌；不会读取其他玩家的暗手。
                    value += visible[tile.Id] * 0.8;

                    if (tile.Suit < 3)
                    {
                        value += Math.Abs(tile.Rank - 5) * 0.08;
                    }
                }

                if (value > bestValue)
                {
                    bestValue = value;
                    best = tile;
                }
            }

            return best;
        }

        private static double ShapeScore(int[] counts)
        {
            double score = 0;

            for (var id = 0; id < counts.Length; id++)
            {
                if (counts[id] == 0)
                {
                    continue;
                }

                score += counts[id] switch
                {
                    4 => 12,
                    3 => 11,
                    2 => 5,
                    _ => id >= 27 ? -1 : 0
                };

                if (id >= 27)
                {
                    continue;
                }

                if (id % 9 < 8 && counts[id + 1] > 0)
                {
                    score += 3 * Math.Min(counts[id], counts[id + 1]);
                }

                if (id % 9 < 7 && counts[id + 2] > 0)
                {
                    score += 1.4 * Math.Min(counts[id], counts[id + 2]);
                }
            }

            return score;
        }
    }
}
