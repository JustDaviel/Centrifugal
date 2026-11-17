using UnityEngine;
using UnityEngine.UI;

public class SliderBarController : MonoBehaviour {
    [SerializeField] private RectTransform slider;
    [SerializeField] private Image upperFillMask;
    [SerializeField] private Image lowerFillMask;
    [SerializeField] private Image[] mainFills;
    [SerializeField] private Image[] sliderFills;

    void Awake() {
    }

    void Start() {
    }

    void Update() {
    }

    public void SetSliderColor(Color color) {
        foreach (Image fill in sliderFills) {
            fill.color = color;
        }
    }

    public void SetMainColor(Color color) {
        foreach (Image fill in mainFills) {
            fill.color = color;
        }
    }

    public void SetSliderOffset(float offset) {
        slider.anchorMin = slider.anchorMax = new Vector2(.5f, .5f + offset);
        upperFillMask.fillAmount = offset * 2;
        lowerFillMask.fillAmount = -offset * 2;
    }
}
