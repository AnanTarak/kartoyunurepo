using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The drawings and Blender models are connected to the right cards and stand the right way.</summary>
    public sealed class HandDrawnCardTests
    {
        static readonly string[] Units =
        {
            "patates_joe", "buyucu", "cyborg", "fritoz", "dinozor", "keskin_nisanci", "sevimli", "zombi",
            "canli_kalkan", "sovalye", "canli_bomba", "palyaco", "magara_adami", "korsan",
            "viking", "kovboy", "ciftci", "boksor"
        };

        [TestCaseSource(nameof(Units))]
        public void UnitUsesItsDrawingAndModel(string id)
        {
            var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset");
            Assert.AreEqual(id, card.Id);
            Assert.AreEqual($"Assets/Art/Cards/{id}.png", AssetDatabase.GetAssetPath(card.Artwork));

            var rig = card.Skin.baseRig;
            Assert.AreEqual(id, rig.name);
            Assert.IsNotNull(rig.GetComponent("PotatoRig"), "PotatoRig must be on the root.");
            Assert.AreEqual(Vector3.one, rig.transform.localScale);
            Assert.IsEmpty(card.Skin.accessories);
            AssertMaterials(rig);

            var bounds = rig.GetComponentInChildren<Renderer>().bounds;
            Assert.AreEqual(0, bounds.min.y, 0.06f, "Feet on the ground.");
            Assert.That(bounds.size.y, Is.InRange(0.9f, 1.9f));
        }

        [Test]
        public void FireballUsesItsDrawingAndModel()
        {
            var card = AssetDatabase.LoadAssetAtPath<SpellCardData>("Assets/Cards/Spells/alev_topu.asset");
            Assert.AreEqual("Assets/Art/Cards/alev_topu.png", AssetDatabase.GetAssetPath(card.Artwork));
            Assert.AreEqual("yanan_patates", card.ProjectilePrefab.name);
            AssertMaterials(card.ProjectilePrefab);
            Assert.Less(Part(card.ProjectilePrefab, "eye_white").z, -0.1f, "Face towards the camera.");
        }

        [Test]
        public void ModelsFaceForwardAndAreNotMirrored()
        {
            var wizard = AssetDatabase.LoadAssetAtPath<PotatoCardData>("Assets/Cards/Units/buyucu.asset").Skin.baseRig;
            Assert.Greater(Part(wizard, "eye_white").z, 0.2f, "Units face +Z.");
            // Seen from the front, +X is on the left, where the drawing has the staff.
            Assert.Greater(Part(wizard, "crystal_pink").x, 0.5f);
        }

        [Test]
        public void EveryUnitUsesTheToonShader()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:PotatoCardData", new[] { "Assets/Cards/Units" }))
            {
                var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid));
                var materials = card.Skin.accessories.Select(a => a.prefab).Append(card.Skin.baseRig)
                    .SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).ToList();
                if (card.Skin.bodyMaterial != null) materials.Add(card.Skin.bodyMaterial);
                foreach (var material in materials)
                    Assert.AreEqual("Toon/Toon", material.shader.name, $"{card.Id}: {material.name}");
            }
        }

        static Vector3 Part(GameObject prefab, string material)
        {
            var renderer = prefab.GetComponentInChildren<MeshRenderer>();
            int index = System.Array.FindIndex(renderer.sharedMaterials, m => m.name == material);
            var center = renderer.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(index).bounds.center;
            return renderer.transform.TransformPoint(center);
        }

        static void AssertMaterials(GameObject prefab)
        {
            var materials = prefab.GetComponentInChildren<Renderer>().sharedMaterials;
            Assert.IsTrue(materials.All(m => AssetDatabase.GetAssetPath(m).StartsWith("Assets/Art/Potatoes/Materials/")),
                "Every material must be remapped from the FBX.");
        }
    }
}
