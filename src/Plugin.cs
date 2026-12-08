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
        public const string VERSION = "0.1.0";
        public const string DIYLevelGUID = "dev.gua.overcooked.diylevel";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "自制关卡里，锅/搅拌碗的允许列表只写了某一版本（原版或 DLC）的食材时，同时接受同名的其它版本。" +
                "\nIn DIY levels, let pans/pots/mixers whose allowed list names one game version of an ingredient (base game or DLC) also accept same-named variants.");
            SceneManager.activeSceneChanged += (from, to) => VariantFixer.Reset();
            new Harmony(GUID).PatchAll(typeof(Patches));
            Log.LogInfo(NAME + " " + VERSION + " loaded");
        }
    }
}
