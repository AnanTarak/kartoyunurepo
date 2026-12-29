using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PatatesJoe.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// C: numbers and passive types on card and synergy assets. A field that is in the file already was set by an earlier run
    /// or by hand, also when it is 0 there, and is never written again. Only these lines go into the file: saving the asset
    /// would write every other field that is new since it was made as well.
    /// </summary>
    static partial class CombatTweaks
    {
        const string Units = "Assets/Cards/Units/", Synergies = "Assets/Cards/Synergies/";

        internal static void Install()
        {
            // The fryer has its type for long and only gets the share.
            Give(Units + "fritoz.asset", "passive", PassiveType.BoardWipeSelfDamage, PassiveType.BoardWipeSelfDamage, "selfDamageShare", 0.35f);
            Give(Units + "astronot.asset", "passive", PassiveType.None, PassiveType.ShieldAlliesOnTurnStart, "allyShield", 25);
            Give(Units + "vampir.asset", "passive", PassiveType.None, PassiveType.Lifesteal, "lifestealShare", 0.35f);
            Give(Synergies + "futuristik.asset", null, PassiveType.None, PassiveType.None, "shieldsAtOnce", true);
        }

        /// <summary>Sets the field, and the passive type with it if it is still the expected one. Without a parent it is a field of the asset itself.</summary>
        static void Give(string path, string parent, PassiveType expected, PassiveType type, string field, object value)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (asset == null)
            {
                Debug.LogWarning($"Mashed!: {path} yok, savaş ayarı atlandı.");
                return;
            }
            var lines = File.ReadAllText(path).Split('\n').ToList();
            string indent = parent == null ? "  " : "    ";
            if (lines.Any(l => l.StartsWith(indent + field + ":"))) return;

            var serialized = new SerializedObject(asset);
            string prefix = parent == null ? "" : parent + ".";
            if (parent != null && serialized.FindProperty(prefix + "type").intValue != (int)expected) return; // Someone chose another passive.

            if (EditorUtility.IsDirty(asset))
            {
                // Unsaved changes of the user: reading the file again would lose them, so this one joins them until they are saved.
                var property = serialized.FindProperty(prefix + field);
                if (parent == null ? property.boolValue : type == expected && property.floatValue > 0) return;
                AssetWriter.Set(asset, (prefix + field, value));
                if (parent != null) AssetWriter.Set(asset, (prefix + "type", type));
                EditorUtility.SetDirty(asset);
                return;
            }

            int at = parent == null ? lines.FindIndex(l => l.StartsWith("  tiers:")) : lines.FindIndex(l => l == "  " + parent + ":");
            if (at < 0) throw new InvalidOperationException($"{path} is not the YAML this was written for.");
            if (parent != null)
            {
                int typeLine = lines.FindIndex(at, l => l.StartsWith("    type:"));
                lines[typeLine] = "    type: " + (int)type;
                at = lines.FindIndex(at + 1, l => !l.StartsWith("    ")); // Behind the last field of the passive.
            }
            lines.Insert(at, $"{indent}{field}: {Yaml(value)}");
            File.WriteAllText(path, string.Join("\n", lines));
            AssetDatabase.ImportAsset(path);
        }

        static string Yaml(object value) => value is bool on ? on ? "1" : "0" : Convert.ToString(value, CultureInfo.InvariantCulture);
    }
}
