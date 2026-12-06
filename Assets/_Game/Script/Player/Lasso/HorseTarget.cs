using UnityEngine;

public sealed class HorseTarget : MonoBehaviour
{
    public void LogCapture() => Debug.Log($"Laço capturou: {name}", this);
}
