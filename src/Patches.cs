using System;
using HarmonyLib;

namespace OC2DIYLevelIngredientVariantFix
{
    // Runs before OC2DIYLevel's own AllowItemPlacement prefixes. It never decides the result;
    // it only widens the container's allowed list once, then the normal checks run unchanged.
    internal static class Patches
    {
        [HarmonyPatch(typeof(CookableContainer), "AllowItemPlacement")]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        [HarmonyBefore(Plugin.DIYLevelGUID)]
        private static void CookablePrefix(CookableContainer __instance)
        {
            try
            {
                if (VariantFixer.Active()) VariantFixer.FixCookable(__instance);
            }
            catch (Exception e) { VariantFixer.Fail(e); }
        }

        [HarmonyPatch(typeof(MixableContainer), "AllowItemPlacement")]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        [HarmonyBefore(Plugin.DIYLevelGUID)]
        private static void MixablePrefix(MixableContainer __instance, ref OrderDefinitionNode[] _orderDefinitionNodes)
        {
            try
            {
                if (!VariantFixer.Active()) return;
                OrderDefinitionNode[] before = __instance.m_ApprovedIngredients;
                VariantFixer.FixMixable(__instance);
                // The caller already read m_ApprovedIngredients into the argument; hand over the widened list.
                if (ReferenceEquals(_orderDefinitionNodes, before)) _orderDefinitionNodes = __instance.m_ApprovedIngredients;
            }
            catch (Exception e) { VariantFixer.Fail(e); }
        }
    }
}
