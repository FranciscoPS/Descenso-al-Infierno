using UnityEngine;
using System.Collections.Generic;

public class UI_CardSelectionController : MonoBehaviour
{
    public static UI_CardSelectionController Instance;

    public List<GameObject> totalCharacters = new List<GameObject>();
    public List<GameObject> selectedCharacters = new List<GameObject>();

    [SerializeField] public GameObject confirmSelectionButton;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }
    public void SelectCharacter(int ID)
    {
        selectedCharacters.Add(totalCharacters[ID]);
        if (selectedCharacters.Count == 3)
        {
            confirmSelectionButton.SetActive(true);
        }
    }

    public void DeselectCharacter(int ID)
    {
        selectedCharacters.Remove(totalCharacters[ID]);
        if (selectedCharacters.Count < 3)
        {
            confirmSelectionButton.SetActive(false);
        }
    }

    public void ShowZoomIn(int ID)
    {
        MainMenuManager.Instance.ScreenDarkenControl(true);
        MainMenuManager.Instance.ShowCardZoomIn(ID, true);
    }

    public void HideZoomIn(int ID)
    {
        MainMenuManager.Instance.ScreenDarkenControl(false);
        MainMenuManager.Instance.ShowCardZoomIn(ID, false);
    }
}
