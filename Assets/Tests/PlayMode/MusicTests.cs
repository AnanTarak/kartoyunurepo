using System.Collections;
using NUnit.Framework;
using PatatesJoe.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    public sealed class MusicTests
    {
        MusicLibrary _library;
        AudioClip _menu, _match;
        float _master, _music;
        bool _muted;

        [SetUp]
        public void SetUp()
        {
            if (MusicManager.Instance != null) Object.DestroyImmediate(MusicManager.Instance.gameObject);
            _master = GameVolume.Get(VolumeChannel.Master);
            _music = GameVolume.Get(VolumeChannel.Music);
            _muted = GameVolume.Muted;
            GameVolume.SetMuted(false);
            GameVolume.Set(VolumeChannel.Music, 1);
            _menu = AudioClip.Create("menu", 44100, 1, 44100, false);
            _match = AudioClip.Create("match", 44100, 1, 44100, false);
            _library = ScriptableObject.CreateInstance<MusicLibrary>();
            var so = new SerializedObject(_library);
            so.FindProperty("menuMusic").objectReferenceValue = _menu;
            so.FindProperty("matchMusic").objectReferenceValue = _match;
            so.FindProperty("menuVolume").floatValue = so.FindProperty("matchVolume").floatValue = 0.5f;
            so.FindProperty("fadeIn").floatValue = so.FindProperty("fadeOut").floatValue = 0.2f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            if (MusicManager.Instance != null) Object.DestroyImmediate(MusicManager.Instance.gameObject);
            GameVolume.Set(VolumeChannel.Master, _master);
            GameVolume.Set(VolumeChannel.Music, _music);
            GameVolume.SetMuted(_muted);
        }

        MusicManager Create(MusicTrack track)
        {
            var holder = new GameObject("Music");
            holder.SetActive(false); // Awake must see the fields.
            var manager = holder.AddComponent<MusicManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("library").objectReferenceValue = _library;
            so.FindProperty("sceneTrack").intValue = (int)track;
            so.ApplyModifiedPropertiesWithoutUndo();
            holder.SetActive(true);
            return manager;
        }

        [UnityTest]
        public IEnumerator FadesInLoopsAndCrossfadesWhenTheNextSceneAsksForAnotherTrack()
        {
            var first = Create(MusicTrack.Menu);
            Assert.AreSame(_menu, first.CurrentClip);
            Assert.Less(first.CurrentVolume, 0.1f, "starts silent");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0.5f, first.CurrentVolume, 0.01f);
            foreach (var source in first.GetComponents<AudioSource>()) Assert.IsTrue(source.loop);

            Create(MusicTrack.Match);
            yield return null;
            Assert.AreSame(first, MusicManager.Instance, "one player for all scenes");
            Assert.AreEqual(1, Object.FindObjectsByType<MusicManager>(FindObjectsSortMode.None).Length);
            Assert.AreSame(_match, first.CurrentClip);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0.5f, first.CurrentVolume, 0.01f);
        }

        [UnityTest]
        public IEnumerator PotsAndShopGoOnWithTheMenuMusicUntilTheyHaveTheirOwn([Values(MusicTrack.Hatch, MusicTrack.Shop)] MusicTrack track)
        {
            var music = Create(MusicTrack.Menu);
            yield return new WaitForSecondsRealtime(0.6f);
            music.Play(track);
            yield return null;
            Assert.AreSame(_menu, music.CurrentClip);
            Assert.AreEqual(0.5f, music.CurrentVolume, 0.01f, "it does not start again");

            string slot = track == MusicTrack.Hatch ? "hatch" : "shop";
            var own = AudioClip.Create(slot, 44100, 1, 44100, false);
            var so = new SerializedObject(_library);
            so.FindProperty(slot + "Music").objectReferenceValue = own;
            so.FindProperty(slot + "Volume").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            music.Play(MusicTrack.Menu);
            music.Play(track);
            Assert.AreSame(own, music.CurrentClip);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0.3f, music.CurrentVolume, 0.01f);
        }

        [UnityTest]
        public IEnumerator VolumeAndMuteActAtOnceAndAnEmptySlotIsSilent()
        {
            var music = Create(MusicTrack.Match);
            yield return new WaitForSecondsRealtime(0.6f);
            GameVolume.Set(VolumeChannel.Music, 0);
            yield return null;
            Assert.AreEqual(0, music.CurrentVolume, 0.001f);
            GameVolume.SetMuted(true);
            Assert.AreEqual(0, AudioListener.volume);

            var so = new SerializedObject(_library);
            so.FindProperty("menuMusic").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            music.Play(MusicTrack.Menu);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsNull(music.CurrentClip);
        }
    }
}
