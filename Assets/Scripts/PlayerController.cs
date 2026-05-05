using System;
using Unity.Cinemachine;
using Unity.Collections;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour {
    public Transform playerSpawn;
    public Rigidbody playerRigidbody;
    public Transform cameraObject;

    private InputAction moveAction;
    private Vector2 moveInput2D;
    public float moveStrength; // movement acceleration in revolutions per second^2
    public float maxSpeed;

    private InputAction jumpAction;
    private float timeJumpHeld = 0;
    private bool jumpReleased;

    private void Start() {
        playerSpawn.DetachChildren();
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
    }

    private void Update() {
        // take input
        moveInput2D = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1);
        while (jumpAction.IsPressed()) {
            timeJumpHeld += Time.deltaTime;
        }
        jumpReleased = jumpAction.WasReleasedThisFrame();

        // set brain position and rotation
        Vector3 up = Vector3.up; // Vector3 up = Vector3.Scale(-transform.position, new Vector3(0, 1, 1)).normalized // direction towards x axis
        Vector3 right = Vector3.Cross(up, transform.position - cameraObject.position).normalized;
        Vector3 forward = Vector3.Cross(right, up).normalized;
        transform.rotation = Quaternion.LookRotation(forward, up);
        transform.position = playerRigidbody.position;

    }

    private void FixedUpdate() {
        // convert move input into angular acceleration
        // speed correction redirects target to opposite direction of current speed
        // weight of correction decided current speed compared to max speed
        // idle stabilizer prevents erroneous spin at low speeds with no input
        Vector3 targetMovement = transform.TransformDirection(new Vector3(moveInput2D.y, 0, -moveInput2D.x));
        Vector3 speedCorrection = -playerRigidbody.angularVelocity.normalized;
        float correctionWeight = Mathf.Min(playerRigidbody.linearVelocity.magnitude/maxSpeed, 1);
        float idleStabilizer = Mathf.Min(playerRigidbody.linearVelocity.magnitude + targetMovement.magnitude, 1);
        Vector3 actualMovement = (targetMovement * (1 - correctionWeight) + speedCorrection * correctionWeight).normalized * idleStabilizer;
        playerRigidbody.AddTorque(actualMovement * moveStrength * 2 * MathF.PI * Time.fixedDeltaTime, ForceMode.Acceleration);
    }
}
