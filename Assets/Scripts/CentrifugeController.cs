using UnityEngine;

public class CentrifugeController : MonoBehaviour {
    [SerializeField] private Vector3 spinDegPerSec;
    public Rigidbody rb;

    private Quaternion deltaRotation;

    void Awake() {
        deltaRotation = Quaternion.Euler(spinDegPerSec * Time.fixedDeltaTime);
    }

    void Start() {

    }

    void Update() {
    }

    void FixedUpdate() {
        rb.MoveRotation(rb.rotation * deltaRotation);
    }

    public Vector3 GetAngularVelocity() {
        return spinDegPerSec * Mathf.PI / 180;
    }

    public Rigidbody GetRigidBody() {
        return rb;
    }
}
