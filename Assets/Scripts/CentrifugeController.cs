using UnityEngine;

public class CentrifugeController : MonoBehaviour {
    [SerializeField] private Vector3 spinDegPerSec;
    [SerializeField] private Rigidbody body;
    public Vector3 centerPosition => body.position;
    public Vector3 linearVelocity => Vector3.zero;
    public Vector3 angularVelocity => spinDegPerSec * Mathf.PI / 180;
    public Vector3 linearAcceleration => Vector3.zero;
    public Vector3 angularAcceleration => Vector3.zero;

    private Quaternion deltaRotation;

    void Awake() {
        deltaRotation = Quaternion.Euler(spinDegPerSec * Time.fixedDeltaTime);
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
