using UnityEngine;

public class UICards : MonoBehaviour
{
    public int cardID;
    public int cardClass;
    public int cardSPD;

    public void SelectCharacter()
    {
        UI_CardSelectionController.Instance.SelectCharacter(cardID);
        UI_CardSelectionController.Instance.HideZoomIn(cardID);
        MainMenuManager.Instance.ShowCardSelectionDarkener(cardID);
    }
}
