#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Campaign;
using Survival.Domain.Crusade;
using Survival.Domain.Ids;
using Survival.Domain.Store;
using Survival.Domain.Subscription;

namespace Survival.Domain.Iap
{
    /// <summary>
    /// Server entitlements (and non-wallet grant extras) from a purchase that arrived with nobody waiting (a redelivery,
    /// or a restore before the campaign screen exists). The campaign view applies them onto the live track, crusade
    /// banner, Royal Charter, one-time starter, featured hero unlocks, skins and shard grants.
    /// </summary>
    public sealed class EntitlementInbox
    {
        public const string TrackPremium = "ent.track_premium";
        public const string TrackRoyal = "ent.track_royal";
        public const string CrusadeRoyal = "ent.crusade_royal";
        public const string PermanentBuilder = "ent.permanent_builder";
        public const string RoyalCharter = "ent.royal_charter";
        public const string HeroPrefix = "ent.hero.";
        public const string SkinPrefix = "ent.skin.";

        private readonly List<string> _entitlements = new();
        private readonly List<string> _offers = new();
        private readonly List<IReadOnlyDictionary<string, int>> _extras = new();
        private double? _charterExpiresAt;

        /// <summary>Fired when a verified purchase added an unlock the campaign has not been told about yet.</summary>
        public event Action? Changed;

        /// <summary>Remember unlocks from a server-verified purchase. Unverified outcomes are ignored.</summary>
        public void Note(PurchaseOutcome outcome)
        {
            if (!outcome.Ok || !outcome.Verified)
            {
                return;
            }

            var changed = false;
            if (outcome.Entitlements != null)
            {
                foreach (var id in outcome.Entitlements)
                {
                    if (!string.IsNullOrEmpty(id) && !_entitlements.Contains(id))
                    {
                        _entitlements.Add(id);
                        changed = true;
                    }

                    if (id == RoyalCharter && outcome.ExpiresAt.HasValue && (!_charterExpiresAt.HasValue || outcome.ExpiresAt.Value > _charterExpiresAt.Value))
                    {
                        _charterExpiresAt = outcome.ExpiresAt.Value;
                        changed = true;
                    }
                }
            }

            var offer = OfferFor(outcome.ProductId);
            if (offer != null && !_offers.Contains(offer))
            {
                _offers.Add(offer);
                changed = true;
            }

            if (outcome.Grants != null && outcome.Grants.Count > 0)
            {
                // Keep only non-wallet keys for roster application (wallet already credited by StoreSystem).
                var shards = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var g in outcome.Grants)
                {
                    if (CampaignGrants.IsShardKey(g.Key) && g.Value > 0)
                    {
                        shards[g.Key] = g.Value;
                    }
                }

                if (shards.Count > 0)
                {
                    _extras.Add(shards);
                    changed = true;
                }
            }

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Idempotent. Applies whatever of the remembered unlocks <paramref name="campaign"/>, <paramref name="crusade"/> and <paramref name="charter"/> can hold.</summary>
        public void Apply(CampaignSession? campaign, CrusadeBanner? crusade, RoyalCharter? charter = null)
        {
            if (campaign != null)
            {
                foreach (var id in _entitlements)
                {
                    if (id == TrackPremium)
                    {
                        campaign.MarkBought(SurvIds.OfferTrackPremium);
                    }
                    else if (id == TrackRoyal)
                    {
                        campaign.MarkBought(SurvIds.OfferTrackRoyal);
                    }
                    else if (id.StartsWith(HeroPrefix, StringComparison.Ordinal))
                    {
                        var heroId = "hero." + id.Substring(HeroPrefix.Length);
                        campaign.Roster.GrantOwn(heroId);
                        var offer = SurvIds.OfferHeroBundlePrefix + id.Substring(HeroPrefix.Length);
                        campaign.MarkBought(offer);
                    }
                    else if (id.StartsWith(SkinPrefix, StringComparison.Ordinal))
                    {
                        var skinId = "skin." + id.Substring(SkinPrefix.Length);
                        campaign.Skins.Grant(skinId);
                        if (campaign.Skins.Equipped == null)
                        {
                            campaign.Skins.Equip(skinId);
                        }

                        if (string.Equals(skinId, SurvIds.SkinRowanCoat, StringComparison.Ordinal))
                        {
                            campaign.MarkBought(SurvIds.OfferSkinRowanCoat);
                        }
                    }
                }

                foreach (var offer in _offers)
                {
                    campaign.MarkBought(offer);
                }

                foreach (var grants in _extras)
                {
                    CampaignGrants.ApplyExtras(campaign, grants);
                }

                _extras.Clear();
            }

            if (crusade != null)
            {
                foreach (var id in _entitlements)
                {
                    if (id == CrusadeRoyal)
                    {
                        crusade.UnlockPremium();
                    }
                }
            }

            if (charter != null)
            {
                foreach (var id in _entitlements)
                {
                    if (id == RoyalCharter)
                    {
                        charter.Activate(_charterExpiresAt);
                    }
                }
            }
        }

        private static string? OfferFor(string productId)
        {
            if (productId.EndsWith(".starter_pack", StringComparison.Ordinal))
            {
                return SurvIds.OfferPowerStarter;
            }

            if (productId.EndsWith(".power_breakthrough", StringComparison.Ordinal))
            {
                return SurvIds.OfferPowerBreakthrough;
            }

            // Gem packs: mark the matching offer so the first-buy 2× badge clears after an unsolicited grant.
            // Longer suffixes first so hard_xxl is not mistaken for hard_xl.
            if (productId.EndsWith(".hard_mega", StringComparison.Ordinal)) return SurvIds.OfferGemsMega;
            if (productId.EndsWith(".hard_xxl", StringComparison.Ordinal)) return SurvIds.OfferGemsXxl;
            if (productId.EndsWith(".hard_xl", StringComparison.Ordinal)) return SurvIds.OfferGemsXl;
            if (productId.EndsWith(".hard_l", StringComparison.Ordinal)) return SurvIds.OfferGemsL;
            if (productId.EndsWith(".hard_m", StringComparison.Ordinal)) return SurvIds.OfferGemsM;
            if (productId.EndsWith(".hard_s", StringComparison.Ordinal)) return SurvIds.OfferGemsS;
            return null;
        }
    }
}
