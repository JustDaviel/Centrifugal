using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour {
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform head;
    [SerializeField] private Transform cam;
    [SerializeField] private Transform camTarget;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private StationController stationController;
    [SerializeField] private ParentConstraint spawnContraint;
    private Rigidbody srb;
    
    private InputAction spinAction;
    private InputAction brakeAction;
    private InputAction jumpAction;
    private Vector3 inputSpin;
    private bool doJump = false;
    private bool braking = false;
    private bool airborne = true;

    [SerializeField] private float AngularSpeedSoftcap; // does not take into account external forces
    [SerializeField] private float accelerationStrength;
    [SerializeField] private float decelerationStrength; // should be at least acceleration strength to enforce max speed
    [SerializeField] private float jumpStrength;
    [SerializeField] private float headRotationSpeed;

    private Vector3 totalCollisionImpulse = Vector3.zero;
    private Vector3 groundNormal = Vector3.zero;
    private Vector3 relativeLinearVelocity;
    private Vector3 relativeAngularVelocity;

    void Start() {
        srb = stationController.GetRigidBody();
        spawn.DetachChildren();
        SpawnPlayer(true);
        spinAction = InputSystem.actions.FindAction("Spin");
        brakeAction = InputSystem.actions.FindAction("Brake");
        jumpAction = InputSystem.actions.FindAction("Jump");
    }

    void Update() {
        // rotate camera frame of reference to match percieved gravity
        Vector3 apparentUp = Vector3.Scale(-rb.position, new Vector3(1, 1, 0)).normalized;
        camTarget.rotation = UpOrientedLookRotation(Vector3.forward, apparentUp);

        // set head rotation relative to camera/ground
        if (airborne) {
            // head rotation is relative to only camera
            head.rotation = Quaternion.RotateTowards(head.rotation, UpOrientedLookRotation(cam.forward, apparentUp), headRotationSpeed * Time.deltaTime);
        } else {
            // head rotation is relative to both camera and ground
            head.rotation = Quaternion.RotateTowards(head.rotation, UpOrientedLookRotation(cam.forward, groundNormal), headRotationSpeed * Time.deltaTime);
        }

        // take input
        inputSpin = head.rotation * -spinAction.ReadValue<Vector3>();
        braking = brakeAction.IsPressed();
        doJump = doJump | jumpAction.WasPressedThisFrame();
    }

    void FixedUpdate() {
        // ground detection
        groundNormal = totalCollisionImpulse.normalized;
        airborne = groundNormal == Vector3.zero;
        totalCollisionImpulse = Vector3.zero;
        
        relativeLinearVelocity = rb.linearVelocity - srb.GetPointVelocity(rb.position);
        relativeAngularVelocity = rb.angularVelocity - srb.angularVelocity;

        // movement physics
        Vector3 stoppingSpin = -relativeAngularVelocity.normalized;
        Vector3 appliedTorque;
        if (braking) {
            appliedTorque = stoppingSpin * decelerationStrength;
        } else {
            Vector3 accelTorque = inputSpin * accelerationStrength;
            Vector3 decelTorque = stoppingSpin * decelerationStrength;
            float speedCapRatio = relativeAngularVelocity.magnitude / AngularSpeedSoftcap;
            appliedTorque = Vector3.Slerp(accelTorque, decelTorque, speedCapRatio);
        }
        rb.AddTorque(appliedTorque * Time.fixedDeltaTime, ForceMode.Acceleration);

        // jump
        if (doJump & !airborne) {
            rb.AddForce(groundNormal * jumpStrength, ForceMode.Impulse);
            doJump = false;
        }
    }

    // returns a look rotation that preserves the up axis rather than the forward axis
    private Quaternion UpOrientedLookRotation(Vector3 forward, Vector3 up) {
        Vector3 right = Vector3.Cross(up, forward);
        Vector3 adjustedForward = Vector3.Cross(right, up);
        return Quaternion.LookRotation(adjustedForward, up);
    }
    
    // track all active collisions
    void OnCollisionEnter(Collision collision) => AddCollisionImpulse(collision);
    void OnCollisionStay(Collision collision) => AddCollisionImpulse(collision);
    
    // adds provided collision to running total (total is cleared once used in FixedUpdate)
    private void AddCollisionImpulse(Collision collision)
    {
        float impulseAlignment = Vector3.Dot(collision.impulse, this.transform.position - collision.GetContact(0).point);
        if (impulseAlignment > 0) {
            // impulse is pushing from object to player
            totalCollisionImpulse += collision.impulse;
        } else if (impulseAlignment < 0) { 
            // impulse is pushing from player to object
            totalCollisionImpulse -= collision.impulse;
        }
    }

    public void SpawnPlayer(bool wait = false) {
        if (wait) {
            StartCoroutine(SpawnPlayerAfterWait());
        } else {
            rb.position = spawn.position;
            rb.isKinematic = true;
            spawnContraint.constraintActive = true;
            StartCoroutine(ReleasePlayerAfterWait());
        }
    }

    private IEnumerator SpawnPlayerAfterWait() {
        yield return new WaitForFixedUpdate();
        SpawnPlayer();
    }

    private IEnumerator ReleasePlayerAfterWait() {
        yield return new WaitForFixedUpdate();
        rb.isKinematic = false;
        spawnContraint.constraintActive = false;
        rb.AddForce(srb.GetPointVelocity(spawn.position), ForceMode.VelocityChange);
        rb.AddTorque(srb.angularVelocity, ForceMode.VelocityChange);
    }
}