using UnityEngine;

public class StationController : MonoBehaviour {
    [SerializeField] private Rigidbody rb;

    public Vector3 spinDegPerSec;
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

    public Vector3 GetSpinRadPerSec() {
        return spinDegPerSec * Mathf.PI / 180;
    }

    public Rigidbody GetRigidBody() {
        return rb;
    }
}
