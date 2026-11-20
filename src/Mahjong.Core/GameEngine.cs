namespace Mahjong.Core
{
    public enum GamePhase
    {
        AwaitingDiscard,
        AwaitingResponse,
        Finished
    }

    public enum ClaimAction
    {
        Pass,
        Peng,
        Kong,
        Hu
    }

    public sealed record RoundResult(
        int? Winner,
        int? Provider,
        bool SelfDraw,
        Tile? WinningTile,
        HandValue? Value,
        IReadOnlyList<int> Deltas,
        string Summary);

    public sealed class GameEngine
    {
        public const int ManualScoreLimit = 999999;

        private readonly Random random;
        private readonly List<Tile> wall = [];
        private readonly List<Claim> aiClaims = [];
        private readonly List<ClaimAction> humanActions = [];
        private readonly List<string> history = [];
        private Tile[]? presetWall;
        private bool hasDrawn;
        private bool afterKong;
        private Tile? upgradingKong;

        public IReadOnlyList<Player> Players { get; } =
        [
            new Player(0, "你"),
            new Player(1, "听竹"),
            new Player(2, "观云"),
            new Player(3, "望月")
        ];

        public event Action<GameEventKind>? ActionOccurred;

        public GamePhase Phase { get; private set; } = GamePhase.Finished;

        public int CurrentPlayer { get; private set; }

        public int Dealer { get; private set; }

        public int RoundNumber { get; private set; }

        public int RemainingTiles => wall.Count;

        public Tile? LastDiscard { get; private set; }

        public int LastDiscardPlayer { get; private set; } = -1;

        public Tile? LastDraw { get; private set; }

        public RoundResult? Result { get; private set; }

        public bool AdvancedAi { get; set; } = true;

        public IReadOnlyList<string> History => history;

        public IReadOnlyList<ClaimAction> HumanActions => humanActions;

        public bool IsHumanTurn => Phase == GamePhase.AwaitingDiscard && CurrentPlayer == 0;

        public bool IsHumanResponse => Phase == GamePhase.AwaitingResponse && humanActions.Count > 0;

        public bool IsRobbingKong => upgradingKong.HasValue;

        public bool CanSelfHu => Phase == GamePhase.AwaitingDiscard && hasDrawn
            && HandAnalyzer.IsWinning(Players[CurrentPlayer].Hand, Players[CurrentPlayer].Melds.Count);

        public IReadOnlyList<Tile> Wall => wall.AsReadOnly();

        public GameEngine(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        // 测试使用完整牌墙注入，不在界面中开放修改手牌或偷看暗牌的能力。
        internal GameEngine(Tile[] orderedWall) : this(1)
        {
            if (orderedWall.Length != 136 || HandAnalyzer.Counts(orderedWall).Any(count => count != 4))
            {
                throw new ArgumentException("预设牌墙必须包含完整的 136 张麻将牌。", nameof(orderedWall));
            }

            presetWall = orderedWall;
        }

        public void SetScores(IReadOnlyList<int> scores)
        {
            if (scores.Count != Players.Count || scores.Any(score => score is < -ManualScoreLimit or > ManualScoreLimit))
            {
                throw new ArgumentException("请为每位玩家提供有效的积分。", nameof(scores));
            }

            for (var seat = 0; seat < Players.Count; seat++)
            {
                Players[seat].Score = scores[seat];
            }
        }

        public void StartRound()
        {
            if (Phase != GamePhase.Finished)
            {
                throw new InvalidOperationException("当前对局尚未结束。");
            }

            if (RoundNumber > 0 && Result?.Winner != Dealer)
            {
                Dealer = (Dealer + 1) % 4;
            }

            RoundNumber++;
            Result = null;
            LastDiscard = null;
            LastDiscardPlayer = -1;
            LastDraw = null;
            upgradingKong = null;
            hasDrawn = false;
            afterKong = false;
            history.Clear();
            humanActions.Clear();
            aiClaims.Clear();

            foreach (var player in Players)
            {
                player.Hand.Clear();
                player.Discards.Clear();
                player.Melds.Clear();
            }

            wall.Clear();

            if (presetWall is not null)
            {
                wall.AddRange(presetWall);
                presetWall = null;
            }
            else
            {
                wall.AddRange(Tile.All.SelectMany(tile => Enumerable.Repeat(tile, 4)));
                random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(wall));
            }

            for (var round = 0; round < 13; round++)
            {
                foreach (var player in Players)
                {
                    player.Hand.Add(TakeTile());
                }
            }

            foreach (var player in Players)
            {
                player.Hand.Sort();
            }

            CurrentPlayer = Dealer;
            Log($"第 {RoundNumber} 局开始，{Players[Dealer].Name}坐庄");
            ActionOccurred?.Invoke(GameEventKind.RoundStarted);
            Draw(false);
        }

        public void AbandonRound()
        {
            if (Phase == GamePhase.Finished)
            {
                return;
            }

            Result = new RoundResult(null, null, false, null, null, [0, 0, 0, 0], "本局已重新开局，不计分");
            Phase = GamePhase.Finished;
            humanActions.Clear();
        }

        public bool Discard(int seat, Tile tile)
        {
            if (Phase != GamePhase.AwaitingDiscard || seat != CurrentPlayer
                || !Players[seat].Hand.Contains(tile))
            {
                return false;
            }

            Players[seat].Hand.Remove(tile);
            Players[seat].Discards.Add(tile);
            LastDiscard = tile;
            LastDiscardPlayer = seat;
            LastDraw = null;
            hasDrawn = false;
            afterKong = false;
            Log($"{Players[seat].Name}打出 {tile.Name}");
            BeginResponses(tile, false);
            ActionOccurred?.Invoke(GameEventKind.TileDiscarded);
            return true;
        }

        public IReadOnlyList<Tile> AvailableKongs()
        {
            if (Phase != GamePhase.AwaitingDiscard || !hasDrawn || wall.Count == 0)
            {
                return [];
            }

            var player = Players[CurrentPlayer];
            return player.Hand.Distinct().Where(tile =>
                player.Hand.Count(item => item == tile) == 4
                || player.Melds.Any(meld => meld.Kind == MeldKind.Peng && meld.Tile == tile))
                .Order().ToArray();
        }

        public bool DeclareKong(Tile tile)
        {
            if (!AvailableKongs().Contains(tile))
            {
                return false;
            }

            var player = Players[CurrentPlayer];
            var peng = player.Melds.FindIndex(meld => meld.Kind == MeldKind.Peng && meld.Tile == tile);

            if (peng >= 0)
            {
                // 补杠先给其他玩家抢杠胡的机会，确定无人胡牌后再实际移牌。
                upgradingKong = tile;
                Log($"{player.Name}尝试补杠 {tile.Name}");
                BeginResponses(tile, true);
                return true;
            }

            player.Hand.RemoveAll(item => item == tile);
            player.Melds.Add(new Meld(tile, MeldKind.ConcealedKong, CurrentPlayer));
            Log($"{player.Name}暗杠 {tile.Name}");
            ActionOccurred?.Invoke(GameEventKind.KongDeclared);
            Draw(true);
            return true;
        }

        public bool DeclareSelfHu()
        {
            if (!CanSelfHu)
            {
                return false;
            }

            FinishWin(CurrentPlayer, null, true, LastDraw, false);
            return true;
        }

        public bool Respond(ClaimAction action)
        {
            if (!IsHumanResponse || !humanActions.Contains(action))
            {
                return false;
            }

            ResolveResponses(action == ClaimAction.Pass ? null : new Claim(0, action));
            return true;
        }

        public bool AdvanceAi()
        {
            if (Phase == GamePhase.Finished || IsHumanResponse || IsHumanTurn)
            {
                return false;
            }

            if (Phase == GamePhase.AwaitingResponse)
            {
                ResolveResponses(null);
                return true;
            }

            PlayCurrentAutomatically();
            return true;
        }

        public void PlayHumanAutomatically()
        {
            if (IsHumanResponse)
            {
                var action = humanActions.OrderByDescending(ActionRank).First();
                Respond(action);
            }
            else if (IsHumanTurn)
            {
                PlayCurrentAutomatically();
            }
        }

        public Tile? RecommendDiscard()
        {
            if (!IsHumanTurn)
            {
                return null;
            }

            return MahjongAi.ChooseDiscard(Players[0], VisibleTiles(), true);
        }

        public IEnumerable<Tile> VisibleTiles()
        {
            return Players.SelectMany(player => player.Discards)
                .Concat(Players.SelectMany(player => player.Melds)
                    .Where(meld => meld.Kind != MeldKind.ConcealedKong)
                    .SelectMany(meld => Enumerable.Repeat(meld.Tile, meld.Count)));
        }

        public IEnumerable<Tile> PhysicalTiles()
        {
            return wall.Concat(Players.SelectMany(player => player.Hand))
                .Concat(Players.SelectMany(player => player.Discards))
                .Concat(Players.SelectMany(player => player.Melds)
                    .SelectMany(meld => Enumerable.Repeat(meld.Tile, meld.Count)));
        }

        private void PlayCurrentAutomatically()
        {
            if (CanSelfHu)
            {
                DeclareSelfHu();
                return;
            }

            var kongs = AvailableKongs();

            if (kongs.Count > 0)
            {
                DeclareKong(kongs[0]);
                return;
            }

            var player = Players[CurrentPlayer];
            var discard = MahjongAi.ChooseDiscard(player, VisibleTiles(), AdvancedAi);
            Discard(CurrentPlayer, discard);
        }

        private void BeginResponses(Tile tile, bool robKong)
        {
            Phase = GamePhase.AwaitingResponse;
            aiClaims.Clear();
            humanActions.Clear();

            for (var offset = 1; offset < 4; offset++)
            {
                var seat = (CurrentPlayer + offset) % 4;
                var player = Players[seat];
                var actions = new List<ClaimAction>();

                if (HandAnalyzer.IsWinning(player.Hand.Append(tile), player.Melds.Count))
                {
                    actions.Add(ClaimAction.Hu);
                }

                var matches = player.Hand.Count(item => item == tile);

                if (!robKong && matches >= 3 && wall.Count > 0)
                {
                    actions.Add(ClaimAction.Kong);
                }

                if (!robKong && matches >= 2)
                {
                    actions.Add(ClaimAction.Peng);
                }

                if (seat == 0 && actions.Count > 0)
                {
                    humanActions.AddRange(actions);
                    humanActions.Add(ClaimAction.Pass);
                }
                else if (seat != 0 && actions.Count > 0)
                {
                    aiClaims.Add(new Claim(seat, actions.OrderByDescending(ActionRank).First()));
                }
            }
        }

        private void ResolveResponses(Claim? humanClaim)
        {
            var provider = CurrentPlayer;
            var robKong = upgradingKong.HasValue;
            var tile = upgradingKong ?? LastDiscard
                ?? throw new InvalidOperationException("没有可响应的牌。");
            var claims = aiClaims.ToList();

            if (humanClaim is not null)
            {
                claims.Add(humanClaim);
            }

            // 胡 > 杠 > 碰；相同操作按离出牌者最近的座次优先，仅支持一炮一响。
            var winner = claims.OrderByDescending(claim => ActionRank(claim.Action))
                .ThenBy(claim => (claim.Seat - provider + 4) % 4)
                .FirstOrDefault();
            humanActions.Clear();
            aiClaims.Clear();

            if (winner is null)
            {
                if (robKong)
                {
                    CompleteAddedKong(tile);
                }
                else
                {
                    CurrentPlayer = (provider + 1) % 4;
                    Draw(false);
                }

                return;
            }

            if (robKong)
            {
                Players[provider].Hand.Remove(tile);
                upgradingKong = null;
            }
            else
            {
                var discards = Players[provider].Discards;
                discards.RemoveAt(discards.Count - 1);
            }

            LastDiscard = null;
            var player = Players[winner.Seat];
            CurrentPlayer = winner.Seat;

            if (winner.Action == ClaimAction.Hu)
            {
                player.Hand.Add(tile);
                player.Hand.Sort();
                FinishWin(winner.Seat, provider, false, tile, robKong);
                return;
            }

            var count = winner.Action == ClaimAction.Kong ? 3 : 2;

            for (var index = 0; index < count; index++)
            {
                player.Hand.Remove(tile);
            }

            var kind = winner.Action == ClaimAction.Kong ? MeldKind.ExposedKong : MeldKind.Peng;
            player.Melds.Add(new Meld(tile, kind, provider));
            Log($"{player.Name}{(count == 3 ? "明杠" : "碰")} {tile.Name}");
            Phase = GamePhase.AwaitingDiscard;
            LastDraw = null;
            hasDrawn = false;
            afterKong = false;

            ActionOccurred?.Invoke(count == 3 ? GameEventKind.KongDeclared : GameEventKind.PengDeclared);

            if (count == 3)
            {
                Draw(true);
            }
        }

        private void CompleteAddedKong(Tile tile)
        {
            var player = Players[CurrentPlayer];
            var index = player.Melds.FindIndex(meld => meld.Kind == MeldKind.Peng && meld.Tile == tile);
            player.Hand.Remove(tile);
            player.Melds[index] = player.Melds[index] with { Kind = MeldKind.AddedKong };
            upgradingKong = null;
            Log($"{player.Name}补杠 {tile.Name}");
            ActionOccurred?.Invoke(GameEventKind.KongDeclared);
            Draw(true);
        }

        private void Draw(bool replacement)
        {
            if (wall.Count == 0)
            {
                Phase = GamePhase.Finished;
                Result = new RoundResult(null, null, false, null, null, [0, 0, 0, 0], "牌墙摸完，本局流局");
                Log(Result.Summary);
                ActionOccurred?.Invoke(GameEventKind.RoundDrawn);
                return;
            }

            var tile = TakeTile(replacement);
            var player = Players[CurrentPlayer];
            player.Hand.Add(tile);
            player.Hand.Sort();
            LastDraw = tile;
            hasDrawn = true;
            afterKong = replacement;
            Phase = GamePhase.AwaitingDiscard;
            Log($"{player.Name}{(replacement ? "杠后补牌" : "摸牌")}");
            ActionOccurred?.Invoke(GameEventKind.TileDrawn);
        }

        private Tile TakeTile(bool fromTail = false)
        {
            var index = fromTail ? wall.Count - 1 : 0;
            var tile = wall[index];
            wall.RemoveAt(index);
            return tile;
        }

        private void FinishWin(int seat, int? provider, bool selfDraw, Tile? tile, bool robKong)
        {
            var player = Players[seat];
            var value = HandAnalyzer.Evaluate(player.Hand, player.Melds, selfDraw, afterKong, robKong);
            var deltas = new int[4];

            for (var other = 0; other < 4; other++)
            {
                if (other == seat || (!selfDraw && other != provider))
                {
                    continue;
                }

                var payment = value.Points * (selfDraw ? 1 : 3);
                deltas[other] -= payment;
                deltas[seat] += payment;
            }

            for (var other = 0; other < 4; other++)
            {
                Players[other].Score += deltas[other];
            }

            var summary = $"{player.Name}{(selfDraw ? "自摸" : "胡牌")} · {value.Name} · {value.Fan} 番";
            Result = new RoundResult(seat, provider, selfDraw, tile, value, deltas, summary);
            Phase = GamePhase.Finished;
            humanActions.Clear();
            Log(summary);
            ActionOccurred?.Invoke(selfDraw ? GameEventKind.SelfDrawDeclared : GameEventKind.HuDeclared);
        }

        private void Log(string message)
        {
            history.Add(message);
        }

        private static int ActionRank(ClaimAction action)
        {
            return action switch
            {
                ClaimAction.Hu => 3,
                ClaimAction.Kong => 2,
                ClaimAction.Peng => 1,
                _ => 0
            };
        }

        private sealed record Claim(int Seat, ClaimAction Action);
    }
}
