using UnityEngine;
using UnityEngine.InputSystem;

public class InteractiveRebind : MonoBehaviour
{

    [Header("Glisse ton composant PlayerInput du cube ici dans l'inspecteur")]
    [SerializeField] private PlayerInput playerInput;


    private InputActionReference rebindActionRef; // Optionnel selon ton setup

    private void Awake()
    {
    
    }


    private void Start()
    {
        
        // On récupère l'Action Map "moove" et on cherche l'action "Jump" via son nom (string)
        InputAction jumpAction = playerInput.actions.FindAction("Jump");;

        if (jumpAction != null)
        {
            StartRebind(jumpAction);
        }
        else
        {
            Debug.LogError("Impossible de trouver l'action 'Jump' ! Vérifie l'orthographe exacte dans l'asset.");
        }
    }

    private void StartRebind(InputAction action)
    {
        Debug.Log("Appuie sur n'importe quelle touche pour remapper le saut...");

        // 1. On désactive l'action pendant qu'on la modifie (recommandé par Unity)
        action.Disable();

        // 2. On lance l'opération interactive (exactement comme dans la doc)
        var rebindOperation = action.PerformInteractiveRebinding()
            // .WithControlsExcluding("Mouse") // (Optionnel) Exclure la souris si tu veux
            .OnComplete(operation =>
            {
                Debug.Log($"<color=green>Rebind réussi ! Nouvelle touche : {action.bindings[0].effectivePath}</color>");
                
                // 3. IMPORTANT : Toujours libérer la mémoire (comme indiqué dans la doc)
                operation.Dispose();

                // 4. On réactive l'action
                action.Enable();
            })
            .OnCancel(operation =>
            {
                Debug.Log("Rebind annulé.");
                operation.Dispose();
                action.Enable();
            })
            .Start(); // Lance l'écoute des entrées clavier/manette
    }
}