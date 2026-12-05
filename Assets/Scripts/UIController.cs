using Unity.VisualScripting;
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
    [SerializeField] private Image HUDPanel;
    [SerializeField] private RectTransform map;
    private float maxMenuWidth;     // as a percent of ui canvas width
    private float menuWidth;

    public int currentPage {get; private set;}
    private int previousPage;
    [SerializeField] private RectTransform[] pages;

    void Awake() {
    }

    void Start() {
        sliderBar.SetSliderColor(backgroundColor);
        sliderBar.SetMainColor(fillColor);
        maxMenuWidth = menuArea.anchorMax.x;
        int width4k = 2160 * Screen.width / Screen.height;
        int wideViewWidth = (int)(width4k * (1 + maxMenuWidth));
        wideRender = new RenderTexture(wideViewWidth, 2160, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        wideRender.name = "wide";
        fadeRender = new RenderTexture(wideViewWidth, 2160, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        fadeRender.name = "fade";
        standardRender = new RenderTexture(width4k, 2160, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        standardRender.name = "standard";
        fadeInCamOutput.texture = fadeRender;
        fadeInCamOutput.rectTransform.sizeDelta = new Vector2(fadeRender.width, fadeRender.height);
        titleCam.enabled = true;
        playerCam.enabled = false;
        activeCam = fadeInCam = titleCam;
        menuWidth = maxMenuWidth;
        previousPage = currentPage = 0;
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
        if (titleCam == activeCam) {
            HUDPanel.fillAmount = camFadeProgress;
        } else {
            HUDPanel.fillAmount = 1 - camFadeProgress;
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

    private void StartCameraFade(Camera cam) {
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
        if (fadeInCam == activeCam) {
            switch (currentPage) {
                case 0:
                    StartCameraFade(titleCam);
                    break;
                case 1:
                    StartCameraFade(playerCam);
                    break;
                default:
                    StartCameraFade(activeCam); // HUD shows on other menus if I don't do this?
                    break;
            }
            for (int p = 0; p < pages.Length; p++) {
                bool isActive = false;
                if (p == currentPage) {
                    isActive = true;
                }
                pages[p].gameObject.SetActive(isActive);
            }
        }
    }

    private void UpdateRenderTargets() {
        if (fadeInCam != activeCam) {
            fadeInCamOutput.texture = fadeInCam.targetTexture = fadeRender;
        }
        RenderTexture activeRender = (menuWidth > 0) ? wideRender : standardRender;
        activeCamOutput.texture = activeCam.targetTexture = activeRender;
        activeCamOutput.rectTransform.sizeDelta = new Vector2(activeRender.width, activeRender.height);
    }

    public void SetMenuWidth(float widthRatio) {
        menuWidth = Mathf.Clamp(widthRatio, 0, 1) * maxMenuWidth;
    }

    public void SetMenuPage(int page) {
        if (page >= 0 && page < pages.Length){
            previousPage = currentPage;
            currentPage = page;
        } else {
            currentPage = previousPage;
        }
    }
}