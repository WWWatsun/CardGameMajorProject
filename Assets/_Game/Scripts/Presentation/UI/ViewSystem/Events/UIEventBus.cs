using System;
using System.Collections.Generic;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Global decoupled event bus for triggering UI view transitions, signals, and game events.
    /// Can be called from any gameplay, combat, or network system.
    /// </summary>
    public static class UIEventBus
    {
        // View-specific events
        public static event Action<string, object> OnShowViewRequested;
        public static event Action<string> OnHideViewRequested;
        public static event Action<string> OnToggleViewRequested;

        // Custom named signal events
        private static readonly Dictionary<string, Action<object>> SignalListeners = new();

        /// <summary>
        /// Request to show a view prefab by its ID.
        /// </summary>
        public static void ShowView(string viewId, object payload = null)
        {
            if (string.IsNullOrEmpty(viewId)) return;
            OnShowViewRequested?.Invoke(viewId, payload);
        }

        /// <summary>
        /// Request to hide a view prefab by its ID.
        /// </summary>
        public static void HideView(string viewId)
        {
            if (string.IsNullOrEmpty(viewId)) return;
            OnHideViewRequested?.Invoke(viewId);
        }

        /// <summary>
        /// Toggle the visibility of a view.
        /// </summary>
        public static void ToggleView(string viewId)
        {
            if (string.IsNullOrEmpty(viewId)) return;
            OnToggleViewRequested?.Invoke(viewId);
        }

        /// <summary>
        /// Trigger a custom named UI signal (e.g. "Combat:Victory", "Card:Inspected").
        /// </summary>
        public static void TriggerSignal(string signalName, object payload = null)
        {
            if (string.IsNullOrEmpty(signalName)) return;

            if (SignalListeners.TryGetValue(signalName, out var handler))
            {
                handler?.Invoke(payload);
            }
        }

        /// <summary>
        /// Register a listener for a custom named signal.
        /// </summary>
        public static void RegisterSignalListener(string signalName, Action<object> callback)
        {
            if (string.IsNullOrEmpty(signalName) || callback == null) return;

            if (!SignalListeners.ContainsKey(signalName))
            {
                SignalListeners[signalName] = callback;
            }
            else
            {
                SignalListeners[signalName] += callback;
            }
        }

        /// <summary>
        /// Unregister a listener for a custom named signal.
        /// </summary>
        public static void UnregisterSignalListener(string signalName, Action<object> callback)
        {
            if (string.IsNullOrEmpty(signalName) || callback == null) return;

            if (SignalListeners.ContainsKey(signalName))
            {
                SignalListeners[signalName] -= callback;
                if (SignalListeners[signalName] == null)
                {
                    SignalListeners.Remove(signalName);
                }
            }
        }

        /// <summary>
        /// Clears all signal listeners (e.g. on scene unload).
        /// </summary>
        public static void Clear()
        {
            SignalListeners.Clear();
            OnShowViewRequested = null;
            OnHideViewRequested = null;
            OnToggleViewRequested = null;
        }
    }
}
