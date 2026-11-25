using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Tools → Loot → Set Up Test Loot (Loot_Build.md §7 step 5). Makes the first loot content and wires it:
// a Material category with Currency / Gem / Monster Part / Junk subtypes, a coin, four gems, and a material and a
// junk item per monster (1x1, placeholder icons);
// the shared Gem Table and one table per monster; a placeholder loot glow; a LootModule on each monster prefab
// with its table and XP; the coin as the Nature Spirit's currency. Anything that already exists is left as it
// is, so a rerun keeps your edits. Staging only: retire it once the loot work graduates.

namespace CrabSystem
{
    public static class LootSetupTool
    {
        private const string ItemFolder = "Assets/Database/Resources/ItemDatabase/Loot";
        private const string TypeFolder = "Assets/Database/Items/Data";
        private const string TableFolder = "Assets/Database/Items/Loot";
        private const string IconFolder = "Assets/Database/Items/Loot/Icons";
        private const string GlowPath = "Assets/Database/VFX/Loot/VFX_LootGlow_Placeholder.prefab";
        private const string MonsterFolder = "Assets/Database/Characters/Monsters";
        private const string ParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
        private const string Coin = "coin";
        private const string InteractableLayer = "Interactable";

        [MenuItem("Tools/Loot/Set Up Test Loot")]
        private static void Run()
        {
            Folder(ItemFolder);
            Folder(TableFolder);
            Folder(IconFolder);
            Folder(Path.GetDirectoryName(GlowPath).Replace('\\', '/'));

            ItemCategory material = Category();
            ItemSubType currency = SubType("currency", "Currency", material);
            ItemSubType gem = SubType("gem", "Gem", material);
            ItemSubType part = SubType("monster_part", "Monster Part", material);
            ItemSubType junk = SubType("junk", "Junk", material);

            Color silver = new Color(0.8f, 0.82f, 0.86f);
            Color slimeGreen = new Color(0.45f, 0.85f, 0.35f);
            Color rabbitTan = new Color(0.85f, 0.7f, 0.5f);
            Color batViolet = new Color(0.55f, 0.35f, 0.7f);
            Color ghostPale = new Color(0.75f, 0.9f, 1f);

            Item(Coin, "Coin", "A small silver coin.", currency, 1000, 1, silver, true);
            Item("sapphire", "Sapphire", "An uncut sapphire.", gem, 10, 25, new Color(0.2f, 0.4f, 0.95f), true);
            Item("emerald", "Emerald", "An uncut emerald.", gem, 10, 50, new Color(0.1f, 0.75f, 0.4f), true);
            Item("ruby", "Ruby", "An uncut ruby.", gem, 10, 100, new Color(0.9f, 0.15f, 0.2f), true);
            Item("diamond", "Diamond", "An uncut diamond.", gem, 10, 200, Color.white, true);

            Item("slime_goo", "Slime Goo", "Sticky. Smells of nothing.", part, 20, 2, slimeGreen, true);
            Item("slime_pebble", "Slimy Pebble", "It was in the slime. Now it's in your bag.", junk, 10, 1, slimeGreen, false);
            Item("slime_pet", "Slime Pet", "It follows you with its eyes.", part, 1, 500, slimeGreen, true);
            Item("rabbit_pelt", "Rabbit Pelt", "Soft, if a little bloody.", part, 20, 2, rabbitTan, true);
            Item("rabbit_foot", "Rabbit Foot", "Not lucky for the rabbit.", junk, 10, 1, rabbitTan, false);
            Item("bat_wing", "Bat Wing", "Leathery and thin.", part, 20, 3, batViolet, true);
            Item("bat_fang", "Chipped Fang", "Too small to be any use.", junk, 10, 1, batViolet, false);
            Item("ghost_essence", "Ghost Essence", "Cold to the touch.", part, 20, 5, ghostPale, true);
            Item("ghost_locket", "Tarnished Locket", "Empty. Whoever it held is gone.", junk, 10, 2, ghostPale, false);
            IdSources.Invalidate();

            LootTable gems = Table("LootTable_Gems", t =>
            {
                t.mainRolls = 1;
                t.main.Add(Entry(32, "sapphire"));
                t.main.Add(Entry(16, "emerald"));
                t.main.Add(Entry(8, "ruby"));
                t.main.Add(Entry(2, "diamond"));
            });
            LootTable slime = MonsterTable("LootTable_Slime", "slime_goo", "slime_pebble", 1, gems, 48, 3, 20, 4, t => t.tertiary.Add(Chance(500, "slime_pet")));
            LootTable rabbit = MonsterTable("LootTable_Rabbit", "rabbit_pelt", "rabbit_foot", 1, gems, 44, 2, 14, 4, null);
            LootTable bat = MonsterTable("LootTable_Bat", "bat_wing", "bat_fang", 1, gems, 48, 3, 8, 4, null);
            LootTable ghost = MonsterTable("LootTable_Ghost", "ghost_essence", "ghost_locket", 2, gems, 40, 4, 10, 6, null);

            GameObject glow = Glow();
            Wire("Slime", slime, 30, glow);
            Wire("Rabbit", rabbit, 25, glow);
            Wire("Bat", bat, 35, glow);
            Wire("Ghost", ghost, 50, glow);

            VendorCurrency();
            AssetDatabase.SaveAssets();
            Debug.Log("[Loot] Test loot set up: items, tables, loot glow, monster LootModules, coin currency.");
        }

        // Main out of 128: Nothing, coins, extra parts, junk (16, 1 in 8), the Gem Table.
        private const int JunkWeight = 16;

        private static LootTable MonsterTable(string name, string part, string junk, int rolls, LootTable gems, int nothing, int coinDice, int extraParts, int gemWeight, System.Action<LootTable> extra)
        {
            return Table(name, t =>
            {
                t.always.Add(new LootLine { itemId = part, quantity = Flat(1) });
                t.mainRolls = rolls;
                t.main.Add(new LootEntry { weight = nothing });
                t.main.Add(new LootEntry { weight = 128 - nothing - extraParts - JunkWeight - gemWeight, itemId = Coin, quantity = new LootQuantity { dice = coinDice, faces = 6, flat = 0 } });
                t.main.Add(new LootEntry { weight = extraParts, itemId = part, quantity = Flat(2) });
                t.main.Add(Entry(JunkWeight, junk));
                t.main.Add(new LootEntry { weight = gemWeight, subTable = gems });
                extra?.Invoke(t);
            });
        }

        private static LootEntry Entry(int weight, string itemId) => new LootEntry { weight = weight, itemId = itemId, quantity = Flat(1) };
        private static LootChance Chance(int oneIn, string itemId) => new LootChance { oneIn = oneIn, itemId = itemId, quantity = Flat(1) };
        private static LootQuantity Flat(int amount) => new LootQuantity { dice = 0, faces = 6, flat = amount };

        private static LootTable Table(string name, System.Action<LootTable> fill)
        {
            string path = $"{TableFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            if (existing != null) return existing;

            var table = ScriptableObject.CreateInstance<LootTable>();
            fill(table);
            AssetDatabase.CreateAsset(table, path);
            return table;
        }

        private static ItemCategory Category()
        {
            string path = $"{TypeFolder}/Catagories/Catagory_Material.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ItemCategory>(path);
            if (existing != null) return existing;

            var category = ScriptableObject.CreateInstance<ItemCategory>();
            category.categoryId = "material";
            category.displayName = "Material";
            category.description = "Loot, currency and crafting materials.";
            category.isStackable = true;
            AssetDatabase.CreateAsset(category, path);
            return category;
        }

        private static ItemSubType SubType(string id, string displayName, ItemCategory parent)
        {
            string path = $"{TypeFolder}/SubTypes/SubType_{displayName.Replace(" ", "")}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ItemSubType>(path);
            if (existing != null) return existing;

            var subType = ScriptableObject.CreateInstance<ItemSubType>();
            subType.subTypeId = id;
            subType.displayName = displayName;
            subType.parentCategory = parent;
            AssetDatabase.CreateAsset(subType, path);
            return subType;
        }

        private static void Item(string id, string displayName, string description, ItemSubType subType, int maxStack, int value, Color colour, bool disc)
        {
            string path = $"{ItemFolder}/Item_{displayName.Replace(" ", "")}.asset";
            if (AssetDatabase.LoadAssetAtPath<ItemDefinition>(path) != null) return;

            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.itemId = id;
            item.displayName = displayName;
            item.description = description;
            item.icon = Icon(id, colour, disc);
            item.gridWidth = 1;
            item.gridHeight = 1;
            item.category = subType.parentCategory;
            item.subType = subType;
            item.maxStackSize = maxStack;
            item.baseValue = value;
            item.tags = new List<string> { subType.subTypeId };
            AssetDatabase.CreateAsset(item, path);
        }

        // Placeholder icon until real art: a disc for materials, a dull square for junk, in the monster's colour.
        private static Sprite Icon(string id, Color colour, bool disc)
        {
            string path = $"{IconFolder}/Icon_{id}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            const int size = 64;
            Color fill = disc ? colour : Color.Lerp(colour, new Color(0.45f, 0.4f, 0.35f), 0.6f);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int i = 0; i < size * size; i++)
            {
                float dx = i % size - size * 0.5f + 0.5f;
                float dy = i / size - size * 0.5f + 0.5f;
                bool inside = disc ? dx * dx + dy * dy < 24f * 24f : Mathf.Abs(dx) < 18f && Mathf.Abs(dy) < 18f;
                texture.SetPixel(i % size, i / size, inside ? fill : Color.clear);
            }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // A small gold shimmer with a soft light, until the real effect is bought or made (VFX_Shopping_List §8).
        private static GameObject Glow()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GlowPath);
            if (existing != null) return existing;

            var root = new GameObject("VFX_LootGlow_Placeholder");
            var particles = root.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.startLifetime = 1.4f;
            main.startSpeed = 0.25f;
            main.startSize = 0.08f;
            main.startColor = new Color(1f, 0.85f, 0.45f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;

            var emission = particles.emission;
            emission.rateOverTime = 14f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterial);

            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.4f);
            light.range = 2f;
            light.intensity = 0.8f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, GlowPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Wire(string monster, LootTable table, int xp, GameObject glow)
        {
            string path = $"{MonsterFolder}/{monster}/{monster}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                Debug.LogError($"[Loot] No monster prefab at {path}.");
                return;
            }

            // The brain only finds modules under itself, so the module goes under the brain. An existing one is
            // moved there too (the first version of this tool put it on the root, where it never ran).
            var brain = root.GetComponentInChildren<ControllerBrain>(true);
            if (brain == null)
            {
                Debug.LogError($"[Loot] {monster} has no ControllerBrain.");
                PrefabUtility.UnloadPrefabContents(root);
                return;
            }

            LootModule module = root.GetComponentInChildren<LootModule>(true);
            if (module == null) module = NewModule(table, xp, glow);
            module.transform.SetParent(brain.transform, false);

            // The player only detects interaction triggers on Interactable; monsters inherit Base_PC's Player layer.
            // Base_PC's interaction is also single-use, which would shut a corpse after the first item taken.
            var interaction = brain.GetComponentInChildren<InteractionSystem>(true);
            if (interaction != null) Corpse(interaction);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void Corpse(InteractionSystem interaction)
        {
            interaction.gameObject.layer = LayerMask.NameToLayer(InteractableLayer);
            var serialized = new SerializedObject(interaction);
            serialized.FindProperty("canInteractMultipleTimes").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static LootModule NewModule(LootTable table, int xp, GameObject glow)
        {
            var module = new GameObject("Loot_Module").AddComponent<LootModule>();
            var serialized = new SerializedObject(module);
            serialized.FindProperty("table").objectReferenceValue = table;
            serialized.FindProperty("xp").intValue = xp;
            serialized.FindProperty("lootMarker").objectReferenceValue = glow;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return module;
        }

        // Only while it has no currency: once set, it's yours to change.
        private static void VendorCurrency()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:VendorDefinition"))
            {
                var vendor = AssetDatabase.LoadAssetAtPath<VendorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (vendor == null || vendor.vendorId != "nature_spirit" || !string.IsNullOrEmpty(vendor.currencyItemId)) continue;

                vendor.currencyItemId = Coin;
                EditorUtility.SetDirty(vendor);
            }
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
