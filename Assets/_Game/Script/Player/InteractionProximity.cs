using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public abstract class InteractionProximity : MonoBehaviour
{
    private readonly HashSet<PlayerInteraction> players = new();
    private SphereCollider area;

    public abstract bool CanInteract { get; }
    public abstract void SetSelected(bool selected);
    public abstract void Interact(PlayerMovement player);

    protected virtual void Awake()
    {
        area = GetComponent<SphereCollider>();
    }

    protected void OnTriggerEnter(Collider other) => Register(other);
    protected void OnTriggerStay(Collider other) => Register(other);

    private void Register(Collider other)
    {
        if (isActiveAndEnabled && other is CharacterController
            && other.TryGetComponent(out PlayerInteraction player) && player.isActiveAndEnabled)
        {
            players.Add(player);
            player.AddNearby(this);
        }
    }

    protected void OnTriggerExit(Collider other)
    {
        if (other is CharacterController && other.TryGetComponent(out PlayerInteraction player)
            && players.Remove(player))
        {
            player.RemoveNearby(this);
        }
    }

    protected virtual void OnDisable()
    {
        foreach (PlayerInteraction player in players)
        {
            if (player != null)
                player.RemoveNearby(this);
        }

        players.Clear();
        SetSelected(false);
    }

    public bool Contains(PlayerInteraction player)
    {
        return isActiveAndEnabled && area.enabled && player.isActiveAndEnabled
            && player.Body.enabled && players.Contains(player)
            && Physics.ComputePenetration(
                area, area.transform.position, area.transform.rotation,
                player.Body, player.transform.position, player.transform.rotation, out _, out _);
    }

    public PlayerInteraction FindClosestPlayer(Vector3 position)
    {
        PlayerInteraction closest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (PlayerInteraction player in players)
        {
            if (player == null || !Contains(player))
                continue;

            Vector3 offset = player.transform.position - position;
            offset.y = 0f;
            if (offset.sqrMagnitude < bestDistance)
            {
                closest = player;
                bestDistance = offset.sqrMagnitude;
            }
        }

        return closest;
    }
}
