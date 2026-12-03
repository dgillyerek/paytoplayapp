using Survival.Domain.Base;
using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.CloudSave;
using Survival.Domain.Ids;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// Campaign saves, village saves and the cloud-save document come back as the same progress.
/// Held: 40 campaign saves, 20 village saves, 40 cloud documents (seed 20261203).
/// </summary>
public class SaveRoundTripInvariants
{
    [Fact]
    public void Campaign_save_round_trips_wallet_runner_progress_and_one_time_offers()
    {
        var catalog = Camp.Catalog();
        var offer = catalog.Stages[0].Id;
        InvariantCheck.For(40, rng =>
        {
            var now = 1_700_000_000d + rng.Int(0, 50_000_000);
            var clock = new ManualClock(now);
            var session = Camp.Session(clock, gold: 0, food: 0, gems: 0);
            var gold = rng.Int(0, 2_000_000);
            var food = rng.Int(0, 2_000_000);
            var gems = rng.Int(0, 20_000);
            var wood = rng.Int(0, 50_000);
            var chests = rng.Int(0, 30);
            session.Wallet.Add(SurvIds.ResSoft, gold);
            session.Wallet.Add(SurvIds.ResFood, food);
            session.Wallet.Add(SurvIds.ResHard, gems);
            session.Wallet.Add(SurvIds.ResWood, wood);
            session.Wallet.Add(SurvIds.ResWarChest, chests);
            var unlocked = rng.Int(1, 50);
            session.UnlockRunner(unlocked);
            session.MarkBought("offer.prop." + rng.Int(1, 20));

            var json = CampaignSave.Write(session);
            var loaded = Camp.Session(new ManualClock(now), gold: 0, food: 0, gems: 0);
            Assert.True(CampaignSave.Read(loaded, json));
            Assert.Equal(gold, loaded.Wallet.Get(SurvIds.ResSoft));
            Assert.Equal(food, loaded.Wallet.Get(SurvIds.ResFood));
            Assert.Equal(gems, loaded.Wallet.Get(SurvIds.ResHard));
            Assert.Equal(wood, loaded.Wallet.Get(SurvIds.ResWood));
            Assert.Equal(chests, loaded.Wallet.Get(SurvIds.ResWarChest));
            Assert.Equal(unlocked, loaded.RunnerUnlocked);
            Assert.Equal(session.BoughtOnce.OrderBy(x => x, StringComparer.Ordinal), loaded.BoughtOnce.OrderBy(x => x, StringComparer.Ordinal));
        });

        Assert.False(string.IsNullOrEmpty(offer));
    }

    [Fact]
    public void Village_save_round_trips_plot_levels()
    {
        InvariantCheck.For(20, rng =>
        {
            var clock = new ManualClock(1_000_000);
            var hook = Hook.Session(clock).Hook!;
            var level = rng.Int(1, 5);
            Assert.True(hook.Base.RestoreLevel(SurvIds.BasePlotHq01, level));
            var json = VillageSave.Capture(hook.Base, hook.Build);

            var again = Hook.Session(new ManualClock(1_000_000)).Hook!;
            Assert.True(VillageSave.Apply(json, again.Base, again.Build));
            Assert.Equal(hook.Base.Find(SurvIds.BasePlotHq01)!.Level, again.Base.Find(SurvIds.BasePlotHq01)!.Level);
            Assert.Equal(json, VillageSave.Capture(again.Base, again.Build));
        });
    }

    [Fact]
    public void Cloud_save_document_round_trips_quests_stock_receipts_and_the_grant_ledger()
    {
        InvariantCheck.For(40, rng =>
        {
            var doc = new CloudSaveDocument { SavedAt = 1_700_000_000d + rng.NextDouble() };
            var quests = rng.Int(0, 6);
            for (var i = 0; i < quests; i++)
            {
                doc.Quests["quest.chain." + i + (rng.Next(4) == 0 ? "\"quoted\"" : "")] = new CloudSaveDocument.QuestProgress
                {
                    Index = rng.Int(0, 32),
                    Progress = rng.Int(0, 100),
                };
            }

            doc.FtueStepId = rng.Next(2) == 0 ? null : "ftue.step." + rng.Int(0, 12);
            var nodes = rng.Int(0, 4);
            for (var i = 0; i < nodes; i++)
            {
                doc.Gather["node.quarry." + i] = new CloudSaveDocument.GatherStock
                {
                    Available = rng.Int(0, 10_000),
                    UpdatedAt = doc.SavedAt,
                    RegenAt = rng.Next(2) == 0 ? null : doc.SavedAt + rng.Int(1, 10_000),
                };
            }

            var receipts = rng.Int(0, 5);
            for (var i = 0; i < receipts; i++)
            {
                doc.IapApplied.Add("gp:token-" + i + "-" + rng.Int(0, 9999));
            }

            if (rng.Next(2) == 0)
            {
                doc.GrantLedger["sku.hard_m"] = new Dictionary<string, int> { [SurvIds.ResHard] = rng.Int(1, 5000) };
            }

            var parsed = CloudSaveDocument.Parse(doc.Write());
            Assert.NotNull(parsed);
            Assert.Equal(doc.SavedAt, parsed!.SavedAt, 9);
            Assert.Equal(doc.FtueStepId, parsed.FtueStepId);
            Assert.Equal(doc.Quests.Count, parsed.Quests.Count);
            foreach (var kv in doc.Quests)
            {
                Assert.Equal(kv.Value.Index, parsed.Quests[kv.Key].Index);
                Assert.Equal(kv.Value.Progress, parsed.Quests[kv.Key].Progress);
            }

            foreach (var kv in doc.Gather)
            {
                Assert.Equal(kv.Value.Available, parsed.Gather[kv.Key].Available);
                Assert.Equal(kv.Value.RegenAt, parsed.Gather[kv.Key].RegenAt);
            }

            Assert.Equal(doc.IapApplied, parsed.IapApplied);
            foreach (var kv in doc.GrantLedger)
            {
                Assert.Equal(kv.Value[SurvIds.ResHard], parsed.GrantLedger[kv.Key][SurvIds.ResHard]);
            }
        });
    }
}
