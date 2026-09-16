using System.Collections.Generic;
using UnityEditor.Callbacks;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal.Internal;

public class PlayerController : MonoBehaviour {
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform head;
    [SerializeField] private Transform cam;
    [SerializeField] private Transform camTarget;
    [SerializeField] private Rigidbody body;
    [SerializeField] private LineRenderer brakeTorqueLine;
    [SerializeField] private LineRenderer rollTorqueLine;
    [SerializeField] private LineRenderer appliedTorqueLine;
    [SerializeField] private LineRenderer angularVelocityLine;
    private static float g = 9.80665f;

    // behavior
    [SerializeField] private float maxRollTorque;       // torque
    [SerializeField] private float minBrakeTorque;      // torque
    [SerializeField] private float jumpForce;           // force
    [SerializeField] private float headRotationSpeed;   // deg/s
    [SerializeField] private float maxSpeed;            // m/s
    [SerializeField] private int coyoteTime;            // num fixed updates, min 1
    private float maxAngularSpeed;                      // loosely enforced in Move(), derived from maxSpeed and body size
    private float maxBrakeTorque;                       // amount of torque required to fully stop from maxAngularSpeed in 1 fixed update
    private float sqrMaxAngularSpeed;
    private float sqrBodyRadius;

    // input
    [SerializeField] private InputActionReference roll;
    [SerializeField] private InputActionReference brake;
    [SerializeField] private InputActionReference jump;
    private Vector3 rollValue = Vector3.zero;
    private float brakeValue = 0;
    private bool jumpQueued = false;

    // collision tracking
    private List<CentrifugeController> collidingCentrifuges = new List<CentrifugeController>();
    private Vector3 accumulatedCollisionImpulse = Vector3.zero;
    private Vector3 accumulatedContactNormal = Vector3.zero;
    private bool grounded;
    private Vector3 groundNormal;

    // state
    private MotionState latest = new MotionState();
    private MotionState referenceFrame = new MotionState();
    private MotionState relative = new MotionState();
    private Vector3 gForce;
    private Vector3 apparentGravity;
    private Vector3 apparentDrift;
    private int airTime = 1;
    
    public struct MotionState {
        public Vector3 position;
        public Vector3 linearVelocity;
        public Vector3 angularVelocity;
        public Vector3 linearAcceleration;
        public Vector3 angularAcceleration;
    }

    void Awake() {
    }

    void Start() {
        spawn.DetachChildren();
        RaycastHit hitInfo;
        if (body.SweepTest(-spawn.up, out hitInfo) && hitInfo.rigidbody != null) {
            spawn.parent = hitInfo.rigidbody.transform;
            InheritSpawnVelocity();
        }
        float bodyRadius = body.GetComponent<SphereCollider>().radius;
        sqrBodyRadius = bodyRadius * bodyRadius;
        maxAngularSpeed = maxSpeed / bodyRadius;
        maxBrakeTorque = maxAngularSpeed * sqrBodyRadius * body.mass / Time.fixedDeltaTime; 
        sqrMaxAngularSpeed = maxAngularSpeed * maxAngularSpeed;
    }

    void Update() {
        Vector3 radialPosition = Vector3.ProjectOnPlane(body.position - referenceFrame.position, referenceFrame.angularVelocity);
        if (radialPosition != Vector3.zero) {
            camTarget.rotation = UpOrientedLookRotation(camTarget.forward, -radialPosition);
        }
        Quaternion targetHeadRotation;
        if (grounded) {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, groundNormal);
        } else {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, camTarget.up);
        }
        head.rotation = Quaternion.RotateTowards(head.rotation, targetHeadRotation, headRotationSpeed * Time.deltaTime);
        rollValue = roll.action.ReadValue<Vector3>();
        brakeValue = brake.action.ReadValue<float>();
        jumpQueued |= jump.action.WasPressedThisFrame();
    }

    void FixedUpdate() {
        UpdateLatestState();
        UpdateReferenceState();
        UpdateRelativeState();
        if (accumulatedCollisionImpulse != Vector3.zero) {
            grounded = true;
            airTime = 1; // 1 not 0 to account for delay in collision detection
        } else if (airTime <= coyoteTime) {
            grounded = true;
            airTime++;
        } else {
            grounded = false;
        }
        groundNormal = accumulatedContactNormal;
        Vector3 radialPosition = Vector3.ProjectOnPlane(relative.position, referenceFrame.angularVelocity);
        apparentGravity = Vector3.Project(relative.linearAcceleration, radialPosition) / g;
        apparentDrift = Vector3.ProjectOnPlane(relative.linearAcceleration, radialPosition) / g;
        gForce = latest.linearAcceleration / g;
        Move();
        accumulatedCollisionImpulse = Vector3.zero;
        accumulatedContactNormal = Vector3.zero;
        collidingCentrifuges.Clear();
    }

    private void Move() {
        float potentialRollTorque = maxRollTorque;
        if (gForce.sqrMagnitude > 1) {
            potentialRollTorque = maxRollTorque / gForce.sqrMagnitude;
        }
        Vector3 rollTorque = Vector3.zero;
        if (rollValue.sqrMagnitude > 0) {
            float logarithmicSpeedRatio = relative.angularVelocity.sqrMagnitude / sqrMaxAngularSpeed;
            float directionalCoefficient = .5f * (1 + Vector3.Dot(relative.angularVelocity.normalized, head.rotation * rollValue));
            float controlRatio = 1 - (directionalCoefficient * logarithmicSpeedRatio);
            if (controlRatio > 0) {
                rollTorque = head.rotation * Vector3.ClampMagnitude(rollValue, controlRatio) * potentialRollTorque;
            }
        }
        float potentialBrakeTorque = minBrakeTorque;
        if (gForce.sqrMagnitude > 1) {
            potentialBrakeTorque = Mathf.Min(minBrakeTorque * gForce.sqrMagnitude, maxBrakeTorque);
        }
        Vector3 brakeTorque = Vector3.zero;
        if (brakeValue > 0) {
            relative.angularAcceleration += rollTorque / body.mass;
            Vector3 fixedDeltaRelativeAngularVelocity = relative.angularAcceleration * Time.fixedDeltaTime;
            relative.angularVelocity += fixedDeltaRelativeAngularVelocity;
            brakeTorque = Vector3.ClampMagnitude(-relative.angularVelocity, brakeValue) * potentialBrakeTorque;
        }
        float potentialAppliedTorque = Mathf.Max(potentialBrakeTorque, potentialRollTorque);
        Vector3 appliedTorque = Vector3.ClampMagnitude(brakeTorque + rollTorque, potentialAppliedTorque);
        body.AddTorque(appliedTorque, ForceMode.Force);

        if (jumpQueued & grounded) {
            body.AddForce(head.up * jumpStrength, ForceMode.Impulse);
            jumpQueued = false;
        }

        UpdateMovementVisuals(brakeTorque, rollTorque, appliedTorque);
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
            UpdateLatestState();
            UpdateReferenceState();
            UpdateRelativeState();
            body.AddForce(-relative.linearVelocity, ForceMode.VelocityChange);
            body.AddTorque(-relative.angularVelocity, ForceMode.VelocityChange);
        }
    }

    // accounts for unapplied forces
    private void UpdateLatestState() {
        Vector3 fixedDeltaLinearVelocity = (body.GetAccumulatedForce(Time.fixedDeltaTime) + accumulatedCollisionImpulse) / body.mass;
        Vector3 fixedDeltaAngularVelocity = body.GetAccumulatedTorque(Time.fixedDeltaTime) / body.mass;
        latest.position = body.position;
        latest.linearVelocity = body.linearVelocity + fixedDeltaLinearVelocity;
        latest.angularVelocity = body.angularVelocity + fixedDeltaAngularVelocity;
        latest.linearAcceleration = fixedDeltaLinearVelocity / Time.fixedDeltaTime;
        latest.angularAcceleration = fixedDeltaAngularVelocity / Time.fixedDeltaTime;
    }

    private void UpdateReferenceState() {
        if (collidingCentrifuges.Count == 1) {
            CentrifugeController centrifuge = collidingCentrifuges[0];
            referenceFrame.position = centrifuge.position;
            referenceFrame.linearVelocity = centrifuge.linearVelocity;
            referenceFrame.angularVelocity = centrifuge.angularVelocity;
            referenceFrame.linearAcceleration = centrifuge.linearAcceleration;
            referenceFrame.angularAcceleration = centrifuge.angularAcceleration;
        } else {
            referenceFrame.position += referenceFrame.linearVelocity;
            referenceFrame.linearVelocity += referenceFrame.linearAcceleration;
            referenceFrame.angularVelocity += referenceFrame.angularAcceleration;
        }
    }

    // wikipedia.org/wiki/Coriolis_force#Formulation
    // go donate to wikipedia <3
    private void UpdateRelativeState() {
        relative.position = latest.position - referenceFrame.position;
        Vector3 tangentialVelocity = Vector3.Cross(referenceFrame.angularVelocity, relative.position);
        relative.linearVelocity = latest.linearVelocity - referenceFrame.linearVelocity - tangentialVelocity;
        relative.angularVelocity = latest.angularVelocity - referenceFrame.angularVelocity;
        Vector3 eulerAcceleration = -Vector3.Cross(referenceFrame.angularAcceleration, relative.position);
        Vector3 coriolisAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, relative.linearVelocity) * 2;
        Vector3 centrifugalAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, tangentialVelocity);
        Vector3 apparentAcceleration = centrifugalAcceleration + coriolisAcceleration + eulerAcceleration;
        relative.linearAcceleration = latest.linearAcceleration - referenceFrame.linearAcceleration - apparentAcceleration;
        relative.angularAcceleration = latest.angularAcceleration - referenceFrame.angularAcceleration;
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
            Vector3 relativeContactPosition = contact.point - latest.position;
            if (Vector3.Dot(contactImpulse, relativeContactPosition) > 0) {
                contactImpulse *= -1;
            }
            accumulatedCollisionImpulse += contactImpulse;
            if (relativeContactPosition.sqrMagnitude > sqrBodyRadius) {
                float separationRatio = contact.separation / Physics.defaultContactOffset;
                float contactAccuracy = Mathf.Clamp(1 - separationRatio, 0, 1);
                float contactScalar = contactAccuracy * contactAccuracy;
                relativeContactPosition *= contactScalar;
            }
            accumulatedContactNormal -= relativeContactPosition;
        }
        CentrifugeController collisionCentrifuge = collision.body.GetComponent<CentrifugeController>();
        if (collisionCentrifuge != null & !collidingCentrifuges.Contains(collisionCentrifuge)) {
            collidingCentrifuges.Add(collisionCentrifuge);
        }
    }

    private void UpdateMovementVisuals(Vector3 brakeTorque, Vector3 rollTorque, Vector3 appliedTorque) {
        brakeTorque = Quaternion.Inverse(brakeTorqueLine.transform.rotation) * brakeTorque / maxAngularSpeed;
        rollTorque = Quaternion.Inverse(rollTorqueLine.transform.rotation) * rollTorque / maxAngularSpeed;
        appliedTorque = Quaternion.Inverse(appliedTorqueLine.transform.rotation) * appliedTorque / maxAngularSpeed;
        Vector3 angularVelocity = Quaternion.Inverse(angularVelocityLine.transform.rotation) * relative.angularVelocity / maxAngularSpeed;
        Vector3 combinedLoss = appliedTorque - (brakeTorque + rollTorque);
        Vector3 rollLoss = Vector3.Project(combinedLoss/2, rollTorque);
        Vector3 brakeLoss = Vector3.Project(combinedLoss/2, brakeTorque);

        Debug.Log(rollLoss+brakeLoss == combinedLoss);

        brakeTorqueLine.SetPosition(0, brakeLoss);
        brakeTorqueLine.SetPosition(1, brakeTorque + brakeLoss);
        rollTorqueLine.SetPosition(0, rollLoss);
        rollTorqueLine.SetPosition(1, rollTorque + rollLoss);
        if (combinedLoss.sqrMagnitude > 0) {
            appliedTorqueLine.SetPosition(0, combinedLoss);
            appliedTorqueLine.SetPosition(1, appliedTorque);
        } else {
            appliedTorqueLine.SetPosition(0, body.position);
            appliedTorqueLine.SetPosition(1, body.position);
        }
        angularVelocityLine.SetPosition(0, Vector3.zero);
        angularVelocityLine.SetPosition(1, angularVelocity);
    }

    private void SetSpringConstants() {
        float x_max = float.NaN; // todo, spring length field
        float F_max = g + jumpForce;
        float m = body.mass;
        float k = F_max / x_max;
        float w = Mathf.Sqrt(k/m);
        // todo, stiffness/frequency fields
    }

    private void ApplySpringForces(Vector3 force, Vector3 velocity, Vector3 position, float deltaTime) {
        float k = float.NaN; // todo, stiffness field
        float w = float.NaN; // todo, frequency field
        float dt = deltaTime;
        Vector3 F = force;
        Vector3 v_0 = velocity;
        Vector3 x_0 = position;
        Vector3 x_eq = F / k;
        float dtheta = w * dt;
        float retentionFactor = Mathf.Cos(dtheta);
        float lossFactor = 1 - retentionFactor;
        float growthFactor = Mathf.Sin(dtheta);

        Vector3 dx_eq = lossFactor * (x_eq - x_0);
        Vector3 dx_p = growthFactor * v_0 / w;
        Vector3 dx = dx_eq + dx_p;
        Vector3 x_t = x_0 + dx;

        Vector3 v_eq = growthFactor * w * (x_eq - x_0);
        Vector3 v_p = retentionFactor * v_0;
        Vector3 v_t = v_eq + v_p;
        // todo, position/velocity fields
    }
}