using UnityEngine;

public sealed class WorldBoot : MonoBehaviour
{
    private void Start() => WorldFlow.LoadSavedWorld();
}
