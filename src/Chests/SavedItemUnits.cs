using System;

namespace Homestead
{
    // The units of items a container's saved contents list, read record by record as
    // Inventory.Load reads them, without adding any item. The game's load drops a record whose
    // item this game does not know, cuts a stack down to this game's limit and drops an item past
    // the container's width, and keeps none of them. So an inventory that holds fewer units than
    // the bytes it was loaded from has lost items, and its next save would make the loss
    // permanent (see ContainerAccess).
    internal static class SavedItemUnits
    {
        // Counts the units of the records the game's load would try to add: a record saved since
        // item version 108 when it names a prefab, an older one when it has a name. False when
        // the bytes cannot be read so: a read past their end or any other exception, or, in the
        // older layout, a negative record count or a negative stack, which no inventory saves.
        public static bool TryCount(byte[] saved, out long units)
        {
            units = 0;
            try
            {
                // ZPackage copies the bytes, so the saved array is never changed.
                var package = new ZPackage(saved);
                var version = package.ReadInt();
                if (version < (int)Version.Item.Smaller)
                {
                    if (TryCountOlder(package, version, ref units)) return true;
                    units = 0;
                    return false;
                }

                // The game's own decoder, which reads every version this game saves or loads; it
                // only fills a new ItemData and looks nothing up.
                int count = package.ReadUShort();
                for (var i = 0; i < count; i++)
                {
                    var (prefabHash, item) = ItemDrop.ItemData.Load(package, (Version.Item)version);
                    if (prefabHash != 0) units += item.m_stack;
                }

                return true;
            }
            catch (Exception)
            {
                units = 0;
                return false;
            }
        }

        // The total of the stacks the inventory holds.
        public static long Count(Inventory inventory)
        {
            var units = 0L;
            if (inventory == null) return units;
            foreach (var item in inventory.GetAllItems()) units += item.m_stack;
            return units;
        }

        // The layout before item version 108, field by field as Inventory.LoadOld reads it. Every
        // field of every record is read, a record without a name included, so the next record
        // starts where the game starts it.
        private static bool TryCountOlder(ZPackage package, int version, ref long units)
        {
            var count = package.ReadInt();
            if (count < 0) return false;

            for (var i = 0; i < count; i++)
            {
                var name = package.ReadString();
                var stack = package.ReadInt();
                package.ReadSingle(); // durability
                package.ReadVector2i(); // slot
                package.ReadBool(); // equipped
                if (version >= (int)Version.Item.Quality) package.ReadInt();
                if (version >= (int)Version.Item.Variant) package.ReadInt();
                if (version >= (int)Version.Item.CrafterID)
                {
                    package.ReadLong();
                    package.ReadString();
                }

                if (version >= (int)Version.Item.CustomData)
                {
                    var pairs = package.ReadInt();
                    for (var j = 0; j < pairs; j++)
                    {
                        package.ReadString();
                        package.ReadString();
                    }
                }

                if (version >= (int)Version.Item.WorldLevel) package.ReadInt();
                if (version >= (int)Version.Item.PickedUp) package.ReadBool();
                // The cheat flag: of the versions read here, only 107 saves it.
                if (version == (int)Version.Item.AbandonedDN) package.ReadBool();

                if (name == "") continue;
                if (stack < 0) return false;

                units += stack;
            }

            return true;
        }
    }
}
