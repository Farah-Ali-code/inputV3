using System;
using UnityEngine;
// to have acces to uidocument class
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Collections;

public class mainMenu : MonoBehaviour
{
    /*
    Hashtable menuPages;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        UIDocument  mainMenuUI = gameObject.GetComponent<UIDocument >();
        IEnumerable<VisualElement> pageButtonList = mainMenuUI.rootVisualElement.Q<VisualElement>("Pda-Screen").Children();
        foreach (Button child in pageButtonList)
        {
            Debug.Log(child.name);
            child.clicked += () => ButtonClicked(child.name);
        }
        ScrollView mainMenuContentWindow = mainMenuUI.rootVisualElement.Q<ScrollView>("ContentScrollView"); 
        foreach (VisualElement page in mainMenuContentWindow.Children())
        {
            // the section are formatted a such SectionNameOfSection ex :SectionVideo
            this.menuPages.Add(page.name.Substring(6),page);
        }
        
    }

    void ButtonClicked(string ButtonName)
    {
       hideAllPage();
       VisualElement page =(VisualElement)this.menuPages[ButtonName];
       page.style.display = DisplayStyle.Flex;
    }

    void hideAllPage()
    {
        foreach (VisualElement page in this.menuPages.Values)
        {
            page.style.display = DisplayStyle.None;
        }
    }



    // Update is called once per frame
    void Update()
    {
        
    }
    */
}
