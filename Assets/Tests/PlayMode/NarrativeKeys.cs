using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>A keyboard, mouse and gamepad of the tests' own, which also work when the editor has no focus or no window.</summary>
    sealed class NarrativeKeys : IDisposable
    {
        readonly InputSettings.BackgroundBehavior _background = InputSystem.settings.backgroundBehavior;
        readonly InputSettings.EditorInputBehaviorInPlayMode _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
        readonly Keyboard _keyboard;
        readonly Mouse _mouse;
        readonly Gamepad _gamepad;

        public NarrativeKeys()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _keyboard.MakeCurrent();
            _mouse.MakeCurrent();
            _gamepad.MakeCurrent();
        }

        public void Dispose()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.RemoveDevice(_gamepad);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
        }

        public void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        public void Release()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            InputSystem.QueueStateEvent(_gamepad, new GamepadState());
        }

        public void HoldRightMouse() => InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
        public void HoldLeftMouse() => InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));

        /// <summary>The pointer goes there first, then the left button down and up again. In pixels of the screen.</summary>
        public IEnumerator Click(Vector2 at)
        {
            var here = new MouseState { position = at };
            InputSystem.QueueStateEvent(_mouse, here);
            yield return null;
            InputSystem.QueueStateEvent(_mouse, here.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return null;
            yield return null;
        }

        /// <summary>In the middle of a part of a canvas that lies directly on the screen.</summary>
        public IEnumerator Click(Component part) => Click(Middle(part));

        public static Vector2 Middle(Component part)
        {
            var rect = (RectTransform)part.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        /// <summary>The left button stays down there.</summary>
        public void HoldLeftMouse(Vector2 at) => InputSystem.QueueStateEvent(_mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
        public void Hold(GamepadButton button) => InputSystem.QueueStateEvent(_gamepad, new GamepadState(button));

        /// <summary>Down and up again, a few frames each.</summary>
        public IEnumerator Press(Action hold)
        {
            hold();
            yield return null;
            yield return null;
            Release();
            yield return null;
            yield return null;
        }

        public IEnumerator Press(Key key) => Press(() => Hold(key));

        internal static IEnumerator Until(Func<bool> done, string what, float seconds = 20)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, what);
                yield return null;
            }
        }
    }
}
