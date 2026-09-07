using UnityEngine;
using System.Collections.Generic;

public class UI_CardSelectionController : MonoBehaviour
{
    public List<GameObject> totalCharacters = new List<GameObject>();
    public List<GameObject> selectedCharacters = new List<GameObject>();

    public void SelectCharacter(int ID)
    {
        selectedCharacters.Add(totalCharacters[ID]);
    }

    public void ShowZoomIn(int ID)
    {
        MainMenuManager.Instance.ScreenDarkenControl(true);
        MainMenuManager.Instance.ShowCardZoomIn(ID, true);
    }
}
