using System;
using System.Reflection;
using HarmonyLib;

namespace OC2DIYLevelIngredientVariantFix
{
    internal static class VariantFixer
    {
        private static FieldInfo custom;
        private static bool checkedManager, failed;

        internal static bool Active()
        {
            if (!Plugin.Enabled.Value) return false;
            if (!checkedManager)
            {
                checkedManager = true;
                var manager = AccessTools.TypeByName("OC2DIYLevel.PseudoPrefabManager");
                if (manager != null) custom = AccessTools.Field(manager, "isInCustomLevel");
                if (custom == null || !custom.IsStatic || custom.FieldType != typeof(bool))
                {
                    custom = null;
                    Plugin.Log.LogWarning("DIY level flag unavailable; checks disabled.");
                }
            }
            return custom != null && (bool)custom.GetValue(null);
        }

        internal static void Fail(Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError("Ingredient variant check failed: " + e);
        }
    }
}
