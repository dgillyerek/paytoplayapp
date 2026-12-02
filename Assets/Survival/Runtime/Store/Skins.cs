#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Serialization;

namespace Survival.Domain.Store
{
    /// <summary>One cosmetic skin the player can own and equip (non-power).</summary>
    public sealed record SkinDef(string Id, string OfferId, string Sku, string Entitlement, double Usd);

    /// <summary>skins.json: purchasable cosmetics. RowanCoat is the first skin.</summary>
    public sealed class SkinCatalog
    {
        public const string FileName = "skins.json";

        public string StoreId { get; private init; } = SurvIds.StoreSkins;
        public IReadOnlyList<SkinDef> Skins { get; private init; } = Array.Empty<SkinDef>();

        public SkinDef? Find(string skinId) => Skins.FirstOrDefault(s => s.Id == skinId);

        public SkinDef? ByOffer(string offerId) => Skins.FirstOrDefault(s => s.OfferId == offerId);

        public SkinDef? ByEntitlement(string entitlement) =>
            Skins.FirstOrDefault(s => string.Equals(s.Entitlement, entitlement, StringComparison.Ordinal));

        public static SkinCatalog Parse(string json)
        {
            var root = LayoutJson.Root(json, FileName);
            var skins = LayoutJson.Objs(root, "skins")
                .Select(s => new SkinDef(
                    LayoutJson.Str(s, "id"),
                    LayoutJson.Str(s, "offer"),
                    LayoutJson.Str(s, "sku"),
                    LayoutJson.Str(s, "entitlement"),
                    s.TryGet("usd", out var n) && n is JsonNode.Num num ? num.Value : 4.99))
                .ToList();
            if (skins.Count == 0)
            {
                throw new FormatException(FileName + ": needs at least one skin.");
            }

            return new SkinCatalog
            {
                StoreId = LayoutJson.OptStr(root, "store", SurvIds.StoreSkins),
                Skins = skins
            };
        }
    }

    /// <summary>
    /// Owned + equipped cosmetics on the campaign save. Default look = nothing equipped.
    /// RowanCoat shows only when <see cref="SurvIds.SkinRowanCoat"/> is owned and equipped.
    /// </summary>
    public sealed class SkinInventory
    {
        private readonly HashSet<string> _owned = new(StringComparer.Ordinal);

        public IReadOnlyCollection<string> Owned => _owned;

        public string? Equipped { get; private set; }

        public bool Owns(string skinId) => _owned.Contains(skinId);

        public bool IsEquipped(string skinId) =>
            !string.IsNullOrEmpty(skinId) && string.Equals(Equipped, skinId, StringComparison.Ordinal);

        /// <summary>True when the Rowan coat mesh should bind / show.</summary>
        public bool RowanCoatActive => Owns(SurvIds.SkinRowanCoat) && IsEquipped(SurvIds.SkinRowanCoat);

        public void Grant(string skinId)
        {
            if (string.IsNullOrEmpty(skinId))
            {
                return;
            }

            _owned.Add(skinId);
        }

        public bool Equip(string skinId)
        {
            if (!Owns(skinId))
            {
                return false;
            }

            Equipped = skinId;
            return true;
        }

        public void Unequip() => Equipped = null;

        internal void Restore(IEnumerable<string> owned, string? equipped)
        {
            _owned.Clear();
            foreach (var id in owned)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    _owned.Add(id);
                }
            }

            Equipped = equipped != null && _owned.Contains(equipped) ? equipped : null;
        }
    }

    /// <summary>Skin shop: buy a non-consumable cosmetic, then equip it.</summary>
    public sealed class SkinShop
    {
        public SkinShop(SkinCatalog catalog, StoreSystem store, CampaignSession campaign)
        {
            Catalog = catalog;
            Store = store;
            Campaign = campaign;
        }

        public SkinCatalog Catalog { get; }
        public StoreSystem Store { get; }
        public CampaignSession Campaign { get; }

        public IReadOnlyList<SkinDef> Available() =>
            Catalog.Skins.Where(s => !Campaign.Skins.Owns(s.Id) && !Campaign.HasBought(s.OfferId)).ToList();

        public string PriceLabel(SkinDef skin) =>
            Store.ProductFor(skin.Sku)?.PriceLabel is { Length: > 0 } label
                ? label
                : "$" + skin.Usd.ToString("0.00", CultureInfo.InvariantCulture);

        public void Buy(string offerId, Action<PurchaseOutcome> done)
        {
            var skin = Catalog.ByOffer(offerId);
            if (skin == null)
            {
                done(new PurchaseOutcome(false, "", "", "store.unknown_offer"));
                return;
            }

            if (Campaign.Skins.Owns(skin.Id) || Campaign.HasBought(offerId))
            {
                done(new PurchaseOutcome(false, Store.ProductFor(skin.Sku)?.ProductId ?? "", "", "store.already_bought"));
                return;
            }

            Store.BuySku(offerId, outcome =>
            {
                if (outcome.Ok && outcome.Unlocks(Store.Purchases.IsSandbox))
                {
                    Campaign.Skins.Grant(skin.Id);
                    Campaign.Skins.Equip(skin.Id);
                    Campaign.MarkBought(offerId);
                    Campaign.Touch();
                }

                done(outcome);
            });
        }
    }
}
