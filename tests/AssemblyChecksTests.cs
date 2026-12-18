using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using OC2DIYLevelIngredientVariantFix;

// Run production patches against stand-ins with the game's HarmonyX, outside Unity.
namespace OC2DIYLevelIngredientVariantFix {
    static class Plugin { public static readonly Log Log = new Log(); }
    class Log { public void LogInfo(string s){Console.WriteLine(s);} }
    static class VariantFixer {
        public static bool enabled = true, diy;
        public static bool Active(){return enabled && diy;}
        public static void Fail(Exception e){throw new Exception("Unexpected patch failure", e);}
    }
}
namespace UnityEngine { public class GameObject {} }
namespace UnityEngine.SceneManagement {
    public class SceneManager { public static SceneManager GetActiveScene(){return new SceneManager();} public string name="fixture"; }
}
public class PlatingStepData {}
public class AssembledDefinitionNode {}
public class IngredientOrderNode { public string name; public int m_uID; }
public class IngredientAssembledNode : AssembledDefinitionNode {
    public IngredientOrderNode m_ingriedientOrderNode;
    public IngredientAssembledNode(string s,int uid){m_ingriedientOrderNode=new IngredientOrderNode{name=s,m_uID=uid};}
    [MethodImpl(MethodImplOptions.NoInlining)]
    protected bool IsMatch(AssembledDefinitionNode n){
        var other=n as IngredientAssembledNode;
        return other!=null && m_ingriedientOrderNode.m_uID==other.m_ingriedientOrderNode.m_uID;
    }
    public bool Match(AssembledDefinitionNode n){return IsMatch(n);}
}
public static class GameUtils {
    public static IngredientAssembledNode expected=new IngredientAssembledNode("Cheese",18636);
    public static int calls;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool IsValidRecipe(AssembledDefinitionNode node){
        return expected.Match(node);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static UnityEngine.GameObject GetOrderPlatingPrefab(AssembledDefinitionNode node,PlatingStepData step){
        calls++;
        return expected.Match(node) && step!=null ? new UnityEngine.GameObject():null;
    }
}
public class OrderToPrefabLookup {
    [MethodImpl(MethodImplOptions.NoInlining)]
    public UnityEngine.GameObject GetPrefabForNode(AssembledDefinitionNode n){
        return GameUtils.expected.Match(n) ? new UnityEngine.GameObject() : null;
    }
}
public class CompositeAssembledNode {
    public bool full,blocked;
    public IngredientAssembledNode existing;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool CanAddOrderNode(AssembledDefinitionNode n,bool raw){
        if(n==null)throw new ArgumentException();
        return GameUtils.expected.Match(n) && !full && !blocked && (existing==null || !existing.Match(n));
    }
}
class Check {
    static void Assert(bool condition,string test){if(!condition)throw new Exception(test);}
    static void Main(){
        new Harmony("oc2.variant.tests").PatchAll(typeof(AssemblyChecks));
        var c=new CompositeAssembledNode();
        var a=new IngredientAssembledNode("DLC07_Cheese",365536);
        var s=new PlatingStepData();
        Assert(!c.CanAddOrderNode(a,true) && GameUtils.GetOrderPlatingPrefab(a,s)==null,"normal scene");
        var models = new OrderToPrefabLookup();
        Assert(!GameUtils.IsValidRecipe(a) && models.GetPrefabForNode(a)==null,"normal station");
        VariantFixer.diy=true;
        VariantFixer.enabled=false;
        Assert(!c.CanAddOrderNode(a,false) && !GameUtils.IsValidRecipe(a) &&
               GameUtils.GetOrderPlatingPrefab(a,s)==null && models.GetPrefabForNode(a)==null,"disabled");
        VariantFixer.enabled=true;
        Assert(c.CanAddOrderNode(a,true),"cheese topping");
        Assert(c.CanAddOrderNode(a,false),"container transfer");
        c.existing=GameUtils.expected;
        Assert(!c.CanAddOrderNode(a,false),"duplicate DLC copy");
        c.existing=null;
        GameUtils.expected=new IngredientAssembledNode("Chicken",15208);
        var chicken=new IngredientAssembledNode("DLC08_Chicken",421028);
        Assert(c.CanAddOrderNode(chicken,true) && GameUtils.IsValidRecipe(chicken) &&
               models.GetPrefabForNode(chicken)!=null,"xqy_level_5 chicken");
        Assert(!GameUtils.IsValidRecipe(a) && models.GetPrefabForNode(a)==null,"wrong recipe/model");
        GameUtils.expected=new IngredientAssembledNode("Cheese",18636);
        Assert(!GameUtils.expected.Match(a),"scope leaked");
        Assert(!c.CanAddOrderNode(new IngredientAssembledNode("DLC07_Tomato",1),true),"wrong topping");
        c.full=true; Assert(!c.CanAddOrderNode(a,true),"limit");
        c.full=false; c.blocked=true; Assert(!c.CanAddOrderNode(a,true),"restriction");
        try{ c.CanAddOrderNode(null,true); throw new Exception("exception swallowed"); }catch(ArgumentException){}
        Assert(!GameUtils.expected.Match(a),"exception leak");
        GameUtils.expected=new IngredientAssembledNode("Chocolate",22804);
        var b=new IngredientAssembledNode("DLC03_Chocolate",375426);
        Assert(GameUtils.GetOrderPlatingPrefab(b,s)!=null,"plate");
        Assert(GameUtils.GetOrderPlatingPrefab(a,s)==null,"wrong plate");
        Assert(!GameUtils.expected.Match(b),"plate scope leaked");
        GameUtils.calls=0;
        Assert(GameUtils.GetOrderPlatingPrefab(GameUtils.expected,s)!=null && GameUtils.calls==1,"exact priority");
        Assert(!FoodNames.Equivalent("Egg","Egg") && !FoodNames.Equivalent("DLC13_Egg","DLC13_Egg") &&
               !FoodNames.Equivalent("DLC13_Egg","CookedEgg") && FoodNames.Equivalent("DLC13_Egg","DLC05_Egg"),"strict aliases");
        Console.WriteLine("PASS");
    }
}
