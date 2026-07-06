using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour {
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform head;
    [SerializeField] private Transform cam;
    [SerializeField] private Transform camTarget;
    [SerializeField] private Rigidbody rb;

    // behavior values
    [SerializeField] private float angularSpeedSoftcap; // DO NOT MAKE ZERO
    [SerializeField] private float movementStrength = 2;
    [SerializeField] private float jumpStrength;
    [SerializeField] private float headRotationSpeed;

    // input
    private InputAction spinAction;
    private InputAction brakeAction;
    private InputAction jumpAction;
    private Vector3 inputSpin;
    
    // player state info
    private bool willJump = false;
    private bool braking = false;
    private bool airborne = true;
    private Vector3 externalAcceleration = Vector3.zero;
    private Vector3 relativeLinearVel = Vector3.zero;
    private Vector3 relativeAngularVel = Vector3.zero;
    private Vector3 apparentGravity = Vector3.zero;

    // other stuff needed for fixed update
    private Vector3 collisionImpulses;
    private List<CentrifugeController> collidingCentrifuges = new List<CentrifugeController>();
    private List<CentrifugeController> referenceCentrifuges = new List<CentrifugeController>();

    void Start() {
        spinAction = InputSystem.actions.FindAction("Spin");
        brakeAction = InputSystem.actions.FindAction("Brake");
        jumpAction = InputSystem.actions.FindAction("Jump");
        spawn.DetachChildren();
        SpawnPlayer();
    }

    void Update() {
        // rotate camera frame of reference to match percieved gravity
        if (apparentGravity != Vector3.zero) {
            camTarget.rotation = UpOrientedLookRotation(camTarget.forward, -apparentGravity);
        }

        // set head input rotation relative to camera/ground
        Vector3 camForward = Vector3.ProjectOnPlane(cam.forward, camTarget.up);
        if (airborne) {
            // head rotation is based only on camera rotation
            head.rotation = Quaternion.RotateTowards(head.rotation, UpOrientedLookRotation(camForward, camTarget.up), headRotationSpeed * Time.deltaTime);
        } else {
            // head rotation is based on camera rotation relative to the ground
            head.rotation = Quaternion.RotateTowards(head.rotation, UpOrientedLookRotation(camForward, externalAcceleration), headRotationSpeed * Time.deltaTime);
        }

        // take input
        inputSpin = head.rotation * spinAction.ReadValue<Vector3>();
        braking = brakeAction.IsPressed();
        willJump = willJump | jumpAction.WasPressedThisFrame();
    }

    void FixedUpdate() {
        // consume collision info
        externalAcceleration = collisionImpulses;
        if (collidingCentrifuges.Count > 0) {
            referenceCentrifuges = new List<CentrifugeController>(collidingCentrifuges);
        }
        collidingCentrifuges.Clear();
        collisionImpulses = Vector3.zero;

        // centrifuge averages as reference frame
        Vector3 centrifugeAngularVel = Vector3.zero;
        Vector3 centrifugePosition = Vector3.zero;
        foreach (CentrifugeController cc in referenceCentrifuges) {
            centrifugeAngularVel += cc.GetAngularVelocity();
            centrifugePosition += cc.rb.position;
        }
        if (referenceCentrifuges.Count > 1) {
            centrifugeAngularVel /= referenceCentrifuges.Count;
            centrifugePosition /= referenceCentrifuges.Count;
        }

        // motion relative to reference frame
        // apparent acceleration is the sum of pseudo forces associated with a spinning reference frame
        // does not account for Euler acceleration (assumes centrifuge velocity is constant)
        airborne = externalAcceleration == Vector3.zero;
        Vector3 centrifugeLeverArm = Vector3.ProjectOnPlane(rb.position - centrifugePosition, centrifugeAngularVel);
        Vector3 centrifugePointVelocity = Vector3.Cross(centrifugeAngularVel, centrifugeLeverArm);
        relativeLinearVel = rb.linearVelocity + externalAcceleration - centrifugePointVelocity;
        relativeAngularVel = rb.angularVelocity - centrifugeAngularVel;
        // Vector3 centrifugalAcceleration = Vector3.Cross(centrifugePointVelocity, centrifugeAngularVel);
        // Vector3 coriolisAcceleration = -2 * Vector3.Cross(centrifugeAngularVel, relativeLinearVel);
        // Vector3 apparentAcceleration = centrifugalAcceleration + coriolisAcceleration;
        Vector3 apparentAcceleration = Vector3.Cross(centrifugePointVelocity + 2 * relativeLinearVel, centrifugeAngularVel);
        apparentGravity = Vector3.Project(apparentAcceleration, centrifugeLeverArm);
        Vector3 apparentDrift = apparentGravity - apparentAcceleration;
        Debug.Log("Gravity: " + apparentGravity.magnitude + ", Drift: " + apparentDrift.magnitude);

        // movement
        Vector3 accelTorque = inputSpin * movementStrength;
        Vector3 decelTorque = -relativeAngularVel;
        if (decelTorque.magnitude > movementStrength) {
            decelTorque = decelTorque.normalized * movementStrength;
        } 
        Vector3 appliedTorque;
        if (braking) {
            appliedTorque = decelTorque;
        } else if (airborne) {
            appliedTorque = accelTorque;
        } else {
            float controlLoss = relativeAngularVel.magnitude / angularSpeedSoftcap;
            appliedTorque = Vector3.Lerp(accelTorque, decelTorque * inputSpin.magnitude, controlLoss);
        }
        rb.AddTorque(appliedTorque, ForceMode.Force);

        // jump
        if (willJump & !airborne) {
            rb.AddForce(externalAcceleration.normalized * jumpStrength, ForceMode.Impulse);
            willJump = false;
        }
    }

    // returns a look rotation that preserves the up axis rather than the forward axis if they aren't perpendicular
    private Quaternion UpOrientedLookRotation(Vector3 forward, Vector3 up) {
        Vector3 right = Vector3.Cross(up, forward);
        Vector3 adjustedForward = Vector3.Cross(right, up);
        return Quaternion.LookRotation(adjustedForward, up);
    }
    
    // track all active collisions
    void OnCollisionEnter(Collision collision) => GetCollisionInfo(collision);
    void OnCollisionStay(Collision collision) => GetCollisionInfo(collision);
    
    // get relevant info from collision
    private void GetCollisionInfo(Collision collision) {
        // get average contact location
        ContactPoint[] contactPoints = new ContactPoint[collision.contactCount];
        collision.GetContacts(contactPoints);
        Vector3 avgContactLocation = Vector3.zero;
        foreach (ContactPoint cp in contactPoints) {
            avgContactLocation += cp.point;
        }
        avgContactLocation /= collision.contactCount;

        // add correctly aligned impulse to running total
        float impulseAlignment = Vector3.Dot(collision.impulse, rb.position - avgContactLocation);
        if (impulseAlignment > 0) {
            // impulse pushes player from object
            collisionImpulses += collision.impulse;
        } else if (impulseAlignment < 0) { 
            // impulse pushes object from player
            collisionImpulses -= collision.impulse;
        }

        // add centrifuge to list
        CentrifugeController cc = collision.rigidbody.GetComponent<CentrifugeController>();
        if (cc != null & !collidingCentrifuges.Contains(cc)) {
            collidingCentrifuges.Add(cc);
        }
    }

    // move player to spawn and inherit spawn movement
    public void SpawnPlayer() {
        rb.position = spawn.position;
        rb.rotation = spawn.rotation;
        rb.AddForce(-rb.linearVelocity, ForceMode.VelocityChange);
        rb.AddTorque(-rb.angularVelocity, ForceMode.VelocityChange);
        CentrifugeController cc = spawn.GetComponentInParent<CentrifugeController>();
        if (cc != null) {
            collidingCentrifuges.Add(cc);
            Vector3 spawnAngularVel = cc.GetAngularVelocity();
            Vector3 spawnLeverArm = rb.position - cc.rb.position;
            Vector3 pointVelocity = Vector3.Cross(spawnAngularVel, spawnLeverArm);
            rb.AddForce(pointVelocity, ForceMode.VelocityChange);
        }
    }
}