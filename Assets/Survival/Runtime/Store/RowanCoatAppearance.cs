#nullable enable
namespace Survival.Domain.Store
{
    /// <summary>
    /// Process-wide flag for Unity actors: whether Rowan should bind the coat mesh.
    /// Synced from <see cref="SkinInventory.RowanCoatActive"/> when the campaign loads or the skin shop changes equip.
    /// </summary>
    public static class RowanCoatAppearance
    {
        public static bool Equipped { get; private set; }

        public static void Sync(SkinInventory? skins) => Equipped = skins != null && skins.RowanCoatActive;

        public static void Clear() => Equipped = false;
    }
}
