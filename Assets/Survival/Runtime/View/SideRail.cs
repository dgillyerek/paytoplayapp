#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Survival.Domain.View
{
    /// <summary>One side-rail icon: stable id, sort order (lower sits higher), pinned entries never fold into "More".</summary>
    public sealed record RailEntryDef(string Id, float Order, bool Pinned = false);

    /// <summary>
    /// The slim left rail of icons for timed and event features (Runner, Events, Oracle, Bounty, Merchant...).
    /// All shown entries stack straight down the left edge with no "More" fold; when more than
    /// <see cref="MaxCollapsed"/> entries are shown, slots compress slightly so they stay above the hero card.
    /// Pure model: the Unity view places icons from <see cref="Slot(int, int)"/>.
    /// </summary>
    public sealed class SideRail
    {
        public const string MoreId = "rail.more";
        public const int MaxCollapsed = 9;

        private readonly List<RailEntryDef> _entries = new();
        private readonly HashSet<string> _hidden = new();
        private bool _expanded;

        /// <summary>Raised whenever the visible set or order changes.</summary>
        public event Action? Changed;

        public IReadOnlyList<RailEntryDef> Entries => _entries;

        public bool Contains(string id) => _entries.Any(e => e.Id == id);

        public bool Expanded
        {
            get => _expanded;
            set
            {
                if (_expanded != value)
                {
                    _expanded = value;
                    Changed?.Invoke();
                }
            }
        }

        public void Toggle() => Expanded = !Expanded;

        /// <summary>Add an entry; re-registering an id replaces its order. Returns false for the reserved More id.</summary>
        public bool Register(RailEntryDef def)
        {
            if (string.IsNullOrEmpty(def.Id) || def.Id == MoreId)
            {
                return false;
            }

            _entries.RemoveAll(e => e.Id == def.Id);
            _entries.Add(def);
            Changed?.Invoke();
            return true;
        }

        public bool Unregister(string id)
        {
            var removed = _entries.RemoveAll(e => e.Id == id) > 0;
            _hidden.Remove(id);
            if (removed)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        /// <summary>Hide or show an entry without unregistering it (a merchant who has left, an event that ended).</summary>
        public void SetShown(string id, bool shown)
        {
            var changed = shown ? _hidden.Remove(id) : _hidden.Add(id);
            if (changed && Contains(id))
            {
                Changed?.Invoke();
            }
        }

        /// <summary>All shown entries in display order: pinned first, then by order, ties by registration order.</summary>
        public IReadOnlyList<string> Ordered()
        {
            return _entries
                .Select((e, i) => (e, i))
                .Where(t => !_hidden.Contains(t.e.Id))
                .OrderBy(t => t.e.Pinned ? 0 : 1)
                .ThenBy(t => t.e.Order)
                .ThenBy(t => t.i)
                .Select(t => t.e.Id)
                .ToList();
        }

        /// <summary>All icons stay directly on the rail; overflow folding is disabled.</summary>
        public bool NeedsMore => false;

        /// <summary>Always 0 since all shown icons render directly on the rail.</summary>
        public int Overflow => 0;

        /// <summary>Ids to draw, in slot order — every shown entry stacked down the left rail.</summary>
        public IReadOnlyList<string> Visible() => Ordered();

        /// <summary>Column and row for slot <paramref name="index"/>: single vertical column down the left edge.</summary>
        public static (int Column, int Row) Layout(int index) => (0, index);

        /// <summary>Slot rect inside the rail as fractions (single column width, y from the top of the rail).</summary>
        public static (float XMin, float YTop, float XMax, float YBottom) Slot(int index) => Slot(index, MaxCollapsed);

        /// <summary>
        /// Slot rect inside the rail when <paramref name="visibleCount"/> icons are shown: uses a steady slot height
        /// up to <see cref="MaxCollapsed"/> and scales cleanly if more icons are active simultaneously.
        /// </summary>
        public static (float XMin, float YTop, float XMax, float YBottom) Slot(int index, int visibleCount)
        {
            var rows = Math.Max(MaxCollapsed, visibleCount);
            var h = 1f / rows;
            return (0f, index * h, 1f, (index + 1) * h);
        }
    }
}
