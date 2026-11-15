using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Game.Presentation.UI.ViewSystem.Examples
{
    /// <summary>
    /// Example View showing how to extend UIView for a game screen or popup.
    /// Notice that NO animation code is needed here: all PowerPoint-style transitions
    /// (Fly-In, Stagger, Zoom-In, delays) are handled declaratively by UIElementAnimator
    /// and UIStaggerGroup components placed on the child GameObjects!
    /// </summary>
    public class SamplePresentationView : UIView
    {
        [Header("UI Element References")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private Button closeButton;

        protected override void Awake()
        {
            base.Awake();

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => Hide());
            }
        }

        /// <summary>
        /// Called right before entrance animations begin.
        /// Perfect for populating text, images, or card models from the payload.
        /// </summary>
        protected override void OnBeforeShow(object payload)
        {
            base.OnBeforeShow(payload);

            if (payload is string customTitle && titleText != null)
            {
                titleText.text = customTitle;
            }
        }

        protected override void OnShowCompleted()
        {
            base.OnShowCompleted();
            Debug.Log($"[SamplePresentationView] '{ViewId}' finished all PowerPoint entrance animations!");
        }

        protected override void OnHideCompleted()
        {
            base.OnHideCompleted();
            Debug.Log($"[SamplePresentationView] '{ViewId}' finished exit animations and is now hidden.");
        }
    }
}
