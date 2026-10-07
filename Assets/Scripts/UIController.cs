using UnityEngine;
using UnityEngine.UI;

public class UIController : MonoBehaviour {
    [SerializeField] private PlayerController player;
    [SerializeField] private RectTransform compressionCenterBar;
    [SerializeField] private Image upperFill;
    [SerializeField] private Image lowerFill;
    [SerializeField] private Image centerFill;
    [SerializeField] private Image outerFill;
    [SerializeField] private Color backgroundColor;
    [SerializeField] private Color fillColor;
    [SerializeField] private Color jumpColor;
    [SerializeField] private Color brakeColor;
    private float previousCompression;
    private bool showedJumpWindow;


    void Start() {
        centerFill.color = backgroundColor;
        lowerFill.color = upperFill.color = fillColor;
    }

    void LateUpdate() {
        float compression = player.signedCompression;
        if (player.crouching) {
            upperFill.color = lowerFill.color = brakeColor;
            centerFill.color = outerFill.color = backgroundColor;
            showedJumpWindow = false;
        } else if (player.jumping) {
            upperFill.color = lowerFill.color = jumpColor;
            centerFill.color = outerFill.color = backgroundColor;
            showedJumpWindow = false;
        } else {
            upperFill.color = lowerFill.color = fillColor;
            if (compression < -1 && !showedJumpWindow && compression >= previousCompression) {
                centerFill.color = outerFill.color = jumpColor;
                showedJumpWindow = true;
            } else if (compression > -1){
                centerFill.color = outerFill.color = backgroundColor;
            }
        }
        upperFill.fillAmount = compression * .5f;
        lowerFill.fillAmount = -compression * .5f;
        compressionCenterBar.anchorMin = compressionCenterBar.anchorMax = new Vector2(.5f, .5f + compression / 4);
        previousCompression = compression;
    }
}
