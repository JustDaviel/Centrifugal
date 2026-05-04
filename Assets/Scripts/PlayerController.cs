using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour {
    public Transform playerSpawn;
    public Transform playerBody;
    private Rigidbody rb;
    public Transform cameraObject;

    private InputAction moveAction;
    private Vector3 moveValue3D;
    private float moveStrength = 50; // revolutions per second^2
    private float revToRadCoeff;

    private InputAction jumpAction;
    private float timeJumpHeld = 0;
    private bool jumpReleased;

    private void Start() {
        playerSpawn.DetachChildren();
        rb = playerBody.GetComponent<Rigidbody>();
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
    }

    private void Update() {
        this.transform.position = playerBody.position;

        Vector2 moveValue2D = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1);
        Vector3 up = Vector3.up; // Vector3 up = (Vector3.zero - this.transform.position).normalized
        Vector3 right = Vector3.Cross(up, this.transform.position - cameraObject.position).normalized;
        Vector3 forward = Vector3.Cross(right, up).normalized;
        this.transform.rotation = Quaternion.LookRotation(forward, up);
        moveValue3D = moveValue2D.x * -forward + moveValue2D.y * right;

        while (jumpAction.IsPressed()) {
            timeJumpHeld += Time.deltaTime;
        }
        jumpReleased = jumpAction.WasReleasedThisFrame();
    }

    private void FixedUpdate() {
        Vector3 movementAccel = moveValue3D * moveStrength * 2 * Mathf.PI * Time.fixedDeltaTime; // radians per second^2
        rb.AddTorque(movementAccel, ForceMode.Acceleration);
    }
}
