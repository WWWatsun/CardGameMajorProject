using UnityEngine;
using TMPro;
using DG.Tweening;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Floating world-space damage number popup.
    /// Can be used with a custom prefab or spawned directly via <see cref="Spawn"/> without a prefab.
    /// </summary>
    public class DamagePopup : MonoBehaviour
    {
        [SerializeField] private TMP_Text damageText;
        [SerializeField] private float floatDistance = 1.1f;
        [SerializeField] private float duration = 0.75f;

        private Sequence _sequence;

        private void Awake()
        {
            if (damageText == null)
            {
                damageText = GetComponentInChildren<TMP_Text>();
            }
        }

        private void OnDestroy()
        {
            _sequence?.Kill();
        }

        public static void Spawn(DamagePopup prefab, Vector3 worldPosition, int amount, Color color)
        {
            DamagePopup instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, worldPosition, Quaternion.identity);
            }
            else
            {
                var go = new GameObject("DamagePopup");
                go.transform.position = worldPosition;

                var tmp = go.AddComponent<TextMeshPro>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 5.5f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;

                var meshRenderer = go.GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    meshRenderer.sortingOrder = 100;
                }

                instance = go.AddComponent<DamagePopup>();
                instance.damageText = tmp;
            }

            instance.Play(amount, color);
        }

        public void Play(int amount, Color color)
        {
            if (damageText == null)
            {
                damageText = GetComponentInChildren<TMP_Text>();
            }

            if (damageText != null)
            {
                damageText.text = $"-{amount}";
                damageText.color = color;
            }

            _sequence?.Kill();
            transform.localScale = Vector3.one * 0.6f;

            _sequence = DOTween.Sequence();
            _sequence.Append(transform.DOScale(1.15f, 0.12f).SetEase(Ease.OutBack));
            _sequence.Append(transform.DOScale(1f, 0.1f).SetEase(Ease.InOutQuad));
            _sequence.Join(transform.DOMoveY(transform.position.y + floatDistance, duration).SetEase(Ease.OutCubic));

            if (damageText != null)
            {
                _sequence.Insert(duration * 0.45f, damageText.DOFade(0f, duration * 0.55f));
            }

            _sequence.OnComplete(() => Destroy(gameObject));
        }
    }
}

