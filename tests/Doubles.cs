// In-memory inventory doubles. No game assemblies or plugin loader needed.
namespace UnityEngine
{
    enum KeyCode { F8, LeftControl, RightControl, LeftShift, RightShift }
    static class Input
    {
        public static bool F8;
        public static bool GetKeyDown(KeyCode key) => key == KeyCode.F8 && F8;
        public static bool GetKey(KeyCode key) => false;
    }
    class GameObject { public T AddComponent<T>() where T : new() => new(); }
    class Entity
    {
        public static implicit operator bool(Entity obj) => obj != null;
        public Entity transform => this;
        public Entity Parent { get; set; }
        public T GetComponentInParent<T>() where T : class => Parent as T;
        public bool IsChildOf(Entity other) => this == other || (Parent != null && Parent.IsChildOf(other));
        public Vector3 position;
    }
    class Component : Entity
    {
        public string name = "station";
        public Component gameObject => this;
        public Homestead.ZNetView View = new();
        public T GetComponent<T>() where T : class => View as T;
    }
    record struct Vector3(float x, float y = 0, float z = 0)
    {
        public static Vector3 zero => default;
        public static Vector3 up => new(0, 1);
        public static float Distance(Vector3 a, Vector3 b) => MathF.Sqrt(MathF.Pow(a.x - b.x, 2) + MathF.Pow(a.y - b.y, 2) + MathF.Pow(a.z - b.z, 2));
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    }
    static class Quaternion { public const int identity = 0; }
    static class Time { public static float time = 1; public static float realtimeSinceStartup => time; }
    static class Mathf
    {
        public static int Clamp(int n, int min, int max) => Math.Clamp(n, min, max);
        public static int Max(int x, int y) => Math.Max(x, y);
        public static int Min(int x, int y) => Math.Min(x, y);
    }
}
namespace Homestead
{
    using UnityEngine;
    class ZNet : Entity { public static ZNet instance = new(); }
    class ChestOverlay : Entity { public bool enabled; }
    static class StockText { public static void RestoreAll() { } }
    static class Patches { public static void ResetSession() { } }
    static class Game { public static int m_worldLevel = 1; }
    class MessageHud { public enum MessageType { Center, TopLeft } }
    class Localization
    {
        public static readonly Localization instance = new();
        public string Localize(string text) => text;
    }
    interface IMonoUpdater { }
    class Ship : Entity, IMonoUpdater
    {
        public Container Cargo;
        public T GetComponentInChildren<T>() where T : class => Cargo as T;
    }
    class Vagon : Entity { public Container m_container; }
    class TombStone : Entity { }
    class ZDOID { }
    class ZDO { public readonly ZDOID m_uid = new(); }
    class ZNetView : Entity
    {
        public Piece Piece = new();
        public Entity Vehicle;
        public T GetComponent<T>() where T : class => Piece as T ?? Vehicle as T;
        public bool Owner = true;
        public bool IsOwner() => Owner;
        readonly ZDO data = new();
        public ZDO GetZDO() => data;
        public bool Valid = true;
        public bool IsValid() => Valid;
    }
    class InventoryGui
    {
        public static bool Open;
        public static bool IsVisible() => Open;
    }
    class Switch : Component { }
    record Conversion(ItemDrop m_from);
    class Station : Component { public List<Conversion> m_conversion = new(); }
    class Fermenter : Station { }
    class Smelter : Station { public Switch m_addOreSwitch; }
    class CookingStation : Station { public Switch m_addFoodSwitch; }
    class Recipe { public Piece.Requirement[] m_resources = { new() }; }
    class CraftingStation { public bool m_upgrader = false; }
    class Player : Entity
    {
        public CraftingStation GetCurrentCraftingStation() => null;
        public static Player m_localPlayer;
        public bool Travelling, Building;
        public int TravelChecks;
        public bool IsTeleporting() { TravelChecks++; return Travelling; }
        public bool InPlaceMode() => Building;
        public Entity Hover;
        public Entity GetHoverObject() => Hover;
        readonly Inventory inventory = new();
        public Inventory GetInventory() => inventory;
        public bool IsItemEquiped(ItemDrop.ItemData item) => false;
        public void Message(MessageHud.MessageType type, string text) { }
    }
    class Container : Entity
    {
        public string m_name = "$piece_chestwood";
        public ZNetView View = new(), m_rootObjectOverride;
        public T GetComponent<T>() where T : class => View as T ?? View?.GetComponent<T>();
        public bool accessible = true;
        public bool IsInUse() => !accessible;
        readonly Inventory inventory = new();
        public Inventory GetInventory() => inventory;
    }
    class ItemDrop : Entity
    {
        public ItemData m_itemData = new();
        public class Shared
        {
            public string m_name = "Wood"; public int m_maxQuality = 2;
            public int m_maxStackSize = 50;
        }
        public class ItemData
        {
            public Shared m_shared = new();
            public int m_stack, m_quality = 1, m_worldLevel = 1;
            public bool m_cheated = false, m_dropPrefab = true;
            public ItemData Clone() => (ItemData)MemberwiseClone();
        }
        public static void DropItem(ItemData item, int n, Vector3 pos, int rotation) => throw new Exception("Unexpected drop");
    }
    class Piece : Entity
    {
        public string m_name = "";
        public bool Placed = true;
        public bool IsPlacedByPlayer() => Placed;
        public Requirement[] m_resources = { new() };
        public class Requirement
        {
            public bool m_upgraderResource = false;
            public ItemDrop m_resItem = new();
            public int GetAmount(int quality) => 4;
        }
    }
    class Inventory
    {
        public bool Full;
        readonly List<ItemDrop.ItemData> items = new();
        public bool FailRead;
        public List<ItemDrop.ItemData> GetAllItems() =>
            FailRead ? throw new InvalidOperationException("Inventory unavailable") : items;
        public int GetEmptySlots() => Full ? 0 : 10;
        public void AddItem(ItemDrop.ItemData item)
        {
            if (!Full) { items.Add(item); return; }
            // With no empty slots, a compatible stack can still accept part of a transfer.
            foreach (var stack in items)
            {
                if (stack.m_shared.m_name != item.m_shared.m_name || stack.m_quality != item.m_quality ||
                    stack.m_worldLevel != item.m_worldLevel || stack.m_cheated != item.m_cheated) continue;
                int room = stack.m_shared.m_maxStackSize - stack.m_stack;
                if (room <= 0) continue;
                int accepted = Math.Min(room, item.m_stack);
                stack.m_stack += accepted;
                item.m_stack -= accepted;
                if (item.m_stack == 0) break;
            }
        }
        public void RemoveItem(ItemDrop.ItemData item, int count)
        {
            if (count > item.m_stack) throw new Exception("Overdraw");
            item.m_stack -= count;
            if (item.m_stack == 0) items.Remove(item);
        }
        public int Wood => items.Where(i => i.m_shared.m_name == "Wood").Sum(i => i.m_stack);
    }
    static class ChestDiscovery
    {
        internal static int Searches;
        internal static HashSet<Container> Nearby(Player player, string trigger)
        {
            Searches++;
            return Plugin.Candidates;
        }
        internal static string Toggle(Container chest) => throw new NotSupportedException();
        internal static void Reset(bool clearExclusions = false)
        {
            if (clearExclusions) StorageSource.ClearExclusions();
            StationSelection.Reset();
            SupplyContainers.Clear();
            ChestStatus.Clear();
        }
    }

    public sealed partial class Plugin
    {
        static bool ready = true;
        readonly GameObject gameObject = new();
        internal ChestOverlay Overlay => overlay;
        internal void Frame(bool f8 = false)
        {
            Input.F8 = f8;
            Update();
        }
        static bool HammerEquipped(Player owner) => owner.Building;
        static void ResetEligibilityReport() { }
        static void ReportEligibility() { }
        public static int Range = 10;
        internal static HashSet<Container> Candidates = new();
        public static class Log { public static void LogError(string s) => throw new Exception(s); }
    }
    static class ContainerAccess
    {
        public static string Refusal(Player p, Container c) => StorageSource.Refusal(c);
        public static bool CanWriteContainer(Player p, Container c) => Vector3.Distance(p.position, c.position) <= Plugin.Range && Refusal(p, c) == null && Plugin.Candidates.Contains(c) && Plugin.Active;
        public static bool TryPrepareContainerMutation(Player p, Container c) => CanWriteContainer(p, c);
        public static bool HoldsUnloadableItems(Container c, out bool reused) { reused = false; return false; }
        public static int CountStock(Container c, string name, int quality) => c.GetInventory().GetAllItems()
            .Where(item => item.m_shared.m_name == name && (quality < 0 || quality == item.m_quality))
            .Sum(item => item.m_stack);
    }
}
