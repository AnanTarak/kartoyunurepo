using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>Adds parts to a scene that exists, so that nothing in it has to be built again.</summary>
    static class SceneEdit
    {
        /// <summary>Opens the scene next to the current ones unless it is open already, and saves it if it changed.</summary>
        public static void InScene(string path, Func<Scene, bool> change)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var before = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene); // New objects go here.
            if (change(scene)) EditorSceneManager.SaveScene(scene);
            SceneManager.SetActiveScene(before);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        public static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<T>(true)).First(c => c != null);

        public static bool IsSet(Object target, string field) => new SerializedObject(target).FindProperty(field).objectReferenceValue != null;
    }
}
