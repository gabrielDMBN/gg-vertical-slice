using UnityEngine;

[CreateAssetMenu(menuName = "Item/Item Preview")]
public sealed class ItemPreview : ScriptableObject
{
    [SerializeField] private string displayName;
    [SerializeField] private GameObject model;

    public string DisplayName => displayName;
    public GameObject Model => model;
}
