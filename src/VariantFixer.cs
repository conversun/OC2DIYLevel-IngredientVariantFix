using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OC2DIYLevelIngredientVariantFix
{
    /// <summary>
    /// Same food, different asset: the game has base-game and DLC copies of many ingredients
    /// (Egg / DLC13_Egg, Orange / DLC04_Orange ...). They have different uIDs, and the game
    /// matches ingredients by uID, so a utensil list that names one copy rejects the other.
    /// For every entry in a DIY utensil's allowed list we add the same-named variants.
    /// </summary>
    internal static class VariantFixer
    {
        private static readonly FieldInfo LookupArrayField =
            typeof(OrderToPrefabLookup).GetField("m_lookupArray", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CachedField =
            typeof(OrderToPrefabLookup).GetField("m_cachedAssembledOrderNodes", BindingFlags.Instance | BindingFlags.NonPublic);

        private static FieldInfo _inCustomLevel;
        private static bool _lookedUpDiy;
        private static bool _failedOnce;

        private static readonly HashSet<int> Processed = new HashSet<int>();
        private static readonly List<Object> Clones = new List<Object>();
        private static Dictionary<string, List<IngredientOrderNode>> _aliases;

        public static bool Active()
        {
            if (!Plugin.Enabled.Value) return false;
            if (!_lookedUpDiy)
            {
                _lookedUpDiy = true;
                Type t = AccessTools.TypeByName("OC2DIYLevel.PseudoPrefabManager");
                if (t != null) _inCustomLevel = t.GetField("isInCustomLevel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (_inCustomLevel == null) Plugin.Log.LogWarning("OC2DIYLevel not found; plugin stays idle.");
            }
            return _inCustomLevel != null && (bool)_inCustomLevel.GetValue(null);
        }

        public static void Reset()
        {
            Processed.Clear();
            _aliases = null;
            foreach (Object o in Clones) if (o != null) Object.Destroy(o);
            Clones.Clear();
        }

        public static void Fail(Exception e)
        {
            if (_failedOnce) return;
            _failedOnce = true;
            Plugin.Log.LogError("Variant fix failed, original behaviour kept: " + e);
        }

        // ---------- containers ----------

        public static void FixCookable(CookableContainer c)
        {
            OrderToPrefabLookup lookup = c.m_approvedContentsList;
            // Only lists built by OC2DIYLevel from a level's allowedIngredientSOs ("Lookup_<object>").
            if (lookup == null || !lookup.name.StartsWith("Lookup_")) return;
            if (!Processed.Add(lookup.GetInstanceID())) return;

            var array = (OrderToPrefabLookup.ContentPrefabLookup[])LookupArrayField.GetValue(lookup);
            if (array == null || array.Length == 0) return;
            var seen = new HashSet<string>();
            foreach (var e in array) if (e != null && e.m_content != null) seen.Add(Signature(e.m_content));

            var result = new List<OrderToPrefabLookup.ContentPrefabLookup>(array);
            var added = new List<string>();
            foreach (var e in array)
            {
                if (e == null || e.m_content == null) continue;
                foreach (OrderDefinitionNode v in Variants(e.m_content))
                {
                    if (!seen.Add(Signature(v))) continue;
                    result.Add(new OrderToPrefabLookup.ContentPrefabLookup
                    {
                        m_content = v,
                        m_prefab = e.m_prefab,
                        m_amountAllowed = e.m_amountAllowed,
                        m_restrictedContent = e.m_restrictedContent
                    });
                    added.Add(Describe(v));
                }
            }
            if (added.Count == 0) return;
            LookupArrayField.SetValue(lookup, result.ToArray());
            CachedField.SetValue(lookup, false);
            Report(c.gameObject, added);
        }

        public static void FixMixable(MixableContainer m)
        {
            OrderDefinitionNode[] array = m.m_ApprovedIngredients;
            if (array == null || array.Length == 0) return;
            if (!Processed.Add(m.GetInstanceID())) return;

            var seen = new HashSet<string>();
            foreach (var n in array) if (n != null) seen.Add(Signature(n));
            var result = new List<OrderDefinitionNode>(array);
            var added = new List<string>();
            foreach (var n in array)
            {
                if (n == null) continue;
                foreach (OrderDefinitionNode v in Variants(n))
                {
                    if (!seen.Add(Signature(v))) continue;
                    result.Add(v);
                    added.Add(Describe(v));
                }
            }
            if (added.Count == 0) return;
            m.m_ApprovedIngredients = result.ToArray();
            Report(m.gameObject, added);
        }

        private static void Report(GameObject go, List<string> added)
        {
            Plugin.Log.LogInfo(string.Format("[{0}] {1}: +{2} variant(s): {3}",
                SceneManager.GetActiveScene().name, go != null ? go.name : "?", added.Count, string.Join(", ", added.ToArray())));
        }

        // ---------- variants ----------

        private static Dictionary<string, List<IngredientOrderNode>> Aliases()
        {
            if (_aliases != null) return _aliases;
            _aliases = new Dictionary<string, List<IngredientOrderNode>>();
            var uids = new HashSet<int>();
            foreach (IngredientOrderNode n in Resources.FindObjectsOfTypeAll<IngredientOrderNode>())
            {
                if (n == null || !uids.Add(n.m_uID)) continue;
                string k = Key(n.name);
                if (k.Length == 0) continue;
                List<IngredientOrderNode> list;
                if (!_aliases.TryGetValue(k, out list)) _aliases[k] = list = new List<IngredientOrderNode>();
                list.Add(n);
            }
            return _aliases;
        }

        private static List<IngredientOrderNode> AliasesOf(IngredientOrderNode n)
        {
            var r = new List<IngredientOrderNode>();
            List<IngredientOrderNode> list;
            if (Aliases().TryGetValue(Key(n.name), out list))
                foreach (var a in list) if (a.m_uID != n.m_uID) r.Add(a);
            return r;
        }

        /// <summary>Same-named copies of a node. Composite nodes get one copy per game version (family).</summary>
        private static List<OrderDefinitionNode> Variants(OrderDefinitionNode node)
        {
            var r = new List<OrderDefinitionNode>();
            var ing = node as IngredientOrderNode;
            if (ing != null)
            {
                foreach (var a in AliasesOf(ing)) r.Add(a);
                return r;
            }
            if (!(node is CompositeOrderNode)) return r;

            // Every mix of versions (crates may hand out base egg + DLC11 milk + DLC13 strawberry), capped.
            List<OrderDefinitionNode> combos = Options(node, 0);
            for (int i = 1; i < combos.Count; i++) r.Add(combos[i]);

            // Fallback when the cap cut combinations off: one rebuild per version family.
            var families = new HashSet<string>();
            CollectFamilies(node, families, 0);
            foreach (string f in families)
            {
                bool changed;
                OrderDefinitionNode v = Rebuild(node, f, 0, out changed);
                if (changed) r.Add(v);
            }
            return r;
        }

        internal const int MaxCombos = 64;

        /// <summary>The node itself first, then same-food copies with any mix of ingredient versions.</summary>
        private static List<OrderDefinitionNode> Options(OrderDefinitionNode node, int depth)
        {
            var r = new List<OrderDefinitionNode> { node };
            if (node == null || depth > 6) return r;
            var ing = node as IngredientOrderNode;
            if (ing != null)
            {
                foreach (var a in AliasesOf(ing)) r.Add(a);
                return r;
            }
            var comp = node as CompositeOrderNode;
            if (comp == null || comp.m_composition == null || comp.m_composition.Length == 0) return r;

            int n = comp.m_composition.Length;
            var childOptions = new List<OrderDefinitionNode>[n];
            for (int i = 0; i < n; i++) childOptions[i] = Options(comp.m_composition[i], depth + 1);

            r.Clear();
            var index = new int[n];
            while (r.Count < MaxCombos)
            {
                bool changed = false;
                var children = new OrderDefinitionNode[n];
                for (int i = 0; i < n; i++)
                {
                    children[i] = childOptions[i][index[i]];
                    changed |= index[i] != 0;
                }
                if (!changed) r.Add(node);
                else
                {
                    var clone = Object.Instantiate(comp);
                    clone.name = comp.name + "~v" + r.Count;
                    clone.hideFlags = HideFlags.DontSave;
                    clone.m_composition = children;
                    Clones.Add(clone);
                    r.Add(clone);
                }
                int k = n - 1;
                while (k >= 0 && ++index[k] >= childOptions[k].Count) { index[k] = 0; k--; }
                if (k < 0) break;
            }
            return r;
        }

        private static void CollectFamilies(OrderDefinitionNode node, HashSet<string> families, int depth)
        {
            if (node == null || depth > 6) return;
            var ing = node as IngredientOrderNode;
            if (ing != null)
            {
                foreach (var a in AliasesOf(ing)) families.Add(Family(a.name));
                return;
            }
            var comp = node as CompositeOrderNode;
            if (comp != null && comp.m_composition != null)
                foreach (var child in comp.m_composition) CollectFamilies(child, families, depth + 1);
        }

        private static OrderDefinitionNode Rebuild(OrderDefinitionNode node, string family, int depth, out bool changed)
        {
            changed = false;
            if (node == null || depth > 6) return node;
            var ing = node as IngredientOrderNode;
            if (ing != null)
            {
                if (Family(ing.name) == family) return node;
                foreach (var a in AliasesOf(ing))
                    if (Family(a.name) == family) { changed = true; return a; }
                return node;
            }
            var comp = node as CompositeOrderNode;
            if (comp == null || comp.m_composition == null) return node;

            var children = new OrderDefinitionNode[comp.m_composition.Length];
            for (int i = 0; i < children.Length; i++)
            {
                bool c;
                children[i] = Rebuild(comp.m_composition[i], family, depth + 1, out c);
                changed |= c;
            }
            if (!changed) return node;
            var clone = Object.Instantiate(comp);
            clone.name = comp.name + "~" + (family.Length == 0 ? "base" : family);
            clone.hideFlags = HideFlags.DontSave;
            clone.m_composition = children;
            Clones.Add(clone);
            return clone;
        }

        // ---------- naming ----------

        private static string Family(string name) { return VariantNaming.Family(name); }

        private static string Key(string name) { return VariantNaming.Key(name); }

        private static string Signature(OrderDefinitionNode node)
        {
            var sb = new StringBuilder();
            Sign(node, sb, 0);
            return sb.ToString();
        }

        private static void Sign(OrderDefinitionNode node, StringBuilder sb, int depth)
        {
            if (node == null || depth > 6) { sb.Append('-'); return; }
            if (node is IngredientOrderNode) { sb.Append('I').Append(node.m_uID); return; }
            var cooked = node as CookedCompositeOrderNode;
            var mixed = node as MixedCompositeOrderNode;
            if (cooked != null) sb.Append("C").Append(cooked.m_cookingStep != null ? cooked.m_cookingStep.m_uID : 0).Append(':').Append((int)cooked.m_progress);
            else if (mixed != null) sb.Append("M").Append((int)mixed.m_progress);
            else sb.Append(node.GetType().Name).Append(node.m_uID);
            var comp = node as CompositeOrderNode;
            if (comp == null || comp.m_composition == null) return;
            var parts = new List<string>();
            foreach (var child in comp.m_composition) { var s = new StringBuilder(); Sign(child, s, depth + 1); parts.Add(s.ToString()); }
            parts.Sort(StringComparer.Ordinal);
            sb.Append('(').Append(string.Join(",", parts.ToArray())).Append(')');
        }

        private static string Describe(OrderDefinitionNode n)
        {
            return n.name + "#" + n.m_uID;
        }
    }
}
