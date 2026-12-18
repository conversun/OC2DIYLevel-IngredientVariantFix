# AGENTS.md

BepInEx 5 / Harmony plugin (C#) for Overcooked! 2 DIY levels, plus Python tools that model it offline. README is in Chinese with a short English section.

## Build & test (Windows only for C#)
- No `.csproj`/SDK: `build.ps1` calls the Windows-bundled `csc.exe` (`%WINDIR%\Microsoft.NET\Framework\v4.0.30319`) with `/nostdlib+` against the game's own `Overcooked2_Data\Managed` and `BepInEx\core` DLLs. It needs `-GameDir` of a real install; game assemblies are never committed.
- That compiler is **C# 5**: no `$"..."` interpolation, `?.`, `nameof`, expression-bodied members, `out var`, tuples, etc. Lambdas are fine. Every `*.cs` under `src/` is compiled automatically.
- Tests: `powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1` (naming tests in C# and Python). Add `-GameDir "<game>" [-Only <substring>]` to also build and run the full-level simulation (needs `pip install UnityPy`; the install must have `BepInEx/plugins/oc2diylevel/levels` and a `*RuntimeWLoader` plugin dir).
- On macOS/Linux only the Python half works: `python3 -X utf8 tools/simulate.py --names tests/name_cases.txt`.
- Outputs land in `bin/`, `obj/` (gitignored). `*.json` is gitignored too, so simulate/scan reports are never committed.

## Logic that exists twice — keep in sync
- `src/VariantNaming.cs` (`Key`/`Family`) ↔ `tools/simulate.py` (`key`/`family`). `tests/name_cases.txt` (`name|key|family`, empty family = base game) is checked against both; add cases there when changing name rules.
- `src/FoodNames.cs` is the runtime rule. Keep `simulate.py` `equivalent` in sync. `VariantNaming` and the Python expansion functions preserve the v0.4 comparison baseline.
- `VariantNaming.cs` must stay free of Unity/BepInEx types; the test exe compiles it alone with `tests/NamingTests.cs`.

## Plugin invariants
- Never mutate utensil lists or clone recipes. Cooker queries use model fallback and mixer checks scope leaf matching around DIYLevel's prefix.
- `AssemblyChecks` scopes ingredient leaf comparisons to DIY topping checks and failed plating, cooking, model and standard order lookups. Retry only the read-only `FindBestOrderForRecipe` after an exact miss across the queue. Never retry the delivery handler. Keep `FoodNames` stricter than the utensil name key. Exercise these paths in `tests/AssemblyChecksTests.cs` using HarmonyX. The Python utensil simulation does not run these checks.
- Active only in DIY levels via `OC2DIYLevel.PseudoPrefabManager.isInCustomLevel`. Clear identities and source diagnostics on scene change. Source checks are advisory only.

## Releases
- Update `Plugin.VERSION` in `src/Plugin.cs` and all three version attributes in `src/Properties/AssemblyInfo.cs`.
- OC2 MOD Manager installs the GitHub release asset named exactly `OC2DIYLevel-IngredientVariantFix.dll`, matched by plugin GUID `oc2.diylevel.ingredientvariantfix`. Users get it from the upstream entry `mods/mods-conversun.toml` in `CH3NGYZ/Overcooked-2-MOD-Manager-Repos`; local `oc2modmanager.toml` is only a custom-source copy. Renaming the DLL, GUID or repo needs an upstream PR.
