using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace SortInventory;

class ConcatenatedSorter : Sorter
{
    // cats: Categories with "Advanced Distribution" settings
    // filter: Word filter
    // sharedType: Personal / Shared permission
    // flag: Categories without "Advanced Distribution" settings
    class HashSetComparer : IEqualityComparer<Window.SaveData>
    {
        public bool Equals(Window.SaveData x, Window.SaveData y)
        {
            if (x == null || y == null)
            {
                return x == y;
            }
            return x.cats.SetEquals(y.cats) && (x.filter ?? "") == (y.filter ?? "") && x.sharedType == y.sharedType && x.flag == y.flag;
        }

        public int GetHashCode(Window.SaveData obj)
        {
            if (obj == null)
            {
                return 0;
            }

            int hash = 0;

            foreach (var item in obj.cats)
            {
                hash ^= item.GetHashCode();
            }

            if (obj.filter != null && obj.filter != "")
            {
                hash ^= obj.filter.GetHashCode();
            }

            hash ^= obj.sharedType.GetHashCode();

            hash ^= obj.flag.GetHashCode();

            return hash;
        }
    }

    public static void Sort(LayerInventory backpack)
    {
        var containers = GetContainersFromBackpack(backpack).ToList<Card>();
        containers.Add(EClass.pc);

        // Fixed before anything moves: a container emptied during sorting is still a destination.
        // Movable ones must not be destinations, or they would be filled after being nested in another container.
        var movableContainers = new HashSet<Card>(containers.Where(c => !IsIgnoredMainInventory(c)).SelectMany(c => c.things).Where(IsMovableContainer));
        containers.RemoveAll(movableContainers.Contains);
        SortInventory.Log($"Empty containers excluded from destinations: {string.Join(", ", movableContainers)}");

        var grouped = containers.GroupBy(t => t.GetWindowSaveData(), new HashSetComparer());
        foreach (var group in grouped)
        {
            var targets = group.Where(c => !IsIgnoredMainInventory(c)).ToList();
            if (targets.Count == 0)
            {
                continue;
            }

            // Closed containers have no UI. The main inventory provides the sort settings for them even if it is ignored.
            var ui = group.Select(container => GetUIInventoryForCard(container, backpack)).FirstOrDefault(ui => ui != null);
            if (ui == null)
            {
                SortInventory.Log($"No UI found for group with {group.Count()} containers; ${group.First()}");
                continue;
            }

            SortInventory.Log($"Sorting group with {targets.Count} containers; ${targets[0]}");

            if (targets.Count == 1 && ui == GetUIInventoryForCard(targets[0], backpack))
            {
                ui.Sort();
                continue;
            }

            var tmpContainer = new List<Thing>();
            foreach (var container in targets)
            {
                foreach (var t in container.things.Where(t => !t.isEquipped && !t.IsHotItem && (!t.IsContainer || movableContainers.Contains(t))).ToList())
                {
                    // TODO: TryStack
                    SortInventory.Log($"Moving {t} from {container} to tmpContainer");
                    tmpContainer.Add(t);

                    container.RemoveThing(t);
                }
            }

            tmpContainer.Sort(SortMode(ui), SortOrder(ui));

            var dests = SortContainers(targets).ToList();
            var dest = dests[0];
            dests.RemoveAt(0);

            foreach (var t in tmpContainer)
            {
                while (dest.things.IsFull() && dests.Count > 0)
                {
                    dest = dests[0];
                    dests.RemoveAt(0);
                }
                dest.AddThing(t);
            }
        }
    }

    private static bool IsIgnoredMainInventory(Card container)
    {
        return Settings.IgnoreMainInventory && container == EClass.pc;
    }

    public static IEnumerable<Card> SortContainers(IEnumerable<Card> containers)
    {
        return containers.OrderBy(c =>
        {
            var saveData = c.GetWindowSaveData();
            int priority = 0;
            if (saveData != null)
            {
                priority = -saveData.priority;
            }
            return priority;
        }).ThenBy(c => c == EClass.pc ? -1 : c.invX);
    }

    public static UIList.SortMode SortMode(UIInventory ui)
    {
        return EMono.core.config.game.sortEach ? ui.window.saveData.sortMode : EMono.player.pref.sortInv;
    }

    public static bool SortOrder(UIInventory ui)
    {
        return EMono.core.config.game.sortEach ? ui.window.saveData.sort_ascending : EMono.player.pref.sort_ascending;
    }
}
