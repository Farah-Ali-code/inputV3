using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Collections;


public class MenuUIControllerScrpt : MonoBehaviour
{
    private bool isMenuOpen = false;
 
    private void Awake(){

    }

    private void OnEnable()
    {
        // init controller and data and view of root uxml
    }

    public void OnToggleMenu(InputAction.CallbackContext context){
        // On ne réagit qu'à la phase "Performed" pour éviter les doublons (Started/Canceled)
        if (!context.performed) return;
        Debug.Log("toggleMenu");
        isMenuOpen = !isMenuOpen;
       // this.rootElement.style.display = isMenuOpen ? DisplayStyle.Flex : DisplayStyle.None;
    }
}