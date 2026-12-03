using UnityEngine;

public class CustomCursor : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Cursor.visible = false; // Hides the default Unity cursor
    }

    // Update is called once per frame
    void Update()
    {
        transform.position = Input.mousePosition; // Custom cursor follows the mouse
    }
}
