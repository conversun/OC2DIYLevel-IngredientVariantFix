using System;
using System.Text.RegularExpressions;

namespace OC2DIYLevelIngredientVariantFix
{
    /// <summary>
    /// Name rules that decide which ingredient assets count as the same food.
    /// No Unity types here, so tests/NamingTests.cs can run it outside the game.
    /// tools/simulate.py has a Python port; tests/name_cases.txt is checked against both.
    /// </summary>
    internal static class VariantNaming
    {
        private static readonly Regex DlcPrefix = new Regex(@"^(dlc\d+)_", RegexOptions.IgnoreCase);

        /// <summary>"DLC13_Egg" -> "dlc13", "Egg" -> "" (base game).</summary>
        public static string Family(string name)
        {
            Match m = DlcPrefix.Match(name ?? "");
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
        }

        /// <summary>Version-independent food key: "DLC13_Strawberries" and "Strawberry" -> "strawberry".</summary>
        public static string Key(string name)
        {
            string k = DlcPrefix.Replace((name ?? "").Trim(), "").ToLowerInvariant().Replace("_", "").Replace(" ", "");
            if (k.EndsWith("so", StringComparison.Ordinal) && k.Length > 4) k = k.Substring(0, k.Length - 2);
            if (k.EndsWith("ies", StringComparison.Ordinal) && k.Length > 4) k = k.Substring(0, k.Length - 3) + "y";
            else if (k.EndsWith("s", StringComparison.Ordinal) && !k.EndsWith("ss", StringComparison.Ordinal) && k.Length > 3)
                k = k.Substring(0, k.Length - 1);
            return k;
        }
    }
}
