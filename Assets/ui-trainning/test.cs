using UnityEngine;
using UnityEngine.InputSystem;

public class test : MonoBehaviour
{
    public void ToggleMenu(InputAction.CallbackContext context)
    {
        Debug.Log("test menu");
    }
}

/*

using UnityEditor.Build;
using UnityEngine;
using UnityEngine.InputSystem;
public class Test : MonoBehaviour
{
    public void Jump(InputAction.CallbackContext context)
    {
        Debug.Log("jump");
    }
}

*/
