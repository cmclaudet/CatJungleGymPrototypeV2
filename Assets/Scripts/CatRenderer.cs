using UnityEngine;

public class CatRenderer : MonoBehaviour
{
    public SpriteRenderer faceSpriteRenderer;
    public Sprite sleepFace;
    public Sprite defaultFace;

    public void SetExpression(Expressions expression)
    {
        if (expression == Expressions.Default)
        {
            faceSpriteRenderer.sprite = defaultFace;
        } 
        else if (expression == Expressions.Sleep)
        {
            faceSpriteRenderer.sprite = sleepFace;
        }
    }
}