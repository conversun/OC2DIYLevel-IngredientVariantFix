using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using OC2DIYLevelIngredientVariantFix;

// Run production patches against stand-ins with the game's HarmonyX, outside Unity.
namespace OC2DIYLevelIngredientVariantFix {
    static class Plugin {
        public const string DIYLevelGUID = "fixture.diy";
        public static readonly Log Log = new Log();
        public static readonly Toggle CheckSources = new Toggle();
    }
    class Toggle { public bool Value = true; }
    class Log {
        public readonly System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
        public void LogInfo(string s){lines.Add(s); Console.WriteLine(s);}
        public void LogWarning(string s){throw new Exception(s);}
    }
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
namespace UnityEngine {
    public class Object {
        public static PickupItemSpawner[] crates;
        public static int scans;
        public static T[] FindObjectsOfType<T>() { scans++; return (T[])(object)crates; }
    }
    public class GameObject {
        public IngredientPropertiesComponent item;
        public WorkableItem work;
        public T GetComponent<T>() where T:class { return item as T ?? work as T; }
    }
}
public class PickupItemSpawner { public UnityEngine.GameObject m_itemPrefab; }
public class WorkableItem { public UnityEngine.GameObject m_nextPrefab; }
public class IngredientPropertiesComponent {
    private IngredientOrderNode m_ingredientOrderNode;
    public IngredientPropertiesComponent(IngredientOrderNode node){m_ingredientOrderNode=node;}
    public IngredientOrderNode Node { get { return m_ingredientOrderNode; } }
}
public class RecipeList { public class Entry { public OrderDefinitionNode m_order; } }
public class OrderDefinitionNode { public string name; }
public class CompositeOrderNode : OrderDefinitionNode { public OrderDefinitionNode[] m_composition; }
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
public class IngredientOrderNode : OrderDefinitionNode { public int m_uID; }
public class MixableContainer {
    public AssembledDefinitionNode allowed;
    public int calls;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool AllowItemPlacement(AssembledDefinitionNode item) { calls++; return allowed.Match(item); }
}
[HarmonyPatch(typeof(MixableContainer),"AllowItemPlacement")]
class OtherMixerPatch {
    [HarmonyPrefix]
    static bool Check(MixableContainer __instance,AssembledDefinitionNode __0,ref bool __result) {
        if (__0==null) throw new InvalidOperationException();
        __result=__instance.allowed.Match(__0);
        return false;
    }
}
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
    public static AssembledDefinitionNode expected=new IngredientAssembledNode("Cheese",18636);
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
    [MethodImpl(MethodImplOptions.NoInlining)]
    public RecipeList.Entry AddNewOrder(RecipeList.Entry entry){return entry;}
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
    public AssembledDefinitionNode existing;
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
#if !BENCHMARK
    static void MixerTests(){
        var egg=new IngredientAssembledNode("Egg",1);
        var other=new IngredientAssembledNode("DLC13_Egg",2);
        var mixer=new MixableContainer{allowed=egg};
        Assert(mixer.AllowItemPlacement(other),"base mixer");
        new Harmony(Plugin.DIYLevelGUID).PatchAll(typeof(OtherMixerPatch));
        mixer.calls=0;
        Assert(mixer.AllowItemPlacement(other) && mixer.calls==0,"DIY prefix can skip game");
        Assert(!mixer.AllowItemPlacement(new IngredientAssembledNode("DLC13_CookedEgg",3)),"processed form");
        VariantFixer.diy=false;
        Assert(!mixer.AllowItemPlacement(other),"normal mixer");
        VariantFixer.diy=true;
        try { mixer.AllowItemPlacement(null); throw new Exception("swallowed"); }
        catch(InvalidOperationException){}
        Assert(!egg.Match(other),"mixer exception cleanup");
        var required=new AssembledDefinitionNode[8];
        var actual=new AssembledDefinitionNode[8];
        for(int i=0;i<8;i++){
            required[i]=new IngredientAssembledNode("Item"+i,i+1);
            actual[i]=new IngredientAssembledNode((i%2==0?"DLC05_":"DLC13_")+"Item"+i,i+10);
        }
        mixer.allowed=new Dish("mixed",required);
        Assert(mixer.AllowItemPlacement(new Dish("mixed",actual)),"mixed families beyond 64 combinations");
        Assert(!mixer.AllowItemPlacement(new Dish("raw",actual)),"mixing stage");
        Assert(!mixer.allowed.Match(new Dish("mixed",actual)),"no matching outside checks");
        var round=new Round {plate=new PlatingStepData()};
        var mixture=new Dish("mixed",actual);
        GameUtils.expected=mixer.allowed;
        var pot=new OrderToPrefabLookup();
        Assert(pot.GetPrefabForNode(mixture)!=null,"mixed batter into pan");
        Assert(pot.GetPrefabForNode(new Dish("raw",actual))==null,"do not skip mixing");
        GameUtils.expected=new Dish("fried",mixer.allowed);
        var cooked=new Dish("fried",mixture);
        Assert(GameUtils.IsValidRecipe(cooked),"cook same mixture");
        Assert(GameUtils.GetOrderPlatingPrefab(cooked,round.plate)!=null,"plate same mixture");
        Assert(GameUtils.GetOrderPlatingPrefab(mixture,round.plate)==null,"reject uncooked batter");
        round.orders=new[]{GameUtils.expected};
        Assert(round.Deliver(cooked) && round.deliveries==1,"same mixture delivered once");
        Assert(!round.Deliver(mixture) && round.deliveries==1,"raw mixture not delivered");
        Assert(!GameUtils.expected.Match(cooked),"no scope after full flow");
        Assert(!FoodNames.Equivalent("DLC03_Egg","EggSO") && !FoodNames.Equivalent("DLC03_Egg","Eggs") &&
               !FoodNames.Equivalent("DLC03_","") && !FoodNames.Equivalent(null,"Egg"),"no fuzzy aliases");
        var renamed=new IngredientOrderNode{name="DLC05_Egg",m_uID=5};
        Assert(AssemblyChecks.Identity(renamed).Food=="Egg","cached identity");
        renamed.name="DLC05_Flour";
        AssemblyChecks.Reset();
        Assert(AssemblyChecks.Identity(renamed).Food=="Flour","identity reset");
    }
    static void AuditTests(){
        var round=new Round();
        var egg=new IngredientOrderNode{name="Egg",m_uID=1};
        var item=new IngredientOrderNode{name="DLC05_Egg",m_uID=2};
        var absent=new IngredientOrderNode{name="Orange",m_uID=3};
        var recipe=new RecipeList.Entry{m_order=new CompositeOrderNode{name="Custard",
            m_composition=new OrderDefinitionNode[]{egg,absent}}};
        var prep=new UnityEngine.GameObject{item=new IngredientPropertiesComponent(item)};
        var crate=new UnityEngine.GameObject{work=new WorkableItem{m_nextPrefab=prep}};
        UnityEngine.Object.crates=new[]{new PickupItemSpawner{m_itemPrefab=crate}};
        int before=Plugin.Log.lines.Count;
        Plugin.CheckSources.Value=false;
        round.AddNewOrder(recipe);
        Plugin.CheckSources.Value=true;
        VariantFixer.diy=false;
        round.AddNewOrder(recipe);
        Assert(UnityEngine.Object.scans==0,"inactive audit");
        VariantFixer.diy=true;
        Assert(round.AddNewOrder(recipe)==recipe,"unchanged order");
        round.AddNewOrder(recipe);
        Assert(UnityEngine.Object.scans==1 && Plugin.Log.lines.Count==before+1,"scan and log once");
        Assert(Plugin.Log.lines[before].Contains("Egg <- DLC05_Egg") &&
               Plugin.Log.lines[before].Contains("Orange (source unknown)"),"distinguish variant from unknown");
        SourceCheck.Reset();
        AssemblyChecks.Reset();
        UnityEngine.Object.crates=new[]{new PickupItemSpawner{m_itemPrefab=prep},
            new PickupItemSpawner{m_itemPrefab=new UnityEngine.GameObject{item=new IngredientPropertiesComponent(egg)}}};
        round.AddNewOrder(new RecipeList.Entry{m_order=egg});
        Assert(UnityEngine.Object.scans==2 && Plugin.Log.lines.Count==before+1,"scene reset and exact source wins");
    }
    static void Main(){
        var harmony=new Harmony("oc2.variant.tests");
        harmony.PatchAll(typeof(AssemblyChecks));
        harmony.PatchAll(typeof(MixerChecks));
        harmony.PatchAll(typeof(SourceCheck));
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
        MixerTests();
        AuditTests();
        Console.WriteLine("HarmonyX fixture: " + assertions + " assertions passed");
    }
#endif
}
