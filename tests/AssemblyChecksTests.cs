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
        public static Exception expectedFailure;
        public static void Fail(Exception e){
            if (e != expectedFailure) throw new Exception("Unexpected patch failure", e);
            expectedFailure = null;
        }
    }
}
namespace UnityEngine { public class GameObject {} }
namespace UnityEngine.SceneManagement {
    public class SceneManager { public static SceneManager GetActiveScene(){return new SceneManager();} public string name="fixture"; }
}
public class PlatingStepData {}
public abstract class AssembledDefinitionNode {
    public abstract bool Match(AssembledDefinitionNode other);
}
public class Dish : AssembledDefinitionNode {
    public string stage;
    public AssembledDefinitionNode[] contents;
    public Dish(string stage, params AssembledDefinitionNode[] contents) {
        this.stage=stage;
        this.contents=contents;
    }
    public override bool Match(AssembledDefinitionNode other) {
        var dish=other as Dish;
        if(dish==null || stage!=dish.stage || contents.Length!=dish.contents.Length) return false;
        for(int i=0;i<contents.Length;i++) if(!contents[i].Match(dish.contents[i])) return false;
        return true;
    }
}
public class IngredientOrderNode { public string name; public int m_uID; }
public class IngredientAssembledNode : AssembledDefinitionNode {
    public IngredientOrderNode m_ingriedientOrderNode;
    public IngredientAssembledNode(string s,int uid){m_ingriedientOrderNode=new IngredientOrderNode{name=s,m_uID=uid};}
    [MethodImpl(MethodImplOptions.NoInlining)]
    protected bool IsMatch(AssembledDefinitionNode n){
        var other=n as IngredientAssembledNode;
        return other!=null && m_ingriedientOrderNode.m_uID==other.m_ingriedientOrderNode.m_uID;
    }
    public override bool Match(AssembledDefinitionNode n){return IsMatch(n);}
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
namespace OrderController {
    public struct OrderID {
        public uint value;
        public OrderID(uint v) { value=v; }
    }
}
public abstract class ServerOrderControllerBase {
    public AssembledDefinitionNode[] orders;
    public PlatingStepData plate;
    public int calls;
    public float[] times;
    public Exception retryFailure;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool FindBestOrderForRecipe(AssembledDefinitionNode dish, PlatingStepData type,
        out OrderController.OrderID id, out float remaining) {
        calls++;
        id = new OrderController.OrderID(0);
        remaining = 0;
        if (plate != type || dish==null || type==null) return false;
        int best = -1;
        for (int i=0; i<orders.Length; i++) {
            if (!dish.Match(orders[i])) continue;
            if (best < 0 || (times!=null && times[i]<times[best])) best=i;
        }
        if (best < 0) return false;
        id = new OrderController.OrderID((uint)(best+1));
        remaining = times==null ? 0.25f : times[best];
        if (retryFailure!=null) throw retryFailure;
        return true;
    }
}
class Round : ServerOrderControllerBase {
    public int deliveries;
    public bool Deliver(AssembledDefinitionNode dish) {
        OrderController.OrderID id;
        float time;
        if (!FindBestOrderForRecipe(dish,plate,out id,out time)) return false;
        deliveries++;
        return true;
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
    static int assertions;
    static void Assert(bool condition,string test){if(!condition)throw new Exception(test); assertions++;}
    static void DeliveryTests() {
        var baseMilk = new IngredientAssembledNode("Milk",465544);
        var milk = new IngredientAssembledNode("DLC11_Milk",688188);
        var mug = new PlatingStepData();
        var round = new Round { plate=mug, orders=new[]{baseMilk} };
        OrderController.OrderID id;
        float time;
        VariantFixer.diy=false;
        Assert(!round.FindBestOrderForRecipe(milk,mug,out id,out time) && round.calls==1,"vanilla order");
        VariantFixer.diy=true;
        Assert(round.FindBestOrderForRecipe(milk,mug,out id,out time) && id.value==1 && time==0.25f,"s_level_3 milk");
        Assert(!baseMilk.Match(milk),"delivery scope leaked");
        Assert(!round.FindBestOrderForRecipe(milk,new PlatingStepData(),out id,out time) && id.value==0 && time==0,"wrong plate");
        Assert(!round.FindBestOrderForRecipe(new IngredientAssembledNode("Egg",16620),mug,out id,out time),"wrong food");
        round.orders=new[]{baseMilk,milk};
        round.times=new[]{0.1f,0.8f};
        round.calls=0;
        Assert(round.FindBestOrderForRecipe(milk,mug,out id,out time) && id.value==2 && time==0.8f && round.calls==1,"exact order wins");
        round.orders=new[]{baseMilk,baseMilk};
        round.times=new[]{0.93f,0.17f};
        round.calls=0;
        Assert(round.FindBestOrderForRecipe(milk,mug,out id,out time) && id.value==2 && time==0.17f && round.calls==2,"retry returns game-selected ID and time");
        round.times=null;
        round.calls=0;
        Assert(!round.FindBestOrderForRecipe(null,mug,out id,out time) && round.calls==1,"null dish");
        Assert(!round.FindBestOrderForRecipe(milk,null,out id,out time) && round.calls==2,"null plate");
        round.retryFailure=VariantFixer.expectedFailure=new InvalidOperationException("simulated retry failure");
        Assert(!round.FindBestOrderForRecipe(milk,mug,out id,out time) && id.value==0 && time==0,"retry failure leaves original outputs");
        Assert(VariantFixer.expectedFailure==null && !baseMilk.Match(milk),"retry exception scope");
        round.retryFailure=null;
        Assert(round.Deliver(milk) && round.deliveries==1,"one delivery despite retry");
        Assert(!round.Deliver(new IngredientAssembledNode("DLC11_Milkshake",42)) && round.deliveries==1,"similar name rejected");
        round.orders=new[]{new IngredientAssembledNode("DLC11_Mustard",890076)};
        Assert(round.Deliver(new IngredientAssembledNode("Mustard",17094)),"paopao3 base to DLC");
        round.orders=new[]{new IngredientAssembledNode("Orange",439522)};
        Assert(round.Deliver(new IngredientAssembledNode("DLC04_Orange",718146)),"s_level_7 orange");
        round.orders=new IngredientAssembledNode[0];
        Assert(!round.FindBestOrderForRecipe(milk,mug,out id,out time),"no active order");
        var chocolate=new IngredientAssembledNode("Chocolate",22804);
        round.orders=new[]{new Dish("boiled",baseMilk,chocolate)};
        Assert(round.FindBestOrderForRecipe(new Dish("boiled",milk,chocolate),mug,out id,out time),"hot chocolate");
        Assert(!round.FindBestOrderForRecipe(new Dish("raw",milk,chocolate),mug,out id,out time),"raw");
        Assert(!round.FindBestOrderForRecipe(new Dish("boiled",milk),mug,out id,out time),"missing ingredient");
        Assert(!round.FindBestOrderForRecipe(new Dish("boiled",milk,milk),mug,out id,out time),"wrong second ingredient");
        Assert(!round.FindBestOrderForRecipe(new Dish("boiled",milk,chocolate,milk),mug,out id,out time),"extra ingredient");
        var batter=new Dish("mixed",new IngredientAssembledNode("DLC13_Flour",191408),
            new IngredientAssembledNode("DLC13_Egg",191416),new IngredientAssembledNode("DLC13_Chocolate",191428));
        var actual=new Dish("mixed",new IngredientAssembledNode("Flour",18448),
            new IngredientAssembledNode("Egg",16620),new IngredientAssembledNode("DLC03_Chocolate",375426));
        round.orders=new[]{new Dish("baked",batter)};
        Assert(round.FindBestOrderForRecipe(new Dish("baked",actual),mug,out id,out time),"mixed DLC batter");
        Assert(!round.FindBestOrderForRecipe(new Dish("fried",actual),mug,out id,out time),"wrong cooking step");
        VariantFixer.enabled=false;
        Assert(!round.FindBestOrderForRecipe(new Dish("baked",actual),mug,out id,out time),"delivery disabled");
        VariantFixer.enabled=true;
    }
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
        DeliveryTests();
        Console.WriteLine("HarmonyX fixture: " + assertions + " assertions passed");
    }
}
