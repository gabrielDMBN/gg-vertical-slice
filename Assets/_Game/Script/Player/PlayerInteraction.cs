using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerInteraction : MonoBehaviour
{
    private readonly HashSet<NpcProximity> nearby = new();
    private InputAction interactAction;
    private PlayerMovement movement;

    public CharacterController Body { get; private set; }

    private void Awake()
    {
        Body = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        interactAction = InputSystem.actions?.FindAction("Player/Interact");
        if (interactAction == null)
        {
            Debug.LogError("PlayerInteraction requires the project-wide Player/Interact action.", this);
            enabled = false;
        }
    }

    public void AddNearby(NpcProximity area) => nearby.Add(area);
    public void RemoveNearby(NpcProximity area) => nearby.Remove(area);

    private void OnDisable() => nearby.Clear();

    private void Update()
    {
        if (!interactAction.WasPressedThisFrame())
            return;

        NpcDialogue closest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (NpcProximity area in nearby)
        {
            if (area == null || !area.Contains(this))
                continue;

            NpcDialogue dialogue = area.Dialogue;
            if (dialogue == null || !dialogue.CanInteract)
                continue;

            float distance = (dialogue.transform.position - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                closest = dialogue;
                bestDistance = distance;
            }
        }

        if (closest != null)
            closest.Interact(movement);
    }
}
