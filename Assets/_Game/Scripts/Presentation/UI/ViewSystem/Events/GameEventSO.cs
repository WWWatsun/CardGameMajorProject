using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// ScriptableObject game event channel.
    /// Allows gameplay systems to raise events that UI views can bind to directly in the inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "NewGameEvent", menuName = "Game/UI/Game Event Channel", order = 100)]
    public class GameEventSO : ScriptableObject
    {
        private readonly List<Action<object>> _listeners = new();

        /// <summary>
        /// Raise the event with an optional payload.
        /// </summary>
        public void Raise(object payload = null)
        {
            for (int i = _listeners.Count - 1; i >= 0; i--)
            {
                _listeners[i]?.Invoke(payload);
            }
        }

        public void RegisterListener(Action<object> listener)
        {
            if (listener != null && !_listeners.Contains(listener))
            {
                _listeners.Add(listener);
            }
        }

        public void UnregisterListener(Action<object> listener)
        {
            if (listener != null)
            {
                _listeners.Remove(listener);
            }
        }
    }
}
