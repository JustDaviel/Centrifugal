using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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
    [SerializeField] private ScriptableObject HUD;
    private static float g = 9.80665f;

    // behavior
    [SerializeField] private float rollTorque;          // torque
    [SerializeField] private float brakeTorque;         // torque
    [SerializeField] private float jumpForce;           // force in Gs
    [SerializeField] private float headRotationSpeed;   // deg/s
    [SerializeField] private float headDamping;         // 0 to 1 where 1 is critical damping (no bounce whatsoever)
    [SerializeField] private float maxSpeed;            // m/s
    private float jumpTime;
    private float crouchTime;
    private float maxSpringForce;
    private float springLength;
    private float springStiffness;
    private float naturalAngularFrequency;
    private float dampedAngularFrequency;
    private float maxAngularSpeed;                      // loosely enforced in Move(), derived from maxSpeed and body size
    private float sqrMaxAngularSpeed;
    private float bodyRadius;
    private float sqrBodyRadius;

    // input
    [SerializeField] private InputActionReference roll;
    [SerializeField] private InputActionReference jump;
    [SerializeField] private InputActionReference crouch;
    [SerializeField] private InputActionReference rewind;
    private Vector3 rollInputValue = Vector3.zero;
    private float remainingCrouchTime = 0;
    private float remainingJumpTime = 0;
    private float springInputValue = 0;

    // collision tracking
    private List<CentrifugeController> collidingCentrifuges = new List<CentrifugeController>();
    private Vector3 accumulatedCollisionImpulses = Vector3.zero;
    private Vector3 collisionForce = Vector3.zero;
    private Vector3 accumulatedContactPositions = Vector3.zero;
    private Vector3 collisionNormal = Vector3.zero;

    // state
    private bool respawning = false;
    public bool airborne => collisionNormal == Vector3.zero;
    public bool crouching => remainingCrouchTime > 0;
    public bool jumping => remainingJumpTime > 0;
    public float signedCompression => Vector3.Dot(springPosition, head.up) / springLength;
    private MotionState latest = new MotionState();
    private MotionState referenceFrame = new MotionState();
    private MotionState relative = new MotionState();
    private Quaternion lastHeadRotation;
    private Vector3 fixedSpringVelocity = Vector3.zero;
    private Vector3 fixedSpringPosition = Vector3.zero;
    private Vector3 springVelocity = Vector3.zero;
    private Vector3 springPosition;
    private Vector3 apparentGravity;
    private Vector3 apparentDrift;
    private Vector3 gForce;
    
    public struct MotionState {
        public Vector3 position;
        public Vector3 linearVelocity;
        public Vector3 angularVelocity;
        public Vector3 linearAcceleration;
        public Vector3 angularAcceleration;
    }

    void Awake() {
        bodyRadius = body.GetComponent<SphereCollider>().radius;
        sqrBodyRadius = bodyRadius * bodyRadius;
        maxAngularSpeed = maxSpeed / bodyRadius;
        sqrMaxAngularSpeed = maxAngularSpeed * maxAngularSpeed;
        lastHeadRotation = head.rotation;
        maxSpringForce = (jumpForce + body.mass) * g;
        springLength = bodyRadius - .25f;
        springStiffness = maxSpringForce / springLength;
        naturalAngularFrequency = Mathf.Sqrt(springStiffness / body.mass);
        dampedAngularFrequency = naturalAngularFrequency * Mathf.Sqrt(1 - headDamping * headDamping);
        jumpTime = Mathf.PI / naturalAngularFrequency;
        crouchTime = 2 * Mathf.PI / naturalAngularFrequency;
    }

    void Start() {
        spawn.DetachChildren();
        RaycastHit hitInfo;
        if (body.SweepTest(-spawn.up, out hitInfo) && hitInfo.rigidbody != null) {
            spawn.parent = hitInfo.rigidbody.transform;
            InheritSpawnVelocity();
        }
    }

    void Update() {
        UpdateInputValues();
        Vector3 radialPosition = Vector3.ProjectOnPlane(camTarget.position - referenceFrame.position, referenceFrame.angularVelocity);
        if (radialPosition != Vector3.zero) {
            camTarget.rotation = UpOrientedLookRotation(camTarget.forward, -radialPosition);
        }
        Quaternion targetHeadRotation;
        if (airborne) {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, camTarget.up);
        } else {
            targetHeadRotation = UpOrientedLookRotation(cam.forward, collisionNormal);
        }
        head.rotation = Quaternion.RotateTowards(lastHeadRotation, targetHeadRotation, headRotationSpeed * Time.deltaTime);
        lastHeadRotation = head.rotation;
        Vector3 inputSpringForce = head.rotation * new Vector3(-rollInputValue.z * .3f, 1, rollInputValue.x * .3f) * springInputValue * maxSpringForce;
        Vector3 appliedSpringForce = Vector3.ClampMagnitude(inputSpringForce - collisionForce, maxSpringForce);
        ApplyForceToSpring(appliedSpringForce, Time.deltaTime);
        head.position = springPosition + body.transform.position;
    }

    void FixedUpdate() {
        if (respawning) {
            Respawn();
            respawning = false;
        } else {
            collisionForce = accumulatedCollisionImpulses / Time.deltaTime;
            collisionNormal = -accumulatedContactPositions.normalized;
            ApplyForceFromSpring();
            UpdateLatestState();
            UpdateReferenceState();
            UpdateRelativeState();
            ApplyMovement();
            accumulatedCollisionImpulses = Vector3.zero;
            accumulatedContactPositions = Vector3.zero;
            collidingCentrifuges.Clear();
        }
    }

    private Quaternion UpOrientedLookRotation(Vector3 forward, Vector3 up) {
        Vector3 adjustedForward = Vector3.ProjectOnPlane(forward, up);
        return Quaternion.LookRotation(adjustedForward, up);
    }

    private void UpdateInputValues() {
        respawning = respawning || rewind.action.IsPressed();
        rollInputValue = roll.action.ReadValue<Vector3>();
        float crouchInputValue = crouch.action.ReadValue<float>();
        float jumpInputValue = jump.action.ReadValue<float>();
        if (crouchInputValue > 0) {
            remainingCrouchTime = Mathf.Min(remainingCrouchTime + Time.deltaTime, crouchTime);
            remainingJumpTime = 0;
        } else if (jumpInputValue > 0) {
            remainingCrouchTime = 0;
            remainingJumpTime = 0;
        } else if (jump.action.WasReleasedThisFrame()) {
            remainingJumpTime = jumpTime;
        } else if (crouching) {
            remainingCrouchTime = Mathf.Max(remainingCrouchTime - Time.deltaTime, 0);
        } else if (jumping) {
            remainingJumpTime = Mathf.Max(remainingJumpTime - Time.deltaTime, 0);
        }
        if (crouching) {
            springInputValue = -crouchInputValue;
        } else if (!jumping) {
            springInputValue = -jumpInputValue;
        } else if (springInputValue < 0) {
            springInputValue = Mathf.Min((collisionForce / springStiffness + springPosition).magnitude / springLength, 1);
        }
    }

    // https://en.wikipedia.org/wiki/Simple_harmonic_motion#Dynamics
    // https://en.wikipedia.org/wiki/Complex_harmonic_motion#Damped_harmonic_motion
    // https://en.wikipedia.org/wiki/Exponential_decay
    private void ApplyForceToSpring(Vector3 force, float deltaTime) {
        Vector3 F = force;
        float dt = deltaTime;
        float k = springStiffness;
        Vector3 x_0 = springPosition;
        Vector3 v_0 = springVelocity;
        Vector3 x_eq = F / k;
        Vector3 x_t;
        Vector3 v_t;
        if (crouching || headDamping == 1) {
            float w = naturalAngularFrequency;
            float l = naturalAngularFrequency;
            float exp_ldt = Mathf.Exp(-l * dt);
            Vector3 dx = exp_ldt * (x_0 - x_eq + (v_0 + w * (x_0 - x_eq)) * dt);
            x_t = x_eq + dx;
            v_t = exp_ldt * (v_0 - dt * w * (v_0 + w * (x_0 - x_eq)));
        } else {
            float w = dampedAngularFrequency;
            float l = headDamping * naturalAngularFrequency;
            float exp_ldt = Mathf.Exp(-l * dt);
            float cos_wdt = Mathf.Cos(w * dt);
            float sin_wdt = Mathf.Sin(w * dt);
            Vector3 dx = exp_ldt * ((1 - cos_wdt) * (x_eq - x_0) + sin_wdt * v_0 / w);
            x_t = x_0 + dx;
            v_t = exp_ldt * (cos_wdt * v_0 + sin_wdt * w * (x_eq - x_0));
        }
        springPosition = x_t;
        springVelocity = v_t;
    }

    // incorrect when not airborne, but super good enough
    // this solution causes a sort of magnetism to walls
    private void ApplyForceFromSpring() {
        if (airborne) {
            body.AddForce(fixedSpringVelocity - springVelocity, ForceMode.VelocityChange);
        } else {
            body.AddForce((springPosition - fixedSpringPosition) * springStiffness, ForceMode.Force);
        }
        fixedSpringVelocity = springVelocity;
        fixedSpringPosition = springPosition;
    }

    // yaw causes side to side movement due to delay in head rotation and collision tracking
    private void ApplyMovement() {
        Vector3 motorTorque = Vector3.zero;
        if (rollInputValue.sqrMagnitude > 0) {
            float logarithmicSpeedRatio = relative.angularVelocity.sqrMagnitude / sqrMaxAngularSpeed;
            float directionalCoefficient = .5f * (1 + Vector3.Dot(relative.angularVelocity.normalized, head.rotation * rollInputValue));
            float controlRatio = 1 - (directionalCoefficient * logarithmicSpeedRatio);
            if (controlRatio > 0) {
                motorTorque = head.rotation * Vector3.ClampMagnitude(rollInputValue, controlRatio) * rollTorque;
                relative.angularAcceleration += motorTorque / body.mass;
                Vector3 fixedDeltaRelativeAngularVelocity = relative.angularAcceleration * Time.fixedDeltaTime;
                relative.angularVelocity += fixedDeltaRelativeAngularVelocity;
            }
        }
        float brakePressureRatio = Mathf.Min(1, (springPosition / springLength).sqrMagnitude);
        Vector3 resistanceTorque = Vector3.ClampMagnitude(-relative.angularVelocity, brakePressureRatio) * brakeTorque;
        Vector3 appliedTorque = Vector3.ClampMagnitude(motorTorque + resistanceTorque, Mathf.Max(rollTorque, brakeTorque));
        body.AddTorque(appliedTorque, ForceMode.Force);
        UpdateMovementVisuals(resistanceTorque, motorTorque, appliedTorque);
    }

    public void Respawn() {
        body.rotation = lastHeadRotation = spawn.rotation;
        body.position = spawn.position;
        fixedSpringPosition = springPosition = Vector3.zero;
        fixedSpringVelocity = springVelocity = Vector3.zero;
        remainingJumpTime = remainingCrouchTime = 0;
        accumulatedCollisionImpulses = Vector3.zero;
        accumulatedContactPositions = Vector3.zero;
        collidingCentrifuges.Clear();
        InheritSpawnVelocity();
    }

    private void InheritSpawnVelocity() {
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

    // incorrect due to collision tracking delay, super good enough
    // may eventually use a 2nd physics scene for more accuracy (at the cost of doubling the impact of higher fixed timestep)
    private void UpdateLatestState() {
        Vector3 fixedDeltaLinearVelocity = (body.GetAccumulatedForce(Time.fixedDeltaTime) + accumulatedCollisionImpulses) / body.mass;
        Vector3 fixedDeltaAngularVelocity = body.GetAccumulatedTorque(Time.fixedDeltaTime) / body.mass;
        latest.position = body.position;
        latest.linearVelocity = body.linearVelocity + fixedDeltaLinearVelocity;
        latest.angularVelocity = body.angularVelocity + fixedDeltaAngularVelocity;
        latest.linearAcceleration = fixedDeltaLinearVelocity / Time.fixedDeltaTime;
        latest.angularAcceleration = fixedDeltaAngularVelocity / Time.fixedDeltaTime;
        gForce = latest.linearAcceleration / g;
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
    private void UpdateRelativeState() {
        relative.position = latest.position - referenceFrame.position;
        Vector3 tangentialVelocity = Vector3.Cross(referenceFrame.angularVelocity, relative.position);
        relative.linearVelocity = latest.linearVelocity - referenceFrame.linearVelocity - tangentialVelocity;
        relative.angularVelocity = latest.angularVelocity - referenceFrame.angularVelocity;
        Vector3 eulerAcceleration = -Vector3.Cross(referenceFrame.angularAcceleration, relative.position);
        Vector3 coriolisAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, relative.linearVelocity) * 2;
        Vector3 centrifugalAcceleration = -Vector3.Cross(referenceFrame.angularVelocity, tangentialVelocity);
        Vector3 apparentAcceleration = centrifugalAcceleration + coriolisAcceleration + eulerAcceleration;
        relative.linearAcceleration = apparentAcceleration + latest.linearAcceleration - referenceFrame.linearAcceleration;
        relative.angularAcceleration = latest.angularAcceleration - referenceFrame.angularAcceleration;
        Vector3 radialPosition = Vector3.ProjectOnPlane(relative.position, referenceFrame.angularVelocity);
        apparentGravity = Vector3.Project(apparentAcceleration, radialPosition) / g;
        apparentDrift = Vector3.ProjectOnPlane(apparentAcceleration, radialPosition) / g;
    }

    // called from internal physics update (after fixed update)
    // this effectively causes a 1 update delay in collision tracking
    // https://docs.unity3d.com/6000.2/Documentation/Manual/execution-order.html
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
            accumulatedCollisionImpulses += contactImpulse;
            if (relativeContactPosition.sqrMagnitude > sqrBodyRadius) {
                float separationRatio = contact.separation / Physics.defaultContactOffset;
                float contactAccuracy = Mathf.Clamp(1 - separationRatio, 0, 1);
                relativeContactPosition *= contactAccuracy * contactAccuracy;
            }
            accumulatedContactPositions += relativeContactPosition;
        }
        if (collision.body != null) {
            CentrifugeController collisionCentrifuge = collision.body.GetComponent<CentrifugeController>();
            if (collisionCentrifuge != null && !collidingCentrifuges.Contains(collisionCentrifuge)) {
                collidingCentrifuges.Add(collisionCentrifuge);
            }
        }
    }

    // currently for debugging, may later be repurposed for HUD info
    private void UpdateMovementVisuals(Vector3 brakeTorque, Vector3 rollTorque, Vector3 appliedTorque) {
        brakeTorque = Quaternion.Inverse(brakeTorqueLine.transform.rotation) * brakeTorque / maxAngularSpeed;
        rollTorque = Quaternion.Inverse(rollTorqueLine.transform.rotation) * rollTorque / maxAngularSpeed;
        appliedTorque = Quaternion.Inverse(appliedTorqueLine.transform.rotation) * appliedTorque / maxAngularSpeed;
        Vector3 angularVelocity = Quaternion.Inverse(angularVelocityLine.transform.rotation) * relative.angularVelocity / maxAngularSpeed;
        Vector3 combinedLoss = appliedTorque - (brakeTorque + rollTorque);
        Vector3 rollLoss = Vector3.Project(combinedLoss/2, rollTorque);
        Vector3 brakeLoss = Vector3.Project(combinedLoss/2, brakeTorque);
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
}