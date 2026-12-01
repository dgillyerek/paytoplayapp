#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Ota;
using Survival.Domain.Serialization;

namespace Survival.Domain.Store
{
    /// <summary>One live-ops event with a schedule window, score stub, and $4.99 event pack.</summary>
    public sealed record LiveEventDef(
        string TypeId,
        string StoreId,
        string OfferId,
        string Sku,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc,
        int ScorePerAction,
        double Usd)
    {
        public bool IsActive(DateTime nowUtc) =>
            (StartsAtUtc == null || nowUtc >= StartsAtUtc) && (EndsAtUtc == null || nowUtc < EndsAtUtc);

        /// <summary>Prefer a remote OTA schedule when one is published for this event type; else the baked window.</summary>
        public bool IsActive(DateTime nowUtc, RemoteEventSchedule? remote)
        {
            if (remote != null)
            {
                return remote.IsLive(nowUtc);
            }

            return IsActive(nowUtc);
        }
    }

    /// <summary>
    /// Richer read of events.json: schedule / active window, per-event shop + $4.99 pack, thin score stub
    /// via <see cref="SurvIds.ResEventScore"/>. Deep siege/crusade combat stays deferred.
    /// </summary>
    public sealed class LiveEventCatalog
    {
        public const string FileName = "events.json";
        public const double DefaultUsd = 4.99;

        public IReadOnlyList<LiveEventDef> Events { get; private init; } = Array.Empty<LiveEventDef>();

        public LiveEventDef? Find(string typeId) =>
            Events.FirstOrDefault(e => string.Equals(e.TypeId, typeId, StringComparison.Ordinal));

        public LiveEventDef? ByOffer(string offerId) =>
            Events.FirstOrDefault(e => string.Equals(e.OfferId, offerId, StringComparison.Ordinal));

        public IReadOnlyList<LiveEventDef> Active(DateTime nowUtc, Func<string, RemoteEventSchedule?>? remote = null) =>
            Events.Where(e => e.IsActive(nowUtc, remote?.Invoke(e.TypeId))).ToList();

        public static LiveEventCatalog Parse(string json)
        {
            var root = LayoutJson.Root(json, FileName);
            var list = new List<LiveEventDef>();
            foreach (var e in LayoutJson.Objs(root, "events"))
            {
                var type = LayoutJson.Str(e, "type");
                var slug = type.Replace("event.type.", "", StringComparison.Ordinal);
                list.Add(new LiveEventDef(
                    type,
                    LayoutJson.OptStr(e, "store", "store.event_" + slug),
                    LayoutJson.OptStr(e, "offer", "offer.event_" + slug + "_pack"),
                    LayoutJson.OptStr(e, "sku", "sku.event_" + slug + "_pack"),
                    ParseTime(e, "starts_at"),
                    ParseTime(e, "ends_at"),
                    LayoutJson.OptInt(e, "score_per_action", 10),
                    e.TryGet("usd", out var n) && n is JsonNode.Num num ? num.Value : DefaultUsd));
            }

            return new LiveEventCatalog { Events = list };
        }

        private static DateTime? ParseTime(JsonNode.Obj o, string key)
        {
            var s = LayoutJson.OptStr(o, key, "");
            if (s.Length == 0)
            {
                return null;
            }

            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
            {
                return dt;
            }

            throw new FormatException(FileName + ": bad " + key + " '" + s + "'.");
        }
    }

    /// <summary>Per-event $4.99 pack shop while the event window is live. Adds to <see cref="SurvIds.ResEventScore"/>.</summary>
    public sealed class EventPackShop
    {
        public EventPackShop(LiveEventCatalog catalog, StoreSystem store, CampaignSession campaign)
        {
            Catalog = catalog;
            Store = store;
            Campaign = campaign;
        }

        public LiveEventCatalog Catalog { get; }
        public StoreSystem Store { get; }
        public CampaignSession Campaign { get; }

        public IReadOnlyList<LiveEventDef> Available(DateTime nowUtc, Func<string, RemoteEventSchedule?>? remote = null) =>
            Catalog.Active(nowUtc, remote).Where(e => Store.Find(e.StoreId) != null).ToList();

        public string PriceLabel(LiveEventDef ev) =>
            Store.ProductFor(ev.Sku)?.PriceLabel is { Length: > 0 } label
                ? label
                : "$" + ev.Usd.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>Thin score stub: bump <see cref="SurvIds.ResEventScore"/> by the event's per-action amount.</summary>
        public int AddScore(string typeId)
        {
            var ev = Catalog.Find(typeId);
            if (ev == null || ev.ScorePerAction <= 0)
            {
                return 0;
            }

            Campaign.Wallet.Add(SurvIds.ResEventScore, ev.ScorePerAction);
            Campaign.Touch();
            return ev.ScorePerAction;
        }

        public void Buy(string offerId, DateTime nowUtc, Action<PurchaseOutcome> done, Func<string, RemoteEventSchedule?>? remote = null)
        {
            var ev = Catalog.ByOffer(offerId);
            if (ev == null)
            {
                done(new PurchaseOutcome(false, "", "", "store.unknown_offer"));
                return;
            }

            if (!ev.IsActive(nowUtc, remote?.Invoke(ev.TypeId)))
            {
                done(new PurchaseOutcome(false, Store.ProductFor(ev.Sku)?.ProductId ?? "", "", "store.event_closed"));
                return;
            }

            if (!ReferenceEquals(Store.Wallet, Campaign.Wallet))
            {
                throw new InvalidOperationException("Event packs grant into the store wallet; it must be the campaign's wallet.");
            }

            Store.BuySku(offerId, outcome =>
            {
                if (outcome.Ok)
                {
                    Campaign.Touch();
                }

                done(outcome);
            });
        }
    }
}
