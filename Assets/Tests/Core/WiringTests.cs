using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.Core.Tests
{
    /// <summary>
    /// Opens every scene of the build list and every UI prefab, and names scripts that are gone and references whose target is
    /// gone. A field that was never filled is not among them. Reads only: the scenes are opened as previews, beside whatever is
    /// open in the editor, and never saved.
    /// </summary>
    public sealed class WiringTests
    {
        static readonly string[] UiPrefabFolders = { "Assets/Prefabs/UI", "Assets/Prefabs/Campaign", "Assets/Cards/Diyalog/Resources", "Assets/Resources" };

        static IEnumerable<string> Scenes => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path);

        static IEnumerable<string> Prefabs => AssetDatabase.FindAssets("t:Prefab", UiPrefabFolders.Where(AssetDatabase.IsValidFolder).ToArray())
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p);

        [TestCaseSource(nameof(Scenes))]
        public void SceneIsWired(string path)
        {
            Assert.IsTrue(File.Exists(path), "in the build list, but there is no such file");
            Assert.IsEmpty(FaultsOfScene(path));
        }

        [Test]
        public void UiPrefabsAreWired()
        {
            var paths = Prefabs.ToArray();
            Assert.IsNotEmpty(paths);
            var faults = new List<string>();
            foreach (string path in paths) faults.AddRange(FaultsOf(path));
            Assert.IsEmpty(faults);
        }

        /// <summary>Without this a check that sees nothing would pass as well.</summary>
        [Test]
        public void TheCheckSeesWhatIsBroken()
        {
            const string whole = "Assets/Scenes/Hub.unity", broken = "Assets/WiringTestTemporary.unity";
            string yaml = File.ReadAllText(whole);
            string script = AssetDatabase.AssetPathToGUID("Assets/Scripts/UI/Hub/OnlinePanel.cs");
            string font = AssetDatabase.AssetPathToGUID("Assets/Art/UI/Mashed.ttf");
            string map = Regex.Match(yaml, @"^  map: \{fileID: (\d+)\}", RegexOptions.Multiline).Groups[1].Value;
            StringAssert.Contains(script, yaml);
            StringAssert.Contains(font, yaml);
            Assert.IsNotEmpty(map);
            yaml = yaml.Replace(script, "0123456789abcdef0123456789abcde1").Replace(font, "0123456789abcdef0123456789abcde2").Replace($"  map: {{fileID: {map}}}", "  map: {fileID: 987654321}");
            try
            {
                File.WriteAllText(broken, yaml);
                AssetDatabase.ImportAsset(broken);
                // Unity itself reports this one, which fails the tests above as well.
                LogAssert.Expect(LogType.Error, new Regex("987654321.*doesn't exist"));
                var faults = FaultsOfScene(broken);
                Assert.IsTrue(faults.Any(f => f.Contains("script is missing")), "script");
                Assert.IsTrue(faults.Any(f => f.Contains("m_Font")), "asset");
                Assert.IsTrue(faults.Any(f => f.Contains("HubController.map ")), "object in the scene:\n" + string.Join("\n", faults));
            }
            finally
            {
                AssetDatabase.DeleteAsset(broken);
            }
        }

        // ---- The check ----

        static List<string> FaultsOfScene(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                return scene.GetRootGameObjects().SelectMany(root => Faults(path, root)).Distinct().ToList();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static List<string> FaultsOf(string prefab) => Faults(prefab, AssetDatabase.LoadAssetAtPath<GameObject>(prefab)).Distinct().ToList();

        static IEnumerable<string> Faults(string file, GameObject root)
        {
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
            {
                string where = $"{file}: {PathOf(part)}";
                if (PrefabUtility.IsPrefabAssetMissing(part.gameObject)) yield return $"{where}: its prefab is missing";
                foreach (var component in part.GetComponents<Component>())
                {
                    if (component == null)
                    {
                        yield return $"{where}: a script is missing";
                        continue;
                    }
                    using (var fields = new SerializedObject(component))
                    {
                        var field = fields.GetIterator();
                        while (field.Next(true))
                            if (field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue == null && IsMissing(field))
                                yield return $"{where}: {component.GetType().Name}.{field.propertyPath} points to something that is gone";
                    }
                }
            }
        }

        /// <summary>Empty and gone both read as null, but what is gone still has a number.</summary>
        static bool IsMissing(SerializedProperty field) => field.objectReferenceEntityIdValue != EntityId.None;

        static string PathOf(Transform part) => part.parent == null ? part.name : PathOf(part.parent) + "/" + part.name;
    }
}
