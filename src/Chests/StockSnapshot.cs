namespace Homestead
{
    // Cache only the decoder result. Never trust a mutable ZDO byte array by reference.
    internal sealed class StockSnapshot
    {
        private byte[] bytes;
        private long units;

        internal bool Matches(byte[] saved, out long count)
        {
            count = units;
            if (bytes == null || saved.Length != bytes.Length) return false;
            for (int i = 0; i < saved.Length; i++)
                if (saved[i] != bytes[i]) return false;
            return true;
        }

        internal void Remember(byte[] saved, long count)
        {
            bytes = (byte[])saved.Clone();
            units = count;
        }
    }
}
