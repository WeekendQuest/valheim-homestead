using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Homestead
{
    /// <summary>
    ///     The text that puts the stock, what the player carries plus what the containers hold,
    ///     next to the amount a requirement row needs.
    /// </summary>
    internal static class StockText
    {
        // How far the text may shrink, as a part of the row's own size. The widest text expected,
        // 999 (9.9k), needs about 0.79 of it in the crafting panel's row and 0.74 in the build
        // HUD's.
        private const float MinSizeFactor = 0.7f;

        /// <summary>
        ///     A count in a few characters: below 1000 the number, from 1000 to 9999 thousands with
        ///     one decimal (1000 is 1k, 1550 is 1.5k, 9999 is 9.9k), from 10000 whole thousands
        ///     (12345 is 12k). Both abbreviations round down, so the text never shows more than the
        ///     player and the containers hold. The invariant culture keeps the decimal point a point.
        /// </summary>
        internal static string Format(int count)
        {
            if (count < 1000) return count.ToString(CultureInfo.InvariantCulture);
            if (count >= 10000) return (count / 1000).ToString(CultureInfo.InvariantCulture) + "k";

            var tenths = count / 100;
            var whole = (tenths / 10).ToString(CultureInfo.InvariantCulture);
            return tenths % 10 == 0
                ? whole + "k"
                : whole + "." + (tenths % 10).ToString(CultureInfo.InvariantCulture) + "k";
        }

        /// <summary>
        ///     <paramref name="amount" /> followed by the stock in brackets. The stock is drawn at
        ///     90% of the size when the text supports rich text, so that the needed amount stays
        ///     the larger part and the row has less to shrink.
        /// </summary>
        internal static string Compose(string amount, int stock, bool richText)
        {
            var text = "(" + Format(stock) + ")";
            return richText ? amount + " <size=90%>" + text + "</size>" : amount + " " + text;
        }

        /// <summary>
        ///     Keeps the row's text on one line inside the row: it no longer wraps, and
        ///     TextMeshPro's auto-sizing shrinks it only as far as it must, from the row's own size
        ///     down to <see cref="MinSizeFactor" /> of it, or to the row's own smaller minimum. A
        ///     text that fits at the row's own size is drawn at that size. The row's own size is
        ///     its font size, or its maximum when the game already auto-sizes it; the maximum is
        ///     set to that size, so the next call finds the row as this call left it and returns.
        ///     The row's own settings are recorded the first time they are changed, for
        ///     <see cref="Restore" /> and <see cref="RestoreAll" />.
        /// </summary>
        internal static void FitOnOneLine(TMP_Text text)
        {
            var size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
            var min = Mathf.Min(text.fontSizeMin, size * MinSizeFactor);
            if (text.enableAutoSizing && text.textWrappingMode == TextWrappingModes.NoWrap && text.fontSizeMin == min)
                return;
            if (!Originals.ContainsKey(text)) Originals.Add(text, new Original(text));
            text.fontSizeMax = size;
            text.fontSizeMin = min;
            text.enableAutoSizing = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>
        ///     Puts the row's own settings back and forgets them, when <see cref="FitOnOneLine" />
        ///     changed them: for a row the game fills with text of its own.
        /// </summary>
        internal static void Restore(TMP_Text text)
        {
            if (!Originals.TryGetValue(text, out var original)) return;
            Originals.Remove(text);
            original.PutBack(text);
        }

        /// <summary>
        ///     Restore every surviving row when the selection is cleared.
        /// </summary>
        internal static void RestoreAll()
        {
            foreach (var pair in Originals)
                if (pair.Key) pair.Value.PutBack(pair.Key);
            Originals.Clear();
        }

        // Each changed row's own settings, from before FitOnOneLine first changed them.
        private static readonly Dictionary<TMP_Text, Original> Originals = new Dictionary<TMP_Text, Original>();

        private readonly struct Original
        {
            public readonly bool AutoSizing;
            public readonly float Min;
            public readonly float Max;
            public readonly TextWrappingModes Wrapping;

            // The size the text is drawn at when it does not auto-size.
            public readonly float Size;

            public Original(TMP_Text text)
            {
                AutoSizing = text.enableAutoSizing;
                Min = text.fontSizeMin;
                Max = text.fontSizeMax;
                Wrapping = text.textWrappingMode;
                Size = text.fontSize;
            }

            public void PutBack(TMP_Text text)
            {
                text.textWrappingMode = Wrapping;
                text.fontSizeMin = Min;
                text.fontSizeMax = Max;
                text.enableAutoSizing = AutoSizing;
                // Auto-sizing leaves the size it chose last; with it off, the setter also makes
                // this size the text's own again.
                if (!AutoSizing) text.fontSize = Size;
            }
        }
    }
}
