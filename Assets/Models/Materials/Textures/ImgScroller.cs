using UnityEngine;
using UnityEngine.UI;

public class ImgScroller : MonoBehaviour
{
    //https://youtu.be/3F7IVQIYHZw?si=xAdjk_YmFANyhBhQ
    public RawImage img;
    public float x;
    public float y;
    void Start()
    {
        
    }
    void Update()
    {
        img.uvRect = new Rect(img.uvRect.position + new Vector2(x, y) * Time.deltaTime, img.uvRect.size);
    }
}
