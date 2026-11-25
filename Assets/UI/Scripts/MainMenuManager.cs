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

        // La selección de personajes ya no se muestra nunca: Jugar entra directo a la partida.
        if (characterSelectPanel != null) characterSelectPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    public void ChangeMenuScreens(int screen)
    {
        panelOption = screen;

        switch (screen)
        {
            case 0: //MainMenu
                if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
                CloseOptions();
                if (characterSelectPanel != null) characterSelectPanel.SetActive(false);
                if (UI_CardSelectionController.Instance != null)
                {
                    UI_CardSelectionController.Instance.selectedCharacters.Clear();
                    if (UI_CardSelectionController.Instance.confirmSelectionButton != null)
                        UI_CardSelectionController.Instance.confirmSelectionButton.SetActive(false);
                }
                if (dpsCardDarkener != null) dpsCardDarkener.SetActive(false);
                if (tnkCardDarkener != null) tnkCardDarkener.SetActive(false);
                if (hlrCardDarkener != null) hlrCardDarkener.SetActive(false);
                break;

            case 1: //Opciones: se abren encima del menú principal
                OpenOptions();
                break;

            case 2: //Jugar: directo a la partida, sin selección de personajes
                LoadGameScene();
                break;
            case 4: //Exit
                Application.Quit();
                break;
        }
    }

    private void OpenOptions()
    {
        var options = ajustesPanel != null ? ajustesPanel.GetComponent<DescensoCartas3D.Menus.OptionsPanel>() : null;
        if (options == null) options = FindAnyObjectByType<DescensoCartas3D.Menus.OptionsPanel>(FindObjectsInactive.Include);
        if (options != null) options.Open();
        else if (ajustesPanel != null) ajustesPanel.SetActive(true);
    }

    private void CloseOptions()
    {
        if (ajustesPanel == null) return;
        var options = ajustesPanel.GetComponent<DescensoCartas3D.Menus.OptionsPanel>();
        if (options != null) options.Close();
        else ajustesPanel.SetActive(false);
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

    /// <summary>Carga la partida. Es lo único que hace Jugar: la selección de personajes ya no se muestra.</summary>
    public void LoadGameScene()
    {
        SceneManager.LoadScene("MesaAuto");
    }
}
