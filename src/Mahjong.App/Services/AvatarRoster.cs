using Mahjong.App.Controls;

namespace Mahjong.App.Services
{
    public sealed class AvatarRoster
    {
        private readonly Random random;
        private readonly int[] avatarIds = [-1, -1, -1, -1];
        private readonly IReadOnlyList<int> readOnlyIds;

        public int AssignedRound { get; private set; }

        public IReadOnlyList<int> AvatarIds => readOnlyIds;

        public AvatarRoster(Random? randomSource = null)
        {
            random = randomSource ?? Random.Shared;
            readOnlyIds = Array.AsReadOnly(avatarIds);
        }

        public void AssignForRound(int roundNumber)
        {
            if (roundNumber <= 0 || roundNumber == AssignedRound)
            {
                return;
            }

            // 在开局时抽取四个不重复头像，重绘及出牌时沿用本局分配结果。
            var candidates = Enumerable.Range(0, AvatarPainter.Count).ToArray();
            random.Shuffle(candidates);
            var unchanged = candidates.Take(4).SequenceEqual(avatarIds);
            Array.Copy(candidates, avatarIds, avatarIds.Length);

            if (unchanged)
            {
                var first = avatarIds[0];
                avatarIds[0] = avatarIds[1];
                avatarIds[1] = first;
            }

            AssignedRound = roundNumber;
        }
    }
}
