using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using static PatatesJoe.EditorTools.BlenderImport;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Connects the Blender models (BlenderSource/build_potatoes.py) and the scanned drawings to the cards.
    /// Existing materials and prefabs are kept. A card changes only while it has its generated look, and never in its numbers.
    /// </summary>
    public static class HandDrawnPotatoes
    {
        const string Art = "Assets/Art/Potatoes/";
        const string Fireball = "alev_topu";

        /// <summary>Every unit with a drawing.</summary>
        static readonly string[] Units =
        {
            "patates_joe", "buyucu", "cyborg", "fritoz", "dinozor", "keskin_nisanci", "sevimli", "zombi",
            "canli_kalkan", "sovalye", "canli_bomba", "palyaco", "magara_adami", "korsan",
            "viking", "kovboy", "ciftci", "boksor", "ninja", "asci", "vampir", "frankenstein", "kurt_adam"
        };

        [MenuItem("Mashed!/3. Çizim Modellerini Kartlara Bağla", priority = 3)]
        public static void Connect()
        {
            var dinosaur = Dinosaur();
            var fireball = Load<SpellCardData>($"Assets/Cards/Spells/{Fireball}.asset");
            DressUnits();
            Illustrate(fireball);
            if (fireball.ProjectilePrefab == null || fireball.ProjectilePrefab.name == Fireball)
                AssetWriter.Set(fireball, ("projectilePrefab", FireballPrefab()));

            var deck = SampleCardGenerator.LoadDeck("PlayerDeck");
            if (!deck.Units.Contains(dinosaur))
                AssetWriter.Set(deck, ("units", deck.Units.Append(dinosaur).ToArray()));
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: birimler ve Alev Topu çizimlere bağlandı.");
        }

        /// <summary>Drawing and model for every listed unit that is in the project.</summary>
        internal static void DressUnits()
        {
            BlenderImport.CreateMaterials(Art, stylized: true);
            foreach (string id in Units)
            {
                var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset");
                if (card == null) continue; // The newest ones come with "Mashed! > 9".
                Illustrate(card);
                if (HasPlaceholderRig(card) && WorldArt.HasModel(Art, id))
                    AssetWriter.Set(card, ("skin.baseRig", UnitPrefab(id)), ("skin.bodyMaterial", null), ("skin.accessories", new Object[0]));
            }
            ConvertPlaceholders();
        }

        internal static bool HasPlaceholderRig(PotatoCardData card) =>
            card.Skin.baseRig == null || card.Skin.baseRig == PotatoPrefabs.BaseRig.gameObject;

        /// <summary>Swaps the generated picture for the drawing.</summary>
        internal static void Illustrate(CardData card)
        {
            if (card.Artwork == null || PotatoPrefabs.IsPortrait(card.Artwork)) AssetWriter.Set(card, ("artwork", Drawing(card.Id)));
        }

        static PotatoCardData Dinosaur() => AssetWriter.GetOrCreate("Assets/Cards/Units/dinozor.asset", () =>
        {
            var card = ScriptableObject.CreateInstance<PotatoCardData>();
            AssetWriter.Set(card, ("id", "dinozor"), ("displayName", "Dinozor Patates"), ("rarity", Rarity.Rare),
                ("description", "Kostümü korkunç, kendisi ürkek."), ("maxHp", 4), ("attack", 3));
            return card;
        });

        /// <summary>Units without a drawing keep their placeholder shapes but get the same shading and an ink line.</summary>
        static void ConvertPlaceholders()
        {
            var skins = AssetDatabase.FindAssets("t:PotatoCardData", new[] { "Assets/Cards/Units" })
                .Select(guid => Load<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid)).Skin).ToArray();
            var materials = skins.SelectMany(s => s.accessories.Select(a => a.prefab).Append(s.baseRig))
                .Where(prefab => prefab != null)
                .SelectMany(prefab => prefab.GetComponentsInChildren<Renderer>(true))
                .SelectMany(renderer => renderer.sharedMaterials)
                .Concat(skins.Select(s => s.bodyMaterial))
                .Where(m => m != null && m.shader.name == "Universal Render Pipeline/Lit" && m.color.a >= 1).Distinct().ToArray();
            foreach (var material in materials)
            {
                ToonMaterials.Apply(material, material.color, material.mainTexture, outline: 0.013f);
                StylizedMaterials.Move(material);
                Debug.Log("Mashed!: " + AssetDatabase.GetAssetPath(material));
            }
        }

        /// <summary>PotatoFigure animates the root, so the model sits in a child.</summary>
        static GameObject UnitPrefab(string id) =>
            AssetWriter.GetOrCreatePrefab($"Assets/Prefabs/Potatoes/{id}.prefab", () =>
            {
                var root = new GameObject(id);
                var model = Place(id, root.transform);
                AssetWriter.Set(root.AddComponent<PotatoRig>(), ("body", model.GetComponentInChildren<Renderer>()));
                return root;
            });

        /// <summary>Centred on its pivot and turned to the camera, so the face shows in flight.</summary>
        static GameObject FireballPrefab() =>
            AssetWriter.GetOrCreatePrefab("Assets/Prefabs/Projectiles/yanan_patates.prefab", () =>
            {
                var root = new GameObject("yanan_patates");
                var turn = new GameObject("Turn").transform;
                turn.SetParent(root.transform, false);
                turn.localRotation = Quaternion.Euler(-30, 180, 0);
                turn.localScale = Vector3.one * 0.8f;
                Place(Fireball, turn).transform.localPosition += Vector3.down * 0.6f;
                return root;
            });

        static GameObject Place(string id, Transform parent) =>
            (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Model(Art, id), parent);

        static Sprite Drawing(string id)
        {
            string path = $"Assets/Art/Cards/{id}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // Drawn at a fraction of its size on the card.
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }
            return Load<Sprite>(path);
        }
    }
}
