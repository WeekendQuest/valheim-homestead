namespace Homestead
{
    /// <summary>
    ///     While a vanilla requirement check or requirement panel runs for the local player, the
    ///     inventory counts it asks for include what the nearby containers hold. Everything lives on
    ///     the Unity main thread; every raise is undone by a finalizer.
    /// </summary>
    internal static class SupplyScope
    {
        private static int _depth;
        private static int _suppression;
        private static object _context;

        /// <summary>
        ///     True while container stock is added to the local player's counts: a scope is raised,
        ///     no craft is re-checking its requirements, and the module runs.
        /// </summary>
        internal static bool Counting => _depth > 0 && _suppression == 0 && Plugin.Active;

        internal static string Trigger => _context is Piece ? "hammer-requirements" : "recipe-requirements";

        internal static bool Suppressed => _suppression > 0;

        internal static Frame Raise(object context)
        {
            var frame = new Frame(true, _context);
            _depth++;
            _context = context;
            return frame;
        }

        internal static void Lower(Frame frame)
        {
            if (!frame.Raised) return;
            if (_depth > 0) _depth--;
            _context = frame.PreviousContext;
        }

        internal static void Suppress()
        {
            _suppression++;
        }

        internal static void Unsuppress()
        {
            if (_suppression > 0) _suppression--;
        }

        internal static void Reset()
        {
            _depth = 0;
            _suppression = 0;
            _context = null;
        }

        /// <summary>
        ///     Whether <paramref name="name" /> is a requirement of the current context, so that only
        ///     the items the check or panel is about are counted from containers.
        /// </summary>
        internal static bool IsRequirement(string name)
        {
            Piece.Requirement[] requirements;
            switch (_context)
            {
                case Recipe recipe:
                    requirements = recipe.m_resources;
                    break;
                case Piece piece:
                    requirements = piece.m_resources;
                    break;
                default:
                    return false;
            }

            if (requirements == null) return false;
            foreach (var requirement in requirements)
                if (requirement != null && requirement.m_resItem &&
                    requirement.m_resItem.m_itemData.m_shared.m_name == name)
                    return true;
            return false;
        }

        internal readonly struct Frame
        {
            public Frame(bool raised, object previousContext)
            {
                Raised = raised;
                PreviousContext = previousContext;
            }

            public bool Raised { get; }
            public object PreviousContext { get; }
        }
    }
}
