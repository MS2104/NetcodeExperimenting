using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 15f;
    [SerializeField] private Transform orientation; // Add this field
    [SerializeField] private Transform cameraTransform;

    public bool canMove;

    private Rigidbody rb;
    private bool isGrounded;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearDamping = 0.1f;
        rb.useGravity = true; // Ensure gravity is enabled
        canMove = true;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && isGrounded && canMove)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z); // Updated to use linearVelocity
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    private void FixedUpdate()
    {
        if (canMove)
        {
            float moveX = Input.GetAxisRaw("Horizontal");
            float moveZ = Input.GetAxisRaw("Vertical");

            Vector3 moveDirection = cameraTransform.forward * moveZ + cameraTransform.right * moveX;
            moveDirection.y = 0;
            moveDirection = moveDirection.normalized;

            if (moveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 targetVelocity = moveDirection * moveSpeed;
                Vector3 velocityChange = targetVelocity - new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                rb.AddForce(velocityChange, ForceMode.VelocityChange);
            }
            else if (isGrounded)
            {
                Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                rb.AddForce(-horizontalVelocity * 5f, ForceMode.Acceleration);
            }
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        isGrounded = collision.contacts[0].normal.y > 0.7f;
        canMove = true;
    }

    private void OnCollisionExit(Collision collision)
    {
        isGrounded = false;
    }
}
