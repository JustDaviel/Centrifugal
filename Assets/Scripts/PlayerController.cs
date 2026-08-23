using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal.Internal;

public class PlayerController : MonoBehaviour {
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform head;
    [SerializeField] private Transform cam;
    [SerializeField] private Transform camTarget;
    [SerializeField] private Rigidbody body;
    private static float g = 9.80665f;

    // behavior
    [SerializeField] private float maxRollTorque;       // torque
    [SerializeField] private float minBrakeTorque;      // torque
    [SerializeField] private float jumpStrength;        // impulse
    [SerializeField] private float maxSpeed;            // m/s
    [SerializeField] private float headRotationSpeed;   // deg/s
    private float sqrMaxAngularSpeed;

    // input
    [SerializeField] private InputActionReference roll;
    [SerializeField] private InputActionReference brake;
    [SerializeField] private InputActionReference jump;
    private Vector3 rollValue = Vector3.zero;
    private float brakeValue = 0;
    private bool jumpQueued = false;

    // collision tracking
    private List<CentrifugeController> collidingCentrifuges = new List<CentrifugeController>();
    private Vector3 relativeCollisionPosition = Vector3.zero;
    private Vector3 accumulatedCollisionImpulse = Vector3.zero;
    private bool colliding => accumulatedCollisionImpulse != Vector3.zero;

    // state
    private Motion current = new Motion();
    private Motion referenceFrame = new Motion();
    private Motion relative = new Motion();
    private Vector3 gForce;
    private Vector3 apparentGravity;
    private Vector3 apparentDrift;
    private Quaternion targetHeadRotation;
    
    public struct Motion {
        public Vector3 centerPosition;
        public Vector3 linearVelocity;
        public Vector3 angularVelocity;
        public Vector3 linearAcceleration;
        public Vector3 angularAcceleration;
    }

    void Awake() {
        spawn.DetachChildren();
    }

    void Start() {
        sqrMaxAngularSpeed = maxSpeed / body.GetComponent<SphereCollider>().radius;
        sqrMaxAngularSpeed *= sqrMaxAngularSpeed;
        InheritSpawnVelocity();
    }

    void Update() {
        if (colliding) {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, accumulatedCollisionImpulse);
        } else {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, camTarget.up);
        }
        head.rotation = Quaternion.RotateTowards(head.rotation, targetHeadRotation, headRotationSpeed * Time.deltaTime);
        rollValue = head.rotation * roll.action.ReadValue<Vector3>();
        brakeValue = brake.action.ReadValue<float>();
        jumpQueued |= jump.action.WasPressedThisFrame();
    }

    void FixedUpdate() {
        UpdateCurrentState();
        UpdateReferenceState();
        UpdateRelativeState();
        Vector3 radialPosition = Vector3.ProjectOnPlane(relative.centerPosition, referenceFrame.angularVelocity);
        gForce = current.linearAcceleration / g;
        apparentGravity = Vector3.Project(relative.linearAcceleration, radialPosition) / g;
        apparentDrift = Vector3.ProjectOnPlane(relative.linearAcceleration, radialPosition) / g;
        if (radialPosition != Vector3.zero) {
            camTarget.rotation = UpOrientedLookRotation(camTarget.forward, -radialPosition);
        }
        Move();
        accumulatedCollisionImpulse = Vector3.zero;
        relativeCollisionPosition = Vector3.zero;
        collidingCentrifuges.Clear();
    }

    private void Move() {
        Vector3 moveTorque = Vector3.zero;
        float rollTorque = 0;
        float brakeTorque = 0;
        if (rollValue.sqrMagnitude > 0) {
            float speedRatio = relative.angularVelocity.sqrMagnitude / sqrMaxAngularSpeed;
            float controlRatio = Mathf.Max(0, 1 - speedRatio);
            Vector3 rollInput = Vector3.ClampMagnitude(rollValue, controlRatio);
            rollTorque = Mathf.Max(1, 1 - 1 / gForce.sqrMagnitude) * maxRollTorque;
            moveTorque += rollInput * rollTorque;
            Debug.Log(relative.linearVelocity.magnitude + ", " + controlRatio);
        }
        if (brakeValue > 0) {
            Vector3 brakeInput = Vector3.ClampMagnitude(-relative.angularVelocity, brakeValue);
            brakeTorque = Mathf.Min(1, gForce.sqrMagnitude) * minBrakeTorque;
            moveTorque += brakeInput * brakeTorque;
        }
        moveTorque = Vector3.ClampMagnitude(moveTorque, Mathf.Max(rollTorque, brakeTorque));
        body.AddTorque(moveTorque, ForceMode.Force);
        if (jumpQueued & colliding) {
            body.AddForce(accumulatedCollisionImpulse.normalized * jumpStrength, ForceMode.Impulse);
            jumpQueued = false;
        }
        
    }

    public void Respawn() {
        jumpQueued = false;
        body.position = spawn.position;
        body.rotation = spawn.rotation;
        camTarget.rotation = spawn.rotation;
        InheritSpawnVelocity();
    }

    private void InheritSpawnVelocity() {
        accumulatedCollisionImpulse = Vector3.zero;
        collidingCentrifuges.Clear();
        CentrifugeController spawnCentrifuge = spawn.GetComponentInParent<CentrifugeController>();
        if (spawnCentrifuge != null) {
            collidingCentrifuges.Add(spawnCentrifuge);
            UpdateCurrentState();
            UpdateReferenceState();
            UpdateRelativeState();
            body.AddForce(-relative.linearVelocity, ForceMode.VelocityChange);
            body.AddTorque(-relative.angularVelocity, ForceMode.VelocityChange);
        } else {
        }
    }

    // accounts for unapplied forces
    private void UpdateCurrentState() {
        Vector3 accumulatedCollisionTorque = Vector3.Cross(relativeCollisionPosition, accumulatedCollisionImpulse);
        Vector3 fixedDeltaLinearVelocity = (body.GetAccumulatedForce(Time.fixedDeltaTime) + accumulatedCollisionImpulse) / body.mass;
        Vector3 fixedDeltaAngularVelocity = (body.GetAccumulatedTorque(Time.fixedDeltaTime) + accumulatedCollisionTorque) / body.mass;
        current.centerPosition = body.position + body.centerOfMass;
        current.linearVelocity = body.linearVelocity + fixedDeltaLinearVelocity;
        current.angularVelocity = body.angularVelocity + fixedDeltaAngularVelocity;
        current.linearAcceleration = fixedDeltaLinearVelocity / Time.fixedDeltaTime;
        current.angularAcceleration = fixedDeltaAngularVelocity / Time.fixedDeltaTime;
    }

    private void UpdateReferenceState() {
        if (collidingCentrifuges.Count == 1) {
            CentrifugeController centrifuge = collidingCentrifuges[0];
            referenceFrame.centerPosition = centrifuge.centerPosition;
            referenceFrame.linearVelocity = centrifuge.linearVelocity;
            referenceFrame.angularVelocity = centrifuge.angularVelocity;
            referenceFrame.linearAcceleration = centrifuge.linearAcceleration;
            referenceFrame.angularAcceleration = centrifuge.angularAcceleration;
        } else {
            referenceFrame.centerPosition += referenceFrame.linearVelocity;
            referenceFrame.linearVelocity += referenceFrame.linearAcceleration;
            referenceFrame.angularVelocity += referenceFrame.angularAcceleration;
        }
    }

    // wikipedia.org/wiki/Coriolis_force#Formulation
    private void UpdateRelativeState() {
        relative.centerPosition = current.centerPosition - referenceFrame.centerPosition;
        Vector3 tangentialVelocity = Vector3.Cross(referenceFrame.angularVelocity, relative.centerPosition);
        relative.linearVelocity = current.linearVelocity - referenceFrame.linearVelocity - tangentialVelocity;
        relative.angularVelocity = current.angularVelocity - referenceFrame.angularVelocity;
        Vector3 eulerAcceleration = -Vector3.Cross(referenceFrame.angularAcceleration, relative.centerPosition);
        Vector3 coriolisAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, relative.linearVelocity) * 2;
        Vector3 centrifugalAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, tangentialVelocity);
        Vector3 apparentAcceleration = centrifugalAcceleration + coriolisAcceleration + eulerAcceleration;
        relative.linearAcceleration = current.linearAcceleration - referenceFrame.linearAcceleration - apparentAcceleration;
        relative.angularAcceleration = current.angularAcceleration - referenceFrame.angularAcceleration;
    }

    private Quaternion UpOrientedLookRotation(Vector3 forward, Vector3 up) {
        Vector3 adjustedForward = Vector3.ProjectOnPlane(forward, up);
        return Quaternion.LookRotation(adjustedForward, up);
    }

    void OnCollisionEnter(Collision collision) => OnCollision(collision);
    void OnCollisionStay(Collision collision) => OnCollision(collision);
    private void OnCollision(Collision collision) {
        ContactPoint[] contacts = new ContactPoint[collision.contactCount];
        collision.GetContacts(contacts);
        foreach (ContactPoint contact in contacts) {
            Vector3 contactImpulse = contact.impulse;
            Vector3 relativeContactPosition = contact.point - current.centerPosition;
            if (Vector3.Dot(contactImpulse, relativeContactPosition) > 0) {
                contactImpulse *= -1;
            }
            accumulatedCollisionImpulse += contactImpulse;
            relativeCollisionPosition += relativeContactPosition;
        }
        CentrifugeController collisionCentrifuge = collision.body.GetComponent<CentrifugeController>();
        if (collisionCentrifuge != null & !collidingCentrifuges.Contains(collisionCentrifuge)) {
            collidingCentrifuges.Add(collisionCentrifuge);
        }
    }
}