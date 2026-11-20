namespace Mahjong.Core
{
    public sealed record HandValue(string Name, int Fan)
    {
        public int Points => 10 * (1 << Math.Min(Fan, 6));
    }

    public static class HandAnalyzer
    {
        public static bool IsWinning(IEnumerable<Tile> tiles, int meldCount = 0)
        {
            var hand = tiles.ToArray();

            if (meldCount is < 0 or > 4 || hand.Length != 14 - meldCount * 3)
            {
                return false;
            }

            var counts = Counts(hand);

            if (counts.Any(count => count > 4))
            {
                return false;
            }

            // 七对只允许门清；四张同牌在本规则中可计为两对。
            if (meldCount == 0 && counts.All(count => count % 2 == 0))
            {
                return true;
            }

            for (var pair = 0; pair < 34; pair++)
            {
                if (counts[pair] < 2)
                {
                    continue;
                }

                counts[pair] -= 2;
                var complete = RemoveMelds(counts);
                counts[pair] += 2;

                if (complete)
                {
                    return true;
                }
            }

            return false;
        }

        public static IReadOnlyList<Tile> WinningTiles(
            IEnumerable<Tile> tiles,
            IReadOnlyList<Meld>? melds = null)
        {
            var hand = tiles.ToList();
            var groups = melds ?? [];
            var counts = Counts(hand.Concat(groups.SelectMany(
                meld => Enumerable.Repeat(meld.Tile, meld.Count))));

            return Tile.All.Where(tile => counts[tile.Id] < 4
                && IsWinning(hand.Append(tile), groups.Count)).ToArray();
        }

        public static HandValue Evaluate(
            IReadOnlyList<Tile> hand,
            IReadOnlyList<Meld> melds,
            bool selfDraw,
            bool afterKong = false,
            bool robKong = false)
        {
            if (!IsWinning(hand, melds.Count))
            {
                throw new ArgumentException("这副手牌尚未胡牌。", nameof(hand));
            }

            var counts = Counts(hand);
            var sevenPairs = melds.Count == 0 && counts.All(count => count % 2 == 0);
            var allPungs = !sevenPairs && counts.Count(count => count % 3 == 2) == 1
                && counts.All(count => count % 3 is 0 or 2);
            var suits = hand.Concat(melds.Select(meld => meld.Tile))
                .Select(tile => tile.Suit).Distinct().ToArray();
            var names = new List<string>();
            var fan = 1;

            if (sevenPairs)
            {
                names.Add("七对");
                fan += 2;
            }
            else if (allPungs)
            {
                names.Add("碰碰胡");
                fan++;
            }
            else
            {
                names.Add("平胡");
            }

            if (suits.Length == 1 && suits[0] != 3)
            {
                names.Add("清一色");
                fan += 2;
            }

            if (selfDraw)
            {
                names.Add("自摸");
                fan++;
            }

            if (afterKong && selfDraw)
            {
                names.Add("杠上开花");
                fan++;
            }

            if (robKong)
            {
                names.Add("抢杠胡");
                fan++;
            }

            return new HandValue(string.Join(" · ", names), Math.Min(fan, 6));
        }

        public static int[] Counts(IEnumerable<Tile> tiles)
        {
            var counts = new int[34];

            foreach (var tile in tiles)
            {
                if (tile.Id is < 0 or >= 34)
                {
                    throw new ArgumentOutOfRangeException(nameof(tiles), "牌面索引应在 0 到 33 之间。");
                }

                counts[tile.Id]++;
            }

            return counts;
        }

        private static bool RemoveMelds(int[] counts)
        {
            var first = Array.FindIndex(counts, count => count > 0);

            if (first < 0)
            {
                return true;
            }

            if (counts[first] >= 3)
            {
                counts[first] -= 3;
                var complete = RemoveMelds(counts);
                counts[first] += 3;

                if (complete)
                {
                    return true;
                }
            }

            // 字牌不能组成顺子；数牌的顺子不能跨越花色边界。
            if (first < 27 && first % 9 <= 6 && counts[first + 1] > 0 && counts[first + 2] > 0)
            {
                counts[first]--;
                counts[first + 1]--;
                counts[first + 2]--;
                var complete = RemoveMelds(counts);
                counts[first]++;
                counts[first + 1]++;
                counts[first + 2]++;
                return complete;
            }

            return false;
        }
    }
}
