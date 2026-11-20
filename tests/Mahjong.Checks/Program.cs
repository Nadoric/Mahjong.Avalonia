using Mahjong.Core;

namespace Mahjong.Checks
{
    internal static class Program
    {
        private static int passed;

        public static int Main()
        {
            try
            {
                Check("标准四面子一对将", () => Require(Win(0, 1, 2, 3, 4, 5, 9, 10, 11, 18, 19, 20, 27, 27)));
                Check("刻子和字牌", () => Require(Win(0, 0, 0, 9, 9, 9, 27, 27, 27, 31, 31, 31, 33, 33)));
                Check("七对", () => Require(Win(0, 0, 1, 1, 9, 9, 10, 10, 18, 18, 27, 27, 31, 31)));
                Check("四张可作七对中的两对", () => Require(Win(0, 0, 0, 0, 9, 9, 10, 10, 18, 18, 27, 27, 31, 31)));
                Check("顺子不能跨花色", () => Require(!Win(7, 8, 9, 10, 11, 12, 18, 19, 20, 27, 27, 27, 31, 31)));
                Check("字牌不能组成顺子", () => Require(!Win(0, 1, 2, 9, 10, 11, 18, 19, 20, 27, 28, 29, 31, 31)));
                Check("不能有第五张同牌", () => Require(!Win(0, 0, 0, 0, 0, 1, 2, 9, 10, 11, 18, 19, 20, 20)));
                Check("牌张数必须正确", () => Require(!Win(0, 1, 2, 3, 4)));
                Check("四副露后的单钓", () => Require(HandAnalyzer.IsWinning(Tiles(27, 27), 4)));
                Check("副露后不能以七对胡牌", () => Require(!HandAnalyzer.IsWinning(Tiles(0, 0, 1, 1, 9, 9, 18, 18, 27, 27, 31), 1)));
                Check("听牌分析", TestWaits);
                Check("番型与计分", TestValues);
                Check("AI 保留面子并打出孤张字牌", TestAi);
                Check("非法操作不改变牌局", TestIllegalOperations);
                Check("固定牌墙自摸与计分守恒", TestSelfDraw);
                Check("暗杠从牌尾补牌", TestConcealedKong);
                Check("碰后必须出牌，不能直接自摸", TestPeng);
                Check("胡牌优先于碰", TestHuPriority);
                Check("补杠与抢杠胡", TestRobKong);
                Check("补杠无人抢胡后正常补牌", TestAddedKong);
                Check("明杠与牌张守恒", TestExposedKong);
                Check("过后继续下家摸牌", TestPass);
                Check("摸完牌墙流局且不能无牌补杠", TestExhaustion);
                Check("游戏动作事件与无效操作、抢杠音效时序", TestActionEvents);
                Check("300 局全自动对局与每步牌张守恒", TestSimulation);
                Console.WriteLine($"PASS: {passed} checks");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestWaits()
        {
            var hand = Tiles(0, 1, 2, 3, 4, 5, 9, 10, 11, 18, 19, 20, 27);
            var waits = HandAnalyzer.WinningTiles(hand);
            Require(waits.SequenceEqual(Tiles(27)));
            var withMeld = HandAnalyzer.WinningTiles(
                Tiles(0, 1, 2, 9, 10, 11, 18, 19, 20, 27),
                [new Meld(new Tile(27), MeldKind.Peng, 1)]);
            Require(!withMeld.Contains(new Tile(27)), "不能听自己碰出的同牌第五张");
        }

        private static void TestValues()
        {
            var hand = Tiles(0, 1, 2, 3, 4, 5, 6, 7, 8, 0, 1, 2, 4, 4);
            var ordinary = HandAnalyzer.Evaluate(hand, [], false);
            Require(ordinary.Name.Contains("清一色") && ordinary.Fan == 3 && ordinary.Points == 80);
            var selfDraw = HandAnalyzer.Evaluate(hand, [], true, true);
            Require(selfDraw.Fan == 5 && selfDraw.Points == 320);
            var pungs = HandAnalyzer.Evaluate(
                Tiles(0, 0, 0, 9, 9, 9, 27, 27, 27, 31, 31, 31, 33, 33), [], false);
            Require(pungs.Name.Contains("碰碰胡") && pungs.Fan == 2);
        }

        private static void TestAi()
        {
            var player = new Player(0, "测试");
            player.Hand.AddRange(Tiles(0, 1, 2, 3, 4, 5, 9, 10, 11, 18, 19, 20, 27, 31));
            var tile = MahjongAi.ChooseDiscard(player, []);
            Require(tile.Id is 27 or 31);
        }

        private static void TestIllegalOperations()
        {
            var game = new GameEngine(72);
            game.StartRound();
            var before = game.PhysicalTiles().ToArray();
            Require(!game.Discard(1, game.Players[1].Hand[0]));
            Require(!game.Discard(0, new Tile(80)));
            Require(!game.Respond(ClaimAction.Hu));
            Require(!game.DeclareKong(new Tile(33)));
            Require(game.PhysicalTiles().SequenceEqual(before));
            Require(!game.AdvanceAi());
            Require(game.RecommendDiscard().HasValue);
        }

        private static void TestSelfDraw()
        {
            var game = Fixture(new Dictionary<int, int[]>
            {
                [0] = [0, 1, 2, 3, 4, 5, 9, 10, 11, 18, 19, 20, 27]
            }, 27);
            Require(game.RemainingTiles == 83 && game.CanSelfHu);
            Require(game.DeclareSelfHu());
            Require(game.Result?.Winner == 0 && game.Result.SelfDraw);
            Require(game.Result!.Deltas.Sum() == 0 && game.Players.Sum(player => player.Score) == 4000);
            Conserved(game);
            game.StartRound();
            Require(game.Dealer == 0 && game.RoundNumber == 2);
            Conserved(game);
        }

        private static void TestConcealedKong()
        {
            var game = Fixture(new Dictionary<int, int[]>
            {
                [0] = [0, 0, 0, 1, 3, 5, 9, 12, 15, 18, 22, 27, 31]
            }, 0);
            var tail = game.Wall[^1];
            var remaining = game.RemainingTiles;
            Require(game.AvailableKongs().Contains(new Tile(0)));
            Require(game.DeclareKong(new Tile(0)));
            Require(game.Players[0].Melds.Single().Kind == MeldKind.ConcealedKong);
            Require(game.Players[0].Hand.Count == 11 && game.LastDraw == tail);
            Require(game.RemainingTiles == remaining - 1);
            Conserved(game);
        }

        private static GameEngine PengFixture(bool winningRobber)
        {
            var waiting = winningRobber
                ? new[] { 1, 2, 9, 10, 11, 18, 19, 20, 31, 31, 31, 27, 27 }
                : new[] { 1, 3, 5, 7, 9, 12, 15, 18, 21, 24, 28, 30, 33 };
            return Fixture(new Dictionary<int, int[]>
            {
                [0] = waiting,
                [1] = [0, 0, 3, 6, 8, 10, 13, 16, 19, 22, 25, 28, 32],
                [2] = [5, 5, 7, 7, 12, 12, 14, 14, 21, 21, 23, 23, 29],
                [3] = [8, 8, 15, 15, 17, 17, 24, 24, 26, 26, 30, 30, 33]
            }, 0, [2, 4, 6, 0]);
        }

        private static void MakePeng(GameEngine game)
        {
            Require(game.Discard(0, new Tile(0)));
            Require(game.AdvanceAi());
            Require(game.CurrentPlayer == 1 && game.Players[1].Melds.Single().Kind == MeldKind.Peng);
            Require(game.Players[1].Hand.Count == 11);
        }

        private static void TestPeng()
        {
            var game = PengFixture(false);
            MakePeng(game);
            Require(!game.CanSelfHu && game.AvailableKongs().Count == 0);
            Conserved(game);
        }

        private static void TestHuPriority()
        {
            var game = Fixture(new Dictionary<int, int[]>
            {
                [1] = [27, 27, 0, 3, 6, 10, 13, 16, 19, 22, 25, 28, 32],
                [2] = [0, 1, 2, 9, 10, 11, 18, 19, 20, 31, 31, 31, 27]
            }, 27);
            Require(game.Discard(0, new Tile(27)));
            Require(game.AdvanceAi());
            Require(game.Result?.Winner == 2 && game.Result.Provider == 0);
            Require(game.Players[1].Melds.Count == 0);
            Conserved(game);
        }

        private static void PrepareAddedKong(GameEngine game)
        {
            MakePeng(game);
            // 按公开 API 控制出牌，循环一圈后让南家摸到第四张一万。
            Require(game.Discard(1, new Tile(32)));
            ResolveWithoutHumanClaim(game);
            Require(game.CurrentPlayer == 2);
            Require(game.Discard(2, new Tile(2)));
            ResolveWithoutHumanClaim(game);
            Require(game.CurrentPlayer == 3);
            Require(game.Discard(3, new Tile(4)));
            ResolveWithoutHumanClaim(game);
            Require(game.CurrentPlayer == 0);
            Require(game.Discard(0, new Tile(6)));
            ResolveWithoutHumanClaim(game);
            Require(game.CurrentPlayer == 1, "补杠测试未能回到南家");
            Require(game.AvailableKongs().Contains(new Tile(0)), "南家应摸到第四张一万");
        }

        private static void TestRobKong()
        {
            var game = PengFixture(true);
            PrepareAddedKong(game);
            Require(game.DeclareKong(new Tile(0)));
            Require(game.IsHumanResponse && game.IsRobbingKong);
            Require(game.HumanActions.Contains(ClaimAction.Hu));
            Require(game.Respond(ClaimAction.Hu));
            Require(game.Result?.Winner == 0 && game.Result.Value!.Name.Contains("抢杠胡"));
            Require(game.Players[1].Melds.Single().Kind == MeldKind.Peng);
            Conserved(game);
        }

        private static void TestAddedKong()
        {
            var game = PengFixture(false);
            PrepareAddedKong(game);
            Require(game.DeclareKong(new Tile(0)));
            ResolveWithoutHumanClaim(game);
            Require(game.Players[1].Melds.Single().Kind == MeldKind.AddedKong);
            Require(game.CurrentPlayer == 1 && game.Players[1].Hand.Count == 11);
            Conserved(game);
        }

        private static void TestExposedKong()
        {
            var game = Fixture(new Dictionary<int, int[]>
            {
                [1] = [27, 27, 27, 0, 3, 6, 10, 13, 16, 19, 22, 25, 32]
            }, 27);
            Require(game.Discard(0, new Tile(27)));
            Require(game.AdvanceAi());
            Require(game.CurrentPlayer == 1);
            Require(game.Players[1].Melds.Single().Kind == MeldKind.ExposedKong);
            Require(game.Players[1].Hand.Count == 11);
            Conserved(game);
        }

        private static void TestPass()
        {
            var game = new GameEngine(61);
            game.StartRound();

            for (var step = 0; step < 800 && game.Phase != GamePhase.Finished; step++)
            {
                if (game.IsHumanResponse)
                {
                    Require(game.Respond(ClaimAction.Pass));
                    Require(!game.IsHumanResponse);
                    Conserved(game);
                    return;
                }

                if (game.IsHumanTurn)
                {
                    game.PlayHumanAutomatically();
                }
                else
                {
                    game.AdvanceAi();
                }
            }

            throw new Exception("测试牌局未出现玩家响应");
        }

        private static void TestExhaustion()
        {
            var reachedDraw = false;

            for (var seed = 0; seed < 20 && !reachedDraw; seed++)
            {
                var game = new GameEngine(seed);
                game.StartRound();

                for (var step = 0; step < 600 && game.Phase != GamePhase.Finished; step++)
                {
                    if (game.Phase == GamePhase.AwaitingDiscard)
                    {
                        // 故意不胡、不碰，让牌墙走到最后一张。
                        game.Discard(game.CurrentPlayer, game.Players[game.CurrentPlayer].Hand[0]);
                    }
                    else if (game.IsHumanResponse)
                    {
                        game.Respond(ClaimAction.Pass);
                    }
                    else
                    {
                        game.AdvanceAi();
                    }

                    if (game.RemainingTiles == 0)
                    {
                        Require(game.AvailableKongs().Count == 0);
                    }
                }

                reachedDraw = game.Result?.Winner is null && game.RemainingTiles == 0;
                Conserved(game);
            }

            Require(reachedDraw, "未走到牌墙流局");
        }

        private static void TestActionEvents()
        {
            var events = new List<GameEventKind>();
            var game = new GameEngine(42);
            game.ActionOccurred += events.Add;
            game.StartRound();
            Require(events.SequenceEqual(
                new[] { GameEventKind.RoundStarted, GameEventKind.TileDrawn }));
            Require(!game.Discard(1, game.Players[1].Hand[0]));
            Require(events.Count == 2, "非法操作不应触发音效事件");
            Require(game.Discard(0, game.Players[0].Hand[0]));
            Require(events[^1] == GameEventKind.TileDiscarded);

            var kong = Fixture(new Dictionary<int, int[]>
            {
                [0] = [0, 0, 0, 1, 3, 5, 9, 12, 15, 18, 22, 27, 31]
            }, 0);
            events.Clear();
            kong.ActionOccurred += events.Add;
            Require(kong.DeclareKong(new Tile(0)));
            Require(events.SequenceEqual(
                new[] { GameEventKind.KongDeclared, GameEventKind.TileDrawn }));

            var win = Fixture(new Dictionary<int, int[]>
            {
                [0] = [0, 1, 2, 3, 4, 5, 9, 10, 11, 18, 19, 20, 27]
            }, 27);
            events.Clear();
            win.ActionOccurred += events.Add;
            Require(win.DeclareSelfHu());
            Require(events.SequenceEqual(new[] { GameEventKind.SelfDrawDeclared }));

            var rob = PengFixture(true);
            PrepareAddedKong(rob);
            events.Clear();
            rob.ActionOccurred += events.Add;
            Require(rob.DeclareKong(new Tile(0)));
            Require(events.Count == 0, "尚未成功的补杠不应提前播放杠音效");
            Require(rob.Respond(ClaimAction.Hu));
            Require(events.SequenceEqual(new[] { GameEventKind.HuDeclared }));
        }

        private static void TestSimulation()
        {
            var wins = 0;
            var draws = 0;

            for (var seed = 0; seed < 100; seed++)
            {
                var game = new GameEngine(seed) { AdvancedAi = seed % 2 == 0 };

                for (var round = 0; round < 3; round++)
                {
                    game.StartRound();

                    for (var step = 0; step < 1000 && game.Phase != GamePhase.Finished; step++)
                    {
                        Conserved(game);

                        foreach (var player in game.Players)
                        {
                            var extra = (game.Phase == GamePhase.AwaitingDiscard || game.IsRobbingKong)
                                && game.CurrentPlayer == player.Seat ? 1 : 0;
                            Require(player.Hand.Count == 13 - player.Melds.Count * 3 + extra,
                                $"手牌张数错误 seed={seed}, seat={player.Seat}, phase={game.Phase}");
                        }

                        if (game.IsHumanTurn || game.IsHumanResponse)
                        {
                            game.PlayHumanAutomatically();
                        }
                        else
                        {
                            Require(game.AdvanceAi(), "电脑无法继续");
                        }
                    }

                    Require(game.Phase == GamePhase.Finished && game.Result is not null);
                    Conserved(game);
                    Require(game.Result!.Deltas.Sum() == 0);
                    Require(game.Players.Sum(player => player.Score) == 4000);

                    if (game.Result.Winner.HasValue)
                    {
                        var winner = game.Players[game.Result.Winner.Value];
                        Require(HandAnalyzer.IsWinning(winner.Hand, winner.Melds.Count));
                        wins++;
                    }
                    else
                    {
                        draws++;
                    }
                }
            }

            Console.WriteLine($"  Simulated: {wins} wins, {draws} draws");
        }

        private static GameEngine Fixture(
            Dictionary<int, int[]> hands,
            int dealerDraw,
            int[]? nextDraws = null)
        {
            var pool = Tile.All.SelectMany(tile => Enumerable.Repeat(tile, 4)).ToList();

            foreach (var ids in hands.Values)
            {
                Require(ids.Length == 13, "测试手牌必须为 13 张");

                foreach (var tile in Tiles(ids))
                {
                    Require(pool.Remove(tile), "测试手牌超过四张同牌");
                }
            }

            Require(pool.Remove(new Tile(dealerDraw)));
            var upcoming = nextDraws ?? [];

            foreach (var id in upcoming)
            {
                Require(pool.Remove(new Tile(id)), "测试牌墙超过四张同牌");
            }

            var random = new Random(127);
            random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(pool));
            var playerHands = new List<Tile>[4];

            for (var seat = 0; seat < 4; seat++)
            {
                if (hands.TryGetValue(seat, out var ids))
                {
                    playerHands[seat] = Tiles(ids).ToList();
                }
                else
                {
                    playerHands[seat] = pool.Take(13).ToList();
                    pool.RemoveRange(0, 13);
                }
            }

            var wall = new List<Tile>();

            for (var index = 0; index < 13; index++)
            {
                for (var seat = 0; seat < 4; seat++)
                {
                    wall.Add(playerHands[seat][index]);
                }
            }

            wall.Add(new Tile(dealerDraw));
            wall.AddRange(Tiles(upcoming));
            wall.AddRange(pool);
            var game = new GameEngine(wall.ToArray());
            game.StartRound();
            return game;
        }

        private static void ResolveWithoutHumanClaim(GameEngine game)
        {
            if (game.IsHumanResponse)
            {
                game.Respond(ClaimAction.Pass);
            }
            else
            {
                game.AdvanceAi();
            }
        }

        private static void Conserved(GameEngine game)
        {
            var tiles = game.PhysicalTiles().ToArray();
            Require(tiles.Length == 136, "麻将总数不等于 136");
            Require(HandAnalyzer.Counts(tiles).All(count => count == 4), "每种牌必须恰好四张");
        }

        private static Tile[] Tiles(params int[] ids)
        {
            return ids.Select(id => new Tile(id)).ToArray();
        }

        private static bool Win(params int[] ids)
        {
            return HandAnalyzer.IsWinning(Tiles(ids));
        }

        private static void Check(string name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("PASS " + name);
            }
            catch (Exception exception)
            {
                throw new Exception("FAIL " + name, exception);
            }
        }

        private static void Require(bool condition, string message = "断言未通过")
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
