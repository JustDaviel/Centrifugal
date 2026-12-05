using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour {
    [SerializeField] private InputActionReference pause;
    [SerializeField] private InputActionReference map;
    [SerializeField] private PlayerController player;
    [SerializeField] private UIController ui;
    [SerializeField] private float baseTimeScale;       // useful for debugging
    [SerializeField] private float transitionTime;      // time in s for menu / timescale transitions
    [SerializeField] private float airtimeForRespawn;   // time in s before respawn prompt
    public float rescaledDeltaTime => Time.unscaledDeltaTime * baseTimeScale;
    private float sqrTransitionTime;
    private float airtime = 0;
    private float pauseTimer = 0;
    private float menuTimer = 0;
    private float pauseProgress => pauseTimer * pauseTimer / sqrTransitionTime;
    private float menuProgress => menuTimer * menuTimer / sqrTransitionTime;
    public bool playing {get; private set;} = false;
    public bool viewingTitle {get; private set;} = true;

    
    
    void Awake() {
        sqrTransitionTime = transitionTime * transitionTime;
    }

    void Start() {

    }
    
    void Update() {
        if (pause.action.WasReleasedThisFrame()) {
            switch (ui.currentPage) {
                case 1: // paused or playing
                    playing = !playing;
                    break;
                case 2: // guide
                    Back();
                    break;
                case 0: // title
                case 3: // failure
                case 4: // success
                    Play();
                    break;
                default: // title
                    break;
            }
        }
        if (player.airborne && ui.currentPage == 1) {
            if (airtime < airtimeForRespawn) {
                airtime += Time.deltaTime * baseTimeScale;
            } else {
                playing = false;
                ui.SetMenuPage(3);
            }
        } else {
            airtime = 0;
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
        if (playing) {
            Cursor.lockState = CursorLockMode.Locked;
        } else {
            Cursor.lockState = CursorLockMode.None;
        }
    }

    void LateUpdate() {
    }

    public void ViewTitle() {
        player.EnableInputs(false);
        ui.SetMenuPage(0);
        playing = false;
        viewingTitle = true;
    }


    public void Play() {
        player.EnableInputs(true);
        if (viewingTitle || ui.currentPage == 4) {
            player.Respawn(true);
        } else if (ui.currentPage == 3) {
            player.Respawn(false);
        }
        ui.SetMenuPage(1);
        playing = true;
        viewingTitle = false;
    }

    public void ViewGuide() {
        ui.SetMenuPage(2);
        playing = false;
    }

    public void ViewSuccess() {
        ui.SetMenuPage(4);
        playing = false;
        viewingTitle = false;
    }

    public void Back() {
        ui.SetMenuPage(-1);
    }

    public void Quit() {
        Application.Quit();
    }
}