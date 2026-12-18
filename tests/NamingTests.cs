using System;
using System.IO;
using OC2DIYLevelIngredientVariantFix;

internal static class NamingTests
{
    private static int Main(string[] args)
    {
        int total = 0, failed = 0;
        foreach (string raw in File.ReadAllLines(args[0]))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] p = line.Split('|');
            total++;
            string key = VariantNaming.Key(p[0]);
            string family = VariantNaming.Family(p[0]);
            if (key != p[1] || family != p[2])
            {
                failed++;
                Console.WriteLine("FAIL {0}: key={1} (want {2}) family={3} (want {4})", p[0], key, p[1], family, p[2]);
            }
        }
        foreach (string line in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(args[0]), "aliases.txt")))
        {
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] p = line.Split('|');
            total++;
            bool expected = p[2] == "1";
            if (FoodNames.Equivalent(p[0], p[1]) != expected || FoodNames.Equivalent(p[1], p[0]) != expected)
            {
                failed++;
                Console.WriteLine("FAIL alias: " + line);
            }
        }
        Console.WriteLine("C# naming tests: {0}/{1} passed", total - failed, total);
        return failed == 0 && total > 0 ? 0 : 1;
    }
}
