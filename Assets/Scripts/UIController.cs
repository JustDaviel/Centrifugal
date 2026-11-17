using UnityEngine;
using UnityEngine.UI;

public class UIController : MonoBehaviour {
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerController player;

    // compression bar
    [SerializeField] private SliderBarController sliderBar;
    private float previousCompression;
    private bool showJumpWindow = true;

    // visuals
    [SerializeField] private Color backgroundColor;
    [SerializeField] private Color fillColor;
    [SerializeField] private Color jumpColor;
    [SerializeField] private Color brakeColor;

    // cameras
    [SerializeField] private Camera playerCam;
    [SerializeField] private Camera titleCam;
    [SerializeField] private Camera mapCam;
    [SerializeField] private RawImage activeCamOutput;
    [SerializeField] private RawImage fadeInCamOutput;
    [SerializeField] private float camFadeTime;
    private float camFadeTimer = 0;
    private float camFadeProgress => camFadeTimer / camFadeTime;
    private RenderTexture standardRender;
    private RenderTexture wideRender;
    private RenderTexture fadeRender;
    private Camera activeCam;
    private Camera fadeInCam;
    
    // layout
    [SerializeField] private RectTransform viewArea;
    [SerializeField] private RectTransform menuArea;
    [SerializeField] private RectTransform map;
    [SerializeField] private RectTransform pauseMenu;
    [SerializeField] private RectTransform titleMenu;
    private float maxMenuWidth;     // as a percent of ui canvas width
    private float menuWidth;

    void Awake() {
    }

    void Start() {
        sliderBar.SetSliderColor(backgroundColor);
        sliderBar.SetMainColor(fillColor);
        maxMenuWidth = menuArea.anchorMax.x;
        int wideViewWidth = (int)((1 + maxMenuWidth) * Screen.width);
        wideRender = new RenderTexture(wideViewWidth, Screen.height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        wideRender.name = "wide";
        fadeRender = new RenderTexture(wideViewWidth, Screen.height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        fadeRender.name = "fade";
        standardRender = new RenderTexture(Screen.width, Screen.height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        standardRender.name = "standard";
        fadeInCamOutput.texture = fadeRender;
        fadeInCamOutput.rectTransform.sizeDelta = new Vector2(fadeRender.width, fadeRender.height);
        if (gameManager.viewingTitle) {
            titleCam.enabled = true;
            playerCam.enabled = mapCam.enabled = false;
            activeCam = fadeInCam = titleCam;
            menuWidth = maxMenuWidth;
        } else {
            titleCam.enabled = false;
            playerCam.enabled = mapCam.enabled = true;
            activeCam = fadeInCam = playerCam;
            menuWidth = 0;
        }
    }

    void Update() {
        viewArea.anchorMin = new Vector2(menuWidth, 0);
        menuArea.anchorMax = new Vector2(menuWidth, 1);
        UpdateCameraFade();
        UpdatePrimaryMenu();
        UpdateRenderTargets();
        if (Time.timeScale > 0) {
            UpdateSliderBar(player.signedCompression);
        }

    }

    void LateUpdate() {
    }

    private void UpdateSliderBar(float compression) {
        if (player.crouching) {
            sliderBar.SetMainColor(brakeColor);
            sliderBar.SetSliderColor(backgroundColor);
            showJumpWindow = true;
        } else if (player.jumping) {
            sliderBar.SetMainColor(jumpColor);
            sliderBar.SetSliderColor(backgroundColor);
            showJumpWindow = true;
        } else {
            if (compression <= 0) {
                sliderBar.SetMainColor(fillColor);
            }
            if (compression < -1.01 && showJumpWindow && compression >= previousCompression) {
                sliderBar.SetSliderColor(jumpColor);
                showJumpWindow = false;
            } else if (compression > -1){
                sliderBar.SetSliderColor(backgroundColor);
            }
        }
        sliderBar.SetSliderOffset(compression / 4);
        previousCompression = compression;
    }

    public void viewTitle() => startCameraFade(titleCam);
    public void viewPlayer() => startCameraFade(playerCam);
    private void startCameraFade(Camera cam) {
        bool resetTimer = true;
        if (fadeInCam != activeCam) {
            if (cam == activeCam) {
                activeCam = fadeInCam;
                camFadeTimer = camFadeTime - camFadeTimer;
                resetTimer = false;
            } else if (cam != fadeInCam) {
                fadeInCam.enabled = false;
            }
        }
        if (resetTimer) {
            camFadeTimer = 0;
        }
        fadeInCam = cam;
        fadeInCam.enabled = true;
    }

    private void UpdateCameraFade() {
        if (fadeInCam != activeCam) {
            fadeInCam.targetTexture = fadeRender;
            camFadeTimer = Mathf.Min(camFadeTimer + gameManager.rescaledDeltaTime, camFadeTime);
            if (camFadeTimer == camFadeTime) {
                activeCam.enabled = false;
                activeCam = fadeInCam;
            }
            fadeInCamOutput.color = new Color(1, 1, 1, camFadeProgress);
        } else {
            camFadeTimer = camFadeTime;
            fadeInCamOutput.color = new Color(1, 1, 1, 0);
        }
        
    }

    private void UpdatePrimaryMenu() {
        if (!gameManager.playing || menuWidth == 0) {
            float menuSwapProgress = camFadeProgress;
            if (fadeInCam == playerCam) {
                menuSwapProgress = 1 - menuSwapProgress;
            }
            pauseMenu.anchorMin = new Vector2(menuSwapProgress, 0);
            titleMenu.anchorMax = new Vector2(menuSwapProgress, 1);
        }
    }

    private void UpdateRenderTargets() {
        if (fadeInCam != activeCam) {
            fadeInCamOutput.texture = fadeInCam.targetTexture = fadeRender;
            // if (fadeRender != null && !fadeRender.IsCreated()) fadeRender.Create();
        }
        RenderTexture activeRender = (menuWidth > 0) ? wideRender : standardRender;
        // if (activeRender != null && !activeRender.IsCreated()) activeRender.Create();
        activeCamOutput.texture = activeCam.targetTexture = activeRender;
        activeCamOutput.rectTransform.sizeDelta = new Vector2(activeRender.width, activeRender.height);
    }

    public void SetMenuWidth(float widthRatio) {
        menuWidth = Mathf.Clamp(widthRatio, 0, 1) * maxMenuWidth;
    }
}