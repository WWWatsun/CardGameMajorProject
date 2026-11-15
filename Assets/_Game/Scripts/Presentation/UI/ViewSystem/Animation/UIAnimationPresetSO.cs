using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Reusable ScriptableObject preset containing a list of animation actions.
    /// Designers can create presets (e.g. "FlyIn_Bottom_Bounce", "FadeIn_Smooth")
    /// and assign them to any UIElementAnimator without retyping tween parameters.
    /// </summary>
    [CreateAssetMenu(fileName = "NewAnimationPreset", menuName = "Game/UI/Animation Preset", order = 101)]
    public class UIAnimationPresetSO : ScriptableObject
    {
        [Tooltip("Description or notes about this preset.")]
        [TextArea(2, 4)]
        public string description;

        [Tooltip("Default startup delay for this preset.")]
        public float defaultDelay = 0f;

        [Tooltip("Play mode for actions in this preset.")]
        public UIPlayMode playMode = UIPlayMode.Parallel;

        [Tooltip("List of animation actions making up this preset.")]
        public List<UIAnimationAction> actions = new();
    }
}
