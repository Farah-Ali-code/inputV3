using UnityEngine;
            using UnityEngine.UIElements;
            using UnityEngine.InputSystem;
            using System.Collections.Generic;
            using System.Collections;
            
            public class MenuUIControllerScript : MonoBehaviour
            {
                private RootBackgroundController rootControllerClass;
                private RootBackgroundData rootDataClass;
                private RootBackgroundView rootViewClass;
                
                private bool isMenuOpen = false;
            
                private void Awake(){
                }

                private void OnEnable()
                {
                    // init controller and data and view of root uxml
                    UIDocument  rootUxml = gameObject.GetComponent<UIDocument >();
                    rootControllerClass = new RootBackgroundController(rootUxml.rootVisualElement);
                }

                public void OnToggleMenu(InputAction.CallbackContext context){
                    // On ne réagit qu'à la phase "Performed" pour éviter les doublons (Started/Canceled)
                    if (!context.performed) return;
                    Debug.Log("toggleMenu");

                    if(isMenuOpen){
                        rootControllerClass.Show();
                    }else{
                        rootControllerClass.Hide();
                    }
                    isMenuOpen = !isMenuOpen;
                }
            }
            