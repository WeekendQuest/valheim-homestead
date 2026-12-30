namespace Homestead
{
    internal static class DiscoveryPolicy
    {
        internal const float Padding = 2f;
        internal static bool SearchDue(float age, float movementSquared) =>
            age < 0 || age >= 3f || movementSquared >= Padding * Padding;
    }
}
