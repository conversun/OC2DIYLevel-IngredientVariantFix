using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OC2DIYLevelIngredientVariantFix
{
    // Advisory only. Sources other than active pickup crates (dispensers, scripted
    // spawns, transformations) cannot be ruled out by a scan of the current scene.
    internal static class SourceCheck
    {
        private static readonly HashSet<OrderDefinitionNode> seen = new HashSet<OrderDefinitionNode>();
        private static readonly List<IngredientOrderNode> available = new List<IngredientOrderNode>();
        private static readonly FieldInfo ingredient = AccessTools.Field(typeof(IngredientPropertiesComponent), "m_ingredientOrderNode");
        private static bool scanned, failed;

        internal static void Reset()
        {
            seen.Clear();
            available.Clear();
            scanned = failed = false;
        }

        private static void Scan()
        {
            foreach (var crate in UnityEngine.Object.FindObjectsOfType<PickupItemSpawner>())
            {
                var prefab = crate.m_itemPrefab;
                for (int i = 0; i < 5 && prefab != null; i++)
                {
                    var item = prefab.GetComponent<IngredientPropertiesComponent>();
                    if (item != null)
                    {
                        var node = ingredient.GetValue(item) as IngredientOrderNode;
                        if (node != null && !available.Contains(node)) available.Add(node);
                    }
                    var work = prefab.GetComponent<WorkableItem>();
                    if (work == null) break;
                    prefab = work.m_nextPrefab;
                }
            }
            scanned = true;
        }

        internal static string Source(IngredientOrderNode required)
        {
            string alternative = null;
            foreach (var item in available)
            {
                if (item == null) continue;
                if (item.m_uID == required.m_uID) return null;
                if (AssemblyChecks.Identity(required).EquivalentTo(AssemblyChecks.Identity(item)))
                    alternative = item.name;
            }
            return required.name + (alternative == null ? " (source unknown)" : " <- " + alternative);
        }

        private static void Visit(OrderDefinitionNode node, HashSet<string> notes, int depth)
        {
            if (node == null || depth > 8) return;
            var leaf = node as IngredientOrderNode;
            if (leaf != null)
            {
                var note = Source(leaf);
                if (note != null) notes.Add(note);
                return;
            }
            var dish = node as CompositeOrderNode;
            if (dish == null || dish.m_composition == null) return;
            foreach (var child in dish.m_composition) Visit(child, notes, depth + 1);
        }

        [HarmonyPatch(typeof(ServerOrderControllerBase), "AddNewOrder", new Type[] { typeof(RecipeList.Entry) })]
        [HarmonyPostfix]
        private static void Inspect(RecipeList.Entry __0)
        {
            if (failed || !Plugin.CheckSources.Value || __0 == null || ingredient == null) return;
            try
            {
                var order = __0.m_order;
                if (order == null || !VariantFixer.Active() || !seen.Add(order)) return;
                if (!scanned) Scan();
                if (available.Count == 0) return;
                var notes = new HashSet<string>();
                Visit(order, notes, 0);
                if (notes.Count > 0)
                    Plugin.Log.LogInfo("[crate audit] " + SceneManager.GetActiveScene().name + " / " +
                        order.name + ": " + string.Join(", ", new List<string>(notes).ToArray()));
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogWarning("Crate audit disabled for this scene: " + e.Message);
            }
        }
    }
}
