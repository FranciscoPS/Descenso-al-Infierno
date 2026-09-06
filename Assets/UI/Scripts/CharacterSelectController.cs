using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class CharacterSelectController : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button sortSpdBtn;
    [SerializeField] private Button sortAtkBtn;
    [SerializeField] private Button sortDefBtn;
    [SerializeField] private Button sortHlrBtn;
    [SerializeField] private Button disSortSpdBtn;
    [SerializeField] private Button disSortAtkBtn;
    [SerializeField] private Button disSortDefBtn;
    [SerializeField] private Button disSortHlrBtn;

    [Header("Sort Windows")]
    [SerializeField] private GameObject spdSortwindow;
    [SerializeField] private GameObject atkSortwindow;
    [SerializeField] private GameObject defSortwindow;
    [SerializeField] private GameObject hlrSortwindow;

    public List<GameObject> selectedCharacters = new List<GameObject>();

    public void SortSpd()
    {
        //Windows
        spdSortwindow.SetActive(true);
        atkSortwindow.SetActive(false);
        defSortwindow.SetActive(false);
        hlrSortwindow.SetActive(false);

        //Active Buttons
        sortSpdBtn.gameObject.SetActive(false);
        sortAtkBtn.gameObject.SetActive(true);
        sortDefBtn.gameObject.SetActive(true);
        sortHlrBtn.gameObject.SetActive(true);

        //Disabled Buttons
        disSortSpdBtn.gameObject.SetActive(true);
        disSortAtkBtn.gameObject.SetActive(false);
        disSortDefBtn.gameObject.SetActive(false);
        disSortHlrBtn.gameObject.SetActive(false);
    }

    public void SortAtk()
    {
        //Windows
        spdSortwindow.SetActive(false);
        atkSortwindow.SetActive(true);
        defSortwindow.SetActive(false);
        hlrSortwindow.SetActive(false);

        //Active Buttons
        sortSpdBtn.gameObject.SetActive(true);
        sortAtkBtn.gameObject.SetActive(false);
        sortDefBtn.gameObject.SetActive(true);
        sortHlrBtn.gameObject.SetActive(true);

        //Disabled Buttons
        disSortSpdBtn.gameObject.SetActive(false);
        disSortAtkBtn.gameObject.SetActive(true);
        disSortDefBtn.gameObject.SetActive(false);
        disSortHlrBtn.gameObject.SetActive(false);
    }

    public void SortDef()
    {
        //Windows
        spdSortwindow.SetActive(false);
        atkSortwindow.SetActive(false);
        defSortwindow.SetActive(true);
        hlrSortwindow.SetActive(false);

        //Active Buttons
        sortSpdBtn.gameObject.SetActive(true);
        sortAtkBtn.gameObject.SetActive(true);
        sortDefBtn.gameObject.SetActive(false);
        sortHlrBtn.gameObject.SetActive(true);

        //Disabled Buttons
        disSortSpdBtn.gameObject.SetActive(false);
        disSortAtkBtn.gameObject.SetActive(false);
        disSortDefBtn.gameObject.SetActive(true);
        disSortHlrBtn.gameObject.SetActive(false);
    }

    public void SortHlr()
    {
        //Windows
        spdSortwindow.SetActive(false);
        atkSortwindow.SetActive(false);
        defSortwindow.SetActive(false);
        hlrSortwindow.SetActive(true);

        //Active Buttons
        sortSpdBtn.gameObject.SetActive(true);
        sortAtkBtn.gameObject.SetActive(true);
        sortDefBtn.gameObject.SetActive(true);
        sortHlrBtn.gameObject.SetActive(false);

        //Disabled Buttons
        disSortSpdBtn.gameObject.SetActive(false);
        disSortAtkBtn.gameObject.SetActive(false);
        disSortDefBtn.gameObject.SetActive(false);
        disSortHlrBtn.gameObject.SetActive(true);
    }


}
