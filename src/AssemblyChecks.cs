using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OC2DIYLevelIngredientVariantFix
{
    internal static class AssemblyChecks
    {
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Dictionary<IngredientOrderNode, string> names = new Dictionary<IngredientOrderNode, string>();
        [ThreadStatic] private static bool comparing;
        [ThreadStatic] private static string matched;

        internal static void Reset()
        {
            reported.Clear();
            names.Clear();
        }

        private static string NameOf(IngredientOrderNode node)
        {
            string name;
            if (!names.TryGetValue(node, out name)) names[node] = name = node.name;
            return name;
        }

        private static void Report(string message)
        {
            if (reported.Count >= 32 || !reported.Add(message)) return;
            Plugin.Log.LogInfo("[" + SceneManager.GetActiveScene().name + "] " + message);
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
                if (a == null || b == null || !FoodNames.Equivalent(NameOf(a), NameOf(b))) return;
                if (matched == null) matched = NameOf(a) + "#" + a.m_uID + " / " + NameOf(b) + "#" + b.m_uID;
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
                    Report("plate lookup recovered: " + matched);
                }
                else if (matched != null) Report("plate lookup rejected: " + __0.GetType().Name + " / " + matched);
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { comparing = false; matched = null; }
        }

        // A valid topping may also need its model looked up by another DLC's ID.
        // Retry a missing model only, including utensil mixtures above MaxCombos.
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
            finally { comparing = false; matched = null; }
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
                    Report("cooking recipe recovered: " + matched);
                }
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { comparing = false; matched = null; }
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
                Report("delivery lookup recovered: " + matched);
                __2 = id;
                __3 = remaining;
                __result = true;
            }
            catch (Exception e) { VariantFixer.Fail(e); }
            finally { comparing = false; matched = null; }
        }

        // Both direct placement and transfers (raw=false) call CanAddOrderNode.
        // Scope the entire check so duplicate limits and forbidden combinations
        // use the same equivalence as the permitted-ingredient list.
        [HarmonyPatch(typeof(CompositeAssembledNode), "CanAddOrderNode")]
        [HarmonyPrefix]
        private static void Enter(out bool __state)
        {
            __state = false;
            if (comparing) return;
            try { __state = comparing = VariantFixer.Active(); }
            catch (Exception e) { VariantFixer.Fail(e); }
        }

        [HarmonyPatch(typeof(CompositeAssembledNode), "CanAddOrderNode")]
        [HarmonyFinalizer]
        private static void Leave(bool __state, bool __result, Exception __exception)
        {
            if (!__state) return;
            var alias = matched;
            comparing = false;
            matched = null;
            if (__exception != null || alias == null) return;
            try { Report("topping check " + __result + ": " + alias); }
            catch (Exception e) { VariantFixer.Fail(e); }
        }
    }
}
