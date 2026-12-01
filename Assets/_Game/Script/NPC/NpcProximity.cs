using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public class NpcProximity : MonoBehaviour
{
    [SerializeField] private NpcDialogue dialogue;

    private readonly HashSet<PlayerInteraction> players = new();
    private SphereCollider area;

    public NpcDialogue Dialogue => dialogue;

    private void Awake()
    {
        area = GetComponent<SphereCollider>();
    }

    private void OnTriggerEnter(Collider other) => Register(other);
    private void OnTriggerStay(Collider other) => Register(other);

    private void Register(Collider other)
    {
        if (isActiveAndEnabled && other is CharacterController
            && other.TryGetComponent(out PlayerInteraction player) && player.isActiveAndEnabled)
        {
            players.Add(player);
            player.AddNearby(this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other is CharacterController && other.TryGetComponent(out PlayerInteraction player)
            && players.Remove(player))
        {
            player.RemoveNearby(this);
        }
    }

    private void OnDisable()
    {
        foreach (PlayerInteraction player in players)
        {
            if (player != null)
                player.RemoveNearby(this);
        }

        players.Clear();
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
