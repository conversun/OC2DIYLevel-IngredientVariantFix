using System;

namespace OC2DIYLevelIngredientVariantFix
{
    internal static class FoodNames
    {
        private static int Prefix(string s)
        {
            if (!s.StartsWith("DLC", StringComparison.OrdinalIgnoreCase)) return 0;
            int i = 3;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            return i > 3 && i < s.Length && s[i] == '_' ? i + 1 : 0;
        }

        public static bool Equivalent(string a, string b)
        {
            if (String.IsNullOrEmpty(a) || String.IsNullOrEmpty(b)) return false;
            int x = Prefix(a), y = Prefix(b);
            int len = a.Length - x;
            return len > 0 && len == b.Length - y
                && (x != y || String.Compare(a, 0, b, 0, x, StringComparison.OrdinalIgnoreCase) != 0)
                && String.Compare(a, x, b, y, len, StringComparison.OrdinalIgnoreCase) == 0;
        }
    }
}
