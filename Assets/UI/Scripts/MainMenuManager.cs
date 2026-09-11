using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [SerializeField] private GameObject confirmationScreen;
    [Header("Cards Zoom")]
    [SerializeField] private GameObject dpsCardZoom;
    [SerializeField] private GameObject tnkCardZoom;
    [SerializeField] private GameObject hlrCardZoom;

    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject ajustesPanel;
    [SerializeField] private GameObject characterSelectPanel;

    [Header("Darkeners")]
    [SerializeField] private GameObject dpsCardDarkener;
    [SerializeField] private GameObject tnkCardDarkener;
    [SerializeField] private GameObject hlrCardDarkener;
    [SerializeField] private GameObject screenDarkener;

    [Header("CardGroups")]
    [SerializeField] private GameObject dpsCardGroup;
    [SerializeField] private GameObject tnkCardGroup;
    [SerializeField] private GameObject hlrCardGroup;

    int panelOption;

    public static MainMenuManager Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(this);
        }
    }

    public void ChangeMenuScreens(int screen)
    {
        panelOption = screen;

        switch (screen)
        {
            case 0: //MainMenu
                mainMenuPanel.SetActive(true);
                ajustesPanel.SetActive(false);
                characterSelectPanel.SetActive(false);
                UI_CardSelectionController.Instance.selectedCharacters.Clear();
                UI_CardSelectionController.Instance.confirmSelectionButton.SetActive(false);
                dpsCardDarkener.SetActive(false);
                tnkCardDarkener.SetActive(false);
                hlrCardDarkener.SetActive(false);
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

    public void ScreenDarkenControl(bool interruptor)
    {
        screenDarkener.SetActive(interruptor);
    }

    public void ShowCardZoomIn(int ID, bool show)
    {
        switch (ID)
        {
            case 0:
                if (show == true)
                {
                    dpsCardZoom.SetActive(true);
                }
                else dpsCardZoom.SetActive(false);
                break;
            case 1:
                if (show == true)
                {
                    tnkCardZoom.SetActive(true);
                }
                else tnkCardZoom.SetActive(false);
                break;
            case 2:
                if (show == true)
                {
                    hlrCardZoom.SetActive(true);
                }
                else hlrCardZoom.SetActive(false);
                break;
        }
    }

    public void ShowCardSelectionDarkener(int ID)
    {
        switch (ID)
        {
            case 0:
                dpsCardDarkener.SetActive(true);
                break;
            case 1:
                tnkCardDarkener.SetActive(true);
                break;
            case 2:
                hlrCardDarkener.SetActive(true);
                break;
        }
    }

    public void ShowConfirmationScreen(bool show)
    {
        confirmationScreen.SetActive(show);
    }

    public void ShowCardGroups(int ID)
    {
        switch (ID)
        {
            case 0:
                dpsCardGroup.SetActive(true);
                tnkCardGroup.SetActive(false);
                hlrCardGroup.SetActive(false);
                break;
            case 1:
                dpsCardGroup.SetActive(false);
                tnkCardGroup.SetActive(true);
                hlrCardGroup.SetActive(false);
                break;
            case 2:
                dpsCardGroup.SetActive(false);
                tnkCardGroup.SetActive(false);
                hlrCardGroup.SetActive(true);
                break;
            case 3:
                dpsCardGroup.SetActive(true);
                tnkCardGroup.SetActive(true);
                hlrCardGroup.SetActive(true);
                break;
        }
    }

    public void LoadGameScene()
    {
        SceneManager.LoadScene("MesaAuto");
    }
}
