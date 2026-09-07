using UnityEngine;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject ajustesPanel;
    [SerializeField] private GameObject characterSelectPanel;

    int panelOption;

    public void ChangeMenuScreens(int screen)
    {
        panelOption = screen;

        switch (screen)
        {
            case 0: //MainMenu
                mainMenuPanel.SetActive(true);
                ajustesPanel.SetActive(false);
                characterSelectPanel.SetActive(false);
                break;

            case 1: //Ajustes
                mainMenuPanel.SetActive(false);
                ajustesPanel.SetActive(true);
                characterSelectPanel.SetActive(false);
                break;

            case 2: //Character Select
                mainMenuPanel.SetActive(false);
                ajustesPanel.SetActive(false);
                characterSelectPanel.SetActive(true);
                break;
            case 4: //Exit
                Application.Quit();
                break;
        }
    }
}
