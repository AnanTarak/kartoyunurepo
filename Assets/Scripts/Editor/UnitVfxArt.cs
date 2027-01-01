using System;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using static PatatesJoe.EditorTools.WorldArt;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// One <see cref="UnitVfx"/> per unit, so that every potato attacks, dies and shows its passive in its own way.
    /// Creates only what is missing and puts it only into cards whose VFX field is empty.
    /// </summary>
    static class UnitVfxArt
    {
        const string Folder = "Assets/Cards/UnitVfx/";

        sealed class Look
        {
            public AttackStyle Attack = AttackStyle.Strike;
            public int Hits = 1;
            public Func<GameObject> Launch, Hit, FlightFx, DeathFx, Passive, PassiveTarget;
            public float HitScale = 1, Shake = 0.07f, HitStop = 0.05f;
            public string Projectile;
            public float FlightTime = 0.5f, Arc = 1.2f, Spin, Width = 0.22f;
            public Vector3 Axis = Vector3.right;
            public Gradient Trail = Fade("FFFFFF", "DDDDDD");
            public string Line = "FFFFFF", PassiveLine = "FFFFFF";
            public float LineWidth = 0.1f, Jitter, PassiveWidth, PassiveJitter;
            public DeathStyle Death = DeathStyle.Fall;
        }

        /// <summary>Returns how many cards got their effects.</summary>
        public static int FillEmptyCardFields()
        {
            int filled = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:PotatoCardData"))
            {
                var card = BlenderImport.Load<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid));
                var look = LookFor(card.Id);
                if (look == null) continue; // Your own units: assign one in the Inspector, or let the library decide.
                var vfx = Asset(card.Id, look);
                var serialized = new SerializedObject(card);
                var field = serialized.FindProperty("vfx");
                if (field.objectReferenceValue != null) continue;
                field.objectReferenceValue = vfx;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(card);
                filled++;
            }
            return filled;
        }

        /// <summary>
        /// Dodge, full moon, team shield and lifesteal came later: gives the effects of their units a picture for the passive, and the library an entry
        /// for each, where there is none yet.
        /// </summary>
        internal static void FillEmptyPassives()
        {
            foreach (var (passive, id) in new[] { (PassiveType.Dodge, "ninja"), (PassiveType.FullMoon, "kurt_adam"),
                (PassiveType.ShieldAlliesOnTurnStart, "astronot"), (PassiveType.Lifesteal, "vampir") })
            {
                var look = LookFor(id);
                var vfx = Asset(id, look);
                if (vfx.PassiveEffect == null)
                {
                    AssetWriter.Set(vfx, ("passiveEffect", look.Passive()));
                    // Without a picture there was no use for a line either.
                    if (vfx.PassiveLineWidth <= 0 && look.PassiveWidth > 0)
                    {
                        AssetWriter.Set(vfx, ("passiveLineWidth", look.PassiveWidth), ("passiveLineJitter", look.PassiveJitter));
                        var line = new SerializedObject(vfx);
                        line.FindProperty("passiveLineColor").colorValue = PotatoPrefabs.Hex(look.PassiveLine);
                        line.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                if (vfx.PassiveTargetEffect == null) AssetWriter.Set(vfx, ("passiveTargetEffect", look.PassiveTarget()));

                var library = new SerializedObject(Library);
                var list = library.FindProperty("byPassive");
                bool known = Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).FindPropertyRelative("passive").intValue == (int)passive);
                if (known) continue;
                list.arraySize++;
                var entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                entry.FindPropertyRelative("passive").intValue = (int)passive;
                entry.FindPropertyRelative("vfx").objectReferenceValue = vfx;
                library.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static UnitVfxLibrary Library => AssetWriter.GetOrCreate(Folder + "_Kutuphane.asset", () =>
        {
            var library = ScriptableObject.CreateInstance<UnitVfxLibrary>();
            var serialized = new SerializedObject(library);
            serialized.FindProperty("defaultVfx").objectReferenceValue = Asset("_varsayilan", new Look { Hit = Stars, DeathFx = Dust });
            var entries = new[]
            {
                (PassiveType.ReviveLightningChance, "buyucu"), (PassiveType.BoardWipeSelfDamage, "fritoz"),
                (PassiveType.InterceptProjectile, "keskin_nisanci"), (PassiveType.MindControlOnKill, "sevimli"),
                (PassiveType.GuardPlayer, "canli_kalkan"), (PassiveType.ExplodeAlliesOnDeath, "canli_bomba"),
                (PassiveType.Dodge, "ninja"), (PassiveType.FullMoon, "kurt_adam"),
                (PassiveType.ShieldAlliesOnTurnStart, "astronot"), (PassiveType.Lifesteal, "vampir")
            };
            var list = serialized.FindProperty("byPassive");
            list.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("passive").intValue = (int)entries[i].Item1;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("vfx").objectReferenceValue = Asset(entries[i].Item2, LookFor(entries[i].Item2));
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return library;
        });

        static UnitVfx Asset(string id, Look look) => AssetWriter.GetOrCreate($"{Folder}{id}.asset", () =>
        {
            var vfx = ScriptableObject.CreateInstance<UnitVfx>();
            AssetWriter.Set(vfx,
                ("attackStyle", look.Attack), ("hits", look.Hits), ("launchEffect", look.Launch?.Invoke()), ("hitEffect", look.Hit?.Invoke()),
                ("hitScale", look.HitScale * 1.25f), ("shake", look.Shake), ("hitStop", look.HitStop),
                ("projectile", look.Projectile == null ? null : BlenderImport.Load<GameObject>($"{Art}Models/{look.Projectile}.fbx")),
                ("flightTime", look.FlightTime), ("arcHeight", look.Arc), ("spin", look.Spin), ("trailWidth", look.Width),
                ("flightEffect", look.FlightFx?.Invoke()), ("lineWidth", look.LineWidth), ("lineJitter", look.Jitter),
                ("deathStyle", look.Death), ("deathEffect", look.DeathFx?.Invoke()),
                ("passiveEffect", look.Passive?.Invoke()), ("passiveTargetEffect", look.PassiveTarget?.Invoke()),
                ("passiveLineWidth", look.PassiveWidth), ("passiveLineJitter", look.PassiveJitter));
            var serialized = new SerializedObject(vfx);
            serialized.FindProperty("spinAxis").vector3Value = look.Axis;
            serialized.FindProperty("trailColor").gradientValue = look.Trail;
            serialized.FindProperty("lineColor").colorValue = PotatoPrefabs.Hex(look.Line);
            serialized.FindProperty("passiveLineColor").colorValue = PotatoPrefabs.Hex(look.PassiveLine);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return vfx;
        });

        static Look LookFor(string id)
        {
            switch (id)
            {
                // ---- Units with passives ----
                case "buyucu": // Lightning from the staff; a bolt from the sky brings him back.
                    return new Look
                    {
                        Attack = AttackStyle.Shoot, Line = "9A7BFF", LineWidth = 0.2f, Jitter = 0.45f, Launch = MagicGlow, Hit = MagicHit, Shake = 0.1f, HitStop = 0.06f,
                        Death = DeathStyle.Vanish, DeathFx = MagicHit, Passive = MagicGlow, PassiveTarget = Lightning, PassiveLine = "CFE4FF", PassiveWidth = 0.5f, PassiveJitter = 0.7f
                    };
                case "fritoz": // Throws hot oil. Its passive floods every slot with it.
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_yag", FlightTime = 0.55f, Arc = 1.6f, Trail = Fade("FFF0A0", "F2B52B", "C97F12"), Width = 0.3f,
                        FlightFx = () => StreamPrefab("OilStream", "F2B52B", Drop, 0.08f, 1.2f), Hit = OilSplash, Shake = 0.1f,
                        Death = DeathStyle.Burst, DeathFx = OilBoom, Passive = OilBoom, PassiveTarget = OilSplash
                    };
                case "keskin_nisanci": // One clean shot, also at spells in the air.
                    return new Look
                    {
                        Attack = AttackStyle.Shoot, Line = "FFF3B0", LineWidth = 0.09f, Launch = Muzzle, Hit = BulletHit, Shake = 0.12f, HitStop = 0.08f,
                        DeathFx = Dust, Passive = Muzzle, PassiveTarget = BulletHit, PassiveLine = "FFE27A", PassiveWidth = 0.12f
                    };
                case "sevimli": // Blows hearts; the victim is pulled over by a pink beam.
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_kalp", FlightTime = 0.6f, Arc = 1.3f, Trail = Fade("FFC4E0", "FF6FA8", "B45CFF"), Width = 0.3f,
                        Launch = HeartPuff, Hit = HeartPuff, Shake = 0.04f, Death = DeathStyle.Vanish, DeathFx = HeartPuff,
                        Passive = HeartPuff, PassiveTarget = Charm, PassiveLine = "E07BFF", PassiveWidth = 0.34f, PassiveJitter = 0.16f
                    };
                case "canli_kalkan": // Throws its whole weight; the shield flashes when it guards.
                    return new Look
                    {
                        Attack = AttackStyle.Slam, Hit = ShieldHit, HitScale = 1.1f, Shake = 0.14f, HitStop = 0.08f,
                        DeathFx = SteelSparks, Passive = ShieldFlash
                    };
                case "canli_bomba": // Throws dynamite, and goes off itself when it dies.
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_bomba", FlightTime = 0.6f, Arc = 1.8f, Spin = 620, Trail = Fade("FFE27A", "8A8078", "4A423C"),
                        Hit = SmallBlast, Shake = 0.16f, HitStop = 0.08f, Death = DeathStyle.Burst, DeathFx = BigBlast,
                        Passive = BigBlast, PassiveTarget = SmallBlast, PassiveLine = "FF9A2A", PassiveWidth = 0.3f, PassiveJitter = 0.2f
                    };

                // ---- The four themed ones ----
                case "viking": // A spinning axe, heavy hit.
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_balta", FlightTime = 0.55f, Arc = 1.1f, Spin = 1300, Trail = Fade("FFFFFF", "B9C7D6", "6F8296"), Width = 0.34f,
                        Hit = AxeHit, HitScale = 1.15f, Shake = 0.15f, HitStop = 0.09f, Death = DeathStyle.FlyOff, DeathFx = SteelSparks
                    };
                case "kovboy": // Two quick shots.
                    return new Look
                    {
                        Attack = AttackStyle.Shoot, Hits = 2, Line = "FFD27A", LineWidth = 0.08f, Launch = Muzzle, Hit = BulletHit, HitScale = 0.8f, Shake = 0.09f,
                        DeathFx = Dust
                    };
                case "ciftci": // Hurls the pitchfork; straw everywhere.
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_dirgen", FlightTime = 0.42f, Arc = 0.5f, Trail = Fade("FFF0B0", "E0B84A", "B98A2A"), Width = 0.18f,
                        Launch = Straw, Hit = StrawHit, Shake = 0.09f, DeathFx = Straw
                    };
                case "boksor": // Left, right, hook.
                    return new Look { Hits = 3, Hit = Punch, HitScale = 0.95f, Shake = 0.12f, HitStop = 0.09f, Death = DeathStyle.FlyOff, DeathFx = Stars };

                // ---- Plain fighters ----
                case "patates_joe": return new Look { Hit = Stars, HitScale = 1.1f, DeathFx = Dust };
                case "zombi": return new Look { Hit = Goo, Death = DeathStyle.Melt, DeathFx = Goo };
                case "sovalye": return new Look { Hit = SteelSlash, Shake = 0.09f, HitStop = 0.06f, DeathFx = SteelSparks };
                case "cyborg":
                    return new Look { Attack = AttackStyle.Beam, Line = "FF3B2A", LineWidth = 0.22f, Launch = LaserGlow, Hit = LaserHit, Shake = 0.07f, Death = DeathStyle.Burst, DeathFx = LaserHit };
                case "palyaco":
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_pasta", FlightTime = 0.55f, Arc = 1.7f, Spin = 200, Axis = Vector3.forward, Trail = Fade("FFF6E0", "FFC4D8"),
                        Hit = Cream, Shake = 0.04f, Death = DeathStyle.Burst, DeathFx = Confetti
                    };
                case "magara_adami": return new Look { Attack = AttackStyle.Slam, Hit = Rocks, HitScale = 1.1f, Shake = 0.17f, HitStop = 0.09f, DeathFx = Dust };
                case "dinozor": return new Look { Attack = AttackStyle.Slam, Hit = ClawHit, Shake = 0.13f, HitStop = 0.07f, DeathFx = Dust };
                case "korsan":
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_gulle", FlightTime = 0.5f, Arc = 1.2f, Trail = Fade("9A9088", "6A625C", "3A3430"), Width = 0.3f,
                        Launch = CannonSmoke, Hit = SmallBlast, HitScale = 0.8f, Shake = 0.13f, HitStop = 0.06f, DeathFx = CannonSmoke
                    };
                case "asci":
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Projectile = "shot_tava", FlightTime = 0.5f, Arc = 1.2f, Spin = 1000, Axis = Vector3.up, Trail = Fade("FFFFFF", "C9C4BC"),
                        Hit = SteelSparks, Shake = 0.09f, DeathFx = CannonSmoke
                    };
                case "astronot": // At the start of a turn it links its shield to everybody on its side.
                    return new Look
                    {
                        Attack = AttackStyle.Shoot, Line = "5AF0E0", LineWidth = 0.17f, Launch = PlasmaGlow, Hit = PlasmaHit, Death = DeathStyle.FlyOff, DeathFx = PlasmaHit,
                        Passive = ShieldPulse, PassiveTarget = ShieldLink, PassiveLine = "8CF6FF", PassiveWidth = 0.13f, PassiveJitter = 0.05f
                    };
                case "ninja":
                    return new Look
                    {
                        Attack = AttackStyle.Throw, Hits = 3, Projectile = "shot_shuriken", FlightTime = 0.22f, Arc = 0.15f, Spin = 2200, Axis = Vector3.up, Trail = Fade("E8ECF2", "7C8794"), Width = 0.12f,
                        Hit = SteelSlash, HitScale = 0.75f, Shake = 0.06f, Death = DeathStyle.Vanish, DeathFx = CannonSmoke,
                        Passive = () => Ink("InkSmoke", 22, 1), PassiveTarget = () => Ink("InkPuff", 9, 0.6f)
                    };
                case "vampir": // Swoops down in a cloud of bats, bites, and life rises out of the wound.
                    return new Look
                    {
                        Attack = AttackStyle.Slam, Launch = Bats, Hit = Bite, Shake = 0.1f, HitStop = 0.08f, Death = DeathStyle.Vanish, DeathFx = Bats,
                        Passive = BloodDrink, PassiveTarget = BloodDrawn, PassiveLine = "E8283C", PassiveWidth = 0.26f, PassiveJitter = 0.16f
                    };
                case "frankenstein": // The bolts spark, then all his weight comes down.
                    return new Look { Attack = AttackStyle.Slam, Launch = BoltSparks, Hit = Volt, HitScale = 1.1f, Shake = 0.19f, HitStop = 0.1f, Death = DeathStyle.Burst, DeathFx = Volt };
                case "kurt_adam": // Left paw, right paw.
                    return new Look { Hits = 2, Launch = Fur, Hit = WolfClaw, HitScale = 1.05f, Shake = 0.13f, HitStop = 0.08f, Death = DeathStyle.FlyOff, DeathFx = Fur, Passive = MoonHowl, PassiveTarget = MoonTouch };
                default: return null;
            }
        }

        // ---- Shapes. -1..1, negative inside. ----

        static Material Slash => Shape("slash", 0.7f, (x, y) =>
            Mathf.Max(Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + y * y) - 1.05f, 0.88f - Mathf.Sqrt((x + 0.85f) * (x + 0.85f) + y * y * 0.86f)));
        /// <summary>A square on its tip with a circle on each upper side.</summary>
        static Material Heart => Shape("heart", 0.15f, (x, y) =>
        {
            x = Mathf.Abs(x);
            float square = (x + Mathf.Abs(y + 0.1f) - 0.8f) * 0.7071f;
            return Mathf.Min(square, Circle(x - 0.4f, y - 0.3f, 0.566f));
        });
        static Material Spark => Shape("spark", 0.9f, (x, y) => Mathf.Abs(x) - 0.2f * Mathf.Clamp01(1 - Mathf.Abs(y)));
        static Material Stalk => Shape("stalk", 0, (x, y) => Mathf.Max(Mathf.Abs(x + 0.1f * y * y) - 0.11f, Mathf.Abs(y) - 0.9f));
        static Material Bat => Shape("bat", 0, (x, y) =>
        {
            x = Mathf.Abs(x);
            // Wings: an arched top, and scallops cut out of the bottom.
            float wing = Mathf.Max(y - 0.42f + 0.75f * (x - 0.55f) * (x - 0.55f), Mathf.Max(x - 0.8f - 0.55f * y, -y - 0.32f)); // Swept back to a point.
            foreach (float at in new[] { 0.32f, 0.66f }) wing = Mathf.Max(wing, -Circle(x - at, y + 0.36f - at * 0.2f, 0.2f));
            float ears = Mathf.Max(Mathf.Abs(x - 0.13f) - 0.45f * Mathf.Clamp01(0.62f - y) + 0.02f, Mathf.Abs(y - 0.4f) - 0.2f);
            return Mathf.Min(wing, Mathf.Min(ears, Mathf.Sqrt(x * x * 1.7f + y * y) - 0.38f));
        });
        static Material Bolt => Shape("bolt", 0.75f, (x, y) =>
        {
            float middle = y > 0.12f ? (y - 0.12f) * 0.45f - 0.22f : y < -0.12f ? (y + 0.12f) * 0.45f + 0.22f : -1.8f * y;
            return Mathf.Max(Mathf.Abs(x - middle) - 0.24f * Mathf.Clamp01((y + 1.05f) * 0.9f), Mathf.Abs(y) - 0.93f);
        });

        // ---- Effects ----

        static GameObject Stars() => ImpactPrefab("HitStars", "FFC83A", "FFF3B0", Star, 0.75f);
        static GameObject Goo() => ImpactPrefab("HitGoo", "7FA63A", "C4E07A", Drop, 0.8f, gravity: 1.6f);
        static GameObject Punch() => ImpactPrefab("HitPunch", "F2473A", "FFF0D0", Star, 0.95f, gravity: 0.2f);
        static GameObject SteelSparks() => ImpactPrefab("SteelSparks", "D8E2EC", "FFE9A8", Spark, 0.85f, gravity: 1);
        static GameObject BulletHit() => ImpactPrefab("HitBullet", "FFB53A", "FFF6D0", Spark, 0.75f, gravity: 0.8f);
        static GameObject LaserHit() => ImpactPrefab("HitLaser", "FF3B2A", "FFC0A0", Spark, 0.85f, gravity: 0.3f);
        static GameObject PlasmaHit() => ImpactPrefab("HitPlasma", "3AD8D0", "D8FFF8", Puff, 0.8f, gravity: -0.2f);
        static GameObject MagicHit() => ImpactPrefab("HitMagic", "8A6BFF", "D8CCFF", Star, 1, gravity: -0.3f);
        static GameObject Lightning() => ImpactPrefab("LightningStrike", "8FB8FF", "FFFFFF", Spark, 1.7f, gravity: 0.6f, smoke: true);
        static GameObject OilSplash() => ImpactPrefab("OilSplash", "F2B52B", "FFF0A0", Drop, 1.05f, gravity: 2);
        static GameObject OilBoom() => ImpactPrefab("OilBoom", "F2A01F", "FFE27A", Drop, 2, gravity: 1.7f, smoke: true);
        static GameObject HeartPuff() => ImpactPrefab("HeartPuff", "FF6FA8", "FFC4E0", Heart, 0.85f, gravity: -0.5f);
        static GameObject Charm() => ImpactPrefab("Charm", "C95CFF", "FFB0E8", Heart, 1.5f, gravity: -0.7f);
        static GameObject SmallBlast() => ImpactPrefab("SmallBlast", "FF8A2A", "FFE27A", Flame, 1.05f, smoke: true);
        static GameObject BigBlast() => ImpactPrefab("BigBlast", "FF7A1F", "FFF0A0", Flame, 2.1f, smoke: true);
        static GameObject Rocks() => ImpactPrefab("HitRocks", "8A7A68", "C9B89C", Grain, 1.05f, gravity: 1.8f, smoke: true);
        static GameObject StrawHit() => ImpactPrefab("HitStraw", "E0B84A", "FFF0B0", Stalk, 1.15f, gravity: 0.8f);
        static GameObject Cream() => ImpactPrefab("HitCream", "FFF6E0", "FFFFFF", Puff, 0.95f, gravity: 1.5f);

        static GameObject Volt() => ImpactPrefab("HitVolt", "5FD02E", "E6FFC4", Bolt, 1.3f, gravity: 0.3f, smoke: true);

        static GameObject SteelSlash() => Cuts("HitSlash", "E8F2FF", "9FC4F2", 2);
        static GameObject AxeHit() => Cuts("HitAxe", "FFE9C0", "FF6A3A", 2, 1.35f);
        static GameObject ClawHit() => Cuts("HitClaw", "F4FFD8", "7FC24A", 3, 1.2f);

        static GameObject WolfClaw() => Cuts("HitWolf", "FFF1DC", "C2502A", 3, 1.3f);

        static GameObject Muzzle() => Puffs("Muzzle", "FFF0B0", "FFA82A", Star, 5, 0.55f, smoke: true);
        static GameObject MagicGlow() => Puffs("MagicGlow", "D8CCFF", "7A5CFF", Star, 12, 0.6f);
        static GameObject LaserGlow() => Puffs("LaserGlow", "FFD0C0", "FF3B2A", Spark, 8, 0.5f);
        static GameObject PlasmaGlow() => Puffs("PlasmaGlow", "E0FFFA", "3AD8D0", Puff, 7, 0.5f);
        static GameObject Straw() => Puffs("Straw", "FFF0B0", "D8A83A", Stalk, 14, 0.4f, gravity: 0.7f);
        static GameObject Dust() => Puffs("Dust", "D9C8A8", "A8906A", Puff, 12, 0, gravity: -0.05f);
        static GameObject CannonSmoke() => Puffs("CannonSmoke", "E0DAD2", "7A726A", Puff, 14, 0.4f, gravity: -0.1f);

        static GameObject Fur() => Puffs("Fur", "C98B58", "6B3F22", Stalk, 18, 0, gravity: 0.5f);

        static GameObject ShieldPulse() => AssetWriter.GetOrCreatePrefab(Effects + "ShieldPulse.prefab", () => Shield("ShieldPulse", 3.4f, "E0FFFC", "3AD8E8"));
        static GameObject ShieldLink() => Puffs("ShieldLink", "E0FFFC", "5AC8FF", Spark, 9, 0.6f, gravity: -0.3f);
        static GameObject BloodDrink() => Puffs("BloodDrink", "FF7A86", "C4122C", Drop, 14, 0.7f, gravity: -0.5f);
        static GameObject BloodDrawn() => Puffs("BloodDrawn", "FF5A6A", "9A0E22", Drop, 9, 0.35f, gravity: 0.5f);

        static GameObject MoonHowl() => Puffs("MoonHowl", "FFFFFF", "7FA8F2", Grain, 24, 1, gravity: -0.3f);
        static GameObject MoonTouch() => ImpactPrefab("MoonTouch", "7FA8F2", "F2F8FF", Star, 0.95f, gravity: -0.4f);

        /// <summary>The ninja's smoke: blots of ink that roll out and thin away, torn leaves, and stars of steel that miss.</summary>
        static GameObject Ink(string name, int count, float size) => AssetWriter.GetOrCreatePrefab($"{Effects}{name}.prefab", () =>
        {
            var root = new GameObject(name);
            var pale = Layer(root.transform, "Pale", Puff, 0.6f, 1, 0.5f, 1.9f, 0.9f * size, 1.4f * size, PotatoPrefabs.Hex("8D8AA3"), PotatoPrefabs.Hex("C9C6D6"));
            Once(pale, count / 2, -0.12f);
            var ink = Layer(root.transform, "Ink", Puff, 0.5f, 0.9f, 0.3f, 1.8f, 0.75f * size, 1.35f * size, PotatoPrefabs.Hex("14121C"), PotatoPrefabs.Hex("3A3550"));
            Once(ink, count, -0.08f);
            var leaves = Layer(root.transform, "Leaves", Leaf, 0.5f, 1, 1.4f, 3.4f, 0.13f * size, 0.27f * size, PotatoPrefabs.Hex("4F7F2C"), PotatoPrefabs.Hex("A6CE58"));
            Once(leaves, count / 2, 0.45f);
            var steel = Layer(root.transform, "Steel", Star, 0.25f, 0.4f, 4, 6.5f, 0.24f, 0.32f, PotatoPrefabs.Hex("C9D4E2"), Color.white);
            Once(steel, Mathf.RoundToInt(4 * size), 0);
            foreach (var part in new[] { pale, ink, leaves, steel }) Spin(part);
            foreach (var part in new[] { pale, ink })
            {
                var shape = part.shape;
                shape.radius = 0.4f * size;
                Colors(part, Fade("FFFFFF", "FFFFFF"));
            }
            ink.GetComponent<ParticleSystemRenderer>().sortingFudge = -1; // In front of the pale ones.
            return root;
        });

        /// <summary>A few small shapes drifting apart, with a glow of its own size below them.</summary>
        static GameObject Puffs(string name, string light, string color, Material shape, int count, float glow, float gravity = 0, bool smoke = false) =>
            AssetWriter.GetOrCreatePrefab($"{Effects}{name}.prefab", () =>
            {
                var root = new GameObject(name);
                Color bright = PotatoPrefabs.Hex(light), dark = PotatoPrefabs.Hex(color);
                if (glow > 0) Once(Layer(root.transform, "Glow", Glow, 0.16f, 0.22f, 0, 0, glow * 2.4f, glow * 2.8f, dark, bright), 1, 0);
                var bits = Layer(root.transform, "Bits", shape, 0.3f, 0.65f, 0.7f, 2.4f, 0.16f, 0.4f, dark, bright);
                Once(bits, count, gravity);
                Spin(bits);
                if (!smoke) return root;
                var puffs = Layer(root.transform, "Smoke", Puff, 0.4f, 0.8f, 0.2f, 0.7f, 0.2f, 0.42f, new Color(0.8f, 0.77f, 0.72f, 0.55f), new Color(0.6f, 0.57f, 0.53f, 0.4f));
                Once(puffs, 6, -0.1f);
                Spin(puffs);
                return root;
            });

        /// <summary>Big strokes across the target, one after the other, and sparks.</summary>
        static GameObject Cuts(string name, string light, string color, int strokes, float size = 1) =>
            AssetWriter.GetOrCreatePrefab($"{Effects}{name}.prefab", () =>
            {
                var root = new GameObject(name);
                Color bright = PotatoPrefabs.Hex(light), dark = PotatoPrefabs.Hex(color);
                Once(Layer(root.transform, "Flash", Glow, 0.14f, 0.18f, 0, 0, 1.5f * size, 1.7f * size, bright, bright), 1, 0);
                for (int i = 0; i < strokes; i++)
                {
                    var cut = Layer(root.transform, "Cut " + i, Slash, 0.24f, 0.24f, 0, 0, 1.9f * size, 1.9f * size, bright, bright);
                    Once(cut, 1, 0);
                    Colors(cut, Fade(light, color));
                    var main = cut.main;
                    main.startDelay = i * 0.05f;
                    // Crossed for two, side by side like claws for three.
                    main.startRotation = strokes == 2 ? (i == 0 ? 0.7f : -0.8f) : 0.6f;
                    cut.transform.localPosition = strokes == 2 ? Vector3.zero : new Vector3((i - 1) * 0.3f * size, 0, 0);
                    var shape = cut.shape;
                    shape.enabled = false;
                }
                var sparks = Layer(root.transform, "Sparks", Spark, 0.25f, 0.5f, 2, 4.5f, 0.14f * size, 0.34f * size, dark, bright);
                Once(sparks, 14, 0.9f);
                Spin(sparks);
                return root;
            });

        static GameObject ShieldFlash() => AssetWriter.GetOrCreatePrefab(Effects + "ShieldFlash.prefab", () => Shield("ShieldFlash", 2.6f));
        static GameObject ShieldHit() => AssetWriter.GetOrCreatePrefab(Effects + "ShieldHit.prefab", () => Shield("ShieldHit", 1.7f));

        /// <summary>Rings of light that open one after the other.</summary>
        static GameObject Shield(string name, float size, string light = "E6F6FF", string color = "5AB8FF")
        {
            var root = new GameObject(name);
            Color bright = PotatoPrefabs.Hex(light), blue = PotatoPrefabs.Hex(color);
            Once(Layer(root.transform, "Glow", Glow, 0.3f, 0.35f, 0, 0, size, size * 1.1f, blue, blue), 1, 0);
            for (int i = 0; i < 2; i++)
            {
                var ring = Layer(root.transform, "Ring " + i, WorldArt.Ring, 0.42f, 0.42f, 0, 0, size, size, bright, blue);
                Once(ring, 1, 0);
                var main = ring.main;
                main.startDelay = i * 0.12f;
                var shape = ring.shape;
                shape.enabled = false;
                var growing = ring.sizeOverLifetime;
                growing.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.3f, 0, 3), new Keyframe(1, 1, 0, 0)));
                Colors(ring, Fade(light, color));
            }
            var sparks = Layer(root.transform, "Sparks", Spark, 0.3f, 0.55f, 1.5f, 3.2f, 0.16f, 0.32f, blue, bright);
            Once(sparks, 16, 0.4f);
            Spin(sparks);
            return root;
        }

        /// <summary>A handful of bats that flutter up and away.</summary>
        static GameObject Bats() => AssetWriter.GetOrCreatePrefab(Effects + "Bats.prefab", () =>
        {
            var root = new GameObject("Bats");
            AddBats(root.transform, 9, 0.42f);
            var mist = Layer(root.transform, "Mist", Puff, 0.4f, 0.7f, 0.2f, 0.7f, 0.35f, 0.6f, new Color(0.35f, 0.05f, 0.1f, 0.5f), new Color(0.15f, 0.05f, 0.08f, 0.45f));
            Once(mist, 7, -0.1f);
            Spin(mist);
            return root;
        });

        static void AddBats(Transform root, int count, float size)
        {
            var bats = Layer(root, "Bats", Bat, 0.7f, 1.2f, 1.2f, 2.8f, size, size * 1.6f, PotatoPrefabs.Hex("2A1626"), PotatoPrefabs.Hex("5E1230"));
            Once(bats, count, -0.25f);
            var noise = bats.noise;
            noise.enabled = true;
            noise.strength = 1.1f;
            noise.frequency = 1.6f;
            // Folding and opening wings.
            var flutter = bats.sizeOverLifetime;
            flutter.separateAxes = true;
            var beats = new AnimationCurve();
            for (int i = 0; i <= 10; i++) beats.AddKey(i / 10f, (i % 2 == 0 ? 1 : 0.5f) * (i > 8 ? 0.4f : 1));
            flutter.x = new ParticleSystem.MinMaxCurve(1, beats);
            flutter.y = flutter.z = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.5f));
        }

        /// <summary>Two rows of fangs close on the victim, and its life rises in red drops.</summary>
        static GameObject Bite() => AssetWriter.GetOrCreatePrefab(Effects + "HitBite.prefab", () =>
        {
            var root = new GameObject("HitBite");
            Color blood = PotatoPrefabs.Hex("C2142E"), pale = PotatoPrefabs.Hex("FFE3E3");
            Once(Layer(root.transform, "Flash", Glow, 0.16f, 0.2f, 0, 0, 1.9f, 2.1f, blood, blood), 1, 0);
            foreach (int side in new[] { -1, 1 })
            {
                var fang = Layer(root.transform, "Fang", Spark, 0.34f, 0.34f, 0, 0, 1.3f, 1.3f, pale, pale);
                Once(fang, 1, 0);
                fang.transform.localPosition = new Vector3(side * 0.24f, 0.55f, 0);
                var shape = fang.shape;
                shape.enabled = false;
                Rise(fang, -1.4f);
            }
            var life = Layer(root.transform, "Life", Drop, 0.7f, 1.2f, 0.1f, 0.5f, 0.12f, 0.26f, blood, PotatoPrefabs.Hex("FF5A6E"));
            Once(life, 18, 0);
            Rise(life, 1.5f);
            AddBats(root.transform, 5, 0.3f);
            return root;
        });

        /// <summary>Green lightning left and right of the head, where the bolts are.</summary>
        static GameObject BoltSparks() => AssetWriter.GetOrCreatePrefab(Effects + "BoltSparks.prefab", () =>
        {
            var root = new GameObject("BoltSparks");
            Color green = PotatoPrefabs.Hex("5FD02E"), pale = PotatoPrefabs.Hex("E6FFC4");
            foreach (int side in new[] { -1, 1 })
            {
                var place = new Vector3(side * 0.58f, 0.25f, 0);
                var glow = Layer(root.transform, "Glow", Glow, 0.25f, 0.3f, 0, 0, 0.9f, 1.1f, green, green);
                Once(glow, 1, 0);
                glow.transform.localPosition = place;
                var sparks = Layer(root.transform, "Sparks", Bolt, 0.18f, 0.4f, 0.6f, 1.8f, 0.2f, 0.42f, green, pale);
                Once(sparks, 7, 0);
                Spin(sparks);
                sparks.transform.localPosition = place;
            }
            return root;
        });

        static GameObject Confetti() => AssetWriter.GetOrCreatePrefab(Effects + "Confetti.prefab", () =>
        {
            var root = new GameObject("Confetti");
            foreach (string color in new[] { "F2473A", "FFC83A", "3AA8F2", "6BD05A", "E07BFF" })
            {
                var tint = PotatoPrefabs.Hex(color);
                var bits = Layer(root.transform, "Bits " + color, Grain, 0.7f, 1.3f, 2, 4.6f, 0.12f, 0.24f, tint, Color.Lerp(tint, Color.white, 0.25f));
                Once(bits, 9, 0.9f);
                Spin(bits);
            }
            return root;
        });
    }
}
