#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Campaign;
using Survival.Domain.Crusade;
using Survival.Domain.Ids;
using Survival.Domain.Store;

namespace Survival.Domain.Iap
{
    /// <summary>
    /// Server entitlements from a purchase that arrived with nobody waiting (a redelivery, or a restore before the
    /// campaign screen exists). The campaign view applies them onto the live track, crusade banner and one-time starter.
    /// </summary>
    public sealed class EntitlementInbox
    {
        public const string TrackPremium = "ent.track_premium";
        public const string TrackRoyal = "ent.track_royal";
        public const string CrusadeRoyal = "ent.crusade_royal";

        private readonly List<string> _entitlements = new();
        private readonly List<string> _offers = new();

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
                }
            }

            var offer = OfferFor(outcome.ProductId);
            if (offer != null && !_offers.Contains(offer))
            {
                _offers.Add(offer);
                changed = true;
            }

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Idempotent. Applies whatever of the remembered unlocks <paramref name="campaign"/> and <paramref name="crusade"/> can hold.</summary>
        public void Apply(CampaignSession? campaign, CrusadeBanner? crusade)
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
                }

                foreach (var offer in _offers)
                {
                    campaign.MarkBought(offer);
                }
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
        }

        private static string? OfferFor(string productId) =>
            productId.EndsWith(".starter_pack", StringComparison.Ordinal) ? SurvIds.OfferPowerStarter :
            productId.EndsWith(".power_breakthrough", StringComparison.Ordinal) ? SurvIds.OfferPowerBreakthrough :
            null;
    }
}
