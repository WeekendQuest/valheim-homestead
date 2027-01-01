using System.Collections.Generic;
using UnityEngine;

namespace Homestead
{
    internal static class StorageSource
    {
        private static readonly HashSet<ZDOID> Exclusions = new();

        internal static void ClearExclusions() => Exclusions.Clear();

        // Container.Awake uses the override for cargo stored on a vehicle's ZDO.
        internal static bool TryResolve(Container chest, out ZNetView view)
        {
            view = null;
            if (!chest || chest.GetComponent<TombStone>()) return false;
            var root = chest.m_rootObjectOverride ? chest.m_rootObjectOverride : chest.GetComponent<ZNetView>();
            if (!root || !root.IsValid() || !IsPlayerStorage(chest, root)) return false;
            view = root;
            return true;
        }

        private static bool IsPlayerStorage(Container chest, ZNetView root)
        {
            var piece = root.GetComponent<Piece>();
            if (!piece || !piece.IsPlacedByPlayer()) return false;

            var cart = root.GetComponent<Vagon>();
            if (cart) return cart.m_container == chest;
            var ship = root.GetComponent<Ship>();
            if (ship) return chest.GetComponentInParent<Ship>() == ship;
            return chest.GetComponent<Piece>() == piece && (ChestName(chest.m_name) || ChestName(piece.m_name));
        }

        internal static bool ToggleExclusion(ZNetView view)
        {
            var id = view.GetZDO().m_uid;
            if (Exclusions.Add(id)) return true;
            Exclusions.Remove(id);
            return false;
        }

        internal static string Refusal(Container chest)
        {
            if (!TryResolve(chest, out var view)) return "unsupported container";
            if (chest.IsInUse()) return "in use";
            if (Exclusions.Contains(view.GetZDO().m_uid)) return "excluded";
            return view.IsOwner() ? null : "not locally owned";
        }

        private static bool ChestName(string name) => name is "$piece_chestwood" or "$piece_chest"
            or "$piece_chestblackmetal" or "$piece_chestprivate" or "$piece_charredchest"
            or "$piece_chestbarrel" or "$piece_chestgrausten" or "$piece_chestwarderobe";

        // Cargo may be a child of the hull, outside the building-piece collider layers.
        internal static void AddCargo(HashSet<Container> candidates, Vector3 origin, float radius,
            List<Vagon> carts, List<IMonoUpdater> ships)
        {
            void Add(Container cargo)
            {
                if (cargo && Vector3.Distance(origin, cargo.transform.position) <= radius && TryResolve(cargo, out _))
                    candidates.Add(cargo);
            }

            foreach (var cart in carts)
                if (cart) Add(cart.m_container);
            foreach (var instance in ships)
                if (instance is Ship ship && ship) Add(ship.GetComponentInChildren<Container>());
        }
    }
}
