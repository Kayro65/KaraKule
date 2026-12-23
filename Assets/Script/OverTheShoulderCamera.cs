using UnityEngine;

public class OverTheShoulderCamera : MonoBehaviour
{
    [Header("Hedef Karakter")]
    public Transform target; // Idris objesi

    [Header("Omuz Üstü Konum Ayarları (Last of Us Tarzı)")]
    public Vector3 shoulderOffset = new Vector3(0.65f, 1.65f, 0f); // Sağ omuz ve göz hizası
    public float distance = 2.6f; // Karaktere uzaklık

    [Header("Fare Hassasiyeti ve Açı Sınırları")]
    public float mouseSensitivity = 2.5f;
    public float minPitch = -35f; // Aşağı bakma sınırı
    public float maxPitch = 60f;  // Yukarı bakma sınırı
    public float positionSmoothTime = 0.05f;

    [Header("Duvar Çarpışma Koruması")]
    public LayerMask collisionLayers; // Duvar/Zemin katmanları
    public float cameraRadius = 0.2f;

    private float yaw;
    private float pitch = 10f;
    private Vector3 currentVelocity;

    void Start()
    {
        if (target != null)
            yaw = target.eulerAngles.y;

        // Fare imlecini oyun ekranına kilitle ve gizle
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (target == null) return;

        // ESC ile imleci serbest bırakma, sol tık ile geri kilitleme
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Fare hareketini oku
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Omuz pivot noktası (karakterin sağ omzu hizası)
        Vector3 pivotPoint = target.position + Vector3.up * shoulderOffset.y + (rotation * Vector3.right * shoulderOffset.x);

        // İdeal kamera pozisyonu
        Vector3 desiredPosition = pivotPoint - (rotation * Vector3.forward * distance);

        // İstasyon duvarlarının arkasına geçmeyi önleyen çarpışma kontrolü
        Vector3 direction = desiredPosition - pivotPoint;
        if (Physics.SphereCast(pivotPoint, cameraRadius, direction.normalized, out RaycastHit hit, distance, collisionLayers))
        {
            desiredPosition = pivotPoint + direction.normalized * Mathf.Max(hit.distance - 0.1f, 0.4f);
        }

        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, positionSmoothTime);
        transform.rotation = rotation;
    }
}