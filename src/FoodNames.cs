using System;

namespace OC2DIYLevelIngredientVariantFix
{
    internal struct FoodNames
    {
        internal readonly string Name, Food, Family;

        internal FoodNames(string name)
        {
            Name = name ?? "";
            int offset = Prefix(Name);
            Food = Name.Substring(offset);
            Family = Name.Substring(0, offset);
        }

        private static int Prefix(string s)
        {
            if (!s.StartsWith("DLC", StringComparison.OrdinalIgnoreCase)) return 0;
            int i = 3;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            return i > 3 && i < s.Length && s[i] == '_' ? i + 1 : 0;
        }

        internal bool EquivalentTo(FoodNames other)
        {
            return !String.IsNullOrEmpty(Food)
                && String.Equals(Food, other.Food, StringComparison.OrdinalIgnoreCase)
                && !String.Equals(Family, other.Family, StringComparison.OrdinalIgnoreCase);
        }

        public static bool Equivalent(string a, string b)
        {
            return new FoodNames(a).EquivalentTo(new FoodNames(b));
        }
    }
}
