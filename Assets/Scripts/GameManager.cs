using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour {
    [SerializeField] private InputActionReference pause;
    [SerializeField] private InputActionReference map;
    [SerializeField] private PlayerController player;
    [SerializeField] private UIController ui;
    [SerializeField] private float baseTimeScale;   // useful for debugging
    [SerializeField] private float transitionTime;  // time in s for menu / timescale transitions
    public float rescaledDeltaTime => Time.unscaledDeltaTime * baseTimeScale;
    private float sqrTransitionTime;
    public bool playing {get; private set;} = false;
    public bool viewingSecondaryMenu {get; private set;} = false;
    public bool viewingTitle {get; private set;} = true;
    private float pauseTimer = 0;
    private float menuTimer = 0;
    private float pauseProgress => pauseTimer * pauseTimer / sqrTransitionTime;
    private float menuProgress => menuTimer * menuTimer / sqrTransitionTime;

    
    
    void Awake() {
        sqrTransitionTime = transitionTime * transitionTime;
    }

    void Start() {
    }
    
    void Update() {
        if (viewingTitle) {
            playing = false;
        } else {
            // if (map.action.WasReleasedThisFrame()) {
            //     viewingMap = !viewingMap;
            // }
            if (pause.action.WasReleasedThisFrame()) {
                playing = !playing;
            }
        }
        if (playing) {
            pauseTimer = Mathf.Max(pauseTimer - rescaledDeltaTime, 0);
            menuTimer = Mathf.Max(menuTimer - rescaledDeltaTime, 0);
        } else if (viewingTitle) {
            pauseTimer = Mathf.Max(pauseTimer - rescaledDeltaTime, 0);
            menuTimer = Mathf.Min(menuTimer + rescaledDeltaTime, transitionTime);
        } else {
            pauseTimer = Mathf.Min(pauseTimer + rescaledDeltaTime, transitionTime);
            menuTimer = Mathf.Min(menuTimer + rescaledDeltaTime, transitionTime);
        }
        Time.timeScale = (1 - pauseProgress) * baseTimeScale;
        ui.SetMenuWidth(menuProgress);
    }

    void LateUpdate() {
    }

    public void Play() {
        ui.viewPlayer();
        playing = true;
        viewingTitle = false;
    }

    public void ViewTitle() {
        ui.viewTitle();
        playing = false;
        viewingTitle = true;
    }
}