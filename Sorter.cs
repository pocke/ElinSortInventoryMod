using System.Collections.Generic;
using System.Linq;

namespace SortInventory;

class Sorter
{

    public static IEnumerable<Thing> GetContainersFromBackpack(LayerInventory backpack)
    {
        var containersInBackpack = backpack.Inv.Container.things.Where(t => IsOpenContainer(t));
        var containersInToolBelt = new List<Thing>();
        foreach (var belt in containersInBackpack.Where(t => t.things.owner.trait is TraitToolBelt))
        {
            containersInToolBelt.AddRange(belt.things.Where(t => IsOpenContainer(t)));
        }

        var containers = containersInBackpack.Where(t => t.things.owner.trait is not TraitToolBelt).Concat(containersInToolBelt);

        return containers.Where(container =>
        {
            var pattern = FindIgnorePattern(container);
            if (pattern != null)
            {
                SortInventory.Log($"Ignoring container '{container.Name}' matching pattern '{pattern}'");
            }
            return pattern == null;
        });
    }

    // The game only allows empty containers to be nested in another container. See InvOwner.Transaction.IsValid.
    protected static bool IsMovableContainer(Thing t)
    {
        return IsOpenContainer(t)
            && t.things.Count == 0
            && !t.isEquipped
            && !t.IsHotItem
            && t.trait is not TraitToolBelt
            && !LayerInventory.IsOpen(t)
            && !HasDistributionSettings(t)
            && FindIgnorePattern(t) == null;
    }

    public static UIInventory GetUIInventoryForCard(Card card, LayerInventory backpack)
    {
        if (card == EClass.pc)
        {
            return backpack.invs[0];
        }

        foreach (LayerInventory item in LayerInventory.listInv)
        {
            foreach (UIInventory inventory in item.invs)
            {
                if (inventory.owner.Container.Thing == card)
                {
                    return inventory;
                }
            }
        }
        return null;
    }

    public static IEnumerable<UIInventory> GetUIInventoryForThings(IEnumerable<Thing> things)
    {
        foreach (LayerInventory item in LayerInventory.listInv)
        {
            foreach (UIInventory inventory in item.invs)
            {
                if (things.Contains(inventory.owner.Container.Thing))
                {
                    yield return inventory;
                }
            }
        }
    }

    // Save data exists for every container that has been opened, so its presence does not mean it is configured.
    private static bool HasDistributionSettings(Thing container)
    {
        var data = container.GetWindowSaveData();
        return data != null
            && (data.priority != 0
                || data.flag != ContainerFlag.none
                || data.advDistribution
                || data.userFilter
                || data.onlyRottable
                || data.noRotten);
    }

    private static string FindIgnorePattern(Thing container)
    {
        var name = container.Name;
        return Settings.IgnoredContainerPattern.FirstOrDefault(pattern => name.Contains(pattern));
    }

    private static bool IsContainerLocked(Thing container)
    {
        return container.trait.owner.c_lockLv > 0;
    }

    private static bool IsOpenContainer(Thing t)
    {
        return t.IsContainer && !IsContainerLocked(t);
    }
}
