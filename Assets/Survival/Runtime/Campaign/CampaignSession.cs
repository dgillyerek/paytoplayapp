#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Clock;
using Survival.Domain.Economy;
using Survival.Domain.Ids;
using Survival.Domain.Store;

namespace Survival.Domain.Campaign
{
    /// <summary>
    /// Heroes + battles slice of the Play session: the hero roster with training, stage progress, battle bounties,
    /// rewards and the save file. Shares the HUD wallet with the village.
    /// </summary>
    public enum StageLock
    {
        Open = 0,
        PreviousStage = 1,
        Castle = 2
    }

    public sealed class CampaignSession
    {
        private readonly HashSet<string> _cleared = new(StringComparer.Ordinal);

        public CampaignSession(CampaignCatalog catalog, Wallet wallet, IGameClock clock, RushRules? rush = null)
        {
            Catalog = catalog;
            Wallet = wallet;
            Clock = clock;
            Roster = new HeroRoster(catalog, wallet, clock, rush);
            Skins = new SkinInventory();
        }

        public CampaignCatalog Catalog { get; }
        public Wallet Wallet { get; }
        public IGameClock Clock { get; }
        public HeroRoster Roster { get; }

        /// <summary>Owned / equipped cosmetics (RowanCoat and later skins). Saved as "skins".</summary>
        public SkinInventory Skins { get; }
        public int Wins { get; private set; }
        public int Battles { get; private set; }
        public int BountyIndex { get; private set; }
        public IReadOnlyCollection<string> Cleared => _cleared;

        /// <summary>The next unbeaten runner level (1-based; levels below it are beaten and never play again; level count + 1 = all beaten). Saved as "runner_unlocked".</summary>
        public int RunnerUnlocked { get; private set; } = 1;

        /// <summary>Open runner levels up to <paramref name="number"/> (never closes one).</summary>
        public void UnlockRunner(int number)
        {
            if (number > RunnerUnlocked)
            {
                RunnerUnlocked = number;
                Touch();
            }
        }

        internal void RestoreRunner(int unlocked) => RunnerUnlocked = Math.Max(1, unlocked);

        private readonly HashSet<string> _boughtOnce = new(StringComparer.Ordinal);

        /// <summary>One-time store offers already bought (the power-pack starter offer). Saved as "bought_once".</summary>
        public IReadOnlyCollection<string> BoughtOnce => _boughtOnce;

        public bool HasBought(string offerId) => _boughtOnce.Contains(offerId);

        public void MarkBought(string offerId)
        {
            if (_boughtOnce.Add(offerId))
            {
                Touch();
            }
        }

        internal void RestoreBought(IEnumerable<string> offers)
        {
            _boughtOnce.Clear();
            foreach (var o in offers)
            {
                _boughtOnce.Add(o);
            }
        }

        /// <summary>Absolute clock seconds when the one-time Breakthrough Pack window closes (0 = not yet triggered). Saved as "breakthrough_until".</summary>
        public double BreakthroughUntil { get; private set; }

        /// <summary>Starts the 48h Breakthrough Pack window on the first loss at <paramref name="triggerLevel"/> (idempotent once triggered or bought).</summary>
        public bool TriggerBreakthrough(int lostLevel, int triggerLevel, double durationSeconds)
        {
            if (triggerLevel <= 0 || durationSeconds <= 0 || lostLevel != triggerLevel || BreakthroughUntil > 0 || HasBought(SurvIds.OfferPowerBreakthrough))
            {
                return false;
            }

            BreakthroughUntil = Clock.Now + durationSeconds;
            Touch();
            return true;
        }

        public bool IsBreakthroughActive(double now) =>
            BreakthroughUntil > 0 && now < BreakthroughUntil && !HasBought(SurvIds.OfferPowerBreakthrough);

        public double BreakthroughRemaining(double now) =>
            IsBreakthroughActive(now) ? Math.Max(0, BreakthroughUntil - now) : 0;

        internal void RestoreBreakthrough(double until) => BreakthroughUntil = Math.Max(0, until);

        private readonly HashSet<string> _trackClaimed = new(StringComparer.Ordinal);

        /// <summary>Reward-track cells already claimed ("level:column"). Saved as "track_claimed".</summary>
        public IReadOnlyCollection<string> TrackClaimed => _trackClaimed;

        public bool IsTrackClaimed(string cell) => _trackClaimed.Contains(cell);

        public void MarkTrackClaimed(string cell)
        {
            if (_trackClaimed.Add(cell))
            {
                Touch();
            }
        }

        internal void RestoreTrackClaimed(IEnumerable<string> cells)
        {
            _trackClaimed.Clear();
            foreach (var c in cells)
            {
                _trackClaimed.Add(c);
            }
        }

        /// <summary>Anything the save file holds changed (training, levels, battles, bounties).</summary>
        public event Action? Changed;

        public void Touch() => Changed?.Invoke();

        public bool IsCleared(string stageId) => _cleared.Contains(stageId);

        /// <summary>The village Castle level, for chapter gates. Unset (null) = no Castle gate (tests, the runner's own session).</summary>
        public Func<int>? CastleLevel { get; set; }

        /// <summary>
        /// The first stage is open; each next one opens when the one before is cleared and, for a campaign chapter, the
        /// Castle has reached the chapter's level. Camps are always open.
        /// </summary>
        public bool IsUnlocked(string stageId) => Lock(stageId) == StageLock.Open;

        /// <summary>Why a stage is closed: the stage before is not cleared, or the Castle is too low for its chapter.</summary>
        public StageLock Lock(string stageId)
        {
            if (stageId.StartsWith("camp:", StringComparison.Ordinal))
            {
                return StageLock.Open;
            }

            var i = Catalog.StageIndex(stageId);
            if (i < 0)
            {
                return StageLock.PreviousStage;
            }

            if (i > 0 && !IsCleared(Catalog.Stages[i - 1].Id))
            {
                return StageLock.PreviousStage;
            }

            return CastleLevel != null && CastleLevel() < Catalog.CastleGate(Catalog.Stages[i]) ? StageLock.Castle : StageLock.Open;
        }

        /// <summary>Chapter numbers in order: 0 (prologue) then every generated chapter.</summary>
        public int ChapterCount => 1 + (Catalog.BattleCampaign?.Chapters.Count ?? 0);

        public bool ChapterCleared(int chapter)
        {
            var stages = Catalog.StagesIn(chapter);
            if (stages.Count == 0)
            {
                return false;
            }

            foreach (var s in stages)
            {
                if (!IsCleared(s.Id))
                {
                    return false;
                }
            }

            return true;
        }

        private readonly HashSet<int> _chests = new();

        /// <summary>Chapter clear chests already claimed. Saved as "chapter_chests".</summary>
        public IReadOnlyCollection<int> ChestsClaimed => _chests;

        /// <summary>A chapter's chest is claimable (FREE badge) once every stage in it is cleared.</summary>
        public bool ChestReady(int chapter) =>
            Catalog.Chapter(chapter) is { } ch && ch.Chest.Count > 0 && !_chests.Contains(chapter) && ChapterCleared(chapter);

        /// <summary>Any chapter chest waiting (for the Battle button / chapter tab FREE badge).</summary>
        public bool AnyChestReady
        {
            get
            {
                for (var c = 1; c < ChapterCount; c++)
                {
                    if (ChestReady(c))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public IReadOnlyDictionary<string, int>? ClaimChest(int chapter)
        {
            if (!ChestReady(chapter))
            {
                return null;
            }

            var chest = Catalog.Chapter(chapter)!.Chest;
            Wallet.Grant(chest);
            _chests.Add(chapter);
            Changed?.Invoke();
            return chest;
        }

        internal void RestoreChests(IEnumerable<int> chapters)
        {
            _chests.Clear();
            foreach (var c in chapters)
            {
                _chests.Add(c);
            }
        }

        /// <summary>First stage not yet cleared (the last one when all are).</summary>
        public StageDef? NextStage
        {
            get
            {
                foreach (var s in Catalog.Stages)
                {
                    if (!IsCleared(s.Id))
                    {
                        return s;
                    }
                }

                return Catalog.Stages.Count > 0 ? Catalog.Stages[Catalog.Stages.Count - 1] : null;
            }
        }

        public BattleSetup Setup(StageDef stage)
        {
            var setup = new BattleSetup(Catalog, Roster, stage, IsUnlocked(stage.Id));
            setup.AutoFill();
            return setup;
        }

        public int Tick()
        {
            var n = Roster.Tick();
            if (n > 0)
            {
                Changed?.Invoke();
            }

            return n;
        }

        /// <summary>Pays out a finished battle: wallet, shards, stage clear, win count. Call once per result.</summary>
        public RewardBundle ApplyResult(BattleReport result, StageDef stage)
        {
            var first = result.Won && !stage.Id.StartsWith("camp:", StringComparison.Ordinal) && !IsCleared(stage.Id);
            var bundle = BattleRewards.For(stage, result.Won, first, Catalog.LossGoldShare, Catalog.BattleCampaign?.ReplayShare ?? 1.0);
            Wallet.Grant(bundle.Resources);
            if (bundle.Shards > 0)
            {
                Roster.AddShards(bundle.ShardHero, bundle.Shards);
            }

            Battles++;
            if (result.Won)
            {
                Wins++;
                if (!stage.Id.StartsWith("camp:", StringComparison.Ordinal))
                {
                    _cleared.Add(stage.Id);
                }
            }

            Changed?.Invoke();
            return bundle;
        }

        public BountyDef? CurrentBounty => BountyIndex < Catalog.Bounties.Count ? Catalog.Bounties[BountyIndex] : null;

        public int BountyProgress(BountyDef b) => Math.Min(b.Count, b.Kind switch
        {
            "win" => Wins,
            "clear" => IsCleared(b.Target) ? 1 : 0,
            "hero_level" => Roster.TopLevel(),
            _ => 0
        });

        public bool BountyReady => CurrentBounty is { } b && BountyProgress(b) >= b.Count;

        public IReadOnlyDictionary<string, int>? ClaimBounty()
        {
            var b = CurrentBounty;
            if (b == null || BountyProgress(b) < b.Count)
            {
                return null;
            }

            Wallet.Grant(b.Rewards);
            BountyIndex++;
            Changed?.Invoke();
            return b.Rewards;
        }

        // ---------- save ----------

        public string Save() => CampaignSave.Write(this);

        /// <summary>Loads a save written by <see cref="Save"/>. Unknown heroes or stages are skipped; a broken file changes nothing.</summary>
        public bool Load(string json) => CampaignSave.Read(this, json);

        internal void RestoreCounters(int wins, int battles, int bountyIndex, IEnumerable<string> cleared)
        {
            Wins = Math.Max(0, wins);
            Battles = Math.Max(Wins, battles);
            BountyIndex = Math.Max(0, Math.Min(bountyIndex, Catalog.Bounties.Count));
            _cleared.Clear();
            foreach (var c in cleared)
            {
                if (Catalog.Stage(c) != null)
                {
                    _cleared.Add(c);
                }
            }
        }

        /// <summary>Resource ids the save keeps for the wallet.</summary>
        public static readonly string[] SavedResources =
        {
            SurvIds.ResSoft, SurvIds.ResHard, SurvIds.ResFood, SurvIds.ResWood, SurvIds.ResStone, SurvIds.ResSpeedupM,
            SurvIds.ResHeroXp, SurvIds.ResRunnerBoost, SurvIds.ResEventScore, SurvIds.ResWarChest
        };
    }
}
