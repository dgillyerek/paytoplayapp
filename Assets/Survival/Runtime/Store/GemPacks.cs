#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Survival.Domain.Ids;

namespace Survival.Domain.Store
{
    /// <summary>
    /// Gem shop hard-currency packs: bonus-tier ladder, first-purchase double, and "buy the difference"
    /// (smallest pack that covers a gem shortfall).
    /// </summary>
    public static class GemPacks
    {
        /// <summary>Gem-shop SKU offers in price order (smallest first).</summary>
        public static readonly IReadOnlyList<string> OfferIds = new[]
        {
            SurvIds.OfferGemsS,
            SurvIds.OfferGemsM,
            SurvIds.OfferGemsL,
            SurvIds.OfferGemsXl,
            SurvIds.OfferGemsXxl,
            SurvIds.OfferGemsMega,
        };

        public static bool IsGemSku(string? sku) =>
            sku != null && sku.StartsWith("sku.hard_", StringComparison.Ordinal);

        public static bool IsGemOffer(string? offerId) =>
            offerId != null && OfferIds.Contains(offerId);

        /// <summary>Base gem count on the offer (no first-buy double).</summary>
        public static int BaseGems(OfferDef offer) =>
            offer.Grants.TryGetValue(SurvIds.ResHard, out var n) ? n : 0;

        /// <summary>What the wallet should show / receive in sandbox: base, or 2× on first purchase of that pack.</summary>
        public static IReadOnlyDictionary<string, int> GrantsFor(OfferDef offer, bool firstPurchase)
        {
            if (!firstPurchase || !IsGemOffer(offer.Id))
            {
                return offer.Grants;
            }

            var gems = BaseGems(offer);
            if (gems <= 0)
            {
                return offer.Grants;
            }

            var copy = new Dictionary<string, int>(offer.Grants, StringComparer.Ordinal)
            {
                [SurvIds.ResHard] = gems * 2
            };
            return copy;
        }

        /// <summary>Bonus gems above a linear $0.99 → 80 rate (0 when the pack is at or under that rate).</summary>
        public static int BonusGems(OfferDef offer, double usd)
        {
            if (usd <= 0)
            {
                return 0;
            }

            var expected = (int)Math.Round(80.0 * (usd / 0.99));
            return Math.Max(0, BaseGems(offer) - expected);
        }

        /// <summary>
        /// Smallest gem pack whose base grant covers <paramref name="needGems"/>. Null when need ≤ 0 or no pack is big enough
        /// (caller should open the full shop so the player can stack packs).
        /// </summary>
        public static OfferDef? SmallestCovering(StoreDef gemShop, int needGems)
        {
            if (needGems <= 0)
            {
                return null;
            }

            OfferDef? best = null;
            var bestGems = int.MaxValue;
            foreach (var id in OfferIds)
            {
                var offer = gemShop.Offers.FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.Ordinal));
                if (offer == null || !string.Equals(offer.Kind, OfferKinds.Sku, StringComparison.Ordinal))
                {
                    continue;
                }

                var gems = BaseGems(offer);
                if (gems >= needGems && gems < bestGems)
                {
                    best = offer;
                    bestGems = gems;
                }
            }

            return best;
        }

        /// <summary>Gems still needed after the current balance (0 when the player can already afford <paramref name="cost"/>).</summary>
        public static int Shortfall(int have, int cost) => cost <= 0 ? 0 : Math.Max(0, cost - Math.Max(0, have));
    }
}
