using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClimbPole
{
    /// <summary>Hold-to-confirm button with a circular 2 second progress ring.</summary>
    public class LongPressButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler, IPointerEnterHandler
    {
        public float duration = 2f;
        public System.Action onCompleted;
        public System.Action<float> onProgress;

        public Image ring;
        public Text progressLabel;
        public Image fillTarget;

        bool holding;
        float timer;
        bool fired;

        public bool IsHolding { get { return holding; } }

        public void Configure(float seconds, System.Action completed)
        {
            duration = seconds;
            onCompleted = completed;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (fired || !isActiveAndEnabled) return;
            holding = true;
            timer = 0f;
            if (ring != null) ring.gameObject.SetActive(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!holding) return;
            holding = false;
            if (!fired) ResetProgress();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!holding) return;
            holding = false;
            if (!fired) ResetProgress();
        }

        public void OnPointerEnter(PointerEventData eventData) { }

        void OnDisable()
        {
            holding = false;
            ResetProgress();
        }

        void Update()
        {
            if (!holding || fired) return;
            timer += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));
            if (ring != null) ring.fillAmount = k;
            if (fillTarget != null) fillTarget.fillAmount = k;
            if (progressLabel != null) progressLabel.text = Mathf.CeilToInt((1f - k) * duration * 10f) / 10f + "s";
            onProgress?.Invoke(k);

            if (k >= 1f)
            {
                fired = true;
                holding = false;
                if (progressLabel != null) progressLabel.text = "完成";
                onCompleted?.Invoke();
            }
        }

        public void ResetProgress()
        {
            timer = 0f;
            if (ring != null)
            {
                ring.fillAmount = 0f;
                ring.gameObject.SetActive(false);
            }
            if (fillTarget != null) fillTarget.fillAmount = 0f;
            if (progressLabel != null) progressLabel.text = "";
            fired = false;
        }
    }
}
