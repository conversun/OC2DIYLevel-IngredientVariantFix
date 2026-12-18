using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OC2DIYLevelIngredientVariantFix
{
    internal static class AssemblyChecks
    {
        private static readonly Dictionary<string, HashSet<long>> reported = new Dictionary<string, HashSet<long>>();
        private static int reportCount;
        private static readonly Dictionary<IngredientOrderNode, FoodNames> names = new Dictionary<IngredientOrderNode, FoodNames>();
        [ThreadStatic] private static bool comparing;
        [ThreadStatic] private static IngredientOrderNode matched;
        [ThreadStatic] private static IngredientOrderNode counterpart;

        internal static void Reset()
        {
            reported.Clear();
            reportCount = 0;
            names.Clear();
        }

        internal static FoodNames Identity(IngredientOrderNode node)
        {
            FoodNames name;
            if (!names.TryGetValue(node, out name)) names[node] = name = new FoodNames(node.name);
            return name;
        }

        private static void Report(string operation)
        {
            if (reportCount >= 32 || matched == null || counterpart == null) return;
            long ids = ((long)matched.m_uID << 32) | (uint)counterpart.m_uID;
            HashSet<long> pairs;
            if (!reported.TryGetValue(operation, out pairs)) reported[operation] = pairs = new HashSet<long>();
            if (!pairs.Add(ids)) return;
            reportCount++;
            Plugin.Log.LogInfo("[" + SceneManager.GetActiveScene().name + "] " + operation + ": " +
                Identity(matched).Name + "#" + matched.m_uID + " / " +
                Identity(counterpart).Name + "#" + counterpart.m_uID);
        }

        private static void ClearScope()
        {
            comparing = false;
            matched = counterpart = null;
        }

        // Keep processing state, recipe structure, quantities and exclusions in the game.
        // Compare only leaf nodes during scoped checks.
        [HarmonyPatch(typeof(IngredientAssembledNode), "IsMatch")]
        [HarmonyPostfix]
        private static void Compare(IngredientAssembledNode __instance, AssembledDefinitionNode __0, ref bool __result)
        {
            if (!comparing || __result) return;
            try
            {
                var other = __0 as IngredientAssembledNode;
                if (other == null) return;
                var a = __instance.m_ingriedientOrderNode;
                var b = other.m_ingriedientOrderNode;
                if (a == null || b == null || a.m_uID == b.m_uID) return;
                var left = Identity(a);
                var right = Identity(b);
                if (!left.EquivalentTo(right)) return;
                if (matched == null) { matched = a; counterpart = b; }
                __result = true;
            }
            catch (Exception e) { VariantFixer.Fail(e); }
        }

        [HarmonyPatch(typeof(GameUtils), "GetOrderPlatingPrefab", new Type[] { typeof(AssembledDefinitionNode), typeof(PlatingStepData) })]
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void PlateLookup(AssembledDefinitionNode __0, PlatingStepData __1, ref GameObject __result)
        {
            if (comparing || __result != null || __0 == null || __1 == null) return;
            try
            {
                if (!VariantFixer.Active()) return;
                comparing = true;
                // Retry the lookup only. Never replay the actual transfer.
                var result = GameUtils.GetOrderPlatingPrefab(__0, __1);
                if (matched != null && result != null)
                {
                    __result = result;
                    Report("plate lookup recovered");
                }
                else if (matched != null) Report("plate lookup rejected");
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { ClearScope(); }
        }

        // A valid topping may also need its model looked up by another DLC's ID.
        // CookableContainer also uses this lookup. No prefab or recipe is cloned.
        [HarmonyPatch(typeof(OrderToPrefabLookup), "GetPrefabForNode")]
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void ModelLookup(OrderToPrefabLookup __instance, AssembledDefinitionNode __0, ref GameObject __result)
        {
            if (comparing || __result != null || __0 == null) return;
            try
            {
                if (!VariantFixer.Active()) return;
                comparing = true;
                GameObject result = __instance.GetPrefabForNode(__0);
                if (matched != null && result != null) __result = result;
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { ClearScope(); }
        }

        // The station validates the proposed cooked dish separately from placement.
        [HarmonyPatch(typeof(GameUtils), "IsValidRecipe")]
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void CookingCheck(AssembledDefinitionNode __0, ref bool __result)
        {
            if (comparing || __result || __0 == null) return;
            try
            {
                if (!VariantFixer.Active()) return;
                comparing = true;
                if (GameUtils.IsValidRecipe(__0) && matched != null)
                {
                    __result = true;
                    Report("cooking recipe recovered");
                }
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { ClearScope(); }
        }

        // Retry only the read-only search, never OnFoodDelivered. An exact match
        // anywhere in the queue must win before we try any other ingredient ID.
        [HarmonyPatch(typeof(ServerOrderControllerBase), "FindBestOrderForRecipe")]
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void DeliveryLookup(ServerOrderControllerBase __instance,
            AssembledDefinitionNode __0, PlatingStepData __1, ref OrderController.OrderID __2,
            ref float __3, ref bool __result)
        {
            if (comparing || __result || __0 == null || __1 == null) return;
            try
            {
                if (!VariantFixer.Active()) return;
                comparing = true;
                OrderController.OrderID id;
                float remaining;
                if (!__instance.FindBestOrderForRecipe(__0, __1, out id, out remaining) || matched == null)
                    return;
                // An exception in another lookup patch must not publish partial outputs.
                Report("delivery lookup recovered");
                __2 = id;
                __3 = remaining;
                __result = true;
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { ClearScope(); }
        }

        // Both direct placement and transfers (raw=false) call CanAddOrderNode.
        // Scope the entire check so duplicate limits and forbidden combinations
        // use the same equivalence as the permitted-ingredient list.
        [HarmonyPatch(typeof(CompositeAssembledNode), "CanAddOrderNode")]
        [HarmonyPrefix]
        private static void Enter(out bool __state)
        {
            __state = Begin();
        }

        internal static bool Begin()
        {
            if (comparing) return false;
            try { return comparing = VariantFixer.Active(); }
            catch (Exception e) { VariantFixer.Fail(e); return false; }
        }

        [HarmonyPatch(typeof(CompositeAssembledNode), "CanAddOrderNode")]
        [HarmonyFinalizer]
        private static void Leave(bool __state, bool __result, Exception __exception)
        {
            if (__state) End(__result ? "topping accepted" : "topping rejected", __exception);
        }

        internal static void End(string operation, Exception error)
        {
            try { if (error == null && matched != null) Report(operation); }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { ClearScope(); }
        }
    }

    // The DIYLevel prefix itself checks the mixer list and can skip the original.
    // Enter before that prefix and unwind even when another patch throws.
    [HarmonyPatch(typeof(MixableContainer), "AllowItemPlacement")]
    internal static class MixerChecks
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyBefore(Plugin.DIYLevelGUID)]
        private static void Enter(out bool __state) { __state = AssemblyChecks.Begin(); }

        [HarmonyFinalizer]
        private static void Leave(bool __state, bool __result, Exception __exception)
        {
            if (__state) AssemblyChecks.End(__result ? "mixer accepted" : "mixer rejected", __exception);
        }
    }
}
