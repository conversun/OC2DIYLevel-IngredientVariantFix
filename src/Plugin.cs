using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace OC2DIYLevelIngredientVariantFix
{
    [BepInPlugin(GUID, NAME, VERSION)]
    [BepInDependency(DIYLevelGUID, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "oc2.diylevel.ingredientvariantfix";
        public const string NAME = "OC2DIYLevel Ingredient Variant Fix";
        public const string VERSION = "0.4.0";
        public const string DIYLevelGUID = "dev.gua.overcooked.diylevel";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "自制关卡中，厨具入料、装盘、加料和普通订单交付时兼容原版和 DLC 的同名食材。" +
                "\nMatch base-game and DLC variants in DIY utensils, plating, toppings and standard order delivery.");
            SceneManager.activeSceneChanged += (from, to) => {
                VariantFixer.Reset();
                AssemblyChecks.Reset();
            };
            var harmony = new Harmony(GUID);
            harmony.PatchAll(typeof(Patches));
            if (AccessTools.TypeByName("DiyAssemblyFix.AssemblyFix") == null)
                harmony.PatchAll(typeof(AssemblyChecks));
            else
                Log.LogWarning("Remove DiyAssemblyFix.dll and restart to enable integrated plating, topping and delivery checks.");
            Log.LogInfo(NAME + " " + VERSION + " loaded");
        }
    }
}
