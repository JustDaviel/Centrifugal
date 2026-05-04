using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class MaterialSwitch : MonoBehaviour
{
    public Material[] materials;
    int currentMatIndex = 0;
    private InputAction switchAction;
    private float previousValue;
    
    void Start()
    {
        switchAction = InputSystem.actions.FindAction("Move");
    }

    void Update()
    {
        float switchValue = switchAction.ReadValue<Vector2>().x;
        
        if (switchValue > 0 & previousValue <= 0) {
            currentMatIndex ++;
            if(currentMatIndex>=materials.Length)
                currentMatIndex -= materials.Length;
            updateSky();
        } else if (switchValue < 0 & previousValue >= 0) {
            currentMatIndex --;
            if(currentMatIndex<0)
                currentMatIndex += materials.Length;
            updateSky();
        }

        previousValue = switchValue;
    }

    void updateSky(){
        RenderSettings.skybox = materials[currentMatIndex];
    }
}
