using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Collections;


public class MenuUIControllerScript : MonoBehaviour
{
    private UIDocument uiDocument;

    // Éléments du UXML manipulés via leurs noms (Name dans UI Builder)
    private VisualElement rootElement;
    private bool isMenuOpen = false;
    Hashtable menuPages = new Hashtable();

    private void Awake(){
        uiDocument = GetComponent<UIDocument>();
        this.rootElement = uiDocument.rootVisualElement;
        if (rootElement == null){
            Debug.LogError("FAIL: rootVisualElement is null!");
            return;
        }
    }

    private void OnEnable()
    {
        VisualElement tabBar = rootElement.Q<VisualElement>("TabBar");
        if (tabBar != null){
            Debug.Log("PdaScreen children: " + tabBar.childCount);

            foreach (VisualElement child in tabBar.Children()){
                Debug.Log("Screen child: " + child.name);
            }
        }
        // État initial : fermer le menu proprement au démarrage
        SetMenuState(false);
        // init button with buttonClicked for them to swtich to the right page
        IEnumerable<VisualElement> pageButtonList = rootElement.Q("TabBar").Children();
        foreach (Button child in pageButtonList){
            child.clicked += () => pageButtonClicked(child);
        }
        
        // create an hashtable to be able to get the page with the button's name
        ScrollView mainMenuContentWindow = rootElement.Q<ScrollView>("ContentScrollView"); 
        foreach (VisualElement page in mainMenuContentWindow.Children()){
            Debug.Log("page: " + page.name.Substring(7));
            // the section are formatted a such SectionNameOfSection ex :SectionVideo
            this.menuPages.Add(page.name.Substring(7),page);
        }
        
        //init first page 
        //if no page hidden ==false ( donc pas de page montrer)
        // trouver le btn tabVideo et activer avec ageButtonClicked(Button btn)
    }

    void pageButtonClicked(Button btn){
        hideAllPage();
        VisualElement page = (VisualElement)this.menuPages[btn.name.Substring(3)];
        IEnumerable<VisualElement> pageButtonList = rootElement.Q("TabBar").Children();
        foreach (Button child in pageButtonList){
            child.RemoveFromClassList("tab-active");
        }
        btn.AddToClassList("tab-active");
        page.style.display = DisplayStyle.Flex;
    }

    void hideAllPage(){
        foreach (VisualElement page in this.menuPages.Values){
            page.style.display = DisplayStyle.None;
        }
    }

    /// <summary>
    /// Méthode directement liée au PlayerInput (Invoke Unity Events).
    /// Reçoit l'argument contextuel de l'Input System.
    /// </summary>
    public void OnToggleMenu(InputAction.CallbackContext context){
        // On ne réagit qu'à la phase "Performed" pour éviter les doublons (Started/Canceled)
        if (!context.performed) return;
        Debug.Log("toggleMenu");
        ToggleMenu();
    }

    private void ToggleMenu()
    {
        isMenuOpen = !isMenuOpen;
        SetMenuState(isMenuOpen);
    }

    private void SetMenuState(bool isOpen)
    {
        //Manipulation propre de l'affichage en UI Toolkit
        this.rootElement.style.display = isOpen ? DisplayStyle.Flex : DisplayStyle.None;
    }
}