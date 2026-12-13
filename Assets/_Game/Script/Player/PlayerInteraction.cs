using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] private MissionHudController missionHud;
    private readonly HashSet<InteractionProximity> nearby = new();
    private InteractionProximity selected;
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

    public void AddNearby(InteractionProximity area) => nearby.Add(area);
    public void RemoveNearby(InteractionProximity area)
    {
        nearby.Remove(area);
        if (selected == area)
            Select(null);
    }

    private void OnDisable()
    {
        Select(null);
        nearby.Clear();
    }

    private void LateUpdate()
    {
        if (GameMenuController.BlocksGameplay)
            return;

        if ((movement != null && movement.IsInspectingItem)
            || (missionHud != null && missionHud.BlocksWorldInteraction))
        {
            Select(null);
            return;
        }

        InteractionProximity closest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (InteractionProximity area in nearby)
        {
            if (area == null || !area.CanInteract || !area.Contains(this))
                continue;

            Vector3 offset = area.transform.position - transform.position;
            offset.y = 0f;
            float distance = offset.sqrMagnitude;
            if (distance < bestDistance || (distance == bestDistance && area == selected))
            {
                closest = area;
                bestDistance = distance;
            }
        }

        Select(closest);
        if (closest != null && !DialogueManager.SkippedThisFrame && interactAction.WasPressedThisFrame())
        {
            GameSfx.Play(Sfx.Interact);
            closest.Interact(movement);
            if (!closest.CanInteract)
                Select(null);
        }
    }

    private void Select(InteractionProximity target)
    {
        if (selected == target)
            return;
        if (selected != null)
            selected.SetSelected(false);
        selected = target;
        if (selected != null)
            selected.SetSelected(true);
    }
}
