#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Campaign;

namespace Survival.Domain.Store
{
    /// <summary>
    /// Splits purchase / track grants into wallet resources (<c>res.*</c>) and roster extras
    /// (<c>shard:&lt;heroId&gt;</c>). StoreSystem only credits the wallet portion; shops and
    /// <see cref="Iap.EntitlementInbox"/> apply the extras onto the campaign roster.
    /// </summary>
    public static class CampaignGrants
    {
        public const string ShardPrefix = RewardTrackCatalog.ShardPrefix;

        public static bool IsWalletKey(string key) =>
            !string.IsNullOrEmpty(key) && key.StartsWith("res.", StringComparison.Ordinal);

        public static bool IsShardKey(string key) =>
            !string.IsNullOrEmpty(key) && key.StartsWith(ShardPrefix, StringComparison.Ordinal);

        public static IReadOnlyDictionary<string, int> WalletPortion(IReadOnlyDictionary<string, int>? grants)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            if (grants == null)
            {
                return d;
            }

            foreach (var g in grants)
            {
                if (IsWalletKey(g.Key) && g.Value > 0)
                {
                    d[g.Key] = g.Value;
                }
            }

            return d;
        }

        /// <summary>Applies non-wallet grant keys (hero shards). Wallet keys are ignored here.</summary>
        public static void ApplyExtras(CampaignSession campaign, IReadOnlyDictionary<string, int>? grants)
        {
            if (campaign == null || grants == null)
            {
                return;
            }

            foreach (var g in grants)
            {
                if (IsShardKey(g.Key) && g.Value > 0)
                {
                    campaign.Roster.AddShards(g.Key.Substring(ShardPrefix.Length), g.Value);
                }
            }
        }

        /// <summary>Wallet portion into the campaign wallet, shards into the roster.</summary>
        public static void Apply(CampaignSession campaign, IReadOnlyDictionary<string, int>? grants)
        {
            if (campaign == null || grants == null)
            {
                return;
            }

            ApplyExtras(campaign, grants);
            campaign.Wallet.Grant(WalletPortion(grants));
        }
    }
}
