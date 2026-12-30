namespace Homestead
{
    internal static class BuildingSupply
    {
        /// <summary>
        ///     Takes what the player inventory is missing of every requirement of
        ///     <paramref name="piece" /> at its placement cost, counted as vanilla counts a placement
        ///     (every quality). Returns true when the inventory now holds every requirement.
        /// </summary>
        internal static bool EnsurePieceRequirements(SupplyAction action, Piece piece)
        {
            if (action == null || !piece) return false;
            var complete = true;
            foreach (var requirement in piece.m_resources)
            {
                if (!requirement.m_resItem) continue;
                var need = requirement.GetAmount(0);
                if (need <= 0) continue;
                var name = requirement.m_resItem.m_itemData.m_shared.m_name;
                var have = SupplyTransfer.CountRaw(action.Inventory, name, -1);
                if (have < need && Plugin.Active) have += SupplyTransfer.Pull(action, name, -1, need - have);
                if (have < need) complete = false;
            }
            return complete;
        }
    }
}
