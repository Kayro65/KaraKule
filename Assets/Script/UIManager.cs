using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("HUD Kaynak Barları")]
    public Image healthBarFill;
    public Image oxygenBarFill;

    [Header("Kaybetme Ekranı")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI gameOverReasonText;

    void Start()
    {
        Time.timeScale = 1f;
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
    }

    public void UpdateBars(float healthRatio, float oxygenRatio)
    {
        if (healthBarFill != null) healthBarFill.fillAmount = healthRatio;
        if (oxygenBarFill != null) oxygenBarFill.fillAmount = oxygenRatio;
    }

    public void ShowGameOver(string reason)
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            if (gameOverReasonText != null)
                gameOverReasonText.text = reason;
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}