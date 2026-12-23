using UnityEngine;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance { get; private set; }

    [Header("Arayüz (UI) Bağlantısı")]
    public GameObject gameOverPanel;

    [Header("Kilitlenecek Oyuncu Bileşenleri")]
    public PlayerController playerController;
    public OverTheShoulderCamera thirdPersonCamera;

    private bool isGameOver = false;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
    }

    void Start()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (playerController == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                playerController = playerObj.GetComponent<PlayerController>();
        }

        if (thirdPersonCamera == null && Camera.main != null)
            thirdPersonCamera = Camera.main.GetComponent<OverTheShoulderCamera>();
    }

    public void TriggerGameOver()
    {
        if (isGameOver) return;
        isGameOver = true;

        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.TriggerGameOver();
            return;
        }

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        if (playerController != null) playerController.enabled = false;
        if (thirdPersonCamera != null) thirdPersonCamera.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void RestartLevel()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.RestartLevel();
    }

    public void ResetGameOverState()
    {
        isGameOver = false;
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (playerController != null) playerController.enabled = true;
        if (thirdPersonCamera != null) thirdPersonCamera.enabled = true;
    }
}
