using System;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace OC2DIYLevelIngredientVariantFix
{
    internal static class VariantFixer
    {
        private static Func<bool> inCustomLevel;
        private static bool checkedManager, failed;

        internal static bool Active()
        {
            if (!Plugin.Enabled.Value) return false;
            if (!checkedManager)
            {
                checkedManager = true;
                var manager = AccessTools.TypeByName("OC2DIYLevel.PseudoPrefabManager");
                var flag = manager == null ? null : AccessTools.Field(manager, "isInCustomLevel");
                if (flag == null || !flag.IsStatic || flag.FieldType != typeof(bool))
                    Plugin.Log.LogWarning("DIY level flag unavailable; checks disabled.");
                else
                    inCustomLevel = Reader(flag);
            }
            return inCustomLevel != null && inCustomLevel();
        }

        // FieldInfo.GetValue boxes the bool on every check. Read the live field
        // directly, and keep reflection only as a fallback.
        private static Func<bool> Reader(FieldInfo flag)
        {
            try
            {
                var read = Compile(flag);
                read();
                return read;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Direct DIY level flag access unavailable, using reflection: " + e.Message);
                return () => (bool)flag.GetValue(null);
            }
        }

        private static Func<bool> Compile(FieldInfo flag)
        {
            var method = new DynamicMethod("ReadDIYLevelFlag", typeof(bool), Type.EmptyTypes, typeof(VariantFixer), true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldsfld, flag);
            il.Emit(OpCodes.Ret);
            return (Func<bool>)method.CreateDelegate(typeof(Func<bool>));
        }

        internal static void Fail(Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError("Ingredient variant check failed: " + e);
        }
    }
}
