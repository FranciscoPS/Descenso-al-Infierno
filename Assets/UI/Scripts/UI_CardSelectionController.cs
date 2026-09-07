using UnityEngine;
using System.Collections.Generic;

public class UI_CardSelectionController : MonoBehaviour
{
    [SerializeField] private GameObject dpsCardZoom;
    [SerializeField] private GameObject tnkCardZoom;
    [SerializeField] private GameObject hlrCardZoom;

    public List<GameObject> totalCharacters = new List<GameObject>();
    public List<GameObject> selectedCharacters = new List<GameObject>();

    public void SelectCharacter(int ID)
    {
        selectedCharacters.Add(totalCharacters[ID]);
    }

    public void ShowZoomIn()
    {

    }
}
