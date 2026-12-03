using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuManager : MonoBehaviour
{

    public GameObject pauseMenu;

    // Pause
    public void Pause() {
        pauseMenu.SetActive(true);
        Time.timeScale = 0f;
    }

    // Resume
    public void Resume() {
        pauseMenu.SetActive(false);
        Time.timeScale = 1f;
    }

}
