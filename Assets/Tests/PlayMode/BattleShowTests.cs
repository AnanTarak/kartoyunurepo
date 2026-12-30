using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>
    /// What a match shows on top of the rules: the bottle, the full moon, dodge, splash, revivals and the entrances of upgraded
    /// units, in the real Match scene. Also that none of it hangs, leaks or touches the pub.
    /// </summary>
    public sealed class BattleShowTests
    {
        const PlayerSide One = PlayerSide.One, Two = PlayerSide.Two;

        readonly List<string> _popups = new List<string>();
        MatchController _controller;
        ArenaView _arena;

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1;
            MatchController.FixedFirst = One; // As TestProfile has it.
            GameFlow.Reset();
        }

        IEnumerator Load(PlayerSide first = One)
        {
            MatchController.FixedFirst = first;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _controller = Object.FindAnyObjectByType<MatchController>();
            _arena = _controller.Arena;
            _popups.Clear();
            _arena.PopupRequested += (_, text, __) => _popups.Add(text);
        }

        /// <summary>The scene with an empty arena; the test plays the events itself.</summary>
        IEnumerator LoadQuiet()
        {
            yield return Load();
            yield return null;
            _controller.StopAllCoroutines();
            _controller.Bottle.Hide();
            var units = AssetDatabase.FindAssets("t:PotatoCardData").Select(g => AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(g)));
            var deck = DeckData.Create(units, new SpellCardData[0]);
            _arena.ResetArena(new CardCatalog(deck));
            Object.Destroy(deck);
            yield return null;
            _popups.Clear();
        }

        IEnumerator WaitUntil(System.Func<bool> done, string what, float seconds = 30)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "still waiting for: " + what);
                yield return null;
            }
        }

        IEnumerator Play(params GameEvent[] events)
        {
            foreach (var e in events) yield return _arena.Play(e);
        }

        // ---- Bottle ----

        [UnityTest]
        public IEnumerator BottlePointsAtWhoBeginsAndSaysIt([Values(One, Two)] PlayerSide first)
        {
            Time.timeScale = 5;
            yield return Load(first);
            var bottle = _controller.Bottle;
            GameEvent opening = null;
            _controller.StepPlayed += e => { if (e is TurnStarted && opening == null) opening = e; };

            yield return WaitUntil(() => bottle.Text != "", "the result");
            Assert.IsTrue(bottle.IsShown);
            Assert.IsFalse(_controller.CanAct);
            Assert.IsNull(opening, "nothing is played before");
            Assert.IsEmpty(_controller.Hud.Hand.VisibleCards, "no cards behind the bottle");
            StringAssert.Contains(first == One ? "sende" : "rakibin", bottle.Text);
            yield return WaitUntil(() => opening != null, "the first turn");
            Assert.IsFalse(bottle.IsShown);
            Assert.AreEqual(first, ((TurnStarted)opening).Side);

            Time.timeScale = 15;
            yield return WaitUntil(() => _controller.CanAct, "the player's turn");
            Assert.AreEqual(1, _controller.Hud.GetComponent<CanvasGroup>().alpha, 0.001f);
            Assert.AreEqual(One, _controller.Match.ActiveSide);
        }

        [UnityTest]
        public IEnumerator TheNeckTurnsToThePlayerOrTheRival([Values(true, false)] bool player)
        {
            yield return LoadQuiet();
            Time.timeScale = 15;
            var bottle = _controller.Bottle;
            Vector3 last = Vector3.zero;
            float turned = 0;
            _controller.StartCoroutine(Watch());
            yield return _controller.StartCoroutine(bottle.Spin(player));
            Assert.Greater(Vector3.Dot(last, player ? Vector3.back : Vector3.forward), 0.9f);
            Assert.Greater(turned, 300, "it really spun");
            Assert.IsFalse(bottle.IsShown);

            IEnumerator Watch()
            {
                var before = bottle.Neck;
                while (true)
                {
                    if (bottle.IsShown)
                    {
                        turned += Vector3.Angle(before, bottle.Neck);
                        last = before = bottle.Neck;
                    }
                    yield return null;
                }
            }
        }

        /// <summary>Under the lamp, at every angle and on its way down: nothing on it but a spark reaches what makes light bloom.</summary>
        [UnityTest]
        public IEnumerator TheLampDoesNotBurnTheBottleOut()
        {
            yield return LoadQuiet();
            const int size = 256;
            var stage = _controller.Bottle.transform.GetChild(0);
            var bottle = stage.Find("Bottle");
            stage.gameObject.SetActive(true);
            var eye = new GameObject("Eye").AddComponent<Camera>(); // Without post processing: the light as it is.
            eye.allowHDR = true;
            eye.fieldOfView = 16;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.black;
            const int alone = 31;
            eye.cullingMask = 1 << alone; // Not the red mushrooms in the grass.
            foreach (var part in stage.GetComponentsInChildren<Transform>()) part.gameObject.layer = alone;
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf);
            var picture = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
            eye.targetTexture = target;
            var burnt = new List<string>();
            int seen = 0;
            foreach (float height in new[] { 0f, 4.5f, 9f })
                for (int turn = 0; turn < 360; turn += 30)
                {
                    stage.localPosition = Vector3.up * height;
                    bottle.localRotation = Quaternion.Euler(0, turn, 0);
                    eye.transform.position = stage.position + new Vector3(0, 13, -15);
                    eye.transform.LookAt(stage.position);
                    yield return null;
                    eye.Render();
                    RenderTexture.active = target;
                    picture.ReadPixels(new UnityEngine.Rect(0, 0, size, size), 0, 0);
                    RenderTexture.active = null;
                    seen = picture.GetPixels().Count(c => c.maxColorComponent > 0.05f);
                    int over = picture.GetPixels().Count(c => !(c.maxColorComponent < 0.95f));
                    if (over > size / 10) burnt.Add($"{height} up, {turn} degrees: {over}, {picture.GetPixels().Max(c => c.maxColorComponent):0.00}");
                }
            Object.Destroy(eye.gameObject);
            Object.Destroy(target);
            Object.Destroy(picture);
            CollectionAssert.IsEmpty(burnt);
            Assert.Greater(seen, size * size / 10, "it was in the picture");
        }

        [UnityTest]
        public IEnumerator SkippingShortensTheBottle()
        {
            yield return LoadQuiet();
            float start = Time.time;
            var spin = _controller.StartCoroutine(_controller.Bottle.Spin(true));
            yield return new WaitForSeconds(0.2f);
            _controller.Bottle.Skip();
            yield return spin;
            Assert.Less(Time.time - start, 1.6f);
        }

        // ---- Full moon ----

        static readonly WorldStateChanged MoonUp = new WorldStateChanged(WorldStateKind.FullMoon, true, 1, One, WorldStateEnd.None, WorldStateKind.FullMoon);

        static WorldStateChanged Gone(int source, PlayerSide side, bool last) =>
            new WorldStateChanged(WorldStateKind.FullMoon, false, source, side, WorldStateEnd.SourceLost, last ? WorldStateKind.None : WorldStateKind.FullMoon);

        /// <summary>Everything that lights the pub, or colours the whole picture. Flames flicker, so not how bright they are.</summary>
        static string PubLight()
        {
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .Select(l => $"{l.name} {l.transform.position} {l.enabled} {l.gameObject.activeInHierarchy} {l.color} {l.range} {l.shadowStrength} {l.renderingLayerMask} "
                    + (l.type == LightType.Directional ? $"{l.intensity} {l.transform.rotation}" : ""));
            var volumes = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Where(b => b.GetType().Name == "Volume").Select(EditorJsonUtility.ToJson);
            return string.Join("\n", lights.Concat(volumes).OrderBy(line => line).Concat(new[]
            {
                $"{RenderSettings.ambientMode} {RenderSettings.ambientLight} {RenderSettings.ambientSkyColor} {RenderSettings.ambientIntensity} {RenderSettings.reflectionIntensity}",
                $"{RenderSettings.fog} {RenderSettings.fogColor} {RenderSettings.fogDensity} {RenderSettings.skybox} {RenderSettings.sun}",
                Camera.main.backgroundColor.ToString()
            }));
        }

        static float NightAmount => Shader.GetGlobalFloat(ArenaNight.Amount);

        [UnityTest]
        public IEnumerator MoonRisesOverTheArenaAndLeavesThePubAlone()
        {
            yield return LoadQuiet();
            Time.timeScale = 4;
            yield return Play(new UnitSummoned(One, 1, "kurt_adam", 1), new UnitSummoned(One, 2, "dinozor", 2), new UnitSummoned(Two, 3, "viking", 1), null);
            var camera = Camera.main.transform;
            yield return null;
            var (place, turn) = (camera.position, camera.rotation);
            float fov = Camera.main.fieldOfView;
            string pub = PubLight();
            Assert.AreEqual(0, NightAmount);

            float closest = float.MaxValue, drama = 0;
            var wolf = _arena.Figures[1];
            var facing = wolf.transform.rotation;
            var show = _arena.StartCoroutine(_arena.Play(MoonUp));
            for (bool done = false; !done;)
            {
                yield return null;
                done = !_arena.Night.IsPlaying;
                closest = Mathf.Min(closest, Vector3.Distance(camera.position, wolf.Home));
                drama = Mathf.Max(drama, 1 - _controller.Hud.GetComponent<CanvasGroup>().alpha);
                Assert.AreEqual(pub, PubLight());
            }
            yield return show;
            Assert.IsTrue(_arena.Night.IsNight);
            Assert.AreEqual(1, NightAmount);
            Assert.Less(closest, 7, "the camera went in");
            Assert.Greater(drama, 0.9f, "the match UI made room");

            Time.timeScale = 15;
            yield return Play(new UnitDamaged(2, 10, 90, DamageKind.Attack), null); // The match goes on at night.
            yield return new WaitForSeconds(1);
            Assert.AreEqual(0, Vector3.Distance(place, camera.position), 0.01f);
            Assert.AreEqual(0, Quaternion.Angle(turn, camera.rotation), 0.05f);
            Assert.AreEqual(fov, Camera.main.fieldOfView, 0.01f);
            Assert.AreEqual(0, Quaternion.Angle(facing, wolf.transform.rotation), 0.05f);
            Assert.IsFalse(wolf.IsBusy);
            Assert.AreEqual(pub, PubLight());

            yield return Play(new UnitDied(1, One, 1, One, DamageKind.Attack), Gone(1, One, last: true));
            Assert.IsFalse(_arena.Night.IsNight);
            Assert.AreEqual(0, NightAmount);
            Assert.AreEqual(pub, PubLight());
        }

        /// <summary>From the rules to the screen: a wolf that lives long enough brings the night, a sign and bigger numbers.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator AWolfThatSurvivesBringsTheMoonAndItsSign()
        {
            var save = new SaveData { unlockEverything = true };
            save.copies.Add(new CardCopies { id = "kurt_adam", elite = 3 }); // Survives more often.
            TestProfile.Use(save);
            Time.timeScale = 25;
            yield return Load();
            // A rival that can hardly hurt it: whether the wolf lives must not hang on how the cards are tuned.
            var meek = AssetDatabase.FindAssets("t:PotatoCardData", new[] { "Assets/Cards/Units" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !path.EndsWith("kurt_adam.asset")).Take(DeckRules.MinUnits).Select(path =>
            {
                var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PotatoCardData>(path));
                var serialized = new SerializedObject(card);
                serialized.FindProperty("attack").intValue = 1;
                serialized.FindProperty("passive.type").intValue = (int)PassiveType.None;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return card;
            }).ToArray();
            _controller.FixedRival = DeckData.Create(meek, new SpellCardData[0]);
            int patience = AssetDatabase.LoadAssetAtPath<PotatoCardData>("Assets/Cards/Units/kurt_adam.asset").ToDefinition().Passive.MoonTurns + 2;
            UnitView wolf = null;
            for (int seed = 1; seed <= 150 && (wolf == null || !wolf.MoonLit); seed++)
            {
                _controller.StartMatch(seed);
                yield return null;
                _controller.Bottle.Skip();
                yield return WaitUntil(() => _controller.CanAct, "the first turn");
                Assert.IsFalse(_controller.MoonOf(One).IsShown);
                wolf = _controller.Match.GetView(One).Hand.FirstOrDefault(u => u.DefinitionId == "kurt_adam");
                if (wolf == null) continue;
                int id = wolf.Id;
                Assert.AreEqual(CommandResult.Ok, _controller.Submit(m => m.PlayUnit(One, id, 1)));
                for (int turn = 0; turn < patience; turn++)
                {
                    yield return null;
                    yield return WaitUntil(() => _controller.CanAct || _controller.Hud.ResultShown, "the next turn");
                    wolf = _controller.Match.GetView(One).Self.Board[1];
                    if (wolf == null || wolf.Id != id || wolf.MoonLit || _controller.Hud.ResultShown) break;
                    _controller.Submit(m => m.EndTurn(One));
                }
            }
            Assert.IsTrue(wolf != null && wolf.MoonLit, "a wolf that lives until its moon");
            Assert.IsTrue(_arena.Night.IsNight);
            Assert.IsTrue(_controller.MoonOf(One).IsShown);
            StringAssert.Contains("Yaratık", _controller.MoonOf(One).TipText);
            Assert.AreEqual(2 * wolf.BaseAttack, wolf.Attack);
            Assert.AreEqual(wolf.Attack.ToString(), _controller.Hud.Row(One).Card(1).View.AttackText);

            _controller.StartMatch(1);
            yield return null;
            Assert.IsFalse(_controller.MoonOf(One).IsShown);
            Assert.IsFalse(_arena.Night.IsNight);
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        [UnityTest]
        public IEnumerator TheMoonStaysAsLongAsOneWolfDoes()
        {
            yield return LoadQuiet();
            Time.timeScale = 6;
            yield return Play(new UnitSummoned(One, 1, "kurt_adam", 0), new UnitSummoned(Two, 2, "kurt_adam", 3), MoonUp, null);
            float start = Time.time;
            yield return Play(new WorldStateChanged(WorldStateKind.FullMoon, true, 2, Two, WorldStateEnd.None, WorldStateKind.FullMoon));
            Assert.Less(Time.time - start, _arena.Night.Style.Length - _arena.Night.Style.shortStart + 1, "the second one is shorter");
            Assert.AreEqual(0, _arena.Night.Drama);

            yield return Play(Gone(1, One, last: false));
            Assert.IsTrue(_arena.Night.IsNight);
            Assert.AreEqual(1, NightAmount);
            yield return Play(Gone(2, Two, last: true));
            Assert.AreEqual(0, NightAmount);
        }

        [UnityTest]
        public IEnumerator SkippingShortensTheMoonAndAMissingWolfDoesNotStopIt()
        {
            yield return LoadQuiet();
            float start = Time.time;
            var show = _arena.StartCoroutine(_arena.Play(MoonUp)); // Nobody with this id stands there.
            yield return new WaitForSeconds(0.3f);
            _arena.Night.Skip();
            yield return show;
            Assert.Less(Time.time - start, 2);
            Assert.AreEqual(1, NightAmount);
        }

        [UnityTest]
        public IEnumerator ANewMatchAndAnotherSceneBeginByDay()
        {
            yield return LoadQuiet();
            yield return Play(new UnitSummoned(One, 1, "kurt_adam", 0));
            for (int round = 0; round < 3; round++)
            {
                _arena.StartCoroutine(_arena.Play(MoonUp));
                yield return new WaitForSeconds(0.7f);
                Assert.Greater(NightAmount, 0);
                _controller.StartMatch(5 + round); // In the middle of the show...
                yield return null;
                Assert.AreEqual(0, NightAmount);
                Assert.IsFalse(_arena.Night.IsPlaying);
                yield return new WaitForSeconds(0.4f); // ...and then in the middle of the bottle.
            }
            _controller.StopAllCoroutines();
            _controller.Bottle.Hide();
            yield return Play(MoonUp);
            Assert.AreEqual(1, NightAmount);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            Assert.AreEqual(0, NightAmount, "the menu has no night");
        }

        [UnityTest]
        public IEnumerator RestartsLeaveNothingBehind()
        {
            Time.timeScale = 15;
            yield return Load();
            yield return WaitUntil(() => _controller.CanAct, "the first turn");
            yield return new WaitForSeconds(3);
            int things = Things();
            for (int round = 0; round < 3; round++)
            {
                _controller.StartMatch(20 + round);
                yield return new WaitForSeconds(1.5f);
            }
            _controller.StartMatch(30);
            yield return null;
            yield return WaitUntil(() => _controller.CanAct, "the turn after the restarts");
            yield return new WaitForSeconds(3);
            Assert.AreEqual(things, Things());

            int Things() => _arena.GetComponentsInChildren<Transform>(true).Length;
        }

        // ---- Units ----

        [UnityTest]
        public IEnumerator DodgingUnitIsGoneForTheBlowAndComesBackToItsPlace()
        {
            yield return LoadQuiet();
            Time.timeScale = 2;
            yield return Play(new UnitSummoned(One, 1, "ninja", 1), new UnitSummoned(Two, 2, "viking", 1), new AttackDeclared(2, 1));
            var ninja = _arena.Figures[1];
            float smallest = 1, farthest = 0;
            var dodge = _arena.StartCoroutine(_arena.Play(new UnitDodged(1, 40, DamageKind.Attack)));
            for (float end = Time.time + 1.2f; Time.time < end;)
            {
                smallest = Mathf.Min(smallest, ninja.transform.localScale.y);
                farthest = Mathf.Max(farthest, Vector3.Distance(ninja.transform.position, ninja.Home));
                yield return null;
            }
            yield return dodge;
            Assert.AreEqual(0, smallest);
            Assert.Greater(farthest, 0.5f);
            Assert.AreEqual(0, Vector3.Distance(ninja.transform.position, ninja.Home), 0.001f);
            Assert.AreEqual(_arena.UnitScale, ninja.transform.localScale.x, 0.001f);
            Assert.IsFalse(ninja.IsBusy);
            CollectionAssert.Contains(_popups, "Kaçındı!");

            // Its own attack: it dodges the answer while it is still away from its place.
            Time.timeScale = 15;
            yield return Play(new AttackDeclared(1, 2), new UnitDodged(1, 30, DamageKind.Retaliation), null);
            Assert.AreEqual(0, Vector3.Distance(ninja.transform.position, ninja.Home), 0.001f);
            yield return Play(new UnitDied(1, One, 1, One, DamageKind.Attack), new UnitDodged(1, 30, DamageKind.Burn), null); // Nobody there: nothing happens.
        }

        [UnityTest]
        public IEnumerator FireJumpsFromTheTargetToItsNeighbours()
        {
            yield return LoadQuiet();
            Time.timeScale = 1;
            yield return Play(new UnitSummoned(One, 1, "canli_bomba", 1), new UnitSummoned(Two, 2, "viking", 1), new UnitSummoned(Two, 3, "sovalye", 2),
                new AttackDeclared(1, 2), new UnitDamaged(2, 50, 60, DamageKind.Attack));
            var path = new List<Vector3>();
            var splash = _arena.StartCoroutine(_arena.Play(new UnitDamaged(3, 20, 80, DamageKind.Splash)));
            for (float end = Time.time + 0.7f; Time.time < end;)
            {
                foreach (var fire in Sparks()) path.Add(fire.transform.position);
                yield return null;
            }
            yield return splash;
            Assert.IsNotEmpty(path);
            Assert.Less(Flat(path.First(), _arena.Figures[2].Home), 1.2f);
            Assert.Less(Flat(path.Last(), _arena.Figures[3].Home), 0.3f);
            Assert.Greater(path.Max(p => p.y), path.Last().y + 0.3f, "in an arc");
            CollectionAssert.Contains(_popups, "-20");

            // The splash of a spell has its own picture.
            yield return Play((GameEvent)null);
            yield return new WaitForSeconds(2);
            yield return Play(new UnitDamaged(3, 5, 75, DamageKind.Splash));
            Assert.IsEmpty(Sparks());

            static IEnumerable<SpellProjectile> Sparks() => Object.FindObjectsByType<SpellProjectile>().Where(p => p.name.EndsWith("SplashSpark"));

            static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        [UnityTest]
        public IEnumerator EveryRevivalInARowSaysHowMuchStrongerItMakes()
        {
            yield return LoadQuiet();
            Time.timeScale = 10;
            yield return Play(new UnitSummoned(One, 1, "buyucu", 0));
            float multiplier = 1;
            for (int stacks = 1; stacks <= 10; stacks++)
            {
                multiplier *= 1.5f;
                _popups.Clear();
                yield return Play(new UnitDied(1, One, 0, One, DamageKind.Attack), new UnitRevived(One, 1, 0, stacks), null);
                Assert.AreEqual("x" + multiplier.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")), _popups.Single());
                Assert.IsTrue(_arena.Figures.ContainsKey(1));
            }
        }

        [UnityTest]
        public IEnumerator UpgradedUnitsEnterWithMoreAndKeepAMark([Values(0, 1, 2, 3)] int elite)
        {
            var save = new SaveData { unlockEverything = true };
            foreach (string guid in AssetDatabase.FindAssets("t:PotatoCardData"))
                save.copies.Add(new CardCopies { id = AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid)).Id, elite = elite });
            TestProfile.Use(save);
            try
            {
                Time.timeScale = 15;
                yield return Load();
                yield return WaitUntil(() => _controller.CanAct, "the first turn");
                var hand = _controller.Hud.Hand.VisibleCards.First();
                Assert.AreEqual(elite, hand.Card.Elite);
                Assert.AreEqual(hand.Unit.BaseAttack.ToString(), hand.Card.AttackText);
                int id = hand.Id;
                Time.timeScale = 4;
                Assert.AreEqual(CommandResult.Ok, _controller.Submit(m => m.PlayUnit(One, id, 1)));
                yield return WaitUntil(() => _arena.Figures.ContainsKey(id), "the figure");
                Assert.AreEqual(elite, _controller.Hud.Row(One).Card(1).View.Elite);
                var landings = new HashSet<string>();
                for (float end = Time.time + 1; Time.time < end;)
                {
                    foreach (Transform effect in Object.FindAnyObjectByType<ArenaEffects>().transform) landings.Add(effect.name.Replace("(Clone)", ""));
                    yield return null;
                }
                Assert.AreEqual(elite == 0 ? 0 : 1, landings.Count(n => n.StartsWith("Land")));
                Assert.AreEqual(elite == 3, landings.Contains("HeraldShaft"));
                Assert.AreEqual(elite >= 2 ? 1 : 0, _arena.Figures[id].GetComponentsInChildren<GroundRing>().Length);
                Time.timeScale = 15;
                yield return WaitUntil(() => _controller.CanAct || _controller.Hud.ResultShown, "the next turn");
            }
            finally
            {
                TestProfile.Use(new SaveData { unlockEverything = true });
            }
        }

        // ---- Astronaut and vampire ----

        static int Seen(string effect) => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(o => o.name.StartsWith(effect));

        [UnityTest]
        public IEnumerator AnAstronautPulsesOnceWhenItsSideIsShielded()
        {
            yield return LoadQuiet();
            Time.timeScale = 4;
            yield return Play(new UnitSummoned(One, 1, "astronot", 0), new UnitSummoned(One, 2, "viking", 1), new UnitSummoned(Two, 3, "sovalye", 1), null);
            yield return Play(new UnitShielded(1, 10, 10));
            Assert.AreEqual(0, Seen("ShieldPulse"), "a shield from a spell");
            yield return Play(new TurnStarted(Two, 2), new UnitShielded(3, 10, 10));
            Assert.AreEqual(0, Seen("ShieldPulse"), "the other side's shield");

            yield return Play(new TurnStarted(One, 3));
            Time.timeScale = 1;
            float start = Time.time;
            _arena.StartCoroutine(_arena.Play(new UnitShielded(1, 25, 35)));
            Assert.AreEqual(1, Seen("ShieldPulse"));
            Assert.AreEqual(1, Seen("ShieldLink"), "one ally");
            yield return Play(new UnitShielded(2, 25, 25));
            Assert.AreEqual(1, Seen("ShieldPulse"), "once for the whole side");
            Assert.Less(Time.time - start, 0.3f, "nobody waits for it");
        }

        [UnityTest]
        public IEnumerator AVampireDrinksFromWhomItHitAndNotFromASpell()
        {
            yield return LoadQuiet();
            Time.timeScale = 4;
            yield return Play(new UnitSummoned(One, 1, "vampir", 0), new UnitSummoned(Two, 2, "viking", 1), null, new TurnStarted(One, 1), new UnitHealed(1, 100));
            Assert.AreEqual(0, Seen("BloodDrink"), "a synergy heals it");
            yield return Play(new AttackDeclared(1, 2), new UnitDamaged(2, 50, 50, DamageKind.Attack), new UnitDamaged(1, 50, 50, DamageKind.Retaliation));
            _arena.StartCoroutine(_arena.Play(new UnitHealed(1, 118)));
            Assert.AreEqual(1, Seen("BloodDrink"));
            Assert.AreEqual(1, Seen("BloodDrawn"));
        }

        // ---- Cards and buttons ----

        [Test]
        public void AFrameGoesWithUpgradesAndTheNumbersGrow()
        {
            var view = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Card.prefab")).GetComponent<CardView>();
            var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>("Assets/Cards/Units/viking.asset");
            var economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>("Assets/Cards/_Ekonomi.asset");
            var frame = view.transform.Find("Frame").GetComponent<Image>();
            for (int elite = 0; elite <= economy.MaxElite; elite++)
            {
                view.ShowCard(card, elite);
                Assert.AreEqual(elite, view.Elite);
                Assert.AreEqual(elite > 0, frame.enabled);
                Assert.AreEqual(elite > 0, view.Outset > 0);
                Assert.AreEqual(Mathf.RoundToInt(card.Attack * economy.StatMultiplier(elite)).ToString(), view.AttackText);
                Assert.AreEqual(Mathf.RoundToInt(card.MaxHp * economy.StatMultiplier(elite)).ToString(), view.HpText);
            }
            Assert.AreEqual("PatatesJoe/UI/FrameSheen", frame.material.shader.name, "the best one shimmers");
            view.ShowCard(AssetDatabase.LoadAssetAtPath<SpellCardData>("Assets/Cards/Spells/alev_topu.asset"));
            Assert.IsFalse(frame.enabled, "spells have no upgrades");
            view.ShowCard(card, 3);
            view.ShowLocked(card, "");
            Assert.IsFalse(frame.enabled, "and what is not owned shows none");
            Object.Destroy(view.gameObject);
        }

        [UnityTest]
        public IEnumerator TheWayOutOfACampaignMatchLeadsToTheMap()
        {
            yield return Load();
            Assert.AreEqual("Ana menü", Label());
            var deck = AssetDatabase.LoadAssetAtPath<DeckData>("Assets/Cards/Decks/PlayerDeck.asset");
            if (AssetDatabase.LoadAssetAtPath<CampaignRules>("Assets/Cards/_Macera.asset").Chapters.Count == 0) Assert.Ignore("No campaign yet.");
            GameFlow.StartMatch(deck, 0);
            yield return null;
            yield return null;
            _controller = Object.FindAnyObjectByType<MatchController>();
            Assert.AreEqual("Haritaya dön", Label());

            string Label() => _controller.Hud.ToMenuButton.GetComponentInChildren<Text>(true).text;
        }
    }
}
