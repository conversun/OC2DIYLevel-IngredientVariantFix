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
        public const string VERSION = "0.5.0";
        public const string DIYLevelGUID = "dev.gua.overcooked.diylevel";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> CheckSources;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "自制关卡中，厨具入料、装盘、加料和普通订单交付时兼容原版和 DLC 的同名食材。" +
                "\nMatch base-game and DLC variants in DIY utensils, plating, toppings and standard order delivery.");
            CheckSources = Config.Bind("Diagnostics", "CheckSources", false,
                "首次出现订单时检查可见食材箱，仅供排查，默认关闭。动态生成、酱料机等来源可能未被识别。" +
                "\nCheck visible crate sources once per recipe. Off by default. Dynamic sources may be missed.");
            SceneManager.activeSceneChanged += (from, to) => {
                SourceCheck.Reset();
                AssemblyChecks.Reset();
            };
            var harmony = new Harmony(GUID);
            if (AccessTools.TypeByName("DiyAssemblyFix.AssemblyFix") == null)
            {
                harmony.PatchAll(typeof(AssemblyChecks));
                harmony.PatchAll(typeof(MixerChecks));
                try { harmony.PatchAll(typeof(SourceCheck)); }
                catch (System.Exception e) { Log.LogWarning("Source diagnostics unavailable: " + e.Message); }
            }
            else
            {
                Log.LogWarning("Remove DiyAssemblyFix.dll and restart to enable this plugin.");
                return;
            }
            Log.LogInfo(NAME + " " + VERSION + " loaded");
        }
    }
}
