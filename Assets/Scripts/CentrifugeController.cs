using UnityEngine;

public class CentrifugeController : MonoBehaviour {
    [SerializeField] private Rigidbody body;
    [SerializeField] private Vector3 spin;  // deg/s
    public Vector3 centerPosition => body.position;
    public Vector3 linearVelocity => Vector3.zero;
    public Vector3 angularVelocity => spin * Mathf.PI / 180;
    public Vector3 linearAcceleration => Vector3.zero;
    public Vector3 angularAcceleration => Vector3.zero;

    private Quaternion deltaRotation;

    void Awake() {
        deltaRotation = Quaternion.Euler(spin * Time.fixedDeltaTime);
        body.automaticCenterOfMass = false;
        body.centerOfMass = Vector3.zero;
        body.inertiaTensor = new Vector3(1, 1, 1);
    }

    void Start() {
    }

    void Update() {
    }

    void FixedUpdate() {
        body.MoveRotation(body.rotation * deltaRotation);
    }
}
