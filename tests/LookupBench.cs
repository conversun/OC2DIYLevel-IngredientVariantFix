using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using OC2DIYLevelIngredientVariantFix;

// Run the same lookup fixture against each revision. This measures the patch
// and stand-in methods only, not Unity scene load time or native allocations.
class LookupBench {
    const int Count = 100000;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Measure(string label, IngredientAssembledNode node, bool expected) {
        for (int i=0; i<2000; i++)
            if (GameUtils.IsValidRecipe(node)!=expected) throw new Exception(label);
        var samples = new double[7];
        var watch = new Stopwatch();
        int before = GC.CollectionCount(0);
        for (int sample=0; sample<samples.Length; sample++) {
            watch.Restart();
            for (int i=0; i<Count; i++)
                if (GameUtils.IsValidRecipe(node)!=expected) throw new Exception(label);
            watch.Stop();
            samples[sample]=watch.Elapsed.TotalMilliseconds;
        }
        Array.Sort(samples);
        Console.WriteLine("{0}: median {1:F2} ms / {2} calls, Gen0 collections over all samples: {3}",
            label, samples[3], Count, GC.CollectionCount(0)-before);
    }

    static void Main() {
        new Harmony("oc2.bench").PatchAll(typeof(AssemblyChecks));
        VariantFixer.diy=true;
        Measure("exact", new IngredientAssembledNode("Cheese",18636), true);
        Measure("DLC", new IngredientAssembledNode("DLC07_Cheese",365536), true);
        Measure("unrelated", new IngredientAssembledNode("DLC07_Potato",109880), false);
    }
}
