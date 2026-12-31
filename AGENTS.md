# AGENTS.md

BepInEx 5 / Harmony plugin (C#) for Overcooked! 2 DIY levels, plus Python tools that model it offline. README is in Chinese with a short English section.

## Build & test (Windows only for C#)
- No `.csproj`/SDK: `build.ps1` calls the Windows-bundled `csc.exe` (`%WINDIR%\Microsoft.NET\Framework\v4.0.30319`) with `/nostdlib+` against the game's own `Overcooked2_Data\Managed` and `BepInEx\core` DLLs. It needs `-GameDir` of a real install; game assemblies are never committed.
- That compiler is **C# 5**, for `src/` and `tests/` alike: no `$"..."` interpolation, `?.`, `nameof`, expression-bodied members, `out var`, tuples, etc. Lambdas are fine. Every `*.cs` under `src/` is compiled automatically.
- Tests: `powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1` runs only the naming tests (C# and Python). Add `-GameDir "<game>"` to also build the plugin, run the HarmonyX fixture and simulate every installed level (needs `pip install UnityPy`; the install must have `BepInEx/plugins/oc2diylevel/levels` and a `*RuntimeWLoader` plugin dir).
- `-Only <substring>` filters the simulation by `set/scene`; a filter that matches no scene with restricted utensils reports `SIMULATION FAILED`.
- Test executables use the desktop .NET Framework, not the game's `mscorlib`, so passing tests don't prove the plugin compiles. Only `build.ps1` does.
- On macOS/Linux only the Python half works: `python3 -X utf8 tools/simulate.py --names tests/name_cases.txt`. Say so when C# changes were not compiled.
- Outputs land in `bin/`, `obj/` (gitignored). `*.json` is gitignored too, so simulate/scan reports are never committed.

## Logic that exists twice — keep in sync
- Runtime rule: `src/FoodNames.cs` ↔ `equivalent` in `tools/simulate.py`. Cases go in `tests/aliases.txt` (`name|alternative|1 or 0`, checked in both directions).
- v0.4 comparison baseline, unused by the plugin at runtime: `src/VariantNaming.cs` (`Key`/`Family`) ↔ `key`/`family` in `simulate.py`, plus its list-expansion functions. Cases go in `tests/name_cases.txt` (`name|key|family`, empty family = base game). Don't change these to alter plugin behavior.
- Both case files are run by the C# and Python naming tests. `VariantNaming.cs` and `FoodNames.cs` must stay free of Unity/BepInEx types because that test exe compiles only them with `tests/NamingTests.cs`.

## HarmonyX fixture
- `tests/AssemblyChecksTests.cs` compiles the real `AssemblyChecks.cs`, `FoodNames.cs` and `SourceCheck.cs` against hand-written stand-ins for `Plugin`, `VariantFixer`, Unity and game types. If those sources use a new member or patch a new game method, add it to the stand-ins.
- `tests/benchmark.ps1 -GameDir "<game>"` compiles the same stand-ins against `src/` from the local `v0.4.0` tag, so keep them compatible with both. It leaves out `SourceCheck.cs`, so `AssemblyChecks.cs` must not reference it.
- The Python simulation covers utensil lists only, not plating, toppings, cooking checks or delivery. Exercise those in the fixture.

## Plugin invariants
- Never mutate utensil lists or clone recipes. Cooker queries use model fallback and mixer checks scope leaf matching around DIYLevel's prefix.
- `AssemblyChecks` scopes ingredient leaf comparisons to DIY topping checks and failed plating, cooking, model and standard order lookups. Retry only the read-only `FindBestOrderForRecipe` after an exact miss across the queue. Never retry the delivery handler. Keep `FoodNames` stricter than the utensil name key.
- Active only in DIY levels via `OC2DIYLevel.PseudoPrefabManager.isInCustomLevel`. Clear identities and source diagnostics on scene change. Source checks are advisory only.
- `Plugin.Awake` registers patch classes one by one with `PatchAll(typeof(...))`; a new patch class does nothing until it is added there.

## Releases
- Update `Plugin.VERSION` in `src/Plugin.cs` and all three version attributes in `src/Properties/AssemblyInfo.cs`. The README also hardcodes the version (release link, `... loaded` log line).
- OC2 MOD Manager installs the GitHub release asset named exactly `OC2DIYLevel-IngredientVariantFix.dll`, matched by plugin GUID `oc2.diylevel.ingredientvariantfix`. Users get it from the upstream entry `mods/mods-conversun.toml` in `CH3NGYZ/Overcooked-2-MOD-Manager-Repos`; local `oc2modmanager.toml` is only a custom-source copy. Renaming the DLL, GUID or repo needs an upstream PR.
