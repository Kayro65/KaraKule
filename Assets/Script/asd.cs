using UnityEngine;

public class BarTest : MonoBehaviour
{
    public HudStatBar healthBar;

    void Start()
    {
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
                healthBar.SetValue(20, 100);
        }
    }
}